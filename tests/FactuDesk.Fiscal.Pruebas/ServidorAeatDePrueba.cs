using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Xml.Linq;

namespace FactuDesk.Fiscal.Verifactu.Pruebas;

internal static class LecturaXml
{
    public static string? Valor(this XElement x, string ruta) => ruta.Split('/').Aggregate((XElement?)x, (n, paso) => n?.Element(Espacios.Informacion + paso))?.Value;
}

/// <summary>
/// Imita, para las pruebas, las reglas publicadas de la AEAT. **No es la AEAT**: pasar estas pruebas no demuestra que el servicio real
/// acepte los registros. Lo que recibe y lo que contesta se valida contra los esquemas oficiales.
/// </summary>
internal sealed class ServidorAeatDePrueba : ITransporteAeat
{
    private static readonly XNamespace I = Espacios.Informacion;
    private static readonly XNamespace R = Espacios.Respuesta;
    private static readonly XNamespace C = Espacios.RespuestaConsulta;
    private readonly HashSet<string> _instalaciones = [];

    public ServidorAeatDePrueba(Func<DateTimeOffset> hora) => Hora = hora;

    public Func<DateTimeOffset> Hora { get; set; }
    public Dictionary<(string Num, string Fecha), (XElement Xml, string Estado, int? Codigo, string? Error)> Registro { get; } = [];
    public HashSet<string> FueraDelCenso { get; } = [];
    public List<XElement> Recibidos { get; } = [];
    public int Envios { get; private set; }
    public int Consultas { get; private set; }
    public int Espera { get; set; } = 60;
    public int TamanoPagina { get; set; } = 10_000;

    /// <summary>No llega a salir.</summary>
    public bool SinConexion { get; set; }

    /// <summary>La AEAT lo procesa, pero la respuesta no vuelve.</summary>
    public bool PierdeLaRespuesta { get; set; }
    public string? Fallo { get; set; }

    /// <summary>
    /// Su documentación no aclara qué devuelve al consultar una factura anulada, si los datos de la anulación o los del alta. Y dice dos cosas de otras
    /// dos: anular lo ya anulado se admite (validaciones, 6.2) o es el error 3001, y el estado de una factura es «Correcto» (esquema) o «Correcta»
    /// (ejemplo del manual). El programa tiene que funcionar de las dos maneras.
    /// </summary>
    public bool DeLaOtraManera { get; set; }
    public HttpStatusCode? CodigoHttp { get; set; }
    public Dictionary<string, (string Resultado, string Nombre)> Censo { get; } = [];

    public Task<RespuestaHttp> EnviarAsync(Uri direccion, byte[] sobre, X509Certificate2 certificado, CancellationToken cancelacion)
    {
        cancelacion.ThrowIfCancellationRequested();
        if (SinConexion) throw new HttpRequestException(HttpRequestError.NameResolutionError, "sin red");
        if (CodigoHttp is { } codigo) return Contestar(codigo, []);
        if (Fallo is { } fallo) return Contestar(HttpStatusCode.InternalServerError, Encoding.UTF8.GetBytes($"<env:Envelope xmlns:env=\"{Espacios.Sobre}\"><env:Body><env:Fault><faultcode>env:Client</faultcode><faultstring>{fallo}</faultstring></env:Fault></env:Body></env:Envelope>"));

        var mensaje = EsquemasAeat.LeerSeguro(sobre).Root!.Element(Espacios.Sobre + "Body")!.Elements().Single();
        EsquemasAeat.Validar(mensaje);
        var respuesta = mensaje.Name.LocalName switch
        {
            "RegFactuSistemaFacturacion" => Procesar(mensaje),
            "ConsultaFactuSistemaFacturacion" => Buscar(mensaje),
            _ => Identificar(mensaje),
        };
        EsquemasAeat.Validar(respuesta);
        if (DeLaOtraManera)
            foreach (var estado in respuesta.Descendants(C + "EstadoRegistro").Where(e => !e.HasElements))
                estado.Value = estado.Value switch { "Anulado" => "Anulada", "AceptadoConErrores" => "AceptadaConErrores", _ => "Correcta" };
        if (PierdeLaRespuesta)
        {
            PierdeLaRespuesta = false;
            throw new TaskCanceledException("tiempo agotado");
        }

        return Contestar(HttpStatusCode.OK, Encoding.UTF8.GetBytes(new XElement(Espacios.Sobre + "Envelope", new XElement(Espacios.Sobre + "Body", respuesta)).ToString(SaveOptions.DisableFormatting)));
    }

    private Task<RespuestaHttp> Contestar(HttpStatusCode codigo, byte[] cuerpo) => Task.FromResult(new RespuestaHttp(codigo, cuerpo, Hora()));

    private XElement Procesar(XElement mensaje)
    {
        Envios++;
        Recibidos.Add(mensaje);
        var cabecera = mensaje.Elements().First();
        var lineas = mensaje.Elements(Espacios.Envio + "RegistroFactura").Select(r => Tramitar(r.Elements().Single())).ToList();
        var malas = lineas.Count(l => l.Element(R + "EstadoRegistro")!.Value == "Incorrecto");
        return new XElement(R + "RespuestaRegFactuSistemaFacturacion", malas == lineas.Count ? null : new XElement(R + "CSV", "A-" + RandomNumberGenerator.GetHexString(12)),
            new XElement(R + "Cabecera", cabecera.Elements()), new XElement(R + "TiempoEsperaEnvio", Espera), new XElement(R + "EstadoEnvio", malas == 0 ? "Correcto" : malas == lineas.Count ? "Incorrecto" : "ParcialmenteCorrecto"), lineas);
    }

    private XElement Tramitar(XElement r)
    {
        var esAnulacion = r.Name.LocalName == "RegistroAnulacion";
        var e = RegistroXml.EslabonDe(r);
        var clave = (e.NumSerie, e.FechaExpedicion);
        var consta = Registro.TryGetValue(clave, out var previo);
        var instalacion = r.Valor("SistemaInformatico/NumeroInstalacion")!;
        var subsana = r.Valor("Subsanacion") == "S";
        string estado = "Correcto";
        (int Codigo, string Texto)? error = null;
        void Rechazar(int codigo, string texto) => (estado, error) = ("Incorrecto", (codigo, texto));
        void ConError(int codigo, string texto) => (estado, error) = ("AceptadoConErrores", (codigo, texto));

        if (Huella.DeRegistro(r) != e.Huella) ConError(2000, "El cálculo de la huella suministrada es incorrecta.");
        if (r.Valor("Encadenamiento/PrimerRegistro") == "S" && !_instalaciones.Add(instalacion)) ConError(2007, "No debe informarse como primer registro.");
        if (esAnulacion)
        {
            if (!consta && r.Valor("SinRegistroPrevio") != "S") Rechazar(3002, "No existe el registro de facturación.");
            else if (consta && r.Valor("SinRegistroPrevio") == "S") Rechazar(3000, "Registro de facturación duplicado.");
            else if (consta && previo.Estado == "Anulado" && !DeLaOtraManera) Rechazar(3001, "El registro de facturación ya ha sido dado de baja.");
        }
        else
        {
            var nif = r.Valor("Destinatarios/IDDestinatario/NIF");
            var noCensado = r.Valor("Destinatarios/IDDestinatario/IDOtro/IDType") == "07";
            if (consta && (!subsana || r.Valor("RechazoPrevio") == "X")) Rechazar(3000, "Registro de facturación duplicado.");
            else if (!consta && subsana && r.Valor("RechazoPrevio") != "X") Rechazar(3002, "No existe el registro de facturación.");
            else if (nif is not null && FueraDelCenso.Contains(nif)) Rechazar(1109, "El NIF no está identificado en el censo de la AEAT.");
            else if (noCensado) ConError(2001, "El NIF del bloque Destinatarios no está identificado en el censo de la AEAT.");
        }

        var linea = new XElement(R + "RespuestaLinea",
            new XElement(R + "IDFactura", new XElement(I + "IDEmisorFactura", e.NifEmisor), new XElement(I + "NumSerieFactura", e.NumSerie), new XElement(I + "FechaExpedicionFactura", e.FechaExpedicion)),
            new XElement(R + "Operacion", new XElement(I + "TipoOperacion", esAnulacion ? "Anulacion" : "Alta")), new XElement(R + "EstadoRegistro", estado),
            error is { } x ? new[] { new XElement(R + "CodigoErrorRegistro", x.Codigo), new XElement(R + "DescripcionErrorRegistro", x.Texto) } : null,
            error is { Codigo: 3000 } ? new XElement(R + "RegistroDuplicado", new XElement(I + "IdPeticionRegistroDuplicado", "1"),
                new XElement(I + "EstadoRegistroDuplicado", previo.Estado switch { "Anulado" => "Anulada", "AceptadoConErrores" => "AceptadaConErrores", _ => "Correcta" })) : null);
        if (estado != "Incorrecto") Registro[clave] = (esAnulacion && consta && DeLaOtraManera ? previo.Xml : r, esAnulacion ? "Anulado" : estado, error?.Codigo, error?.Texto);
        return linea;
    }

    private XElement Buscar(XElement mensaje)
    {
        Consultas++;
        XNamespace q = Espacios.Consulta;
        var filtro = mensaje.Element(q + "FiltroConsulta")!;
        var periodo = filtro.Element(q + "PeriodoImputacion")!;
        string anio = periodo.Element(I + "Ejercicio")!.Value, mes = periodo.Element(I + "Periodo")!.Value;
        var rango = filtro.Element(q + "FechaExpedicionFactura")?.Element(I + "RangoFechaExpedicion");
        DateOnly D(string t) => DateOnly.ParseExact(t, "dd-MM-yyyy", CultureInfo.InvariantCulture);
        bool Entra((string Num, string Fecha) clave, XElement x)
        {
            var operacion = x.Valor("FechaOperacion") ?? clave.Fecha;
            return operacion[6..] == anio && operacion[3..5] == mes && (filtro.Element(q + "NumSerieFactura") is not { } n || n.Value == clave.Num)
                && (rango?.Element(I + "Desde") is not { } d || D(clave.Fecha) >= D(d.Value)) && (rango?.Element(I + "Hasta") is not { } h || D(clave.Fecha) <= D(h.Value));
        }

        var todos = Registro.Where(p => Entra(p.Key, p.Value.Xml)).OrderBy(p => p.Key.Num, StringComparer.Ordinal).ToList();
        if (filtro.Element(q + "ClavePaginacion") is { } pagina) todos = [.. todos.SkipWhile(p => p.Key.Num != pagina.Element(I + "NumSerieFactura")!.Value).Skip(1)];
        var estos = todos.Take(TamanoPagina).ToList();
        var hayMas = todos.Count > estos.Count;
        return new XElement(C + "RespuestaConsultaFactuSistemaFacturacion", new XElement(C + "Cabecera", mensaje.Element(q + "Cabecera")!.Elements()), new XElement(C + "PeriodoImputacion", new XElement(C + "Ejercicio", anio), new XElement(C + "Periodo", mes)),
            new XElement(C + "IndicadorPaginacion", hayMas ? "S" : "N"), new XElement(C + "ResultadoConsulta", estos.Count > 0 ? "ConDatos" : "SinDatos"), estos.Select(p => Fila(p.Key, p.Value)),
            hayMas ? new XElement(C + "ClavePaginacion", new XElement(I + "IDEmisorFactura", "89890001K"), new XElement(I + "NumSerieFactura", estos[^1].Key.Num), new XElement(I + "FechaExpedicionFactura", estos[^1].Key.Fecha)) : null);
    }

    private XElement Fila((string Num, string Fecha) clave, (XElement Xml, string Estado, int? Codigo, string? Error) v)
    {
        string[] enOrden = ["NombreRazonEmisor", "Subsanacion", "RechazoPrevio", "SinRegistroPrevio", "TipoFactura", "TipoRectificativa", "FacturasRectificadas", "ImporteRectificacion", "FechaOperacion", "DescripcionOperacion", "Destinatarios",
            "Desglose", "CuotaTotal", "ImporteTotal", "Encadenamiento", "SistemaInformatico", "FechaHoraHusoGenRegistro", "TipoHuella", "Huella"];
        var datos = new XElement(C + "DatosRegistroFacturacion", enOrden.Select(n => v.Xml.Element(I + n)).OfType<XElement>().Select(x => new XElement(C + x.Name.LocalName, x.Name.LocalName switch
        {
            "Destinatarios" => x.Elements().Select(d => new XElement(C + "IDDestinatario", d.Elements())),
            "FacturasRectificadas" => x.Elements().Select(d => new XElement(C + "IDFacturaRectificada", d.Elements())),
            "Encadenamiento" => x.Elements().Select(d => new XElement(C + d.Name.LocalName, d.HasElements ? d.Elements() : d.Value)),
            _ => x.HasElements ? x.Elements() : x.Value,
        })));
        return new XElement(C + "RegistroRespuestaConsultaFactuSistemaFacturacion",
            new XElement(C + "IDFactura", new XElement(I + "IDEmisorFactura", "89890001K"), new XElement(I + "NumSerieFactura", clave.Num), new XElement(I + "FechaExpedicionFactura", clave.Fecha)), datos,
            new XElement(C + "EstadoRegistro", new XElement(C + "TimestampUltimaModificacion", Hora().ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture)), new XElement(C + "EstadoRegistro", v.Estado),
                v.Codigo is { } c ? new[] { new XElement(C + "CodigoErrorRegistro", c), new XElement(C + "DescripcionErrorRegistro", v.Error) } : null));
    }

    private XElement Identificar(XElement mensaje)
    {
        XNamespace e = Espacios.NifEntrada, s = Espacios.NifSalida;
        var c = mensaje.Elements().Single();
        var nif = c.Element(e + "Nif")!.Value;
        var (resultado, nombre) = Censo.TryGetValue(nif, out var v) ? v : ("NO IDENTIFICADO", c.Element(e + "Nombre")!.Value);
        return new XElement(s + "VNifV2Sal", new XElement(s + "Contribuyente", new XElement(s + "Nif", nif), new XElement(s + "Nombre", nombre), new XElement(s + "Resultado", resultado)));
    }
}

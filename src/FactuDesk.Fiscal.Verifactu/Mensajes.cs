using System.Globalization;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using FactuDesk.Aplicacion.Contratos;

namespace FactuDesk.Fiscal.Verifactu;

/// <summary>La AEAT ha rechazado el mensaje entero, no una factura: algo falla en el programa, en el certificado o en su servicio.</summary>
public sealed class FalloAeatException : Exception
{
    public FalloAeatException()
    {
    }

    public FalloAeatException(string mensaje) : base(mensaje)
    {
    }

    public FalloAeatException(string mensaje, Exception interna) : base(mensaje, interna)
    {
    }

    public FalloAeatException(int? codigo, string mensaje) : base(mensaje) => Codigo = codigo;

    public int? Codigo { get; }
}

internal sealed record LineaRespuesta(string NumSerie, string Fecha, bool EsAnulacion, ResultadoRegistro Resultado, int? Codigo, string? Descripcion, DuplicadoAeat? Duplicado);

/// <param name="Estado">Correcta, AceptadaConErrores o Anulada: cómo consta en la AEAT el registro que ya tenía.</param>
internal sealed record DuplicadoAeat(string Estado, int? Codigo, string? Descripcion);

internal sealed record RespuestaEnvio(string? Csv, int EsperaSegundos, string Estado, IReadOnlyList<LineaRespuesta> Lineas);

/// <summary>Una factura tal como consta en la AEAT.</summary>
public sealed record RegistroAeat
{
    public string NumSerie { get; init; } = "";
    public DateOnly FechaExpedicion { get; init; }
    public DateOnly? FechaOperacion { get; init; }

    /// <summary>Correcto, AceptadoConErrores o Anulado.</summary>
    public string Estado { get; init; } = "";
    public int? CodigoError { get; init; }
    public string? DescripcionError { get; init; }
    public string? TipoFactura { get; init; }
    public string? TipoRectificativa { get; init; }
    public string? Descripcion { get; init; }
    public string? ClienteNombre { get; init; }
    public string? ClienteIdTipo { get; init; }
    public string? ClienteIdNumero { get; init; }
    public string? ClienteIdPais { get; init; }
    public decimal? CuotaTotal { get; init; }
    public decimal? ImporteTotal { get; init; }
    public decimal? BaseRectificada { get; init; }
    public decimal? CuotaRectificada { get; init; }
    public decimal? RecargoRectificado { get; init; }
    public string? Huella { get; init; }
    public string? ProductorNif { get; init; }
    public string? IdSistema { get; init; }
    public string? NumeroInstalacion { get; init; }
    public IReadOnlyList<Dominio.Facturas.DesgloseImpuesto> Desglose { get; init; } = [];
    public IReadOnlyList<(string NumSerie, DateOnly Fecha)> Rectificadas { get; init; } = [];

    public bool Anulado => Estado == "Anulado";
}

internal sealed record RespuestaConsulta(IReadOnlyList<RegistroAeat> Registros, (string Nif, string NumSerie, string Fecha)? Siguiente);

public enum ResultadoNif
{
    Identificado,
    NoIdentificado,

    /// <summary>El NIF existe, pero el nombre no coincide del todo. La AEAT devuelve el que tiene.</summary>
    Parecido,
    Baja,
    Revocado,
}

public sealed record RespuestaNif(ResultadoNif Resultado, string? NombreCorrecto);

/// <summary>Escribe y lee los mensajes SOAP 1.1 de la AEAT. Lo que se guardó de cada registro se envía byte a byte.</summary>
internal static partial class Mensajes
{
    private static readonly XNamespace I = Espacios.Informacion;

    public static byte[] Envio(string nombre, string nif, IEnumerable<byte[]> registros, bool conIncidencia)
    {
        using var m = new MemoryStream();
        void Poner(string texto) => m.Write(Encoding.UTF8.GetBytes(texto));
        Poner($"<?xml version=\"1.0\" encoding=\"UTF-8\"?><soapenv:Envelope xmlns:soapenv=\"{Espacios.Sobre}\" xmlns:sum=\"{Espacios.Envio}\" xmlns:sum1=\"{I}\"><soapenv:Header/><soapenv:Body><sum:RegFactuSistemaFacturacion>");
        Poner($"<sum:Cabecera>{Obligado(nombre, nif)}{(conIncidencia ? "<sum1:RemisionVoluntaria><sum1:Incidencia>S</sum1:Incidencia></sum1:RemisionVoluntaria>" : "")}</sum:Cabecera>");
        foreach (var r in registros)
        {
            Poner("<sum:RegistroFactura>");
            m.Write(r);
            Poner("</sum:RegistroFactura>");
        }

        Poner("</sum:RegFactuSistemaFacturacion></soapenv:Body></soapenv:Envelope>");
        return m.ToArray();
    }

    public static RespuestaEnvio LeerEnvio(byte[] xml)
    {
        var r = Cuerpo(xml, Espacios.Respuesta + "RespuestaRegFactuSistemaFacturacion");
        XNamespace n = Espacios.Respuesta;
        return new RespuestaEnvio(r.Element(n + "CSV")?.Value, Entero(r.Element(n + "TiempoEsperaEnvio")) ?? 60, r.Element(n + "EstadoEnvio")?.Value ?? "", [.. r.Elements(n + "RespuestaLinea").Select(l =>
        {
            var id = l.Element(n + "IDFactura")!;
            var duplicado = l.Element(n + "RegistroDuplicado");
            return new LineaRespuesta(
                id.Element(I + "NumSerieFactura")!.Value, id.Element(I + "FechaExpedicionFactura")!.Value, l.Element(n + "Operacion")?.Element(I + "TipoOperacion")?.Value == "Anulacion",
                Enum.TryParse<ResultadoRegistro>(l.Element(n + "EstadoRegistro")?.Value, out var estado) ? estado : ResultadoRegistro.Pendiente, Entero(l.Element(n + "CodigoErrorRegistro")), l.Element(n + "DescripcionErrorRegistro")?.Value,
                duplicado is null ? null : new DuplicadoAeat(duplicado.Element(I + "EstadoRegistroDuplicado")?.Value ?? "", Entero(duplicado.Element(I + "CodigoErrorRegistro")), duplicado.Element(I + "DescripcionErrorRegistro")?.Value));
        })]);
    }

    /// <param name="anio">Año y mes de la operación, no de la factura: la AEAT no admite otra cosa.</param>
    public static byte[] Consulta(string nombre, string nif, int anio, int mes, string? numSerie, DateOnly? desde, DateOnly? hasta, (string Nif, string NumSerie, string Fecha)? siguiente)
    {
        XNamespace c = Espacios.Consulta;
        var filtro = new XElement(c + "FiltroConsulta",
            new XElement(c + "PeriodoImputacion", new XElement(I + "Ejercicio", anio.ToString("0000", CultureInfo.InvariantCulture)), new XElement(I + "Periodo", mes.ToString("00", CultureInfo.InvariantCulture))),
            numSerie is null ? null : new XElement(c + "NumSerieFactura", numSerie),
            desde is null && hasta is null ? null : new XElement(c + "FechaExpedicionFactura", new XElement(I + "RangoFechaExpedicion",
                desde is { } d ? new XElement(I + "Desde", RegistroXml.Fecha(d)) : null, hasta is { } h ? new XElement(I + "Hasta", RegistroXml.Fecha(h)) : null)),
            siguiente is { } p ? new XElement(c + "ClavePaginacion", new XElement(I + "IDEmisorFactura", p.Nif), new XElement(I + "NumSerieFactura", p.NumSerie), new XElement(I + "FechaExpedicionFactura", p.Fecha)) : null);
        return Sobre(new XElement(c + "ConsultaFactuSistemaFacturacion", new XAttribute(XNamespace.Xmlns + "con", c.NamespaceName), new XAttribute(XNamespace.Xmlns + "sum1", I.NamespaceName),
            new XElement(c + "Cabecera", new XElement(I + "IDVersion", "1.0"), new XElement(I + "ObligadoEmision", new XElement(I + "NombreRazon", RegistroXml.Limpio(nombre, 120)), new XElement(I + "NIF", nif))),
            filtro, new XElement(c + "DatosAdicionalesRespuesta", new XElement(c + "MostrarSistemaInformatico", "S"))));
    }

    public static RespuestaConsulta LeerConsulta(byte[] xml)
    {
        XNamespace n = Espacios.RespuestaConsulta;
        var r = Cuerpo(xml, n + "RespuestaConsultaFactuSistemaFacturacion");
        var clave = r.Element(n + "IndicadorPaginacion")?.Value == "S" ? r.Element(n + "ClavePaginacion") : null;
        return new RespuestaConsulta([.. r.Elements(n + "RegistroRespuestaConsultaFactuSistemaFacturacion").Select(LeerRegistro)],
            clave is null ? null : (clave.Element(I + "IDEmisorFactura")!.Value, clave.Element(I + "NumSerieFactura")!.Value, clave.Element(I + "FechaExpedicionFactura")!.Value));
    }

    public static byte[] ComprobarNif(string nif, string nombre)
    {
        XNamespace v = Espacios.NifEntrada;
        return Sobre(new XElement(v + "VNifV2Ent", new XAttribute(XNamespace.Xmlns + "vnif", v.NamespaceName), new XElement(v + "Contribuyente", new XElement(v + "Nif", nif), new XElement(v + "Nombre", RegistroXml.Limpio(nombre, 120)))));
    }

    public static RespuestaNif LeerNif(byte[] xml)
    {
        XNamespace v = Espacios.NifSalida;
        var c = Cuerpo(xml, v + "VNifV2Sal").Element(v + "Contribuyente") ?? throw new FalloAeatException("Hacienda ha contestado sin datos.");
        var texto = Dominio.Texto.Normalizador.ParaBuscar(c.Element(v + "Resultado")?.Value).Replace(" ", "", StringComparison.Ordinal);
        var resultado = texto switch
        {
            "identificado" => ResultadoNif.Identificado,
            "noidentificado-similar" => ResultadoNif.Parecido,
            "identificado-baja" => ResultadoNif.Baja,
            "identificado-revocado" => ResultadoNif.Revocado,
            _ => ResultadoNif.NoIdentificado,
        };
        return new RespuestaNif(resultado, resultado is ResultadoNif.NoIdentificado ? null : c.Element(v + "Nombre")?.Value.Trim());
    }

    private static RegistroAeat LeerRegistro(XElement r)
    {
        XNamespace n = Espacios.RespuestaConsulta;
        XElement id = r.Element(n + "IDFactura")!, d = r.Element(n + "DatosRegistroFacturacion")!, estado = r.Element(n + "EstadoRegistro")!;
        var cliente = d.Element(n + "Destinatarios")?.Elements().FirstOrDefault();
        var otro = cliente?.Element(I + "IDOtro");
        var sistema = d.Element(n + "SistemaInformatico");
        var rectificado = d.Element(n + "ImporteRectificacion");
        return new RegistroAeat
        {
            NumSerie = id.Element(I + "NumSerieFactura")!.Value, FechaExpedicion = Fecha(id.Element(I + "FechaExpedicionFactura")!.Value), FechaOperacion = d.Element(n + "FechaOperacion") is { } fo ? Fecha(fo.Value) : null,
            Estado = Masculino(estado.Element(n + "EstadoRegistro")?.Value), CodigoError = Entero(estado.Element(n + "CodigoErrorRegistro")), DescripcionError = estado.Element(n + "DescripcionErrorRegistro")?.Value,
            TipoFactura = d.Element(n + "TipoFactura")?.Value, TipoRectificativa = d.Element(n + "TipoRectificativa")?.Value, Descripcion = d.Element(n + "DescripcionOperacion")?.Value,
            ClienteNombre = cliente?.Element(I + "NombreRazon")?.Value, ClienteIdTipo = otro?.Element(I + "IDType")?.Value ?? (cliente?.Element(I + "NIF") is null ? null : "NIF"),
            ClienteIdNumero = cliente?.Element(I + "NIF")?.Value ?? otro?.Element(I + "ID")?.Value, ClienteIdPais = otro?.Element(I + "CodigoPais")?.Value,
            CuotaTotal = Decimal(d.Element(n + "CuotaTotal")), ImporteTotal = Decimal(d.Element(n + "ImporteTotal")), BaseRectificada = Decimal(rectificado?.Element(I + "BaseRectificada")),
            CuotaRectificada = Decimal(rectificado?.Element(I + "CuotaRectificada")), RecargoRectificado = Decimal(rectificado?.Element(I + "CuotaRecargoRectificado")), Huella = d.Element(n + "Huella")?.Value,
            ProductorNif = sistema?.Element(I + "NIF")?.Value, IdSistema = sistema?.Element(I + "IdSistemaInformatico")?.Value, NumeroInstalacion = sistema?.Element(I + "NumeroInstalacion")?.Value,
            Rectificadas = [.. (d.Element(n + "FacturasRectificadas")?.Elements() ?? []).Select(x => (x.Element(I + "NumSerieFactura")!.Value, Fecha(x.Element(I + "FechaExpedicionFactura")!.Value)))],
            Desglose = [.. (d.Element(n + "Desglose")?.Elements(I + "DetalleDesglose") ?? []).Select(x => new Dominio.Facturas.DesgloseImpuesto
            {
                Impuesto = x.Element(I + "Impuesto")?.Value ?? "01", ClaveRegimen = x.Element(I + "ClaveRegimen")?.Value ?? "01", Calificacion = x.Element(I + "CalificacionOperacion")?.Value,
                Exencion = x.Element(I + "OperacionExenta")?.Value, Tipo = Decimal(x.Element(I + "TipoImpositivo")), Base = Decimal(x.Element(I + "BaseImponibleOimporteNoSujeto")) ?? 0,
                Cuota = Decimal(x.Element(I + "CuotaRepercutida")) ?? 0, PorcentajeRecargo = Decimal(x.Element(I + "TipoRecargoEquivalencia")), Recargo = Decimal(x.Element(I + "CuotaRecargoEquivalencia")) ?? 0,
            })],
        };
    }

    /// <summary>La AEAT escribe el estado en masculino en su esquema y en femenino en el ejemplo de su manual («Correcta»). Se entienden los dos.</summary>
    private static string Masculino(string? estado) => estado switch
    {
        "Correcta" => "Correcto",
        "AceptadaConErrores" => "AceptadoConErrores",
        "Anulada" => "Anulado",
        _ => estado ?? "",
    };

    /// <summary>El contenido esperado, o una excepción que explica el rechazo.</summary>
    private static XElement Cuerpo(byte[] xml, XName esperado)
    {
        XElement? cuerpo;
        try
        {
            cuerpo = EsquemasAeat.LeerSeguro(xml).Root?.Element(Espacios.Sobre + "Body");
        }
        catch (System.Xml.XmlException e)
        {
            throw new FalloAeatException("Hacienda ha contestado algo que no se entiende. Suele ser una avería temporal de su servicio.", e);
        }

        if (cuerpo?.Element(Espacios.Sobre + "Fault") is { } fallo)
        {
            var texto = fallo.Element("faultstring")?.Value.Trim() ?? "";
            var m = CodigoDeFallo().Match(texto);
            throw new FalloAeatException(m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : null, texto.Length == 0 ? "Hacienda ha rechazado el envío sin explicar por qué." : texto);
        }

        return cuerpo?.Element(esperado) ?? throw new FalloAeatException("Hacienda ha contestado algo distinto de lo esperado.");
    }

    private static string Obligado(string nombre, string nif) =>
        $"<sum1:ObligadoEmision><sum1:NombreRazon>{SecurityElement.Escape(RegistroXml.Limpio(nombre, 120))}</sum1:NombreRazon><sum1:NIF>{nif}</sum1:NIF></sum1:ObligadoEmision>";

    private static byte[] Sobre(XElement contenido) => Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"UTF-8\"?>" + new XElement(Espacios.Sobre + "Envelope",
        new XAttribute(XNamespace.Xmlns + "soapenv", Espacios.Sobre.NamespaceName), new XElement(Espacios.Sobre + "Header"), new XElement(Espacios.Sobre + "Body", contenido)).ToString(SaveOptions.DisableFormatting));

    private static DateOnly Fecha(string texto) => DateOnly.ParseExact(texto, "dd-MM-yyyy", CultureInfo.InvariantCulture);

    private static int? Entero(XElement? e) => int.TryParse(e?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;

    private static decimal? Decimal(XElement? e) => decimal.TryParse(e?.Value, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) ? n : null;

    // «Codigo[4102].El XML no cumple el esquema…»
    [GeneratedRegex(@"\[?\b(\d{4})\b\]?")]
    private static partial Regex CodigoDeFallo();
}

using System.Security.Cryptography;
using System.Xml.Linq;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Tiempo;

namespace FactuDesk.Fiscal.Verifactu;

/// <summary>
/// Marca guardada en la carpeta del programa. Sobrevive a las actualizaciones y desaparece al desinstalar: así se sabe que se ha
/// reinstalado, y la AEAT exige entonces otro número de instalación.
/// </summary>
public interface IMarcaInstalacion
{
    string Leer();
}

/// <summary>Registros de facturación en la modalidad VERI*FACTU. Especificación en docs/LEGAL_REQUIREMENTS.md §6.</summary>
public sealed class ModuloVerifactu(DatosProductor productor, EntornoAeat entorno, ICertificados certificados, IMarcaInstalacion marca, IReloj reloj) : IModuloFiscal
{
    private const double SegundosDesfaseAdmitidos = 60;

    public EntornoAeat Entorno => entorno;

    public DatosProductor Productor => productor;

    public string? PorQueNoSePuedeEmitir(ISesion sesion)
    {
        if (entorno != EntornoAeat.Produccion) return null;
        if (productor.Validar() is { Count: > 0 } faltas) return $"Esta versión no lleva completa su declaración responsable: {string.Join(", ", faltas)}. No puede emitir facturas reales.";
        if (sesion.Emisores.Vigente() is { } emisor && emisor.Nif != productor.Nif) return "Esta versión es de uso propio de quien la ha producido, y el NIF de tus datos es otro. No puede emitir.";
        return SinCertificado(sesion.Preferencias()); // Orden HAC/1177/2024, arts. 4.b y 5. Quedarse sin internet es otra cosa, y no lo impide
    }

    public IReadOnlyList<AvisoEmision> Avisos(ISesion sesion)
    {
        var avisos = new List<AvisoEmision>();
        var p = sesion.Preferencias();
        var falta = SinCertificado(p);
        if (falta is null) avisos.Add(new(NivelAviso.Correcto, "Certificado", "Certificado válido"));
        else if (entorno != EntornoAeat.Produccion) avisos.Add(new(NivelAviso.Atencion, "Certificado", $"{falta} Mientras tanto, la factura quedará por comunicar.")); // En la edición real impide

        if (Math.Abs(p.DesfaseReloj) > SegundosDesfaseAdmitidos)
            avisos.Add(new(NivelAviso.Atencion, "Reloj", $"La última vez que hablamos con Hacienda, el reloj de tu ordenador iba {Duracion(Math.Abs(p.DesfaseReloj))} {(p.DesfaseReloj > 0 ? "adelantado" : "atrasado")}. Compruébalo."));
        return avisos;
    }

    public RegistroFacturacion GenerarAlta(ISesion sesion, Factura factura, DatosEmisor emisor) => GenerarAlta(sesion, factura, emisor, new OpcionesAlta());

    public RegistroFacturacion GenerarAnulacion(ISesion sesion, Factura factura, DatosEmisor emisor)
    {
        // Si el alta fue rechazada, la AEAT no tiene la factura y hay que decirlo. Si aún está por enviar, llegará antes que esta anulación.
        var previos = sesion.Registros.DeFactura(factura.Id);
        var altas = previos.Where(r => r.Clase == ClaseRegistro.Alta).ToList();
        var opciones = new OpcionesAnulacion(
            RechazoPrevio: previos.Any(r => r is { Clase: ClaseRegistro.Anulacion, Resultado: ResultadoRegistro.Incorrecto }),
            SinRegistroPrevio: altas.Count > 0 && altas.All(r => r.Resultado == ResultadoRegistro.Incorrecto));
        return Generar(sesion, factura, ClaseRegistro.Anulacion, emisor, (instalacion, anterior, momento) => RegistroXml.Anulacion(factura, emisor, productor, instalacion, anterior, momento, opciones)) with
        {
            RechazoPrevio = opciones.RechazoPrevio ? RechazoPrevio.S : RechazoPrevio.N,
            SinRegistroPrevio = opciones.SinRegistroPrevio,
        };
    }

    /// <summary>
    /// Vuelve a comunicar una factura que la AEAT rechazó o aceptó con errores. La factura no cambia: solo el registro.
    /// Combinaciones válidas en docs/LEGAL_REQUIREMENTS.md §6.7.
    /// </summary>
    public RegistroFacturacion GenerarSubsanacion(ISesion sesion, Factura factura, DatosEmisor emisor, bool clienteNoCensado)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(factura);
        var altas = sesion.Registros.DeFactura(factura.Id).Where(r => r.Clase == ClaseRegistro.Alta).ToList();
        if (altas.Count == 0) throw new ReglaNegocioException("Esta factura no se ha comunicado desde este programa.");
        if (altas[^1].Resultado == ResultadoRegistro.Pendiente) throw new ReglaNegocioException("Hacienda aún no ha contestado sobre esta factura. Espera a que lo haga.");
        var consta = altas.Any(r => r.Resultado is ResultadoRegistro.Correcto or ResultadoRegistro.AceptadoConErrores);
        var rechazo = !consta ? RechazoPrevio.X : altas[^1].Resultado == ResultadoRegistro.Incorrecto ? RechazoPrevio.S : RechazoPrevio.N;
        return GenerarAlta(sesion, factura, emisor, new OpcionesAlta(true, rechazo, clienteNoCensado));
    }

    public IReadOnlyList<string> ComprobarCadenas(ISesion sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        var problemas = new List<string>();
        foreach (var instalacion in sesion.Registros.Instalaciones())
        {
            string? anterior = null;
            var secuencia = 0;
            while (sesion.Registros.Cadena(instalacion.Id, secuencia + 1, 500) is { Count: > 0 } tramo)
            {
                foreach (var r in tramo)
                {
                    if (r.Secuencia != secuencia + 1 || r.HuellaAnterior != anterior || !HuellaCorrecta(r)) problemas.Add($"El registro {r.Secuencia} de la instalación {instalacion.NumeroInstalacion} no encadena bien.");
                    (anterior, secuencia) = (r.Huella, r.Secuencia);
                }
            }
        }

        return problemas;
    }

    /// <summary>La instalación activa. La crea la primera vez y la cambia si el programa se ha reinstalado.</summary>
    public InstalacionSif AsegurarInstalacion(ISesion sesion)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        var actual = sesion.Registros.InstalacionActiva();
        var identificador = marca.Leer();
        if (actual is not null && actual.Marca == identificador) return actual;
        // Reinstalar a mitad de una restauración no la da por terminada.
        return AbrirInstalacion(sesion, actual is null ? MotivoInstalacion.Instalacion : sesion.Preferencias().ConciliacionDesde is null ? MotivoInstalacion.Reinstalacion : MotivoInstalacion.Restauracion);
    }

    /// <summary>Cierra la cadena actual y empieza otra con un número de instalación que no se repite.</summary>
    public InstalacionSif AbrirInstalacion(ISesion sesion, MotivoInstalacion motivo)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        if (sesion.Registros.InstalacionActiva() is { } anterior) sesion.Registros.CerrarInstalacion(anterior.Id, reloj.Ahora);
        const string alfabeto = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var numero = $"{reloj.Ahora:yyyyMMddHHmmss}-{RandomNumberGenerator.GetString(alfabeto, 6)}";
        sesion.Registros.AbrirInstalacion(new InstalacionSif { NumeroInstalacion = numero, Motivo = motivo, Marca = marca.Leer(), CreadaEn = reloj.Ahora });
        sesion.Auditoria.Anotar("INSTALACION_ABIERTA", null, null, new { Numero = numero, Motivo = motivo.ToString() });
        return sesion.Registros.InstalacionActiva()!;
    }

    /// <summary>Por qué no hay un certificado con el que hablar con Hacienda. Nulo si el elegido está en el ordenador y no ha caducado.</summary>
    private string? SinCertificado(Preferencias p)
    {
        if (p.CertificadoHuella is not { } huella) return "Falta elegir tu certificado digital. Está en Configuración, Hacienda.";
        if (certificados.Buscar(huella) is not { } c) return "No encontramos tu certificado digital en este ordenador. Instálalo, o elige otro en Configuración, Hacienda.";
        return c.Caducado(reloj.Hoy) ? $"Tu certificado digital caducó el {Formato.Fecha(c.CaducaEl)}. Renuévalo y elige el nuevo en Configuración, Hacienda." : null;
    }

    private RegistroFacturacion GenerarAlta(ISesion sesion, Factura factura, DatosEmisor emisor, OpcionesAlta opciones)
    {
        ArgumentNullException.ThrowIfNull(factura);
        ArgumentNullException.ThrowIfNull(emisor);
        return Generar(sesion, factura, ClaseRegistro.Alta, emisor, (instalacion, anterior, momento) => RegistroXml.Alta(factura, emisor, productor, instalacion, anterior, momento, opciones)) with
        {
            Subsanacion = opciones.Subsanacion,
            RechazoPrevio = opciones.RechazoPrevio,
        };
    }

    private RegistroFacturacion Generar(ISesion sesion, Factura factura, ClaseRegistro clase, DatosEmisor emisor, Func<string, Eslabon?, string, XElement> redactar)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        var instalacion = AsegurarInstalacion(sesion);
        var ultimo = sesion.Registros.Ultimo(instalacion.Id);
        var anterior = ultimo is null ? null : RegistroXml.EslabonDe(EsquemasAeat.LeerSeguro(ultimo.Xml).Root!);
        if (ultimo is not null && (!HuellaCorrecta(ultimo) || DateTimeOffset.Parse(ultimo.FechaHoraHuso, null) > reloj.Ahora.AddMinutes(1)))
            sesion.Auditoria.Anotar("CADENA_CON_DUDAS", "registro", ultimo.Id); // Se anota y se sigue: nunca impide facturar

        var momento = RegistroXml.FechaHoraHuso(reloj.Ahora);
        var xml = redactar(instalacion.NumeroInstalacion, anterior, momento);
        EsquemasAeat.Validar(xml);
        return new RegistroFacturacion
        {
            InstalacionId = instalacion.Id, Secuencia = (ultimo?.Secuencia ?? 0) + 1, FacturaId = factura.Id, Clase = clase, FechaHoraHuso = momento, HuellaAnterior = anterior?.Huella,
            Huella = xml.Element(Espacios.Informacion + "Huella")!.Value, Xml = RegistroXml.Escribir(xml), UrlQr = clase == ClaseRegistro.Alta ? UrlQr.De(entorno, factura, emisor.Nif) : null,
            VersionPrograma = productor.Version,
        };
    }

    private static bool HuellaCorrecta(RegistroFacturacion r)
    {
        try
        {
            var xml = EsquemasAeat.LeerSeguro(r.Xml).Root!;
            return Huella.DeRegistro(xml) == r.Huella && xml.Element(Espacios.Informacion + "Huella")?.Value == r.Huella;
        }
        catch (System.Xml.XmlException)
        {
            return false;
        }
    }

    private static string Duracion(double segundos) => segundos < 120 ? $"{segundos:0} segundos" : segundos < 7200 ? $"{segundos / 60:0} minutos" : $"{segundos / 3600:0} horas";
}

using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace FactuDesk.Fiscal.Verifactu;

/// <summary>Se elige al compilar. Un programa de pruebas nunca puede escribir en producción, ni al revés.</summary>
public enum EntornoAeat
{
    Pruebas,
    Produccion,
}

/// <summary>Direcciones de los servicios, tal como figuran en los WSDL de recursos/aeat.</summary>
public static class DireccionesAeat
{
    private const string Ruta = "/wlpl/TIKE-CONT/ws/SistemaFacturacion/VerifactuSOAP";

    /// <summary>Envío y consulta, con certificado personal o de representante.</summary>
    public static Uri Registros(EntornoAeat entorno) =>
        new((entorno == EntornoAeat.Produccion ? "https://www1.agenciatributaria.gob.es" : "https://prewww1.aeat.es") + Ruta);

    /// <summary>Comprobar el NIF de un cliente. Solo consulta. Su WSDL no publica entorno de pruebas.</summary>
    public static Uri ComprobarNif { get; } = new("https://www1.agenciatributaria.gob.es/wlpl/BURT-JDIT/ws/VNifV2SOAP");

    public static string Cotejo(EntornoAeat entorno) =>
        (entorno == EntornoAeat.Produccion ? "https://www2.agenciatributaria.gob.es" : "https://prewww2.aeat.es") + "/wlpl/TIKE-CONT/ValidarQR";
}

internal static class Espacios
{
    private const string Base = "https://www2.agenciatributaria.gob.es/static_files/common/internet/dep/aplicaciones/es/aeat/tike/cont/ws/";
    private const string BaseNif = "http://www2.agenciatributaria.gob.es/static_files/common/internet/dep/aplicaciones/es/aeat/burt/jdit/ws/";
    public static readonly XNamespace Informacion = Base + "SuministroInformacion.xsd";
    public static readonly XNamespace Envio = Base + "SuministroLR.xsd";
    public static readonly XNamespace Respuesta = Base + "RespuestaSuministro.xsd";
    public static readonly XNamespace Consulta = Base + "ConsultaLR.xsd";
    public static readonly XNamespace RespuestaConsulta = Base + "RespuestaConsultaLR.xsd";
    public static readonly XNamespace NifEntrada = BaseNif + "VNifV2Ent.xsd";
    public static readonly XNamespace NifSalida = BaseNif + "VNifV2Sal.xsd";
    public static readonly XNamespace Sobre = "http://schemas.xmlsoap.org/soap/envelope/";
}

/// <summary>
/// Quien produce el programa. En este proyecto, el mismo autónomo que lo usa. Sus datos se leen al compilar de un archivo que no está en
/// el repositorio; en la edición de pruebas son ficticios.
/// </summary>
public sealed partial record DatosProductor
{
    public string NombreRazon { get; init; } = "";
    public string Nif { get; init; } = "";
    public string Direccion { get; init; } = "";

    /// <summary>Con el código postal delante y sin el país, que se añade al escribir la declaración: «14001 Córdoba».</summary>
    public string Localidad { get; init; } = "";
    public string NombreSistema { get; init; } = "FactuDesk";

    /// <summary>Dos caracteres, de la A a la Z o del 0 al 9. Distinto para cada programa del mismo productor.</summary>
    public string IdSistema { get; init; } = "";
    public string Version { get; init; } = "";

    /// <summary>Fecha y lugar en que se suscribe la declaración responsable de esta versión. El lugar es la localidad y el país: «Córdoba (España)».</summary>
    public DateOnly? FechaDeclaracion { get; init; }
    public string LugarDeclaracion { get; init; } = "";

    /// <summary>Lo que falta o no vale. Con algo pendiente, el programa no debe emitir facturas reales.</summary>
    public IReadOnlyList<string> Validar()
    {
        var faltas = new List<string>();
        if (NombreRazon.Trim().Length is 0 or > 120) faltas.Add("Nombre del productor");
        if (!Dominio.Identificadores.Nif.EsValido(Nif)) faltas.Add("NIF del productor");
        if (NombreSistema.Trim().Length is 0 or > 30) faltas.Add("Nombre del programa");
        if (IdSistema.Length != 2 || !IdSistema.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c))) faltas.Add("Código del programa");
        if (Version.Length is 0 or > 50) faltas.Add("Versión");
        if (string.IsNullOrWhiteSpace(Direccion) || !ConCodigoPostal().IsMatch(Localidad)) faltas.Add("Dirección del productor, con su código postal"); // Orden HAC/1177/2024, art. 15.1.j
        if (FechaDeclaracion is null || !ConPais().IsMatch(LugarDeclaracion)) faltas.Add("Fecha y lugar de la declaración responsable, con el país"); // Art. 15.1.l
        return faltas;
    }

    // Las mismas que comprueba FactuDesk.Escritorio.csproj antes de compilar la edición real
    [GeneratedRegex(@"^\d{5} +\S")]
    private static partial Regex ConCodigoPostal();

    [GeneratedRegex(@"^[^(,]*\w[^(,]*[(,] *\w")]
    private static partial Regex ConPais();
}

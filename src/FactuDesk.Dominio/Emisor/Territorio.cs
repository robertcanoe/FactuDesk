using FactuDesk.Dominio.Texto;

namespace FactuDesk.Dominio.Emisor;

/// <summary>Provincias y qué normativa de facturación les corresponde.</summary>
public static class Territorio
{
    public static readonly IReadOnlyList<string> Provincias =
    [
        "A Coruña", "Álava", "Albacete", "Alicante", "Almería", "Asturias", "Ávila", "Badajoz", "Barcelona", "Bizkaia", "Burgos",
        "Cáceres", "Cádiz", "Cantabria", "Castellón", "Ceuta", "Ciudad Real", "Córdoba", "Cuenca", "Gipuzkoa", "Girona", "Granada",
        "Guadalajara", "Huelva", "Huesca", "Illes Balears", "Jaén", "La Rioja", "Las Palmas", "León", "Lleida", "Lugo", "Madrid",
        "Málaga", "Melilla", "Murcia", "Navarra", "Ourense", "Palencia", "Pontevedra", "Salamanca", "Santa Cruz de Tenerife",
        "Segovia", "Sevilla", "Soria", "Tarragona", "Teruel", "Toledo", "Valencia", "Valladolid", "Zamora", "Zaragoza",
    ];

    /// <summary>Las dos primeras cifras del código postal son la provincia, en el orden del INE.</summary>
    private static readonly string[] PorCodigo =
    [
        "Álava", "Albacete", "Alicante", "Almería", "Ávila", "Badajoz", "Illes Balears", "Barcelona", "Burgos", "Cáceres", "Cádiz", "Castellón", "Ciudad Real", "Córdoba", "A Coruña", "Cuenca", "Girona", "Granada",
        "Guadalajara", "Gipuzkoa", "Huelva", "Huesca", "Jaén", "León", "Lleida", "La Rioja", "Lugo", "Madrid", "Málaga", "Murcia", "Navarra", "Ourense", "Asturias", "Palencia", "Las Palmas", "Pontevedra", "Salamanca",
        "Santa Cruz de Tenerife", "Cantabria", "Segovia", "Sevilla", "Soria", "Tarragona", "Teruel", "Toledo", "Valencia", "Valladolid", "Bizkaia", "Zamora", "Zaragoza", "Ceuta", "Melilla",
    ];

    private static readonly HashSet<string> Andalucia =
        new(["almeria", "cadiz", "cordoba", "granada", "huelva", "jaen", "malaga", "sevilla"], StringComparer.Ordinal);

    /// <summary>La provincia de un código postal completo, o nulo.</summary>
    public static string? DeCodigoPostal(string? codigo) =>
        codigo is { Length: 5 } && codigo.All(char.IsAsciiDigit) && ((codigo[0] - '0') * 10) + codigo[1] - '0' is >= 1 and <= 52 and var n ? PorCodigo[n - 1] : null;

    public static bool EsAndalucia(string provincia) => Andalucia.Contains(Normalizador.ParaBuscar(provincia));

    /// <summary>Explica por qué el programa no sirve en ese territorio, o devuelve nulo si está cubierto.</summary>
    public static string? NoCubierto(string provincia) => Normalizador.ParaBuscar(provincia) switch
    {
        "alava" or "bizkaia" or "vizcaya" or "gipuzkoa" or "guipuzcoa" => "En el País Vasco se factura con TicketBAI o Batuz, y este programa no lo incluye.",
        "navarra" => "Navarra tiene su propia normativa de facturación, y este programa no la incluye.",
        "las palmas" or "santa cruz de tenerife" => "En Canarias se aplica el IGIC en lugar del IVA, y esta versión no está preparada.",
        "ceuta" or "melilla" => "En Ceuta y Melilla se aplica el IPSI en lugar del IVA, y esta versión no está preparada.",
        _ => null,
    };
}

using System.Text.RegularExpressions;

namespace FactuDesk.Dominio.Identificadores;

/// <summary>Estructura del NIF-IVA de cada país, según la nota 1 del documento de validaciones de la AEAT (versión 1.2.2).</summary>
public static class NifIva
{
    private static readonly Dictionary<string, string> Estructuras = new(StringComparer.Ordinal)
    {
        ["DE"] = "[0-9]{9}", ["AT"] = "[0-9A-Z]{9}", ["BE"] = "[0-9]{10}", ["CY"] = "[0-9A-Z]{9}", ["CZ"] = "[0-9]{8,10}",
        ["HR"] = "[0-9]{11}", ["DK"] = "[0-9]{8}", ["SK"] = "[0-9]{10}", ["SI"] = "[0-9]{8}", ["EE"] = "[0-9]{9}",
        ["FI"] = "[0-9]{8}", ["FR"] = "[0-9A-Z]{11}", ["EL"] = "[0-9]{9}", ["XI"] = "([0-9A-Z]{5}|[0-9A-Z]{9}|[0-9A-Z]{12})",
        ["NL"] = "[0-9A-Z]{12}", ["HU"] = "[0-9]{8}", ["IT"] = "[0-9]{11}", ["IE"] = "[0-9A-Z]{8,9}", ["LV"] = "[0-9]{11}",
        ["LT"] = "([0-9]{9}|[0-9]{12})", ["LU"] = "[0-9]{8}", ["MT"] = "[0-9]{8}", ["PL"] = "[0-9]{10}", ["PT"] = "[0-9]{9}",
        ["SE"] = "[0-9]{12}", ["BG"] = "[0-9]{9,10}", ["RO"] = "[1-9][0-9]{1,9}",
    };

    public static IReadOnlyCollection<string> Prefijos => Estructuras.Keys;

    /// <summary>El prefijo es el código de país, salvo Grecia, que usa EL.</summary>
    public static bool EsValido(string? texto)
    {
        var nif = Nif.Limpiar(texto);
        return nif.Length > 3
            && Estructuras.TryGetValue(nif[..2], out var patron)
            && Regex.IsMatch(nif[2..], $"^{patron}$", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    }

    /// <summary>Código ISO de un país de la Unión Europea, España incluida. Irlanda del Norte tiene NIF-IVA, pero no lo es.</summary>
    public static bool EsDeLaUnion(string pais) => pais is "ES" or "GR" || (pais is not ("XI" or "EL") && Estructuras.ContainsKey(pais));

    /// <summary>País ISO de un NIF-IVA: EL es GR, y XI, Irlanda del Norte, es GB.</summary>
    public static string Pais(string nifIva) => Nif.Limpiar(nifIva)[..2] switch { "EL" => "GR", "XI" => "GB", var p => p };
}

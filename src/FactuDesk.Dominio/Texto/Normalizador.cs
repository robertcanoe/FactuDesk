using System.Globalization;
using System.Text;

namespace FactuDesk.Dominio.Texto;

public static class Normalizador
{
    /// <summary>Minúsculas, sin tildes y con un solo espacio: «  GARCÍA   Núñez » → «garcia nunez». Para buscar.</summary>
    public static string ParaBuscar(string? texto)
    {
        var salida = new StringBuilder();
        var espacio = false;
        foreach (var c in (texto ?? "").Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsWhiteSpace(c)) { espacio = salida.Length > 0; continue; }
            if (espacio) { salida.Append(' '); espacio = false; }
            salida.Append(char.ToLowerInvariant(c));
        }

        return salida.ToString();
    }

    /// <summary>Texto en una sola línea, recortado a un máximo. Nunca parte un carácter compuesto.</summary>
    public static string UnaLinea(string? texto, int maximo)
    {
        var limpio = string.Join(' ', (texto ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (limpio.Length <= maximo) return limpio;
        var fin = maximo - 1;
        if (char.IsHighSurrogate(limpio[fin - 1])) fin--;
        return limpio[..fin].TrimEnd() + "…";
    }
}

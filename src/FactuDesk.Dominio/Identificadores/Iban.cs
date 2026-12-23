using System.Numerics;
using System.Text;

namespace FactuDesk.Dominio.Identificadores;

public static class Iban
{
    public static bool EsValido(string? texto)
    {
        var iban = Nif.Limpiar(texto);
        if (iban.Length is < 15 or > 34 || !char.IsAsciiLetterUpper(iban[0]) || !char.IsAsciiLetterUpper(iban[1])) return false;
        if (iban.StartsWith("ES", StringComparison.Ordinal) && iban.Length != 24) return false;

        var cifras = new StringBuilder();
        foreach (var c in iban[4..] + iban[..4])
            cifras.Append(char.IsAsciiDigit(c) ? c - '0' : c - 'A' + 10);
        return BigInteger.Parse(cifras.ToString(), System.Globalization.CultureInfo.InvariantCulture) % 97 == 1;
    }

    /// <summary>En grupos de cuatro, como se imprime en la factura.</summary>
    public static string Agrupar(string? texto) => string.Join(' ', Nif.Limpiar(texto).Chunk(4).Select(g => new string(g)));
}

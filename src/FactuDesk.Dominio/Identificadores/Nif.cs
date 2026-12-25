using System.Text;

namespace FactuDesk.Dominio.Identificadores;

public enum ClaseNif
{
    NoValido,
    Dni,
    Nie,

    /// <summary>Persona física sin DNI ni NIE: letras K, L y M.</summary>
    Especial,

    /// <summary>Sociedad, comunidad u otra entidad.</summary>
    Entidad,
}

/// <summary>
/// NIF español: DNI, NIE y NIF de entidades. El dígito de control avisa de errores al escribir; quien decide es el censo de la AEAT.
/// </summary>
public static class Nif
{
    private const string LetrasDni = "TRWAGMYFPDXBNJZSQVHLCKE";
    private const string LetrasEntidad = "JABCDEFGHI";

    /// <summary>Quita espacios, puntos y guiones, y pasa a mayúsculas.</summary>
    public static string Limpiar(string? texto)
    {
        var limpio = new StringBuilder();
        foreach (var c in texto ?? "")
            if (char.IsAsciiLetterOrDigit(c)) limpio.Append(char.ToUpperInvariant(c));
        return limpio.ToString();
    }

    public static bool EsValido(string? texto) => Clase(texto) != ClaseNif.NoValido;

    /// <summary>Anónima, limitada, colectiva o comanditaria (Orden EHA/451/2008, art. 3).</summary>
    public static bool EsSociedadMercantil(string? texto) => Clase(texto) == ClaseNif.Entidad && Limpiar(texto)[0] is >= 'A' and <= 'D';

    public static ClaseNif Clase(string? texto)
    {
        var nif = Limpiar(texto);
        if (nif.Length != 9 || !nif[1..8].All(char.IsAsciiDigit)) return ClaseNif.NoValido;

        return nif[0] switch
        {
            >= '0' and <= '9' => ConLetra(nif, nif[..8], ClaseNif.Dni),
            'X' => ConLetra(nif, "0" + nif[1..8], ClaseNif.Nie),
            'Y' => ConLetra(nif, "1" + nif[1..8], ClaseNif.Nie),
            'Z' => ConLetra(nif, "2" + nif[1..8], ClaseNif.Nie),
            'K' or 'L' or 'M' => ConLetra(nif, nif[1..8], ClaseNif.Especial),
            'A' or 'B' or 'C' or 'D' or 'E' or 'F' or 'G' or 'H' or 'J' or 'N' or 'P' or 'Q' or 'R' or 'S' or 'U' or 'V' or 'W'
                => ControlEntidad(nif) ? ClaseNif.Entidad : ClaseNif.NoValido,
            _ => ClaseNif.NoValido,
        };
    }

    private static ClaseNif ConLetra(string nif, string numero, ClaseNif clase) =>
        LetrasDni[int.Parse(numero, System.Globalization.CultureInfo.InvariantCulture) % 23] == nif[8] ? clase : ClaseNif.NoValido;

    private static bool ControlEntidad(string nif)
    {
        var suma = 0;
        for (var i = 1; i <= 7; i++)
        {
            var cifra = nif[i] - '0';
            if (i % 2 == 0) suma += cifra;
            else suma += cifra * 2 / 10 + cifra * 2 % 10;
        }

        var control = (10 - suma % 10) % 10;
        var porCifra = nif[8] == (char)('0' + control);
        var porLetra = nif[8] == LetrasEntidad[control];
        return nif[0] switch
        {
            'A' or 'B' or 'E' or 'H' => porCifra,
            'N' or 'P' or 'Q' or 'R' or 'S' or 'W' => porLetra,
            _ => porCifra || porLetra,
        };
    }
}

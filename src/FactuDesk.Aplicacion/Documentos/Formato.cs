using System.Globalization;
using System.Text.RegularExpressions;
using FactuDesk.Dominio.Texto;

namespace FactuDesk.Aplicacion.Documentos;

/// <summary>Cómo se escriben importes, cantidades y fechas para una persona. Un solo sitio para la pantalla y el papel.</summary>
public static partial class Formato
{
    public const string EspacioDuro = "\u00A0";
    private static readonly CultureInfo Es = CrearCultura();

    /// <summary>«1.234,56 €», con el signo menos de verdad y siempre con separador de millares.</summary>
    public static string Euros(decimal importe) => Importe(importe) + EspacioDuro + "€";

    public static string Importe(decimal importe) => importe.ToString("#,##0.00", Es);

    /// <summary>Precio unitario: dos decimales, o los que tenga hasta cuatro.</summary>
    public static string Precio(decimal precio) => precio.ToString("#,##0.00##", Es);

    public static string Cantidad(decimal cantidad) => cantidad.ToString("#,##0.####", Es);

    public static string Fecha(DateOnly fecha) => fecha.ToString("dd/MM/yyyy", Es);

    public static string FechaHora(DateTimeOffset momento) => momento.ToString("dd/MM/yyyy HH:mm", Es);

    public static string FechaLarga(DateOnly fecha) => fecha.ToString("d 'de' MMMM 'de' yyyy", Es);

    public static string Mes(int mes) => Es.DateTimeFormat.GetMonthName(mes);

    public static string Plural(int n, string uno, string varios) => n == 1 ? $"1 {uno}" : $"{n.ToString("#,##0", Es)} {varios}";

    /// <summary>Entiende «1.234,56», «1234.56», «12,5 €» y operaciones sencillas como «3*14,95».</summary>
    public static bool TryImporte(string? texto, out decimal valor) => Calculadora.TryEvaluar(texto, out valor);

    /// <summary>
    /// Entiende una fecha como la escribe cada uno: «15/1/2027», «15-1-27», «15.01», «150127», «15 de enero» o «ayer». Sin año, es el que la deja más
    /// cerca de <paramref name="cerca"/>.
    /// </summary>
    public static bool TryFecha(string? texto, DateOnly cerca, out DateOnly fecha)
    {
        fecha = default;
        var t = Normalizador.ParaBuscar(texto ?? "").Trim().TrimEnd('.');
        var relativa = t switch { "hoy" => 0, "ayer" => -1, "manana" => 1, _ => (int?)null };
        if (relativa is { } dias)
        {
            fecha = cerca.AddDays(dias);
            return true;
        }

        var m = FechaSeguida().Match(t) is { Success: true } seguida ? seguida : FechaSeparada().Match(t);
        if (!m.Success) return false;
        var dia = int.Parse(m.Groups["d"].Value, CultureInfo.InvariantCulture);
        var mes = m.Groups["m"].Value is var escrito && char.IsAsciiDigit(escrito[0]) ? int.Parse(escrito, CultureInfo.InvariantCulture)
            : Enumerable.Range(1, 12).FirstOrDefault(n => escrito.Length >= 3 && Normalizador.ParaBuscar(Mes(n)).StartsWith(escrito, StringComparison.Ordinal));
        if (m.Groups["a"] is { Success: true, Value: var a })
        {
            var anio = int.Parse(a, CultureInfo.InvariantCulture);
            return Existe(a.Length == 2 ? 2000 + anio : anio, mes, dia, out fecha);
        }

        var posibles = new List<DateOnly>();
        for (var anio = cerca.Year - 1; anio <= cerca.Year + 1; anio++) if (Existe(anio, mes, dia, out var f)) posibles.Add(f);
        if (posibles.Count == 0) return false;
        fecha = posibles.MinBy(f => Math.Abs(f.DayNumber - cerca.DayNumber));
        return true;

        static bool Existe(int anio, int mes, int dia, out DateOnly f)
        {
            f = default;
            if (anio is < 1900 or > 2200 || mes is < 1 or > 12 || dia < 1 || dia > DateTime.DaysInMonth(anio, mes)) return false;
            f = new DateOnly(anio, mes, dia);
            return true;
        }
    }

    [GeneratedRegex(@"^(?<d>\d{2})(?<m>\d{2})(?<a>\d{4}|\d{2})?$")]
    private static partial Regex FechaSeguida();

    [GeneratedRegex(@"^(?<d>\d{1,2})(?:[/.\-]|\s)+(?:de\s+)?(?<m>\d{1,2}|[a-z]{3,10})\.?(?:(?:[/.\-]|\s)+(?:de\s+)?(?<a>\d{4}|\d{2}))?$")]
    private static partial Regex FechaSeparada();

    private static CultureInfo CrearCultura()
    {
        var c = (CultureInfo)CultureInfo.GetCultureInfo("es-ES").Clone();
        c.NumberFormat.NumberGroupSeparator = ".";
        c.NumberFormat.NumberDecimalSeparator = ",";
        c.NumberFormat.NumberGroupSizes = [3];
        c.NumberFormat.NegativeSign = "−";
        return CultureInfo.ReadOnly(c);
    }

    /// <summary>Sumas, restas, multiplicaciones, divisiones y paréntesis, con números a la española.</summary>
    private static class Calculadora
    {
        public static bool TryEvaluar(string? texto, out decimal valor)
        {
            valor = 0;
            var t = string.Concat((texto ?? "").Where(c => !char.IsWhiteSpace(c) && c is not ('€' or '%')))
                .Replace('−', '-').Replace('×', '*').Replace('x', '*').Replace('X', '*').Replace('÷', '/').Replace(':', '/');
            if (t.Length is 0 or > 100) return false;
            var i = 0;
            try
            {
                return Suma(t, ref i, 0, out valor) && i == t.Length && Math.Abs(valor) < 1_000_000_000m;
            }
            catch (Exception e) when (e is OverflowException or DivideByZeroException)
            {
                return false;
            }
        }

        private static bool Suma(string t, ref int i, int nivel, out decimal valor)
        {
            if (!Producto(t, ref i, nivel, out valor)) return false;
            while (i < t.Length && t[i] is '+' or '-')
            {
                var resta = t[i++] == '-';
                if (!Producto(t, ref i, nivel, out var otro)) return false;
                valor = resta ? valor - otro : valor + otro;
            }

            return true;
        }

        private static bool Producto(string t, ref int i, int nivel, out decimal valor)
        {
            if (!Factor(t, ref i, nivel, out valor)) return false;
            while (i < t.Length && t[i] is '*' or '/')
            {
                var divide = t[i++] == '/';
                if (!Factor(t, ref i, nivel, out var otro)) return false;
                valor = divide ? valor / otro : valor * otro;
            }

            return true;
        }

        private static bool Factor(string t, ref int i, int nivel, out decimal valor)
        {
            valor = 0;
            if (i >= t.Length || nivel > 10) return false;
            if (t[i] is '-' or '+')
            {
                var negativo = t[i++] == '-';
                if (!Factor(t, ref i, nivel + 1, out valor)) return false;
                if (negativo) valor = -valor;
                return true;
            }

            if (t[i] == '(')
            {
                i++;
                if (!Suma(t, ref i, nivel + 1, out valor) || i >= t.Length || t[i] != ')') return false;
                i++;
                return true;
            }

            var inicio = i;
            while (i < t.Length && (char.IsAsciiDigit(t[i]) || t[i] is '.' or ',')) i++;
            return i > inicio && Numero(t[inicio..i], out valor);
        }

        /// <summary>Con los dos signos, el último es el decimal. Un solo punto seguido de tres cifras es de millares: «1.234», pero no en «0.500».</summary>
        private static bool Numero(string n, out decimal valor)
        {
            valor = 0;
            int coma = n.LastIndexOf(','), punto = n.LastIndexOf('.');
            var decimales = coma >= 0 && punto >= 0 ? Math.Max(coma, punto)
                : coma >= 0 ? (n.IndexOf(',', StringComparison.Ordinal) == coma ? coma : -2)
                : punto >= 0 && n.IndexOf('.', StringComparison.Ordinal) == punto && !(n.Length - punto == 4 && punto is >= 1 and <= 3 && n[0] != '0') ? punto
                : -1;
            if (decimales == -2) return false;
            var entero = (decimales < 0 ? n : n[..decimales]).Replace(".", "", StringComparison.Ordinal).Replace(",", "", StringComparison.Ordinal);
            var fraccion = decimales < 0 ? "" : n[(decimales + 1)..];
            return decimal.TryParse((entero.Length == 0 ? "0" : entero) + "." + (fraccion.Length == 0 ? "0" : fraccion), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out valor);
        }
    }
}

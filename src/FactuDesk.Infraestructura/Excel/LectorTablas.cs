using System.Text;
using ClosedXML.Excel;
using FactuDesk.Aplicacion.Clientes;
using FactuDesk.Dominio;

namespace FactuDesk.Infraestructura.Excel;

/// <summary>Lee hojas de cálculo que trae el usuario. No ejecuta fórmulas ni macros: solo textos.</summary>
public sealed class LectorTablas : ILectorTablas
{
    private const long MaximoArchivo = 20_000_000;
    private const int MaximoFilas = 20_000;
    private const int MaximoColumnas = 60;

    public IReadOnlyList<IReadOnlyList<string>> Leer(string ruta)
    {
        if (new FileInfo(ruta).Length > MaximoArchivo) throw new ReglaNegocioException("Ese archivo es demasiado grande para ser una lista de clientes.");
        return Path.GetExtension(ruta).Equals(".xlsx", StringComparison.OrdinalIgnoreCase) ? DeExcel(ruta) : DeCsv(Decodificar(File.ReadAllBytes(ruta)));
    }

    private static List<IReadOnlyList<string>> DeExcel(string ruta)
    {
        XLWorkbook libro;
        try
        {
            libro = HojaDeCalculo.Abrir(ruta);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            throw new ReglaNegocioException("No se ha podido abrir ese Excel. Ciérralo si lo tienes abierto, o guárdalo como CSV y prueba con ese.", e);
        }

        using (libro)
        {
            if (libro.Worksheets.First().RangeUsed() is not { } usado) return [];
            var columnas = Math.Min(usado.ColumnCount(), MaximoColumnas);
            return [.. usado.Rows().Take(MaximoFilas).Select(f => (IReadOnlyList<string>)[.. Enumerable.Range(1, columnas).Select(c => f.Cell(c).CachedValue.ToString(System.Globalization.CultureInfo.InvariantCulture))])];
        }
    }

    /// <summary>UTF-8 si lo es; si no, la codificación que usan los Excel antiguos en español.</summary>
    private static string Decodificar(byte[] datos)
    {
        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(datos).TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(datos);
        }
    }

    internal static List<IReadOnlyList<string>> DeCsv(string texto)
    {
        var primera = texto.AsSpan(0, texto.IndexOf('\n', StringComparison.Ordinal) is >= 0 and var fin ? fin : texto.Length);
        var separador = primera.Count(';') >= Math.Max(primera.Count(','), 1) ? ';' : primera.Contains('\t') ? '\t' : ',';
        var filas = new List<IReadOnlyList<string>>();
        var fila = new List<string>();
        var campo = new StringBuilder();
        var entreComillas = false;
        for (var i = 0; i < texto.Length && filas.Count < MaximoFilas; i++)
        {
            var c = texto[i];
            if (entreComillas)
            {
                if (c != '"') campo.Append(c);
                else if (i + 1 < texto.Length && texto[i + 1] == '"') campo.Append(texto[i++]);
                else entreComillas = false;
            }
            else if (c == '"' && campo.Length == 0)
            {
                entreComillas = true;
            }
            else if (c == separador)
            {
                Cerrar();
            }
            else if (c == '\n')
            {
                Cerrar();
                filas.Add(fila);
                fila = [];
            }
            else if (c != '\r')
            {
                campo.Append(c);
            }
        }

        if (campo.Length > 0 || fila.Count > 0)
        {
            Cerrar();
            filas.Add(fila);
        }

        return filas;

        void Cerrar()
        {
            fila.Add(campo.ToString());
            campo.Clear();
        }
    }
}

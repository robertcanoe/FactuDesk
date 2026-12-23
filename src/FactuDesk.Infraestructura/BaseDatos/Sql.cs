using System.Globalization;
using System.Text;
using FactuDesk.Dominio.Dinero;
using Microsoft.Data.Sqlite;

namespace FactuDesk.Infraestructura.BaseDatos;

/// <summary>
/// Ejecuta SQL explícito, siempre con parámetros. Convierte entre los tipos del programa y los de SQLite según las
/// convenciones de docs/DATABASE_DESIGN.md §2, y se niega a guardar un importe como número de coma flotante.
/// </summary>
internal sealed class Sql(SqliteConnection conexion, SqliteTransaction? transaccion)
{
    public int Ejecutar(string sql, params ReadOnlySpan<(string Nombre, object? Valor)> parametros)
    {
        using var orden = Preparar(sql, parametros);
        return orden.ExecuteNonQuery();
    }

    public long Insertar(string sql, params ReadOnlySpan<(string Nombre, object? Valor)> parametros)
    {
        Ejecutar(sql, parametros);
        return Valor<long>("SELECT last_insert_rowid()");
    }

    public List<T> Lista<T>(string sql, Func<Fila, T> mapa, params ReadOnlySpan<(string Nombre, object? Valor)> parametros)
    {
        using var orden = Preparar(sql, parametros);
        using var lector = orden.ExecuteReader();
        var lista = new List<T>();
        while (lector.Read()) lista.Add(mapa(new Fila(lector)));
        return lista;
    }

    public T? Uno<T>(string sql, Func<Fila, T> mapa, params ReadOnlySpan<(string Nombre, object? Valor)> parametros) where T : class
    {
        using var orden = Preparar(sql, parametros);
        using var lector = orden.ExecuteReader();
        return lector.Read() ? mapa(new Fila(lector)) : null;
    }

    /// <summary>Una llamada por fila, sin guardarlas en memoria. Si no hay ninguna, una sola con el lector vacío, para poder leer los nombres.</summary>
    public void Recorrer(string sql, Action<SqliteDataReader> accion, params ReadOnlySpan<(string Nombre, object? Valor)> parametros)
    {
        using var orden = Preparar(sql, parametros);
        using var lector = orden.ExecuteReader();
        if (!lector.HasRows) accion(lector);
        while (lector.Read()) accion(lector);
    }

    /// <summary>Primer valor de la primera fila; el valor por defecto si no hay filas o es nulo.</summary>
    public T? Valor<T>(string sql, params ReadOnlySpan<(string Nombre, object? Valor)> parametros)
    {
        using var orden = Preparar(sql, parametros);
        return orden.ExecuteScalar() switch
        {
            null or DBNull => default,
            var v when typeof(T) == typeof(bool) => (T)(object)(Convert.ToInt64(v, CultureInfo.InvariantCulture) != 0),
            var v => (T)Convert.ChangeType(v, Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T), CultureInfo.InvariantCulture),
        };
    }

    private SqliteCommand Preparar(string sql, ReadOnlySpan<(string Nombre, object? Valor)> parametros)
    {
        var orden = conexion.CreateCommand();
#pragma warning disable CA2100 // El SQL es siempre un texto fijo del programa; los datos van en parámetros.
        orden.CommandText = sql;
#pragma warning restore CA2100
        orden.Transaction = transaccion;
        foreach (var (nombre, valor) in parametros) orden.Parameters.AddWithValue("@" + nombre, Convertir(valor));
        return orden;
    }

    internal static object Convertir(object? valor) => valor switch
    {
        null => DBNull.Value,
        string or long or int or byte[] => valor,
        bool b => b ? 1 : 0,
        Enum e => Textos.De(e),
        Guid g => g.ToString("D"),
        DateOnly d => Textos.De(d),
        DateTimeOffset m => Textos.De(m),
        _ => throw new ArgumentException($"El tipo {valor.GetType().Name} no se guarda directamente. Usa Escala para los importes.", nameof(valor)),
    };

    /// <summary>Patrón para buscar un texto en cualquier parte, con los comodines del usuario anulados.</summary>
    public static string Contiene(string texto) =>
        "%" + texto.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("%", "\\%", StringComparison.Ordinal).Replace("_", "\\_", StringComparison.Ordinal) + "%";
}

/// <summary>Fila de un resultado. El nombre del método dice en qué unidad está guardada la columna.</summary>
internal readonly struct Fila(SqliteDataReader lector)
{
    public string Texto(string columna) => lector.GetString(lector.GetOrdinal(columna));
    public string? TextoN(string columna) => Es(columna, out var i) ? lector.GetString(i) : null;
    public long Entero(string columna) => lector.GetInt64(lector.GetOrdinal(columna));
    public long? EnteroN(string columna) => Es(columna, out var i) ? lector.GetInt64(i) : null;
    public int Corto(string columna) => lector.GetInt32(lector.GetOrdinal(columna));
    public int? CortoN(string columna) => Es(columna, out var i) ? lector.GetInt32(i) : null;
    public bool Si(string columna) => lector.GetInt64(lector.GetOrdinal(columna)) != 0;
    public decimal Centimos(string columna) => Escala.DeCentimos(Entero(columna));
    public decimal? CentimosN(string columna) => EnteroN(columna) is { } v ? Escala.DeCentimos(v) : null;
    public decimal Diezmil(string columna) => Escala.DeDiezmilesimas(Entero(columna));
    public decimal? DiezmilN(string columna) => EnteroN(columna) is { } v ? Escala.DeDiezmilesimas(v) : null;
    public decimal Porcentaje(string columna) => Escala.DePuntosBasicos(Corto(columna));
    public decimal? PorcentajeN(string columna) => CortoN(columna) is { } v ? Escala.DePuntosBasicos(v) : null;
    public DateOnly Fecha(string columna) => Textos.AFecha(Texto(columna));
    public DateOnly? FechaN(string columna) => TextoN(columna) is { } t ? Textos.AFecha(t) : null;
    public DateTimeOffset Momento(string columna) => Textos.AMomento(Texto(columna));
    public DateTimeOffset? MomentoN(string columna) => TextoN(columna) is { } t ? Textos.AMomento(t) : null;
    public Guid Uid(string columna) => Guid.Parse(Texto(columna));
    public byte[]? BytesN(string columna) => Es(columna, out var i) ? lector.GetFieldValue<byte[]>(i) : null;
    public byte[] Bytes(string columna) => BytesN(columna) ?? [];
    public T Enum<T>(string columna) where T : struct, Enum => Textos.A<T>(Texto(columna));
    public T? EnumN<T>(string columna) where T : struct, Enum => TextoN(columna) is { } t ? Textos.A<T>(t) : null;

    private bool Es(string columna, out int indice)
    {
        indice = lector.GetOrdinal(columna);
        return !lector.IsDBNull(indice);
    }
}

/// <summary>Cómo se escriben en la base de datos las fechas y los estados.</summary>
internal static class Textos
{
    private const string FormatoFecha = "yyyy-MM-dd";
    private const string FormatoMomento = "yyyy-MM-dd'T'HH:mm:sszzz";

    public static string De(DateOnly fecha) => fecha.ToString(FormatoFecha, CultureInfo.InvariantCulture);
    public static string De(DateTimeOffset momento) => momento.ToString(FormatoMomento, CultureInfo.InvariantCulture);
    public static DateOnly AFecha(string texto) => DateOnly.ParseExact(texto, FormatoFecha, CultureInfo.InvariantCulture);
    public static DateTimeOffset AMomento(string texto) => DateTimeOffset.ParseExact(texto, FormatoMomento, CultureInfo.InvariantCulture);

    /// <summary>«AntesDeActualizar» → «ANTES_DE_ACTUALIZAR».</summary>
    public static string De(Enum valor)
    {
        var nombre = valor.ToString();
        var texto = new StringBuilder(nombre.Length + 4);
        for (var i = 0; i < nombre.Length; i++)
        {
            if (i > 0 && char.IsUpper(nombre[i]) && char.IsLower(nombre[i - 1])) texto.Append('_');
            texto.Append(char.ToUpperInvariant(nombre[i]));
        }

        return texto.ToString();
    }

    public static T A<T>(string texto) where T : struct, Enum =>
        System.Enum.TryParse<T>(texto.Replace("_", "", StringComparison.Ordinal), ignoreCase: true, out var valor) && System.Enum.IsDefined(valor)
            ? valor
            : throw new InvalidDataException($"Valor «{texto}» desconocido para {typeof(T).Name}.");
}

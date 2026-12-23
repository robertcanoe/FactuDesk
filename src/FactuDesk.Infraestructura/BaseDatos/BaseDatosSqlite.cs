using System.Security.Cryptography;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Tiempo;
using Microsoft.Data.Sqlite;

namespace FactuDesk.Infraestructura.BaseDatos;

/// <summary>
/// Base de datos SQLite cifrada en un archivo local. La clave son 256 bits aleatorios, sin contraseña de por medio.
/// Un solo escritor; las lecturas van aparte y no se estorban (modo WAL).
/// </summary>
public sealed class BaseDatosSqlite : IBaseDatos, IDisposable
{
    public const int LongitudClave = 32;

    private readonly string _cadena;
    private readonly IReloj _reloj;
    private readonly SemaphoreSlim _escritor = new(1, 1);

    static BaseDatosSqlite() => SQLitePCL.Batteries_V2.Init();

    public BaseDatosSqlite(string ruta, ReadOnlySpan<byte> clave, IReloj reloj)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ruta);
        ArgumentNullException.ThrowIfNull(reloj);
        if (clave.Length != LongitudClave) throw new ArgumentException("La clave debe tener 256 bits.", nameof(clave));
        Ruta = Path.GetFullPath(ruta);
        _reloj = reloj;
        _cadena = Cadena(Ruta, clave, SqliteOpenMode.ReadWriteCreate);
    }

    public string Ruta { get; }

    public static byte[] NuevaClave() => RandomNumberGenerator.GetBytes(LongitudClave);

    /// <summary>Abre o crea la base de datos y la pone al día. <paramref name="antesDeMigrar"/> hace la copia previa.</summary>
    public void Preparar(Action? antesDeMigrar = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Ruta)!);
        using var conexion = Abrir();
        Migrador.Aplicar(conexion, _reloj, antesDeMigrar);
    }

    public T Leer<T>(Func<ISesion, T> consulta)
    {
        ArgumentNullException.ThrowIfNull(consulta);
        using var conexion = Abrir();
        using var transaccion = conexion.BeginTransaction(deferred: true);
        return consulta(new Sesion(conexion, transaccion, _reloj));
    }

    public T Escribir<T>(Func<ISesion, T> trabajo)
    {
        ArgumentNullException.ThrowIfNull(trabajo);
        _escritor.Wait();
        try
        {
            using var conexion = Abrir();
            using var transaccion = conexion.BeginTransaction(deferred: false); // BEGIN IMMEDIATE
            var resultado = trabajo(new Sesion(conexion, transaccion, _reloj));
            transaccion.Commit();
            return resultado;
        }
        finally
        {
            _escritor.Release();
        }
    }

    /// <summary>Copia en caliente con la API de SQLite: nunca pilla una escritura a medias. Queda cifrada con la misma clave.</summary>
    public void CopiarEn(string destino, ReadOnlySpan<byte> clave)
    {
        using var origen = Abrir();
        using var copia = new SqliteConnection(Cadena(destino, clave, SqliteOpenMode.ReadWriteCreate, compartida: false));
        copia.Open();
        origen.BackupDatabase(copia);
    }

    /// <summary>Suelta el archivo para poder sustituirlo.</summary>
    public void Cerrar()
    {
        using var conexion = new SqliteConnection(_cadena);
        SqliteConnection.ClearPool(conexion);
    }

    public void Dispose()
    {
        Cerrar();
        _escritor.Dispose();
    }

    internal static string Cadena(string ruta, ReadOnlySpan<byte> clave, SqliteOpenMode modo, bool compartida = true) => new SqliteConnectionStringBuilder
    {
        DataSource = ruta,
        Mode = modo,
        Password = "raw:" + Convert.ToHexStringLower(clave), // Clave directa: 256 bits al azar no necesitan derivarse
        Pooling = compartida,
        ForeignKeys = true,
        DefaultTimeout = 10,
    }.ToString();

    internal static void Ajustar(SqliteConnection conexion)
    {
        using var orden = conexion.CreateCommand();
        orden.CommandText = "PRAGMA journal_mode = WAL; PRAGMA synchronous = FULL; PRAGMA busy_timeout = 5000; PRAGMA trusted_schema = OFF;";
        orden.ExecuteNonQuery();
    }

    private SqliteConnection Abrir()
    {
        var conexion = new SqliteConnection(_cadena);
        try
        {
            conexion.Open();
            Ajustar(conexion);
            return conexion;
        }
        catch
        {
            conexion.Dispose();
            throw;
        }
    }
}

using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using FactuDesk.Dominio.Tiempo;
using Microsoft.Data.Sqlite;

namespace FactuDesk.Infraestructura.BaseDatos;

/// <summary>Los datos son de una versión más nueva del programa, o alguien ha cambiado una migración ya aplicada.</summary>
public sealed class MigracionException : Exception
{
    public MigracionException()
    {
    }

    public MigracionException(string mensaje) : base(mensaje)
    {
    }

    public MigracionException(string mensaje, Exception interna) : base(mensaje, interna)
    {
    }
}

internal sealed record Migracion(int Version, string Nombre, string Texto)
{
    public string Sha256 { get; } = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Texto)));
}

/// <summary>Aplica las migraciones <c>NNN_nombre.sql</c> incrustadas, en orden y cada una en su transacción.</summary>
internal static class Migrador
{
    public static IReadOnlyList<Migracion> Incrustadas { get; } = [.. Leer(typeof(Migrador).Assembly)];

    public static void Aplicar(SqliteConnection conexion, IReloj reloj, Action? antesDeMigrar) => Aplicar(conexion, reloj, antesDeMigrar, Incrustadas);

    internal static void Aplicar(SqliteConnection conexion, IReloj reloj, Action? antesDeMigrar, IReadOnlyList<Migracion> disponibles)
    {
        var sql = new Sql(conexion, null);
        var hechas = sql.Valor<bool>("SELECT count(*) FROM sqlite_master WHERE type = 'table' AND name = 'migracion'")
            ? sql.Lista("SELECT version, nombre, sha256 FROM migracion ORDER BY version", f => (Version: f.Corto("version"), Nombre: f.Texto("nombre"), Sha256: f.Texto("sha256")))
            : [];

        if (hechas.Count > 0 && hechas[^1].Version > disponibles[^1].Version)
            throw new MigracionException("Estos datos son de una versión más nueva de FactuDesk. Instala la última versión para abrirlos.");
        foreach (var hecha in hechas)
            if (disponibles.FirstOrDefault(m => m.Version == hecha.Version) is not { } m || m.Sha256 != hecha.Sha256)
                throw new MigracionException($"La migración {hecha.Nombre} no es la misma con la que se crearon estos datos. No se va a tocar nada.");

        var pendientes = disponibles.Where(m => hechas.All(h => h.Version != m.Version)).ToList();
        if (pendientes.Count == 0) return;
        if (hechas.Count > 0) antesDeMigrar?.Invoke();

        foreach (var m in pendientes)
        {
            using var transaccion = conexion.BeginTransaction(deferred: false);
            var dentro = new Sql(conexion, transaccion);
            dentro.Ejecutar(m.Texto);
            dentro.Ejecutar("INSERT INTO migracion (version, nombre, sha256, aplicada_en) VALUES (@v, @n, @s, @t)",
                ("v", m.Version), ("n", m.Nombre), ("s", m.Sha256), ("t", reloj.Ahora));
            transaccion.Commit();
        }
    }

    private static IEnumerable<Migracion> Leer(Assembly ensamblado)
    {
        foreach (var recurso in ensamblado.GetManifestResourceNames().Where(n => n.EndsWith(".sql", StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            using var lector = new StreamReader(ensamblado.GetManifestResourceStream(recurso)!, Encoding.UTF8);
            // Los saltos de línea no pueden cambiar la suma: git los convierte según el sistema.
            var texto = lector.ReadToEnd().ReplaceLineEndings("\n");
            yield return new Migracion(int.Parse(recurso[..3], CultureInfo.InvariantCulture), recurso, texto);
        }
    }
}

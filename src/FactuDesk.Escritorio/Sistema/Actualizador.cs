using System.Security.Cryptography;
using System.Text.Json;
using FactuDesk.Dominio;
using Velopack;
using Velopack.Sources;

namespace FactuDesk.Escritorio.Sistema;

/// <summary>Instala una versión nueva desde una carpeta de este ordenador, de un USB o de la red. No busca nada en internet.</summary>
public interface IActualizador
{
    /// <summary>La versión más nueva que hay en esa carpeta, o nulo si no hay ninguna posterior a esta.</summary>
    Task<string?> BuscarAsync(string carpeta);

    /// <summary>Comprueba el paquete, lo instala y vuelve a abrir el programa. No regresa.</summary>
    Task InstalarAsync(string carpeta, params string[] alVolver);
}

/// <summary>En desarrollo y en las pruebas, donde el programa no está instalado.</summary>
public sealed class SinActualizador : IActualizador
{
    public Task<string?> BuscarAsync(string carpeta) => Task.FromResult<string?>(null);

    public Task InstalarAsync(string carpeta, params string[] alVolver) => throw new NotSupportedException("El programa no está instalado.");
}

/// <summary>
/// Una versión solo se instala si la firmó quien hizo esta. La firma cubre el índice, y el índice lleva la suma SHA-256 de cada paquete.
/// </summary>
public sealed class PaqueteDeVersiones(string clavePublica)
{
    public const string Indice = "releases.win.json";
    public const string Firma = Indice + ".firma";
    private const long MaximoIndice = 1_000_000;

    /// <summary>Copia la carpeta a otra privada y la comprueba ahí: lo que hay en un USB podría cambiar entre mirarlo e instalarlo.</summary>
    public string Traer(string carpeta, string destino)
    {
        if (clavePublica.Length == 0) throw new ReglaNegocioException("Esta edición no puede actualizarse desde aquí. Cierra el programa y abre el instalador de la versión nueva: tus datos no se tocan.");
        var (indice, firma) = (Path.Combine(carpeta, Indice), Path.Combine(carpeta, Firma));
        if (!File.Exists(indice)) throw new ReglaNegocioException("En esa carpeta no hay ninguna versión de FactuDesk. Elige la carpeta donde se publicó.");
        if (!File.Exists(firma) || new FileInfo(indice).Length > MaximoIndice) throw NoEsFiable();
        var datos = File.ReadAllBytes(indice);
        using var clave = ECDsa.Create();
        clave.ImportSubjectPublicKeyInfo(Convert.FromBase64String(clavePublica), out _);
        if (!clave.VerifyData(datos, LeerFirma(firma), HashAlgorithmName.SHA256)) throw NoEsFiable();

        Directory.CreateDirectory(destino);
        using var json = JsonDocument.Parse(datos);
        foreach (var paquete in json.RootElement.GetProperty("Assets").EnumerateArray())
        {
            var nombre = paquete.GetProperty("FileName").GetString()!;
            if (Path.GetFileName(nombre) != nombre) throw NoEsFiable();
            var origen = Path.Combine(carpeta, nombre);
            if (!File.Exists(origen)) continue; // Las versiones viejas se pueden haber borrado
            var copia = Path.Combine(destino, nombre);
            File.Copy(origen, copia, overwrite: true);
            using var lectura = File.OpenRead(copia);
            if (!Convert.ToHexString(SHA256.HashData(lectura)).Equals(paquete.GetProperty("SHA256").GetString(), StringComparison.OrdinalIgnoreCase)) throw NoEsFiable();
        }

        File.WriteAllBytes(Path.Combine(destino, Indice), datos);
        return destino;
    }

    private static byte[] LeerFirma(string ruta)
    {
        try
        {
            return Convert.FromBase64String(File.ReadAllText(ruta).Trim());
        }
        catch (FormatException)
        {
            return [];
        }
    }

    private static ReglaNegocioException NoEsFiable() => new("Ese paquete no lo ha firmado quien hizo este programa, o está dañado. No se instala nada.");
}

public sealed class ActualizadorVelopack(string clavePublica) : IActualizador
{
    private readonly PaqueteDeVersiones _paquete = new(clavePublica);

    public async Task<string?> BuscarAsync(string carpeta) => await ConCopiaAsync(carpeta, async gestor =>
        gestor.IsInstalled && await gestor.CheckForUpdatesAsync().ConfigureAwait(false) is { } nueva ? nueva.TargetFullRelease.Version.ToString() : null).ConfigureAwait(false);

    public async Task InstalarAsync(string carpeta, params string[] alVolver) => await ConCopiaAsync(carpeta, async gestor =>
    {
        var nueva = await gestor.CheckForUpdatesAsync().ConfigureAwait(false) ?? throw new ReglaNegocioException("Ya tienes la última versión.");
        await gestor.DownloadUpdatesAsync(nueva).ConfigureAwait(false);
        gestor.ApplyUpdatesAndRestart(nueva, alVolver);
        return true;
    }).ConfigureAwait(false);

    private async Task<T> ConCopiaAsync<T>(string carpeta, Func<UpdateManager, Task<T>> usar)
    {
        var temporal = Directory.CreateTempSubdirectory("factudesk-version-").FullName;
        try
        {
            await Task.Run(() => _paquete.Traer(carpeta, temporal)).ConfigureAwait(false);
            return await usar(new UpdateManager(new SimpleFileSource(new DirectoryInfo(temporal)))).ConfigureAwait(false);
        }
        finally
        {
            Directory.Delete(temporal, recursive: true);
        }
    }
}

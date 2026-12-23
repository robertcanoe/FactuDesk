using Velopack;
using Velopack.Sources;

namespace FactuDesk.Escritorio.Sistema;

/// <summary>Instala una versión nueva desde una carpeta de este ordenador, de un USB o de la red. No busca nada en internet.</summary>
public interface IActualizador
{
    /// <summary>La versión más nueva que hay en esa carpeta, o nulo si no hay ninguna posterior a esta.</summary>
    Task<string?> BuscarAsync(string carpeta);

    /// <summary>Comprueba el paquete, lo instala y vuelve a abrir el programa. No regresa.</summary>
    Task InstalarAsync(string carpeta);
}

/// <summary>En desarrollo y en las pruebas, donde el programa no está instalado.</summary>
public sealed class SinActualizador : IActualizador
{
    public Task<string?> BuscarAsync(string carpeta) => Task.FromResult<string?>(null);

    public Task InstalarAsync(string carpeta) => throw new NotSupportedException("El programa no está instalado.");
}

public sealed class ActualizadorVelopack : IActualizador
{
    public async Task<string?> BuscarAsync(string carpeta)
    {
        var gestor = Gestor(carpeta);
        return gestor.IsInstalled && await gestor.CheckForUpdatesAsync().ConfigureAwait(false) is { } nueva ? nueva.TargetFullRelease.Version.ToString() : null;
    }

    public async Task InstalarAsync(string carpeta)
    {
        var gestor = Gestor(carpeta);
        var nueva = await gestor.CheckForUpdatesAsync().ConfigureAwait(false) ?? throw new InvalidOperationException("Ya tienes la última versión.");
        await gestor.DownloadUpdatesAsync(nueva).ConfigureAwait(false); // Comprueba la suma del paquete antes de darlo por bueno
        gestor.ApplyUpdatesAndRestart(nueva);
    }

    private static UpdateManager Gestor(string carpeta) => new(new SimpleFileSource(new DirectoryInfo(carpeta)));
}

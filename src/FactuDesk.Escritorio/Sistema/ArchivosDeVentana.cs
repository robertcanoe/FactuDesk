using Avalonia.Controls;
using Avalonia.Platform.Storage;
using FactuDesk.Escritorio.Modelos;

namespace FactuDesk.Escritorio.Sistema;

/// <summary>Los diálogos de Windows para elegir archivos y carpetas.</summary>
public sealed class ArchivosDeVentana(Window ventana) : IArchivos
{
    public async Task<string?> ElegirCarpetaAsync(string titulo) =>
        (await ventana.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = titulo, AllowMultiple = false })).FirstOrDefault()?.TryGetLocalPath();

    public async Task<string?> ElegirArchivoAsync(string titulo, string tipo, params string[] extensiones) =>
        (await ventana.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = titulo, AllowMultiple = false, FileTypeFilter = [Tipo(tipo, extensiones)] })).FirstOrDefault()?.TryGetLocalPath();

    public async Task<string?> GuardarComoAsync(string titulo, string nombre, string tipo, string extension) =>
        (await ventana.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { Title = titulo, SuggestedFileName = nombre, DefaultExtension = extension, ShowOverwritePrompt = true, FileTypeChoices = [Tipo(tipo, extension)] }))?.TryGetLocalPath();

    private static FilePickerFileType Tipo(string nombre, params string[] extensiones) => new(nombre) { Patterns = [.. extensiones.Select(e => "*." + e)] };
}

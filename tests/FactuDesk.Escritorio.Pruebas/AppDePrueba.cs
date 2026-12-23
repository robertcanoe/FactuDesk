using System.Globalization;
using Avalonia;
using Avalonia.Headless;
using FactuDesk.Escritorio.Pruebas;

[assembly: AvaloniaTestApplication(typeof(AppDePrueba))]
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace FactuDesk.Escritorio.Pruebas;

/// <summary>La aplicación de verdad, con sus estilos y su letra, dibujada en memoria: sin pantalla, pero con el mismo motor.</summary>
public static class AppDePrueba
{
    public static AppBuilder BuildAvaloniaApp()
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-ES");
        return AppBuilder.Configure<App>().UseSkia().WithInterFont().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
    }
}

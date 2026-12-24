using System.Globalization;
using System.Text;
using FactuDesk.Enlace;
using FactuDesk.Infraestructura.Seguridad;

// Todo en español, tenga el idioma que tenga Windows
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-ES");
Console.OutputEncoding = Encoding.UTF8;
if (!OperatingSystem.IsWindows())
{
    Console.WriteLine("El Enlace funciona en Windows, donde está FactuDesk.");
    return 1;
}

using var parar = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    parar.Cancel();
};
try
{
    return await new Ordenes(new EntornoEnlace
    {
        CarpetaLocal = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Protector = new ProtectorWindows(), Consola = new ConsolaDelSistema(), Tarea = new TareaDeWindows(Environment.ProcessPath!),
    }).EjecutarAsync(args, parar.Token);
}
catch (OperationCanceledException)
{
    return 1;
}

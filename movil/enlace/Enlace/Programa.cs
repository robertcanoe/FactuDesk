using System.Globalization;
using System.Text;
using FactuDesk.Enlace;
using FactuDesk.Infraestructura.Seguridad;

// Todo en español, tenga el idioma que tenga Windows
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-ES");
if (!OperatingSystem.IsWindows())
{
    Console.WriteLine("El Enlace funciona en Windows, donde está FactuDesk.");
    return 1;
}

var tarea = new TareaDeWindows(Environment.ProcessPath!);
tarea.AtenderAlInstalador();
Console.OutputEncoding = Encoding.UTF8;
using var parar = new CancellationTokenSource();
if (args.Contains("--solo")) parar.CancelAfter(TimeSpan.FromMinutes(9)); // Windows la da por colgada a los diez, y podría dejar este programa detrás, ocupando el turno
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    parar.Cancel();
};
try
{
    return await new Ordenes(new EntornoEnlace
    {
        CarpetaLocal = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Protector = new ProtectorWindows(), Consola = new ConsolaDelSistema(), Tarea = tarea,
    }).EjecutarAsync(args, parar.Token);
}
catch (OperationCanceledException)
{
    return 1;
}

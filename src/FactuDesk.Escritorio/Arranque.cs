using System.Globalization;
using System.Reflection;
using Avalonia;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Escritorio.Sistema;
using FactuDesk.Fiscal.Verifactu;
using FactuDesk.Infraestructura.Seguridad;
using FactuDesk.Infraestructura.Sistema;
using Velopack;

namespace FactuDesk.Escritorio;

/// <summary>Punto de entrada. Decide la edición, comprueba que no haya otra ventana abierta y arranca.</summary>
public static class Arranque
{
    /// <summary>El programa en marcha. Avalonia crea la aplicación por su cuenta y lo recoge de aquí.</summary>
    internal static Programa? Programa { get; private set; }

    internal static Action? AlPedirPasoOtraInstancia { get; set; }

    [STAThread]
    public static int Main(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        // Todo se escribe en español, tenga el idioma que tenga Windows
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-ES");
        VelopackApp.Build().Run(); // Atiende al instalador y sale, si es él quien llama

        if (args is ["--autoprueba", var carpeta, .. var versiones]) return Autoprueba.Ejecutar(carpeta, versiones.FirstOrDefault());

        var edicion = LeerEdicion();
        using var unica = new InstanciaUnica(edicion.EsDePruebas ? "FactuDeskPruebas" : "FactuDesk", () => AlPedirPasoOtraInstancia?.Invoke());
        if (!unica.EsLaPrimera) return 0; // Ya está abierto: se trae esa ventana al frente

        var registro = new RegistroErrores(new CarpetaDatos(CarpetaDeDatos(edicion)).Registros, edicion.Version);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => registro.Anotar("Fallo grave", e.ExceptionObject as Exception ?? new InvalidOperationException("Sin detalle"));
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            registro.Anotar("Tarea", e.Exception);
            e.SetObserved();
        };
        Programa = new Programa(CrearEntorno(edicion, CarpetaDeDatos(edicion)));
        return Configurar().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>También lo usa el diseñador de Visual Studio.</summary>
    public static AppBuilder Configurar() => AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont();

    internal static EdicionPrograma LeerEdicion()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version!;
        return new EdicionPrograma(LeerAeat() == EntornoAeat.Pruebas, $"{version.Major}.{version.Minor}.{version.Build}");
    }

    internal static EntornoAeat LeerAeat() => Dato("EntornoAeat") == nameof(EntornoAeat.Produccion) ? EntornoAeat.Produccion : EntornoAeat.Pruebas;

    /// <summary>Quién responde del programa. Viene puesto al compilar; sin él, la edición de pruebas usa unos datos inventados.</summary>
    internal static DatosProductor LeerProductor(EdicionPrograma edicion) => Dato("Productor.Nif").Length == 0
        ? new DatosProductor { NombreRazon = "Ana Ejemplo Ficticio", Nif = "89890001K", Direccion = "Calle Inventada, 1", Localidad = "14001 Córdoba", IdSistema = "01", Version = edicion.Version }
        : new DatosProductor
        {
            NombreRazon = Dato("Productor.NombreRazon"), Nif = Dato("Productor.Nif"), Direccion = Dato("Productor.Direccion"), Localidad = Dato("Productor.Localidad"), IdSistema = Dato("Productor.IdSistema"), Version = edicion.Version,
            FechaDeclaracion = DateOnly.TryParseExact(Dato("Productor.FechaDeclaracion"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var f) ? f : null, LugarDeclaracion = Dato("Productor.LugarDeclaracion"),
        };

    internal static Entorno CrearEntorno(EdicionPrograma edicion, string carpetaDatos) => new()
    {
        Edicion = edicion, Aeat = LeerAeat(), Productor = LeerProductor(edicion), CarpetaDatos = carpetaDatos, CarpetaPrograma = CarpetaDelPrograma(), Protector = CrearProtector(), Impresora = CrearImpresora(),
        Actualizador = OperatingSystem.IsWindows() ? new ActualizadorVelopack(Dato("ClavePublicacion")) : new SinActualizador(),
        CarpetaFacturas = edicion.EsDePruebas ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Facturas de prueba") : null,
    };

    /// <summary>Fuera de la carpeta del programa: desinstalar nunca borra la facturación.</summary>
    private static string CarpetaDeDatos(EdicionPrograma edicion) =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), edicion.EsDePruebas ? "FactuDeskPruebasDatos" : "FactuDeskDatos");

    /// <summary>Velopack pone cada versión en «current». Lo que debe durar entre versiones va en la carpeta que la contiene, y se borra al desinstalar.</summary>
    private static string CarpetaDelPrograma()
    {
        var aqui = Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        return Path.GetFileName(aqui) == "current" ? Path.GetDirectoryName(aqui)! : aqui;
    }

    private static IProtectorLocal CrearProtector() => OperatingSystem.IsWindows() ? new ProtectorWindows() : throw new PlatformNotSupportedException("FactuDesk funciona en Windows.");

    private static Aplicacion.Contratos.IImpresora CrearImpresora() => OperatingSystem.IsWindows() ? new ImpresoraWindows() : throw new PlatformNotSupportedException("FactuDesk funciona en Windows.");

    private static string Dato(string clave) => Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == clave)?.Value ?? "";
}

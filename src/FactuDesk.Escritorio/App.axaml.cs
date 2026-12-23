using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using FactuDesk.Escritorio.Modelos;
using FactuDesk.Escritorio.Sistema;
using FactuDesk.Escritorio.Vistas;

namespace FactuDesk.Escritorio;

public sealed class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime escritorio && Arranque.Programa is { } programa)
        {
            var ventana = new VentanaPrincipal();
            var modelo = new ModeloVentana(programa, new ArchivosDeVentana(ventana));
            ventana.DataContext = modelo;
            escritorio.MainWindow = ventana;
            escritorio.Exit += (_, _) => programa.Dispose();
            // Un fallo inesperado en una pantalla se anota y se dice, pero no tira el programa ni lo que se estuviera escribiendo.
            Dispatcher.UIThread.UnhandledException += (_, e) =>
            {
                programa.Registro.Anotar("Pantalla", e.Exception);
                modelo.Avisar("Algo no ha ido bien. Prueba otra vez; si se repite, guarda un informe de errores en Ayuda y versión.", problema: true);
                e.Handled = true;
            };
            Arranque.AlPedirPasoOtraInstancia = () => Dispatcher.UIThread.Post(ventana.TraerAlFrente);
            ventana.Opened += async (_, _) => await modelo.ArrancarAsync();
        }

        base.OnFrameworkInitializationCompleted();
    }
}

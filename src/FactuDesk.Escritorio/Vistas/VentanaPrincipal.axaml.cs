using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactuDesk.Escritorio.Modelos;

namespace FactuDesk.Escritorio.Vistas;

public sealed partial class VentanaPrincipal : Window
{
    private const double AnchoPanel = 520;
    private const double AnchoComodo = 1080;
    private const double AltoComodo = 560;
    private static readonly TimeSpan CadaCuanto = TimeSpan.FromSeconds(15);
    private readonly DispatcherTimer _inactividad;
    private DateTimeOffset _ultimaActividad = DateTimeOffset.UtcNow;
    private IInputElement? _antesDelDialogo;
    private bool _despedida;

    public VentanaPrincipal()
    {
        InitializeComponent();
        if (Screens.Primary is { } pantalla && !Cabe(pantalla.WorkingArea.Width / pantalla.Scaling, pantalla.WorkingArea.Height / pantalla.Scaling)) WindowState = WindowState.Maximized;
        // El contenido ocupa la ventana. Por debajo de un mínimo deja de encoger y aparece la barra: con la pantalla al 200 % no se pierde nada.
        Desplazable.SizeChanged += (_, e) => (Contenido.Width, Contenido.Height) = (Math.Max(AnchoComodo, e.NewSize.Width), Math.Max(AltoComodo, e.NewSize.Height));
        AddHandler(KeyDownEvent, AlPulsar, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, (_, _) => _ultimaActividad = DateTimeOffset.UtcNow, RoutingStrategies.Tunnel, handledEventsToo: true);
        _inactividad = new DispatcherTimer(CadaCuanto, DispatcherPriority.Background, (_, _) => Modelo?.RevisarInactividad(DateTimeOffset.UtcNow - _ultimaActividad));
        _inactividad.Start();
    }

    private ModeloVentana? Modelo => DataContext as ModeloVentana;

    /// <summary>En un portátil pequeño, centrar una ventana más alta que la pantalla dejaría fuera la barra de título: se abre maximizada.</summary>
    private bool Cabe(double ancho, double alto) => Width <= ancho && Height <= alto;

    public void TraerAlFrente()
    {
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    /// <summary>Al cerrar se despide: comunica lo último y hace la copia. Si algo no ha ido bien, lo dice antes de irse.</summary>
    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (_despedida || Modelo is not { } m) return;
        if (e.CloseReason == WindowCloseReason.OSShutdown)
        {
            _ = m.Principal?.Pagina?.PuedeSalirAsync(); // Windows se apaga y no espera: se guarda el borrador y la copia se hará la próxima vez
            return;
        }

        e.Cancel = true;
        if (!await m.DespedirseAsync()) return;
        _despedida = true;
        _inactividad.Stop();
        Close();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (Modelo is not { } m) return;
        m.PropertyChanged += (_, c) =>
        {
            if (c.PropertyName == nameof(ModeloVentana.Dialogo)) ColocarDialogo(m.Dialogo);
        };
    }

    private void ColocarDialogo(Dialogo? d)
    {
        if (d is null)
        {
            var volver = _antesDelDialogo;
            _antesDelDialogo = null;
            Dispatcher.UIThread.Post(() => volver?.Focus());
            return;
        }

        _antesDelDialogo ??= FocusManager?.GetFocusedElement();
        // Los formularios largos van a un lado, de arriba abajo; las preguntas, en el centro.
        Caja.HorizontalAlignment = d.EsPanel ? HorizontalAlignment.Right : HorizontalAlignment.Center;
        Caja.VerticalAlignment = d.EsPanel ? VerticalAlignment.Stretch : VerticalAlignment.Center;
        Caja.Margin = d.EsPanel ? default : new Thickness(24);
        Caja.CornerRadius = d.EsPanel ? new CornerRadius(12, 0, 0, 12) : new CornerRadius(12);
        Caja.Width = d.EsPanel ? AnchoPanel : d.Ancho;
        Dispatcher.UIThread.Post(() => EnfocarPrimero(Cuerpo), DispatcherPriority.Loaded);
    }

    private static void EnfocarPrimero(Visual donde) => donde.GetVisualDescendants().OfType<InputElement>()
        .FirstOrDefault(x => x is { Focusable: true, IsEffectivelyEnabled: true, IsEffectivelyVisible: true } and (TextBox or Button or ComboBox or RadioButton or CheckBox or ListBoxItem) && KeyboardNavigation.GetIsTabStop(x))?.Focus();

    private async void AlPulsar(object? origen, KeyEventArgs e)
    {
        _ultimaActividad = DateTimeOffset.UtcNow;
        if (Modelo is not { } m) return;
        var control = e.KeyModifiers == KeyModifiers.Control;
        if (e.Key == Key.Escape)
        {
            if (m.HayDialogo) m.CerrarDialogoCommand.Execute(null);
            else if (m.Pantalla is ModeloPrincipal { Pagina.SePuedeVolver: true } p) await p.VolverCommand.ExecuteAsync(null);
            else return;
            e.Handled = true;
            return;
        }

        if (m.HayDialogo || m.Pantalla is not ModeloPrincipal principal) return;
        var orden = (e.Key, control) switch
        {
            (Key.N, true) => principal.NuevaFacturaCommand,
            (Key.Enter, true) => principal.AdelanteCommand,
            (Key.P, true) => principal.ImprimirCommand,
            (Key.F1, false) => principal.AyudaCommand,
            _ => null,
        };
        if (orden is not null)
        {
            e.Handled = true;
            if (orden.CanExecute(null)) await orden.ExecuteAsync(null);
        }
        else if (e.Key == Key.B && control)
        {
            e.Handled = true;
            if (Buscador() is null) await principal.BuscarCommand.ExecuteAsync(null);
            Dispatcher.UIThread.Post(() => Buscador()?.Focus(), DispatcherPriority.Loaded);
        }
    }

    private TextBox? Buscador() => Contenido.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(t => t.Classes.Contains("buscar") && t.IsEffectivelyVisible);
}

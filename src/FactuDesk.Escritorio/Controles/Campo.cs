using System.Windows.Input;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace FactuDesk.Escritorio.Controles;

/// <summary>Un campo con su rótulo, su ayuda y su error. El rótulo es también el nombre que oye quien usa un lector de pantalla.</summary>
public sealed class Campo : ContentControl
{
    public static readonly StyledProperty<string?> TituloProperty = AvaloniaProperty.Register<Campo, string?>(nameof(Titulo));
    public static readonly StyledProperty<string?> AyudaProperty = AvaloniaProperty.Register<Campo, string?>(nameof(Ayuda));
    public static readonly StyledProperty<string?> ErrorProperty = AvaloniaProperty.Register<Campo, string?>(nameof(Error));

    private string? _puesto;

    public string? Titulo { get => GetValue(TituloProperty); set => SetValue(TituloProperty, value); }

    public string? Ayuda { get => GetValue(AyudaProperty); set => SetValue(AyudaProperty, value); }

    public string? Error { get => GetValue(ErrorProperty); set => SetValue(ErrorProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == TituloProperty || change.Property == ContentProperty || change.Property == ErrorProperty || change.Property == AyudaProperty) Rotular();
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        Rotular(); // Ahora ya está dentro todo lo que va a haber
    }

    private void Rotular()
    {
        // Si el contenido son varias cosas, el rótulo es de la que se rellena
        if ((Content is Panel p ? p.Children.FirstOrDefault(h => h.Focusable && h is not Button) ?? p.Children.FirstOrDefault(h => h.Focusable) : Content as Control) is not { } c) return;
        if (c is Button)
        {
            // Un botón ya dice lo que hace: el rótulo explica para qué
            AutomationProperties.SetHelpText(c, Titulo);
            return;
        }

        if (AutomationProperties.GetName(c) is not { Length: > 0 } actual || actual == _puesto) AutomationProperties.SetName(c, _puesto = Titulo);
        AutomationProperties.SetHelpText(c, Error ?? Ayuda);
    }
}

/// <summary>Título, botones y problema de cada pantalla, siempre en el mismo sitio.</summary>
public sealed class Marco : ContentControl
{
    public static readonly StyledProperty<string?> TituloProperty = AvaloniaProperty.Register<Marco, string?>(nameof(Titulo));
    public static readonly StyledProperty<string?> ErrorProperty = AvaloniaProperty.Register<Marco, string?>(nameof(Error));
    public static readonly StyledProperty<object?> AccionesProperty = AvaloniaProperty.Register<Marco, object?>(nameof(Acciones));
    public static readonly StyledProperty<ICommand?> VolverProperty = AvaloniaProperty.Register<Marco, ICommand?>(nameof(Volver));
    public static readonly StyledProperty<bool> SePuedeVolverProperty = AvaloniaProperty.Register<Marco, bool>(nameof(SePuedeVolver));

    public string? Titulo { get => GetValue(TituloProperty); set => SetValue(TituloProperty, value); }

    public string? Error { get => GetValue(ErrorProperty); set => SetValue(ErrorProperty, value); }

    public object? Acciones { get => GetValue(AccionesProperty); set => SetValue(AccionesProperty, value); }

    public ICommand? Volver { get => GetValue(VolverProperty); set => SetValue(VolverProperty, value); }

    public bool SePuedeVolver { get => GetValue(SePuedeVolverProperty); set => SetValue(SePuedeVolverProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AccionesProperty) // Los botones se enlazan a los mismos datos que la pantalla
        {
            if (change.OldValue is ILogical viejo) LogicalChildren.Remove(viejo);
            if (change.NewValue is ILogical nuevo) LogicalChildren.Add(nuevo);
        }
    }
}

/// <summary>Una fila de una lista se abre pulsándola una vez, o con Intro. Los botones de dentro siguen siendo suyos.</summary>
public static class Fila
{
    public static readonly AttachedProperty<ICommand?> AbrirProperty = AvaloniaProperty.RegisterAttached<ListBox, ICommand?>("Abrir", typeof(Fila));

    static Fila() => AbrirProperty.Changed.AddClassHandler<ListBox>((lista, e) =>
    {
        if (e.OldValue is not null) return;
        // Vale cualquier parte de la fila, también las etiquetas, que por dentro tienen sus propios datos
        lista.AddHandler(InputElement.TappedEvent, (_, t) => { if (t.Source is Visual v && !EsBoton(v, lista)) Ejecutar(lista, v.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext); });
        lista.AddHandler(InputElement.KeyDownEvent, (_, k) =>
        {
            if (k.Key != Key.Enter || k.Source is Button) return;
            Ejecutar(lista, lista.SelectedItem);
            k.Handled = true;
        }, RoutingStrategies.Tunnel);

        // Entre pulsar y soltar no se renueva la lista: la fila sería otra y no se abriría. Si no se llega a soltar aquí, se libera sola
        IDisposable? pulsada = null;
        lista.AddHandler(InputElement.PointerPressedEvent, (_, _) =>
        {
            pulsada?.Dispose();
            if ((pulsada = (lista.DataContext as Modelos.Pagina)?.Retener()) is { } esta) DispatcherTimer.RunOnce(esta.Dispose, TimeSpan.FromSeconds(1));
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
        lista.AddHandler(InputElement.PointerReleasedEvent, (_, _) => Dispatcher.UIThread.Post(() => pulsada?.Dispose()), RoutingStrategies.Tunnel, handledEventsToo: true);
    });

    public static ICommand? GetAbrir(ListBox lista) => lista.GetValue(AbrirProperty);

    public static void SetAbrir(ListBox lista, ICommand? orden) => lista.SetValue(AbrirProperty, orden);

    private static void Ejecutar(ListBox lista, object? fila)
    {
        if (fila is not null && lista.Items.Contains(fila) && GetAbrir(lista) is { } orden && orden.CanExecute(fila)) orden.Execute(fila);
    }

    private static bool EsBoton(Visual v, Visual limite) => v.GetSelfAndVisualAncestors().TakeWhile(x => x != limite).Any(x => x is Button or ToggleButton or TextBox or ComboBox);
}

/// <summary>El menú «⋮» de una fila: solo enseña lo que se puede hacer con ella.</summary>
public static class MenuDeFila
{
    public static void Abrir(Control ancla, params IReadOnlyList<(string Texto, ICommand Orden, bool SePuede)> opciones)
    {
        var menu = new MenuFlyout { Placement = PlacementMode.BottomEdgeAlignedRight };
        foreach (var (texto, orden, sePuede) in opciones)
            if (sePuede) menu.Items.Add(texto == "-" ? new Separator() : new MenuItem { Header = texto, Command = orden, CommandParameter = ancla.DataContext });
        menu.ShowAt(ancla);
        if (!menu.IsOpen || ancla.FindLogicalAncestorOfType<UserControl>()?.DataContext is not Modelos.Pagina pagina) return;
        var retencion = pagina.Retener();
        menu.Closed += (_, _) => retencion.Dispose();
    }
}

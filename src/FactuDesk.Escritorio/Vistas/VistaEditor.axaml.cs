using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactuDesk.Dominio.Articulos;
using FactuDesk.Escritorio.Controles;
using FactuDesk.Escritorio.Modelos;

namespace FactuDesk.Escritorio.Vistas;

public sealed partial class VistaEditor : UserControl
{
    public VistaEditor() => InitializeComponent();

    private ModeloEditor? Modelo => DataContext as ModeloEditor;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (Modelo is not { } m) return;
        m.PropertyChanged += (_, c) =>
        {
            if (c.PropertyName == nameof(ModeloEditor.EligiendoCliente)) EnfocarLoSiguiente();
        };
        EnfocarLoSiguiente();
    }

    /// <summary>Primero el cliente; elegido este, el concepto. Así se hace una factura sin tocar el ratón.</summary>
    private void EnfocarLoSiguiente() => Dispatcher.UIThread.Post(() =>
    {
        if (Modelo is not { } m) return;
        if (m.EligiendoCliente) BuscarCliente.Focus();
        else if (m.Lineas.FirstOrDefault(l => l.EstaVacia) is { } vacia) Enfocar(vacia);
    }, DispatcherPriority.Loaded);

    private void AlPulsarEnBuscar(object? origen, KeyEventArgs e)
    {
        if (Modelo is not { } m || m.Recientes.Count == 0) return;
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            if (m.RecienteElegido is not null) m.ElegirClienteCommand.Execute(null);
        }
        else if (e.Key is Key.Down or Key.Up)
        {
            // Las flechas recorren la lista sin salir del campo
            e.Handled = true;
            var i = m.RecienteElegido is { } r ? m.Recientes.ToList().IndexOf(r) : -1;
            m.RecienteElegido = m.Recientes[Math.Clamp(i + (e.Key == Key.Down ? 1 : -1), 0, m.Recientes.Count - 1)];
        }
    }

    /// <summary>Al cerrarse la lista, no antes: recorrerla con las flechas no elige nada.</summary>
    private void AlElegirArticulo(object? origen, EventArgs e)
    {
        if (origen is not AutoCompleteBox { SelectedItem: Articulo a, DataContext: LineaEditor linea } caja) return;
        Dispatcher.UIThread.Post(() =>
        {
            caja.SelectedItem = null;
            linea.Poner(a);
            Cantidad(linea)?.Focus();
        });
    }

    /// <summary>Intro en una cifra pasa a la línea siguiente, y si no hay, la crea.</summary>
    private void AlPulsarIntro(object? origen, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || e.KeyModifiers != KeyModifiers.None || origen is not Control { DataContext: LineaEditor linea }) return;
        e.Handled = true;
        Modelo?.ConfirmarEscrito();
        if (Modelo?.SiguienteLinea(linea) is { } siguiente) Enfocar(siguiente);
    }

    private void AlAnadir(object? origen, RoutedEventArgs e)
    {
        if (Modelo is not { } m) return;
        m.AnadirLineaCommand.Execute(null);
        Enfocar(m.Lineas[^1]);
    }

    private void AlPulsarMenu(object? origen, RoutedEventArgs e)
    {
        if (origen is not Control { DataContext: LineaEditor l } ancla) return;
        MenuDeFila.Abrir(ancla,
            ("Elegir de mis productos…", l.ElegirArticuloCommand, l.EsConcepto), ("Escribir el precio con IVA…", l.PrecioConIvaCommand, l.EsConcepto && l.Tratamiento?.Tipo > 0), ("Descripción en varias líneas", l.AlargarCommand, l is { EsConcepto: true, Larga: false }),
            (l.LlevaRetencion ? "Quitarle la retención" : "Ponerle retención", l.CambiarRetencionCommand, l is { EsConcepto: true, HayRetencion: true }), ("Guardar en mis productos…", l.GuardarComoArticuloCommand, l is { EsConcepto: true, ArticuloId: null } && l.Descripcion.Trim().Length > 0),
            ("Repetir la línea", l.RepetirCommand, true), ("Subir", l.SubirCommand, true), ("Bajar", l.BajarCommand, true), ("Borrar la línea", l.BorrarCommand, true));
    }

    private void Enfocar(LineaEditor linea) => Dispatcher.UIThread.Post(() =>
        Visual(linea)?.GetVisualDescendants().OfType<Control>().FirstOrDefault(c => c is { Name: "Concepto" or "Largo", IsVisible: true })?.Focus(), DispatcherPriority.Loaded);

    private CampoImporte? Cantidad(LineaEditor linea) => Visual(linea)?.GetVisualDescendants().OfType<CampoImporte>().FirstOrDefault();

    private Control? Visual(LineaEditor linea) => ListaLineas.ContainerFromItem(linea);
}

using Avalonia.Controls;
using Avalonia.Interactivity;
using FactuDesk.Escritorio.Controles;
using FactuDesk.Escritorio.Modelos;

namespace FactuDesk.Escritorio.Vistas;

public sealed partial class VistaFichaCliente : UserControl
{
    public VistaFichaCliente() => InitializeComponent();

    private void AlPulsarMenu(object? origen, RoutedEventArgs e)
    {
        if (origen is Control ancla && DataContext is ModeloFichaCliente m) MenuDeFila.Abrir(ancla, ("Quitar este cliente…", m.QuitarCommand, true), ("Ha pedido que borre sus datos…", m.BloquearCommand, true), ("Guardar todo lo que hay de él…", m.ExportarCommand, true));
    }
}

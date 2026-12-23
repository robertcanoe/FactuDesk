using Avalonia.Controls;
using Avalonia.Interactivity;
using FactuDesk.Escritorio.Controles;
using FactuDesk.Escritorio.Modelos;

namespace FactuDesk.Escritorio.Vistas;

public sealed partial class VistaArticulos : UserControl
{
    public VistaArticulos() => InitializeComponent();

    private void AlPulsarMenu(object? origen, RoutedEventArgs e)
    {
        if (origen is Control { DataContext: FilaArticulo f } ancla && DataContext is ModeloArticulos m) MenuDeFila.Abrir(ancla, ("Editar", m.AbrirCommand, !f.A.Archivado), ("Quitar", m.QuitarCommand, !f.A.Archivado), ("Recuperar", m.RecuperarCommand, f.A.Archivado));
    }
}

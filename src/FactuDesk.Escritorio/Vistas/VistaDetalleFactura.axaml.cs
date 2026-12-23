using Avalonia.Controls;
using Avalonia.Interactivity;
using FactuDesk.Escritorio.Controles;
using FactuDesk.Escritorio.Modelos;

namespace FactuDesk.Escritorio.Vistas;

public sealed partial class VistaDetalleFactura : UserControl
{
    public VistaDetalleFactura() => InitializeComponent();

    private void AlPulsarMenu(object? origen, RoutedEventArgs e)
    {
        if (origen is not Control ancla || DataContext is not ModeloDetalleFactura m) return;
        MenuDeFila.Abrir(ancla, ("Abrir el PDF", m.AbrirPdfCommand, !m.SinPdf), ("Guardar el PDF…", m.GuardarPdfCommand, !m.SinPdf), ("Hacer otra igual", m.OtraIgualCommand, true), ("Corregir…", m.CorregirCommand, m.EsEmitida), ("Imprimir un duplicado…", m.DuplicadoCommand, m.EsPropia));
    }

    private void AlDejarNota(object? origen, RoutedEventArgs e) => (DataContext as ModeloDetalleFactura)?.GuardarNotaCommand.Execute(null);
}

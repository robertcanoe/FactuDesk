using Avalonia.Controls;
using Avalonia.Interactivity;
using FactuDesk.Escritorio.Controles;
using FactuDesk.Escritorio.Modelos;

namespace FactuDesk.Escritorio.Vistas;

public sealed partial class VistaFacturas : UserControl
{
    public VistaFacturas() => InitializeComponent();

    private void AlPulsarMenu(object? origen, RoutedEventArgs e)
    {
        if (origen is not Control { DataContext: FilaFactura f } ancla || DataContext is not ModeloFacturas m) return;
        MenuDeFila.Abrir(ancla,
            (f.EsBorrador ? "Continuar" : "Ver", m.AbrirCommand, f.EsBorrador || f.TienePdf), ("Registrar cobro…", m.CobrarCommand, f.SePuedeCobrar), ("Enviar por correo…", m.EnviarCommand, f.TienePdf), ("Imprimir…", m.ImprimirFacturaCommand, f.TienePdf),
            ("Abrir el PDF", m.PdfCommand, f.TienePdf), ("Guardar el PDF…", m.GuardarPdfCommand, f.TienePdf), ("Hacer otra igual", m.OtraIgualCommand, f.TienePdf), ("Corregir…", m.CorregirCommand, f.EsEmitida), ("Imprimir un duplicado…", m.DuplicadoCommand, f.EsPropia),
            ("Descartar", m.DescartarCommand, f.EsBorrador), ("Recuperar", m.AbrirCommand, !f.EsBorrador && !f.TienePdf));
    }
}

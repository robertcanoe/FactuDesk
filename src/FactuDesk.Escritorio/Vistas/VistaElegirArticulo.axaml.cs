using Avalonia.Controls;
using Avalonia.Input;
using FactuDesk.Escritorio.Modelos;

namespace FactuDesk.Escritorio.Vistas;

public sealed partial class VistaElegirArticulo : UserControl
{
    public VistaElegirArticulo() => InitializeComponent();

    private void AlPulsarEnBuscar(object? origen, KeyEventArgs e)
    {
        if (DataContext is not DialogoElegirArticulo { Filas.Count: > 0 } m) return;
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            m.ElegirCommand.Execute(null);
        }
        else if (e.Key is Key.Down or Key.Up)
        {
            e.Handled = true;
            var i = m.Elegida is { } f ? m.Filas.ToList().IndexOf(f) : -1;
            m.Elegida = m.Filas[Math.Clamp(i + (e.Key == Key.Down ? 1 : -1), 0, m.Filas.Count - 1)];
        }
    }
}

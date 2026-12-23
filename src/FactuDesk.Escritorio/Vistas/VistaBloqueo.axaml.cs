using Avalonia.Controls;
using Avalonia.Threading;

namespace FactuDesk.Escritorio.Vistas;

public sealed partial class VistaBloqueo : UserControl
{
    public VistaBloqueo()
    {
        InitializeComponent();
        Loaded += (_, _) => Dispatcher.UIThread.Post(() => Pin.Focus());
    }
}

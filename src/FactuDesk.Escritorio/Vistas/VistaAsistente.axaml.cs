using Avalonia.Controls;
using FactuDesk.Escritorio.Modelos;

namespace FactuDesk.Escritorio.Vistas;

public sealed partial class VistaAsistente : UserControl
{
    public VistaAsistente() => InitializeComponent();

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is ModeloAsistente m) m.PropertyChanged += (_, c) =>
        {
            // Cada paso, y cada problema, se ven desde arriba
            if (c.PropertyName is nameof(ModeloAsistente.Paso) or nameof(Modelo.Error)) Desplazable.ScrollToHome();
        };
    }
}

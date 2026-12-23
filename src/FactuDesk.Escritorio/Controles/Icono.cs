using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace FactuDesk.Escritorio.Controles;

/// <summary>Icono de trazo. Toma el color del texto que lo rodea. Para un lector de pantalla no existe: siempre lo acompaña un texto.</summary>
public sealed class Icono : Control
{
    private const double Cuadricula = 24;

    public static readonly StyledProperty<Geometry?> DibujoProperty = AvaloniaProperty.Register<Icono, Geometry?>(nameof(Dibujo));
    public static readonly StyledProperty<IBrush?> ForegroundProperty = TextElement.ForegroundProperty.AddOwner<Icono>();

    static Icono() => AffectsRender<Icono>(DibujoProperty, ForegroundProperty);

    public Geometry? Dibujo { get => GetValue(DibujoProperty); set => SetValue(DibujoProperty, value); }

    public IBrush? Foreground { get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    public override void Render(DrawingContext context)
    {
        if (Dibujo is not { } dibujo || Bounds.Width <= 0) return;
        var escala = Math.Min(Bounds.Width, Bounds.Height) / Cuadricula;
        using (context.PushTransform(Matrix.CreateScale(escala, escala)))
            context.DrawGeometry(null, new Pen(Foreground ?? Brushes.Black, 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), dibujo);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new NoneAutomationPeer(this);
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using FactuDesk.Escritorio.Modelos;

namespace FactuDesk.Escritorio.Controles;

/// <summary>Una fila de un informe, cuyo número de columnas cambia de uno a otro. La primera columna es la más ancha.</summary>
public sealed class FilaDeTabla : Border
{
    private const double AnchoColumna = 128;
    public static readonly StyledProperty<IReadOnlyList<Celda>?> CeldasProperty = AvaloniaProperty.Register<FilaDeTabla, IReadOnlyList<Celda>?>(nameof(Celdas));
    public static readonly StyledProperty<bool> EsCabeceraProperty = AvaloniaProperty.Register<FilaDeTabla, bool>(nameof(EsCabecera));
    public static readonly StyledProperty<bool> EsTotalProperty = AvaloniaProperty.Register<FilaDeTabla, bool>(nameof(EsTotal));

    public IReadOnlyList<Celda>? Celdas { get => GetValue(CeldasProperty); set => SetValue(CeldasProperty, value); }

    public bool EsCabecera { get => GetValue(EsCabeceraProperty); set => SetValue(EsCabeceraProperty, value); }

    public bool EsTotal { get => GetValue(EsTotalProperty); set => SetValue(EsTotalProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == CeldasProperty || change.Property == EsCabeceraProperty || change.Property == EsTotalProperty) Dibujar();
    }

    private void Dibujar()
    {
        Padding = new Thickness(18, EsCabecera ? 4 : 8);
        BorderBrush = Etiqueta.Recurso<IBrush>("Linea");
        BorderThickness = EsTotal ? new Thickness(0, 1, 0, 0) : new Thickness(0, 0, 0, 1);
        var celdas = Celdas ?? [];
        var rejilla = new Grid { ColumnSpacing = 14 };
        for (var i = 0; i < celdas.Count; i++)
        {
            var c = celdas[i];
            // Los textos se reparten el ancho; las cifras, todas igual, para que cuadren con las de arriba
            rejilla.ColumnDefinitions.Add(new ColumnDefinition(c.ALaDerecha ? new GridLength(AnchoColumna) : new GridLength(i == 0 ? 1.4 : 1, GridUnitType.Star)));
            var texto = new TextBlock { Text = c.Texto, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = c.ALaDerecha ? HorizontalAlignment.Right : HorizontalAlignment.Stretch };
            if (c.ALaDerecha) texto.Classes.Add("importe");
            if (EsCabecera) texto.Classes.AddRange(["suave", "pequeno"]);
            if (c.Fuerte) texto.Classes.Add("fuerte");
            Grid.SetColumn(texto, i);
            rejilla.Children.Add(texto);
        }

        Child = rejilla;
    }
}

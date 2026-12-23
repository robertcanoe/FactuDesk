using System.Globalization;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio.Dinero;

namespace FactuDesk.Escritorio.Controles;

/// <summary>
/// Número con decimales. Acepta coma o punto y cuentas sencillas («3*14,95»). El valor cambia mientras se escribe, para que los totales se
/// vean al momento; al salir se ordena el texto.
/// </summary>
public sealed partial class CampoImporte : TextBox
{
    public static readonly StyledProperty<decimal?> ValorProperty = AvaloniaProperty.Register<CampoImporte, decimal?>(nameof(Valor), defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<int> DecimalesProperty = AvaloniaProperty.Register<CampoImporte, int>(nameof(Decimales), 2);

    /// <summary>Verdadero para importes («48,00»); falso para cantidades y porcentajes («12,5»).</summary>
    public static readonly StyledProperty<bool> EsDineroProperty = AvaloniaProperty.Register<CampoImporte, bool>(nameof(EsDinero), true);

    private bool _escribiendo;

    public CampoImporte() => Classes.Add("numero");

    public decimal? Valor { get => GetValue(ValorProperty); set => SetValue(ValorProperty, value); }

    public int Decimales { get => GetValue(DecimalesProperty); set => SetValue(DecimalesProperty, value); }

    public bool EsDinero { get => GetValue(EsDineroProperty); set => SetValue(EsDineroProperty, value); }

    protected override Type StyleKeyOverride => typeof(TextBox);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValorProperty && !_escribiendo) Text = Escribir(Valor);
        else if (change.Property == TextProperty && IsFocused) Interpretar();
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        SelectAll();
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        Interpretar();
        if (!Classes.Contains("mal")) Text = Escribir(Valor);
        base.OnLostFocus(e);
    }

    /// <summary>Escribe en el campo como lo haría una persona. Para las pruebas.</summary>
    internal void Teclear(string texto)
    {
        Text = texto;
        Interpretar();
    }

    private void Interpretar()
    {
        var vacio = string.IsNullOrWhiteSpace(Text);
        var bien = Formato.TryImporte(Text, out var valor) || vacio;
        Classes.Set("mal", !bien);
        AutomationProperties.SetHelpText(this, bien ? null : "No se entiende este número");
        ToolTip.SetTip(this, bien ? null : "No se entiende este número");
        if (!bien && IsFocused && AMedias().IsMatch(Text!)) return; // «3*»: aún se está escribiendo
        _escribiendo = true;
        SetCurrentValue(ValorProperty, vacio || !bien ? null : Redondeo.A(valor, Decimales)); // Lo que no se entiende no vale, ni tampoco lo que hubiera antes
        _escribiendo = false;
    }

    [GeneratedRegex(@"[-−+*xX×/÷:(,.]\s*$")]
    private static partial Regex AMedias();

    private string Escribir(decimal? valor) => valor is not { } v ? "" : EsDinero ? Formato.Precio(v) : Formato.Cantidad(v);
}

/// <summary>Un año. Sin separador de miles: «2024», no «2.024».</summary>
public sealed class AnioEscrito : TextBox
{
    public static readonly StyledProperty<decimal?> ValorProperty = AvaloniaProperty.Register<AnioEscrito, decimal?>(nameof(Valor), defaultBindingMode: BindingMode.TwoWay);

    private bool _escribiendo;

    public AnioEscrito() => MaxLength = 4;

    public decimal? Valor { get => GetValue(ValorProperty); set => SetValue(ValorProperty, value); }

    protected override Type StyleKeyOverride => typeof(TextBox);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (_escribiendo) return;
        _escribiendo = true;
        if (change.Property == ValorProperty) Text = Valor?.ToString("0", CultureInfo.InvariantCulture) ?? "";
        else if (change.Property == TextProperty) SetCurrentValue(ValorProperty, Text is { Length: 4 } t && int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null);
        _escribiendo = false;
    }
}

/// <summary>
/// Una fecha, escrita como cada uno quiera o elegida en el calendario. El de fábrica solo entiende «15/01/2027» y, si no entiende lo escrito, vuelve
/// a la fecha anterior sin decir nada: aquí se queda en blanco y señalada.
/// </summary>
public sealed class CampoFecha : CalendarDatePicker
{
    private TextBox? _texto;

    protected override Type StyleKeyOverride => typeof(CalendarDatePicker);

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        // Antes que los del calendario, para que ya se encuentre la fecha escrita como la entiende él
        _texto = e.NameScope.Find<TextBox>("PART_TextBox");
        _texto?.AddHandler(LostFocusEvent, (_, _) => Entender(), RoutingStrategies.Direct | RoutingStrategies.Bubble);
        _texto?.AddHandler(KeyDownEvent, (_, k) => { if (k.Key == Key.Enter) Entender(); }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble);
        base.OnApplyTemplate(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SelectedDateProperty && SelectedDate is not null) Senalar(null);
    }

    private void Entender()
    {
        if (_texto?.Text is not { } escrito || string.IsNullOrWhiteSpace(escrito))
        {
            Senalar(null);
            return;
        }

        if (Formato.TryFecha(escrito, DateOnly.FromDateTime(SelectedDate ?? DateTime.Today), out var fecha))
        {
            _texto.Text = Formato.Fecha(fecha);
            Senalar(null);
            return;
        }

        SetCurrentValue(SelectedDateProperty, null);
        Senalar($"No se entiende la fecha «{escrito.Trim()}». Escríbela así: 15/1/2027");
    }

    private void Senalar(string? problema)
    {
        Classes.Set("mal", problema is not null);
        AutomationProperties.SetHelpText(this, problema);
        ToolTip.SetTip(this, problema);
    }
}

/// <summary>Convierte entre las fechas del programa y las del calendario.</summary>
public sealed class ConversorFecha : Avalonia.Data.Converters.IValueConverter
{
    public static readonly ConversorFecha Unico = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is DateOnly f ? f.ToDateTime(TimeOnly.MinValue) : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is DateTime f ? DateOnly.FromDateTime(f) : null;
}

using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using FactuDesk.Escritorio.Modelos;

namespace FactuDesk.Escritorio.Pruebas;

/// <summary>Se puede usar sin ratón, con un lector de pantalla y en una pantalla pequeña.</summary>
public class AccesibilidadPruebas
{
    private static void TodoTieneNombre(Escenario e, string donde)
    {
        var sinNombre = e.Visibles<Control>(c => c is Button or TextBox or ComboBox or CheckBox or RadioButton or ListBox or ListBoxItem or CalendarDatePicker or AutoCompleteBox && c.Focusable && c.TemplatedParent is null or AutoCompleteBox)
            .Where(c => string.IsNullOrWhiteSpace(ControlAutomationPeer.CreatePeerForElement(c).GetName()) || ControlAutomationPeer.CreatePeerForElement(c).GetName()!.StartsWith("FactuDesk.", StringComparison.Ordinal))
            .Select(c => $"{c.GetType().Name} {c.Name} «{ControlAutomationPeer.CreatePeerForElement(c).GetName()}» en {string.Join(" < ", c.GetVisualAncestors().OfType<Control>().Where(a => a.Name is not null || a is UserControl).Take(3).Select(a => a.Name ?? a.GetType().Name))}").Distinct().ToList();
        Assert.True(sinNombre.Count == 0, $"{donde}: el lector de pantalla no sabría qué es:\n{string.Join("\n", sinNombre)}");
    }

    [AvaloniaFact]
    public async Task Todo_lo_que_se_puede_pulsar_tiene_nombre()
    {
        await using var e = await Muestrario.ConMedioAnoAsync();
        await e.AbrirAsync();
        foreach (var seccion in new[] { "Inicio", "Facturas", "Clientes", "Presupuestos", "Productos y servicios", "Informes", "Configuración" })
        {
            await e.IrAAsync(seccion);
            TodoTieneNombre(e, seccion);
        }

        foreach (var pagina in new[] { "Mis datos", "Impuestos", "Numeración", "Formas de pago", "Hacienda", "Correo", "Copias de seguridad", "Seguridad", "Historial", "Ayuda y versión" })
        {
            await e.IrAAsync("Configuración");
            await e.PulsarAsync(pagina);
            TodoTieneNombre(e, pagina);
        }

        await e.PulsarAsync("Facturas");
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura { Numero: "F-2027-0008" }).Single());
        TodoTieneNombre(e, "Detalle de factura");
        foreach (var dialogo in new[] { "Registrar cobro", "Enviar", "Imprimir" })
        {
            await e.PulsarAsync(dialogo);
            TodoTieneNombre(e, dialogo);
            await e.TeclaAsync(Key.Escape);
        }

        await e.TeclaAsync(Key.N, RawInputModifiers.Control);
        TodoTieneNombre(e, "Elegir cliente");
        await e.PulsarAsync("Cliente nuevo");
        TodoTieneNombre(e, "Cliente nuevo");
        await e.TeclaAsync(Key.Escape);
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaClienteReciente).First());
        await e.PulsarAsync("Más opciones");
        TodoTieneNombre(e, "Editor");
        await e.PulsarAsync("Elegir de mis productos y servicios");
        TodoTieneNombre(e, "Elegir producto");
    }

    [AvaloniaFact]
    public async Task El_teclado_recorre_la_pantalla_y_no_se_sale_del_dialogo()
    {
        await using var e = await new Escenario().Estrenado().AbrirAsync();
        var visitados = new HashSet<object>();
        for (var i = 0; i < 40; i++)
        {
            await e.TeclaAsync(Key.Tab);
            if (e.Ventana.FocusManager?.GetFocusedElement() is { } f) visitados.Add(f);
        }

        Assert.Contains(visitados, v => v is Button b && Equals(b.Content, "Crear la primera"));
        Assert.Contains(visitados, v => v is ListBoxItem);
        await e.TeclaAsync(Key.N, RawInputModifiers.Control);
        await e.PulsarAsync("Cliente nuevo");
        var caja = e.Ventana.GetVisualDescendants().OfType<Border>().First(b => b.Name == "Caja");
        Assert.True(((Visual)e.Ventana.FocusManager!.GetFocusedElement()!).GetVisualAncestors().Contains(caja), "Al abrirse, el foco entra en el diálogo");
        for (var i = 0; i < 40; i++)
        {
            await e.TeclaAsync(Key.Tab);
            Assert.True(((Visual)e.Ventana.FocusManager!.GetFocusedElement()!).GetVisualAncestors().Contains(caja), "Con Tab no se sale del diálogo");
        }

        await e.TeclaAsync(Key.Escape);
        await e.CalmaAsync();
        Assert.IsType<Button>(e.Ventana.FocusManager!.GetFocusedElement()); // Vuelve a donde estaba
    }

    [AvaloniaTheory]
    [InlineData(1180, 680)]
    [InlineData(960, 540)] // 1920 × 1080 con Windows al 200 %
    public async Task En_una_ventana_pequena_se_llega_a_todo(int ancho, int alto)
    {
        await using var e = await Muestrario.ConMedioAnoAsync();
        (e.Ventana.Width, e.Ventana.Height) = (ancho, alto);
        await e.AbrirAsync();
        await e.TeclaAsync(Key.N, RawInputModifiers.Control);
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaClienteReciente).First());
        await e.EscribirAsync("Concepto", "Trabajo");
        await e.EscribirAsync("Precio sin IVA", "100");
        await e.PulsarAsync("Más opciones");
        e.Captura($"80-pequena-{ancho}");
        await e.PulsarAsync("Vista previa y emitir");
        await e.PulsarAsync("Emitir factura");
        await Escenario.HastaAsync(() => e.SeLee("Emitida y guardada"));
        e.Captura($"81-emitida-{ancho}");
        await e.PulsarAsync("Cerrar");
        await e.IrAAsync("Configuración");
        await e.PulsarAsync("Ayuda y versión");
    }

    [AvaloniaFact]
    public void Los_colores_se_distinguen()
    {
        static Color C(string clave) => ((ISolidColorBrush)Application.Current!.FindResource(clave)!).Color;
        static double Luz(Color c)
        {
            static double L(byte b) => b / 255d is var v && v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            return (0.2126 * L(c.R)) + (0.7152 * L(c.G)) + (0.0722 * L(c.B));
        }

        static double Contraste(Color a, Color b) => (Math.Max(Luz(a), Luz(b)) + 0.05) / (Math.Min(Luz(a), Luz(b)) + 0.05);
        foreach (var (texto, fondo) in new[] { ("Tinta", "Papel"), ("Tinta", "Fondo"), ("Suave", "Papel"), ("Suave", "Fondo"), ("Acento", "Papel"), ("AcentoFuerte", "AcentoClaro"), ("Bien", "BienFondo"), ("Dato", "DatoFondo"), ("Ojo", "OjoFondo"), ("Mal", "MalFondo"), ("Neutro", "NeutroFondo"), ("Tinta", "OjoFondo"), ("Tinta", "MalFondo") })
            Assert.True(Contraste(C(texto), C(fondo)) >= 4.5, $"{texto} sobre {fondo}: {Contraste(C(texto), C(fondo)):0.0}");
        Assert.True(Contraste(C("BordeCampo"), C("Papel")) >= 3);
        Assert.True(Contraste(Colors.White, C("Acento")) >= 4.5);
        Assert.True(Contraste(Colors.White, C("Ojo")) >= 4.5);
    }

    [AvaloniaFact]
    public async Task Los_textos_de_ayuda_dentro_de_los_campos_se_leen()
    {
        await using var e = await new Escenario().Estrenado().AbrirAsync();
        await e.IrAAsync("Facturas");
        var ayuda = e.Visibles<TextBlock>(t => t.Text?.StartsWith("Buscar número", StringComparison.Ordinal) == true).Single();
        Assert.Equal(1, ayuda.GetVisualAncestors().OfType<Visual>().Append(ayuda).Aggregate(1d, (o, v) => o * v.Opacity));
        Assert.Equal(Color.Parse("#66717F"), ((ISolidColorBrush)ayuda.Foreground!).Color);
    }
}

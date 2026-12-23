using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using ClosedXML.Excel;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Escritorio.Modelos;
using FactuDesk.Infraestructura.Copias;
using FactuDesk.Infraestructura.Seguridad;

namespace FactuDesk.Escritorio.Pruebas;

/// <summary>Lo que se toca de vez en cuando: ajustes, copias e informes. Pulsando, como quien lo usa.</summary>
public class AjustesPruebas
{
    private static async Task ConfigurarAsync(Escenario e, string apartado)
    {
        await e.IrAAsync("Configuración");
        await e.PulsarAsync(apartado);
        await Escenario.HastaAsync(() => e.Pagina.Titulo == apartado);
    }

    [AvaloniaFact]
    public async Task Copias_en_un_USB_comprobarlas_y_cambiar_de_hoja()
    {
        await using var e = new Escenario().Estrenado();
        await e.AbrirAsync();
        await ConfigurarAsync(e, "Copias de seguridad");
        Assert.True(e.SeLee("Añade un USB o un disco"));

        // Un sitio nuevo se estrena en el momento
        Directory.CreateDirectory(e.En("usb"));
        e.Archivos.Respuestas.Enqueue(e.En("usb"));
        await e.PulsarAsync("Añadir un USB o una carpeta");
        await Escenario.HastaAsync(() => Directory.GetFiles(e.En("usb"), "*.copia").Length == 1 && e.SePuedePulsar("Hacer copia ahora"));
        var conLaVieja = Directory.GetFiles(e.En("usb"), "*.copia").Single();
        Assert.False(e.SeLee("Añade un USB o un disco"));

        // Y en cualquier otro
        Directory.CreateDirectory(e.En("otro"));
        e.Archivos.Respuestas.Enqueue(e.En("otro"));
        await e.PulsarAsync("Hacerla en otro sitio…");
        await Escenario.HastaAsync(() => Directory.GetFiles(e.En("otro"), "*.copia").Length == 1);

        // Comprobarla con la hoja
        await e.PulsarAsync("Comprobar una copia…");
        await Escenario.HastaAsync(() => e.Visibles<ListBoxItem>(i => i.DataContext is FilaCopia).Any());
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaCopia).First());
        await e.EscribirAsync("Clave de recuperación", "AAAAA-AAAAA");
        Assert.False(e.SePuedePulsar("Comprobar"));
        await e.EscribirAsync("Clave de recuperación", e.Hoja.ToLowerInvariant());
        await e.PulsarAsync("Comprobar");
        await Escenario.HastaAsync(() => e.SeLee("Esta copia está entera y se abre con tu hoja"));
        e.Captura("90-copia-comprobada");
        await e.PulsarAsync("Cerrar");

        // Hoja nueva: se imprime y se comprueba que se tiene
        await e.PulsarAsync("He perdido una hoja, o la ha visto alguien: hacer una nueva");
        await e.PulsarAsync("Hacer una nueva");
        await e.PulsarAsync("Imprimir");
        await Escenario.HastaAsync(() => e.Impresora.Impresos.Count == 1 && e.SeLee("Coge una de las hojas"));
        var nueva = e.P.Configuracion.Preferencia(p => p.ClaveRecuperacion)!;
        Assert.NotEqual(e.Hoja, nueva);
        var grupos = ClaveRecuperacion.Grupos(nueva);
        var hojas = ((ModeloCopias)e.Pagina).Hojas;
        foreach (var pregunta in (string[])[hojas.Pregunta1, hojas.Pregunta2]) await e.EscribirAsync(pregunta, grupos[Array.FindIndex(["primer", "segundo", "tercer", "cuarto", "quinto"], o => pregunta.Contains(o, StringComparison.Ordinal))].ToLowerInvariant());
        e.Captura("91-hoja-nueva");
        await e.PulsarAsync("Comprobar");
        await Escenario.HastaAsync(() => e.SeLee("Hoja guardada y comprobada"));
        var conLaNueva = Directory.GetFiles(e.En("usb"), "*.copia").Single(c => c != conLaVieja || Directory.GetFiles(e.En("usb"), "*.copia").Length == 1);
        e.P.Copias.Comprobar(conLaNueva, nueva);
        e.P.Copias.Comprobar(Directory.GetFiles(e.En("otro"), "*.copia").Single(), e.Hoja); // Las de antes, con la de antes

        await e.PulsarAsync("Quitar");
        await Escenario.HastaAsync(() => e.SeLee("Añade un USB o un disco"));
        Assert.True(File.Exists(conLaNueva));
    }

    [AvaloniaFact]
    public async Task Otra_numeracion_para_una_obra_y_que_sea_la_habitual()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente();
        await e.AbrirAsync();
        await ConfigurarAsync(e, "Numeración");
        await e.PulsarAsync("Otra numeración");
        await e.EscribirAsync("Letras", "F");
        await e.PulsarAsync("Crear");
        Assert.True(e.SeLee("Ya"), e.Texto); // Esa ya existe
        await e.EscribirAsync("Letras", "OBRA");
        await e.EscribirAsync("Empezar en el", "5");
        await e.PulsarAsync("Crear");
        await Escenario.HastaAsync(() => e.SeLee("OBRA-2027-0005"));
        e.Captura("92-otra-numeracion");
        await e.PulsarAsync("Usar como habitual");
        await Escenario.HastaAsync(() => e.P.Configuracion.Series().Any(s => s is { Codigo: "OBRA-2027", Predeterminada: true }));

        await e.IrAAsync("Facturas");
        await e.TeclaAsync(Avalonia.Input.Key.N, Avalonia.Input.RawInputModifiers.Control);
        await e.PulsarAsync("Estudio Norte SL");
        await e.EscribirAsync("Concepto", "Obra");
        await e.EscribirAsync("Precio sin IVA", "100");
        await e.PulsarAsync("Vista previa y emitir");
        await e.PulsarAsync("Emitir factura");
        await Escenario.HastaAsync(() => e.SeLee("Emitida y guardada: OBRA-2027-0005"));
    }

    [AvaloniaFact]
    public async Task Cobrar_por_Bizum_y_que_sea_lo_habitual()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente();
        await e.AbrirAsync();
        await ConfigurarAsync(e, "Formas de pago");
        await e.PulsarAsync("Añadir otra");
        var fila = e.Visibles<TextBox>(t => Avalonia.Automation.AutomationProperties.GetName(t) == "Nombre").Count() - 1;
        await e.EscribirAsync("Nombre", "Bizum", fila);
        await e.EscribirAsync("Lo que pone en la factura", "Bizum al 600 000 000", fila);
        await e.EscribirAsync("Días de plazo", "7", fila);
        await e.PulsarAsync(e.Campo<RadioButton>("Habitual", fila));
        e.Captura("93-formas-de-pago");
        await e.PulsarAsync("Guardar");
        await Escenario.HastaAsync(() => e.Pagina is ModeloConfiguracion);

        await e.TeclaAsync(Avalonia.Input.Key.N, Avalonia.Input.RawInputModifiers.Control);
        await e.PulsarAsync("Estudio Norte SL");
        await Escenario.HastaAsync(() => ((ModeloEditor)e.Pagina).FormaPago?.Nombre == "Bizum");
        Assert.Equal(new DateOnly(2027, 1, 22), ((ModeloEditor)e.Pagina).Vence);
    }

    [AvaloniaFact]
    public async Task El_logotipo_se_reduce_se_ve_y_sale_en_la_factura()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente();
        await e.AbrirAsync();
        await ConfigurarAsync(e, "Mis datos");
        await File.WriteAllTextAsync(e.En("nota.png"), "esto no es una imagen", TestContext.Current.CancellationToken);
        e.Archivos.Respuestas.Enqueue(e.En("nota.png"));
        await e.PulsarAsync("Elegir imagen…");
        Assert.True(e.SeLee("tiene que ser una imagen PNG o JPG"), e.Texto);

        using (var grande = new RenderTargetBitmap(new Avalonia.PixelSize(2400, 900)))
        {
            using (var d = grande.CreateDrawingContext()) d.FillRectangle(Avalonia.Media.Brushes.SeaGreen, new Avalonia.Rect(0, 0, 2400, 900));
            grande.Save(e.En("logo.png"), new PngBitmapEncoderOptions());
        }

        e.Archivos.Respuestas.Enqueue(e.En("logo.png"));
        await e.PulsarAsync("Elegir imagen…");
        await Escenario.HastaAsync(() => e.SePuedePulsar("Quitar"));
        e.Captura("94-logotipo");
        await e.PulsarAsync("Guardar");
        await Escenario.HastaAsync(() => e.Pagina is ModeloConfiguracion);
        var logo = e.P.Configuracion.Emisor()!.Logo!;
        using (var leido = new Bitmap(new MemoryStream(logo))) Assert.Equal((600, 225), (leido.PixelSize.Width, leido.PixelSize.Height));

        var f = e.Factura(e.P.Clientes.Obtener(e.P.Clientes.Listar(new FiltroClientes())[0].Id)!, 100, "Con logotipo");
        using var pdf = UglyToad.PdfPig.PdfDocument.Open(e.P.Facturas.PdfOriginal(f)!);
        Assert.NotEmpty(pdf.GetPage(1).GetImages());
    }

    [AvaloniaFact]
    public async Task Cada_informe_se_ve_y_se_guarda()
    {
        await using var e = await Muestrario.ConMedioAnoAsync();
        await e.AbrirAsync();
        await e.IrAAsync("Informes");
        var n = 0;
        foreach (var clase in (string[])["Ventas", "Por cliente", "IVA", "Retenciones", "Cobrado", "Pendiente"])
        {
            await e.PulsarAsync(clase);
            await Escenario.HastaAsync(() => e.SePuedePulsar("Exportar a Excel"));
            e.Captura($"95-informe-{++n}");
            e.Archivos.Respuestas.Enqueue(e.En($"{n}.xlsx"));
            await e.PulsarAsync("Exportar a Excel");
            await Escenario.HastaAsync(() => File.Exists(e.En($"{n}.xlsx")));
            using (var libro = new XLWorkbook(e.En($"{n}.xlsx"))) Assert.True(libro.Worksheets.First().RowsUsed().Count() > 2, clase);
            Assert.EndsWith(".xlsx", e.Archivos.UltimoNombre, StringComparison.Ordinal);
            Assert.DoesNotContain(e.Archivos.UltimoNombre!, c => Path.GetInvalidFileNameChars().Contains(c) || c is ':' or '/' or '\\' or '?' or '*');
            e.Archivos.Respuestas.Enqueue(e.En($"{n}.csv"));
            await e.PulsarAsync("CSV");
            await Escenario.HastaAsync(() => File.Exists(e.En($"{n}.csv")));
            Assert.Contains(';', await File.ReadAllTextAsync(e.En($"{n}.csv"), TestContext.Current.CancellationToken));
        }

        await e.PulsarAsync("IVA");
        e.Archivos.Respuestas.Enqueue(e.En("libro.xlsx"));
        await e.PulsarAsync("Libro de facturas para Hacienda o tu asesor");
        await Escenario.HastaAsync(() => File.Exists(e.En("libro.xlsx")) && e.SeLee("Libro guardado"));
        using (var libro = new XLWorkbook(e.En("libro.xlsx"))) Assert.True(libro.Worksheets.Contains("EXPEDIDAS_INGRESOS"));

        // Cancelar no hace nada ni da error
        e.Archivos.Respuestas.Enqueue(null);
        await e.PulsarAsync("CSV");
        Assert.Null(e.Pagina.Error);
    }

    [AvaloniaFact]
    public async Task Cambiar_los_impuestos_vale_desde_la_siguiente_factura()
    {
        await using var e = new Escenario().Estrenado();
        var c = e.Cliente();
        e.Factura(c, 100);
        await e.AbrirAsync();
        await ConfigurarAsync(e, "Impuestos");
        await e.PulsarAsync(e.Campo<ListBox>("Retención de IRPF").GetVisualDescendants().OfType<ListBoxItem>().Single(i => i.DataContext is Opcion<ClaseRetencion> { Valor: ClaseRetencion.Ninguna }));
        e.Captura("96-impuestos");
        await e.PulsarAsync("Guardar");
        await Escenario.HastaAsync(() => e.Pagina is ModeloConfiguracion);
        await e.TeclaAsync(Avalonia.Input.Key.N, Avalonia.Input.RawInputModifiers.Control);
        await e.PulsarAsync("Estudio Norte SL");
        await e.EscribirAsync("Precio sin IVA", "100");
        await Escenario.HastaAsync(() => e.SeLee("121,00"));
        Assert.False(e.SeLee("Retención IRPF"), e.Texto);
        Assert.Equal(106m, e.P.Facturas.Listar(new FiltroFacturas()).Single(f => f.Estado == EstadoFactura.Emitida).TotalPagar);
    }

    [AvaloniaFact]
    public async Task Informe_de_errores_declaracion_y_PIN()
    {
        await using var e = new Escenario().Estrenado();
        await e.AbrirAsync();
        await ConfigurarAsync(e, "Ayuda y versión");
        e.Archivos.Respuestas.Enqueue(e.En("informe.zip"));
        await e.PulsarAsync("Guardar un informe de errores…");
        await Escenario.HastaAsync(() => File.Exists(e.En("informe.zip")) && e.SeLee("Informe guardado"));
        e.Archivos.Respuestas.Enqueue(e.Carpeta);
        await e.PulsarAsync("Instalar una versión nueva…");
        Assert.True(e.SeLee("Ahí no hay ninguna versión más nueva") || e.Pagina.Error is not null, e.Texto);
        await e.PulsarAsync("Verla");
        await e.PulsarAsync("Imprimir");
        await e.PulsarAsync("Imprimir");
        await Escenario.HastaAsync(() => e.Impresora.Impresos.Count == 1);
        await e.PulsarAsync("Cerrar");

        await ConfigurarAsync(e, "Seguridad");
        await e.EscribirAsync("PIN", "482619");
        await e.EscribirAsync("Escríbelo otra vez", "482619");
        await e.PulsarAsync("Activar");
        await e.ElegirAsync("Bloquear después de", "5 minutos");
        await Escenario.HastaAsync(() => e.P.Configuracion.Preferencia(p => p.MinutosBloqueo) == 5);
        await e.PulsarAsync("Quitar el PIN");
        await Escenario.HastaAsync(() => !e.P.Bloqueo.TienePin);
        await e.PulsarAsync("Comprobar ahora");
        await Escenario.HastaAsync(() => e.SeLee("Todo está como debe"));
        e.Captura("97-seguridad");
    }

    /// <summary>El historial es para personas: ningún suceso se enseña con su nombre de dentro.</summary>
    [Fact]
    public void Cada_suceso_del_historial_tiene_su_texto()
    {
        var fuente = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src"));
        var sucesos = Directory.GetFiles(fuente, "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(f => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), @"Auditoria\.Anotar\(\s*(?:[^""]*\?\s*)?""([A-ZÑ_]+)""(?:\s*:\s*""([A-ZÑ_]+)"")?").SelectMany(m => m.Groups.Cast<System.Text.RegularExpressions.Group>().Skip(1).Where(g => g.Success).Select(g => g.Value))).Where(s => !s.EndsWith('_')).Concat(["CORREO_ENVIADO", "CORREO_DUDOSO", "CORREO_FALLIDO"]).Distinct().ToList();
        Assert.True(sucesos.Count > 30, string.Join(" ", sucesos));
        Assert.DoesNotContain(sucesos, s => ModeloHistorial.Nombre(s) is null);
    }
}

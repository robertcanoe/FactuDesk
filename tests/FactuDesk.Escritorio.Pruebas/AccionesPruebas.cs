using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Escritorio.Modelos;

namespace FactuDesk.Escritorio.Pruebas;

/// <summary>Cada botón y cada opción de los menús de tres puntos hace lo que dice.</summary>
public class AccionesPruebas
{
    private static async Task<ModeloEditor> NuevaFacturaAsync(Escenario e, string cliente = "Estudio Norte SL")
    {
        await e.TeclaAsync(Key.N, RawInputModifiers.Control);
        await e.PulsarAsync(cliente);
        await Escenario.HastaAsync(() => e.SeLee("Añadir línea"));
        return (ModeloEditor)e.Pagina;
    }

    private static async Task EnLaLineaAsync(Escenario e, int linea, string accion)
    {
        await e.PulsarAsync(e.Visibles<Button>(b => Avalonia.Automation.AutomationProperties.GetName(b) == "Más acciones de esta línea").ElementAt(linea));
        await e.PulsarAsync(accion);
    }

    private static async Task EnLaFilaAsync<T>(Escenario e, Func<T, bool> cual, string accion)
    {
        var fila = e.Visibles<ListBoxItem>(i => i.DataContext is T t && cual(t)).First();
        await e.PulsarAsync(fila.GetVisualDescendants().OfType<Button>().First(b => Avalonia.Automation.AutomationProperties.GetName(b) == "Más acciones"));
        await e.PulsarAsync(accion);
    }

    private static string[] Conceptos(ModeloEditor editor) => [.. editor.Lineas.Select(l => l.Descripcion)];

    [AvaloniaFact]
    public async Task Las_lineas_se_repiten_se_mueven_y_se_borran()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente();
        await e.AbrirAsync();
        var editor = await NuevaFacturaAsync(e);
        await e.EscribirAsync("Concepto", "Uno");
        await e.EscribirAsync("Precio sin IVA", "10");
        await e.PulsarAsync("Añadir línea");
        await e.EscribirAsync("Concepto", "Dos", 1);
        await e.EscribirAsync("Precio sin IVA", "20", 1);
        await EnLaLineaAsync(e, 0, "Repetir la línea");
        Assert.Equal(["Uno", "Uno", "Dos"], Conceptos(editor));
        await EnLaLineaAsync(e, 2, "Subir");
        Assert.Equal(["Uno", "Dos", "Uno"], Conceptos(editor));
        await EnLaLineaAsync(e, 0, "Bajar");
        await EnLaLineaAsync(e, 0, "Subir"); // La primera no puede subir más
        Assert.Equal(["Dos", "Uno", "Uno"], Conceptos(editor));
        await EnLaLineaAsync(e, 2, "Borrar la línea");
        await EnLaLineaAsync(e, 1, "Quitarle la retención");
        await Escenario.HastaAsync(() => e.SeLee("33,30")); // 30 más 6,30 de IVA, menos 3 de retención de una sola línea
        await EnLaLineaAsync(e, 1, "Descripción en varias líneas");
        Assert.True(editor.Lineas[1].Larga);

        await e.PulsarAsync("Más opciones");
        await e.PulsarAsync("Añadir una línea de texto");
        await e.PulsarAsync("Añadir un suplido");
        await e.EscribirAsync("Concepto", "Trabajos de enero", 2);
        await e.EscribirAsync("Concepto", "Tasa del ayuntamiento", 3);
        await e.EscribirAsync("Importe pagado", "12");
        await e.PulsarAsync("Poner descuentos por línea");
        await e.EscribirAsync("Descuento en tanto por ciento", "50");
        e.Captura("A0-lineas");
        await e.PulsarAsync("Vista previa y emitir");
        await e.PulsarAsync("Emitir factura");
        await Escenario.HastaAsync(() => e.SeLee("Emitida y guardada"));
        var f = e.P.Facturas.Listar(new FiltroFacturas()).Single();
        Assert.Equal((24.20m, 34.70m), (f.TotalFactura, f.TotalPagar)); // Dos a mitad de precio con retención (−1,50) y el suplido
        foreach (var texto in (string[])["Trabajos de enero", "Tasa del ayuntamiento"])
            Assert.Contains(texto.Replace(" ", "", StringComparison.Ordinal), TextoPdf(e, f.Id), StringComparison.Ordinal);
    }

    private static string TextoPdf(Escenario e, long id)
    {
        using var pdf = UglyToad.PdfPig.PdfDocument.Open(e.P.Facturas.PdfOriginal(id)!);
        return string.Concat(pdf.GetPages().SelectMany(p => p.Letters).Select(l => l.Value)).Replace(" ", "", StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task Los_productos_se_eligen_se_crean_y_se_calculan_con_IVA()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente();
        e.Articulo("Mantenimiento mensual", 89.95m);
        e.Articulo("Hora de trabajo", 35m, unidad: "HUR");
        await e.AbrirAsync();
        var editor = await NuevaFacturaAsync(e);
        await e.PulsarAsync("Elegir de mis productos y servicios");
        await e.EscribirAsync("Buscar", "hora");
        await Escenario.HastaAsync(() => e.Visibles<ListBoxItem>(i => i.DataContext is FilaArticulo).Count() == 1);
        await e.TeclaAsync(Key.Enter);
        await Escenario.HastaAsync(() => editor.Lineas[0].Descripcion == "Hora de trabajo");
        Assert.Equal((35m, "HUR"), (editor.Lineas[0].Precio, editor.Lineas[0].Unidad?.Codigo));

        // Uno que no existía, con el precio que se le dice al cliente
        await e.PulsarAsync("Elegir de mis productos y servicios");
        await e.EscribirAsync("Buscar", "desplazamiento");
        await e.PulsarAsync("Añadir uno nuevo");
        await e.PulsarAsync("Tengo el precio con IVA");
        await e.EscribirAsync("Precio final, con IVA del 21 %", "30");
        await e.PulsarAsync("Usar este precio");
        e.Captura("A1-producto-con-iva");
        Assert.True(e.SeLee("30,00 € con IVA"), e.Texto);
        await e.PulsarAsync("Guardar");
        await Escenario.HastaAsync(() => editor.Lineas.Count == 2 && editor.Lineas[1].Descripcion == "Desplazamiento");
        Assert.Equal(24.7934m, editor.Lineas[1].Precio);

        await EnLaLineaAsync(e, 0, "Escribir el precio con IVA…");
        await e.EscribirAsync("Precio final, con IVA del 21 %", "121");
        await e.PulsarAsync("Usar este precio");
        await Escenario.HastaAsync(() => editor.Lineas[0].Precio == 100m);
    }

    [AvaloniaFact]
    public async Task Se_cambia_de_cliente_o_su_ficha_sin_perder_lo_escrito()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente();
        e.P.Clientes.Guardar(new Cliente { Tipo = TipoCliente.Particular, Nombre = "Marta Gil Pérez", Direccion = "C/ Ficticia, 3", CodigoPostal = "14001", Localidad = "Córdoba", Provincia = "Córdoba" });
        await e.AbrirAsync();
        var editor = await NuevaFacturaAsync(e);
        await e.EscribirAsync("Concepto", "Trabajo");
        await e.EscribirAsync("Precio sin IVA", "100");
        await Escenario.HastaAsync(() => e.SeLee("106,00"));
        await e.PulsarAsync("Cambiar de cliente");
        await e.PulsarAsync("Marta Gil Pérez");
        await Escenario.HastaAsync(() => editor.Cliente?.Nombre == "Marta Gil Pérez");
        Assert.Equal("Trabajo", editor.Lineas[0].Descripcion);
        await Escenario.HastaAsync(() => e.SeLee("121,00")); // Un particular no retiene
        Assert.True(e.SeLee("Sin su NIF no podrás emitir"), e.Texto);
        await e.PulsarAsync("Editar ficha");
        await e.EscribirAsync("NIF", "12345678z");
        await e.PulsarAsync("Guardar");
        await Escenario.HastaAsync(() => !e.SeLee("Sin su NIF no podrás emitir"));

        await e.PulsarAsync("Guardar borrador");
        await Escenario.HastaAsync(() => e.Pagina is not ModeloEditor);
        await e.IrAAsync("Facturas");
        await e.PulsarAsync("Borradores 1");
        await Escenario.HastaAsync(() => e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura).Any());
        await EnLaFilaAsync<FilaFactura>(e, f => f.EsBorrador, "Descartar");
        await Escenario.HastaAsync(() => e.SeLee("Borrador descartado"));
        await e.PulsarAsync("Descartadas");
        await Escenario.HastaAsync(() => e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura).Any());
        await EnLaFilaAsync<FilaFactura>(e, _ => true, "Recuperar");
        await Escenario.HastaAsync(() => e.Pagina is ModeloEditor { Lineas: [{ Descripcion: "Trabajo" }, ..] });
    }

    [AvaloniaFact]
    public async Task Desde_la_lista_se_abre_guarda_imprime_y_envia_cada_factura()
    {
        await using var e = new Escenario().Estrenado();
        e.Factura(e.Cliente(email: "norte@ejemplo.example"), 100);
        await e.AbrirAsync();
        await e.IrAAsync("Facturas");
        static bool Primera(FilaFactura f) => f.Numero == "F-2027-0001";

        await EnLaFilaAsync<FilaFactura>(e, Primera, "Abrir el PDF");
        await Escenario.HastaAsync(() => e.Escritorio.Abiertos.Count == 1);
        Assert.True(File.Exists(e.Escritorio.Abiertos[0]));
        e.Archivos.Respuestas.Enqueue(e.En("guardada.pdf"));
        await EnLaFilaAsync<FilaFactura>(e, Primera, "Guardar el PDF…");
        await Escenario.HastaAsync(() => File.Exists(e.En("guardada.pdf")));
        Assert.Equal(e.P.Facturas.PdfOriginal(1), await File.ReadAllBytesAsync(e.En("guardada.pdf"), TestContext.Current.CancellationToken));

        await EnLaFilaAsync<FilaFactura>(e, Primera, "Imprimir…");
        await e.PulsarAsync("Imprimir");
        await EnLaFilaAsync<FilaFactura>(e, Primera, "Imprimir un duplicado…");
        await e.PulsarAsync("Imprimir");
        await Escenario.HastaAsync(() => e.Impresora.Impresos.Count == 2);
        Assert.Equal(e.P.Facturas.PdfOriginal(1), e.Impresora.Impresos[0].Pdf); // Siempre el original
        Assert.NotEqual(e.Impresora.Impresos[0].Pdf, e.Impresora.Impresos[1].Pdf);

        await EnLaFilaAsync<FilaFactura>(e, Primera, "Enviar por correo…");
        await e.PulsarAsync("Abrir en mi programa de correo");
        await Escenario.HastaAsync(() => e.Escritorio.Correos.Count == 1);
        Assert.Equal("norte@ejemplo.example", e.Escritorio.Correos[0].Para);

        await EnLaFilaAsync<FilaFactura>(e, Primera, "Registrar cobro…");
        await e.PulsarAsync("Registrar");
        await Escenario.HastaAsync(() => e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura { SePuedeCobrar: false }).Any());
        await EnLaFilaAsync<FilaFactura>(e, Primera, "Corregir…");
        Assert.True(e.SeLee("¿Qué ha pasado?"), e.Texto);
        await e.PulsarAsync("Cancelar");
    }

    [AvaloniaFact]
    public async Task Una_fila_se_abre_se_pulse_donde_se_pulse()
    {
        await using var e = new Escenario().Estrenado();
        e.Factura(e.Cliente(), 100);
        await e.AbrirAsync();
        foreach (var donde in (string[])["F-2027-0001", "Estudio Norte SL", "Pendiente", "Comunicada"])
        {
            await e.IrAAsync("Facturas");
            await Escenario.HastaAsync(() => e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura).Any());
            await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura).Single().GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == donde));
            await Escenario.HastaAsync(() => e.Pagina is ModeloDetalleFactura, donde);
        }
    }

    [AvaloniaFact]
    public async Task Los_productos_se_cambian_se_archivan_y_se_recuperan()
    {
        await using var e = new Escenario().Estrenado();
        var usado = e.Articulo("Mantenimiento mensual", 89.95m);
        e.Articulo("Hora de trabajo", 35m);
        var c = e.Cliente();
        var f = e.P.Facturas.NuevaPara(c.Id) with { Lineas = [e.Linea("Mantenimiento mensual", 1, 89.95m) with { ArticuloId = usado.Id }] };
        f = e.P.Facturas.Guardar(f);
        e.P.Facturas.Emitir(f.Id, f.Revision);
        await e.AbrirAsync();
        await e.IrAAsync("Productos y servicios");
        await EnLaFilaAsync<FilaArticulo>(e, a => a.A.Id == usado.Id, "Editar");
        await e.EscribirAsync("Precio sin IVA", "99,50");
        await e.PulsarAsync("Guardar");
        await Escenario.HastaAsync(() => e.SeLee("99,50"));
        await EnLaFilaAsync<FilaArticulo>(e, a => a.A.Id == usado.Id, "Quitar");
        await Escenario.HastaAsync(() => e.SeLee("Archivado. Las facturas que lo usan no cambian"));
        await EnLaFilaAsync<FilaArticulo>(e, a => a.A.Nombre == "Hora de trabajo", "Quitar");
        await Escenario.HastaAsync(() => e.SeLee("Borrado"));
        await e.PulsarAsync("Ver los archivados");
        await Escenario.HastaAsync(() => e.Visibles<ListBoxItem>(i => i.DataContext is FilaArticulo).Count() == 1);
        await EnLaFilaAsync<FilaArticulo>(e, _ => true, "Recuperar");
        await Escenario.HastaAsync(() => e.P.Articulos.Buscar().Count == 1);
        Assert.Equal(89.95m, e.Ver(f.Id).Lineas[0].Precio);
    }

    [AvaloniaFact]
    public async Task Un_presupuesto_se_imprime_se_guarda_se_rechaza_y_se_reabre()
    {
        await using var e = await Muestrario.ConMedioAnoAsync();
        await e.AbrirAsync();
        await e.IrAAsync("Presupuestos");
        await e.EscribirAsync("Buscar presupuestos", "P-2027");
        var entregado = e.Visibles<ListBoxItem>(i => i.DataContext is FilaPresupuesto { R.Estado: Dominio.Presupuestos.EstadoPresupuesto.Entregado }).First();
        await e.PulsarAsync(entregado);
        await Escenario.HastaAsync(() => e.Pagina is ModeloDetallePresupuesto && e.SePuedePulsar("Imprimir"));
        await e.PulsarAsync("Imprimir");
        await e.PulsarAsync("Imprimir");
        await Escenario.HastaAsync(() => e.Impresora.Impresos.Count == 1);
        e.Archivos.Respuestas.Enqueue(e.En("presupuesto.pdf"));
        await e.PulsarAsync("Guardar PDF");
        await Escenario.HastaAsync(() => File.Exists(e.En("presupuesto.pdf")));
        await e.PulsarAsync("Rechazado");
        await Escenario.HastaAsync(() => e.SePuedePulsar("Volver a «esperando respuesta»"));
        e.Captura("A2-presupuesto-rechazado");
        await e.PulsarAsync("Volver a «esperando respuesta»");
        await Escenario.HastaAsync(() => e.SePuedePulsar("Aceptado"));
        await e.PulsarAsync("Enviar");
        await Escenario.HastaAsync(() => e.SeLee("Abrir en mi programa de correo"));
        await e.TeclaAsync(Key.Escape);
        await e.PulsarAsync(((ModeloDetallePresupuesto)e.Pagina).Resumen!.ClienteNombre);
        await Escenario.HastaAsync(() => e.Pagina is ModeloFichaCliente);
    }

    [AvaloniaFact]
    public async Task Desde_la_ficha_de_un_cliente_se_llega_a_todo_lo_suyo()
    {
        await using var e = await Muestrario.ConMedioAnoAsync();
        await e.AbrirAsync();
        await e.IrAAsync("Clientes");
        await e.EscribirAsync("Buscar clientes", "norte");
        await Escenario.HastaAsync(() => e.Visibles<ListBoxItem>(i => i.DataContext is FilaCliente).Count() == 1);
        await e.PulsarAsync("Hacerle una factura");
        await Escenario.HastaAsync(() => e.Pagina is ModeloEditor { Cliente.Nombre: "Estudio Norte SL" });
        await e.IrAAsync("Clientes");
        await e.EscribirAsync("Buscar clientes", "norte");
        await Escenario.HastaAsync(() => e.Visibles<ListBoxItem>(i => i.DataContext is FilaCliente).Count() == 1);
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaCliente).Single());
        await Escenario.HastaAsync(() => e.Pagina is ModeloFichaCliente && e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura).Any());
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura { EsEmitida: true }).First());
        await Escenario.HastaAsync(() => e.Pagina is ModeloDetalleFactura);
        await e.TeclaAsync(Key.Escape);
        await Escenario.HastaAsync(() => e.Pagina is ModeloFichaCliente);
        await e.PulsarAsync("Editar");
        await e.EscribirAsync("Teléfono", "957 000 000");
        await e.PulsarAsync("Guardar");
        await e.PulsarAsync("Datos");
        await Escenario.HastaAsync(() => e.SeLee("957 000 000"));

        await e.PulsarAsync("Más acciones");
        e.Archivos.Respuestas.Enqueue(e.En("cliente.zip"));
        await e.PulsarAsync("Guardar todo lo que hay de él…");
        await Escenario.HastaAsync(() => File.Exists(e.En("cliente.zip")));
        await e.PulsarAsync("Más acciones");
        await e.PulsarAsync("Quitar este cliente…");
        await e.PulsarAsync("Archivar");
        await Escenario.HastaAsync(() => e.SeLee("Cliente archivado") && e.Pagina is ModeloClientes);
        await e.PulsarAsync("Archivados");
        e.Captura("A4-archivados");
        await Escenario.HastaAsync(() => e.Visibles<ListBoxItem>(i => i.DataContext is FilaCliente { C.Estado: EstadoCliente.Archivado }).Any());
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaCliente { C.Nombre: "Estudio Norte SL" }).Single());
        await e.PulsarAsync("Recuperar de los archivados");
        await Escenario.HastaAsync(() => e.P.Clientes.Listar(new FiltroClientes("norte")).Count == 1);
        await e.PulsarAsync("Más acciones");
        await e.PulsarAsync("Ha pedido que borre sus datos…");
        await e.PulsarAsync("Bloquear");
        await Escenario.HastaAsync(() => e.SeLee("Bloqueado: pidió que se borraran sus datos"));
        e.Captura("A3-bloqueado");
        Assert.Empty(e.Visibles<TextBlock>(x => x.Text is "Factura" or "Presupuesto" or "Editar")); // Ya no se le puede facturar ni cambiar
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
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
        // Si la lista cambia justo al ir a pulsar, se vuelve a mirar dónde está la fila, como haría cualquiera
        for (var intento = 0; intento == 0 || (intento < 4 && !e.SePuedePulsar(accion)); intento++)
        {
            for (var i = 0; intento == 0 && i < 40 && e.SePuedePulsar(accion); i++) await Task.Delay(25, TestContext.Current.CancellationToken); // El menú de antes acaba de cerrarse
            await Escenario.HastaAsync(() => e.Visibles<ListBoxItem>(i => i.DataContext is T t && cual(t)).Any());
            var fila = e.Visibles<ListBoxItem>(i => i.DataContext is T t && cual(t)).First();
            await e.PulsarAsync(fila.GetVisualDescendants().OfType<Button>().First(b => Avalonia.Automation.AutomationProperties.GetName(b) == "Más acciones"));
            for (var i = 0; i < 20 && !e.SePuedePulsar(accion); i++) await Task.Delay(25, TestContext.Current.CancellationToken);
        }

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

    /// <summary>Si Hacienda contesta mientras se elige en el menú, la lista espera a que se cierre.</summary>
    [AvaloniaFact]
    public async Task Un_menu_abierto_no_se_cierra_porque_llegue_una_novedad()
    {
        await using var e = new Escenario().Estrenado();
        var id = e.Factura(e.Cliente(), 100);
        await e.AbrirAsync();
        await e.ComunicadoAsync();
        await e.IrAAsync("Facturas");
        await Escenario.HastaAsync(() => e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura).Any());
        await e.PulsarAsync("Más acciones");
        Assert.True(e.SePuedePulsar("Registrar cobro…"));
        e.P.Cobros.Registrar(new Aplicacion.Cobros.PeticionCobro(Guid.NewGuid(), id, 106m, new DateOnly(2027, 1, 15), 1), confirmado: true);
        await e.Pagina.PonerAlDiaAsync();
        await e.CalmaAsync();
        Assert.True(e.SePuedePulsar("Registrar cobro…"));
        await e.TeclaAsync(Key.Escape);
        await Escenario.HastaAsync(() => e.SeLee("Cobrada"));
    }

    /// <summary>El programa guarda y se pone al día solo. Eso no puede llevarse por delante lo que le acaba de decir a la persona.</summary>
    [AvaloniaFact]
    public async Task Un_mensaje_no_desaparece_hasta_que_se_arregla()
    {
        await using var e = new Escenario().Estrenado();
        var id = e.Factura(e.Cliente(), 100);
        await e.AbrirAsync();
        await e.ComunicadoAsync();

        // El guardado automático
        var editor = await NuevaFacturaAsync(e);
        await e.EscribirAsync("Concepto", "Trabajo");
        await e.EscribirAsync("Precio sin IVA", "100");
        await e.PulsarAsync("Otro día");
        await e.EscribirAsync("Día en que se hizo el trabajo", "31/2");
        await e.TeclaAsync(Key.Tab);
        await e.PulsarAsync("Vista previa y emitir");
        Assert.True(e.SeLee("Escribe qué día se hizo el trabajo"), e.Texto);
        await Escenario.HastaAsync(() => editor.Guardado.Length > 0);
        Assert.True(e.SeLee("Escribe qué día se hizo el trabajo"), e.Texto);
        await e.EscribirAsync("Día en que se hizo el trabajo", "10/1");
        await e.TeclaAsync(Key.Tab);
        Assert.False(e.SeLee("Escribe qué día se hizo el trabajo"), e.Texto); // Arreglado, se va

        // Y lo que llega de Hacienda
        await e.IrAAsync("Facturas");
        await Escenario.HastaAsync(() => e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura).Any());
        e.Archivos.Respuestas.Enqueue(e.En("no existe", "lista.xlsx"));
        await e.PulsarAsync("Exportar");
        Assert.True(e.SeLee("No se ha podido leer o escribir en el disco"), e.Texto);
        e.P.Cobros.Registrar(new Aplicacion.Cobros.PeticionCobro(Guid.NewGuid(), id, 106m, new DateOnly(2027, 1, 15), 1), confirmado: true);
        await e.Pagina.PonerAlDiaAsync();
        await Escenario.HastaAsync(() => e.SeLee("Cobrada"));
        Assert.True(e.SeLee("No se ha podido leer o escribir en el disco"), e.Texto);
        await e.PulsarAsync("Fecha"); // Otra cosa que hace la persona
        Assert.False(e.SeLee("No se ha podido leer o escribir en el disco"), e.Texto);
    }

    /// <summary>Entre pulsar el botón y soltarlo pasa una décima de segundo. Si justo entonces contesta Hacienda, la pulsación no se puede perder.</summary>
    [AvaloniaTheory]
    [InlineData("F-2027-0001")]
    [InlineData("Más acciones")]
    public async Task Una_pulsacion_no_se_pierde_porque_llegue_una_novedad(string donde)
    {
        await using var e = new Escenario().Estrenado();
        var id = e.Factura(e.Cliente(), 100);
        await e.AbrirAsync();
        await e.ComunicadoAsync();
        await e.IrAAsync("Facturas");
        await Escenario.HastaAsync(() => e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura).Any());
        var blanco = donde == "Más acciones" ? e.Boton(donde)! : e.Visibles<TextBlock>(t => t.Text == donde).First();
        var punto = blanco.TranslatePoint(new Point(blanco.Bounds.Width / 2, blanco.Bounds.Height / 2), e.Ventana)!.Value;
        e.Ventana.MouseMove(punto);
        e.Ventana.MouseDown(punto, MouseButton.Left);
        e.P.Cobros.Registrar(new Aplicacion.Cobros.PeticionCobro(Guid.NewGuid(), id, 106m, new DateOnly(2027, 1, 15), 1), confirmado: true);
        await e.Pagina.PonerAlDiaAsync();
        await e.CalmaAsync();
        e.Ventana.MouseUp(punto, MouseButton.Left);
        await e.CalmaAsync();
        if (donde == "Más acciones")
        {
            await Escenario.HastaAsync(() => e.SePuedePulsar("Corregir…"));
            await e.TeclaAsync(Key.Escape);
            await Escenario.HastaAsync(() => e.SeLee("Cobrada")); // Y al cerrarlo, la novedad se ve
        }
        else await Escenario.HastaAsync(() => e.Pagina is ModeloDetalleFactura);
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

    [AvaloniaFact]
    public async Task A_una_empresa_de_Alemania_se_le_factura_sin_IVA_y_se_dice_por_que()
    {
        await using var e = new Escenario().Estrenado();
        await e.AbrirAsync();
        await e.IrAAsync("Clientes");
        await e.PulsarAsync("Cliente nuevo");
        await e.EscribirAsync("Nombre o razón social", "Beispiel GmbH");
        await e.PulsarAsync("Este cliente me retiene IRPF");
        await e.PulsarAsync("Es de otro país");
        await e.EscribirAsync("Número", "DE12");
        await e.EscribirAsync("Dirección", "Musterstraße 1, 10115 Berlin");
        await e.PulsarAsync("Guardar");
        Assert.True(e.M.HayDialogo); // Falta el país, y el número no es correcto
        await e.EscribirAsync("Número", "DE123456789");
        e.Captura("A5-cliente-aleman");
        Assert.Equal("Alemania", e.Campo<ComboBox>("País").SelectedItem?.ToString()); // Lo dice el propio número
        Assert.Equal("Servicio a empresa de otro país de la UE", e.Campo<ComboBox>("IVA").SelectedItem?.ToString());
        Assert.True(e.SeLee("registro de operadores intracomunitarios"), e.Texto);
        await e.PulsarAsync("Guardar");
        await Escenario.HastaAsync(() => e.P.Clientes.Listar(new FiltroClientes()).Count == 1);
        await Escenario.HastaAsync(() => !e.M.HayDialogo);

        var editor = await NuevaFacturaAsync(e, "Beispiel GmbH");
        await e.EscribirAsync("Concepto", "Diseño web");
        await e.EscribirAsync("Precio sin IVA", "1000");
        Assert.Equal("UE_SERVICIO", editor.Lineas[0].Tratamiento?.Codigo);
        Assert.Contains(editor.Lineas[0].Tratamientos, t => t.Codigo == "UE_BIENES");
        Assert.DoesNotContain(editor.Lineas[0].Tratamientos, t => t.Codigo is "EXPORTACION" or "ISP");
        await e.PulsarAsync("Vista previa y emitir");
        await e.PulsarAsync("Emitir factura");
        await Escenario.HastaAsync(() => e.SeLee("Emitida y guardada") && e.Aeat.Registro.Count == 1);
        var f = e.P.Facturas.Listar(new FiltroFacturas()).Single();
        Assert.Equal((1000m, 1000m), (f.TotalFactura, f.TotalPagar)); // Ni IVA ni retención
        Assert.Contains("Inversióndelsujetopasivo", TextoPdf(e, f.Id), StringComparison.Ordinal);
        await Escenario.HastaAsync(() => e.P.Facturas.Listar(new FiltroFacturas()).Single().Hacienda == SituacionHacienda.Comunicada);
    }

    /// <summary>Abriendo cada lista y pulsando una opción, que es lo que hace una persona. Lo elegido se queda y cuenta.</summary>
    [AvaloniaFact]
    public async Task Lo_que_se_elige_en_cada_lista_del_editor_se_queda()
    {
        await using var e = new Escenario().Estrenado();
        e.P.Configuracion.CrearSerie(Dominio.Series.UsoSerie.Factura, "OBRA", 1);
        e.Cliente();
        await e.AbrirAsync();
        var editor = await NuevaFacturaAsync(e);
        await e.EscribirAsync("Concepto", "Trabajo");
        await e.EscribirAsync("Precio sin IVA", "100");
        foreach (var (opcion, total) in new[] { ("IVA 10 %", "95,00"), ("IVA 4 %", "89,00"), ("Exento de IVA (formación, sanidad…)", "85,00"), ("IVA 21 %", "106,00"), ("IVA 10 %", "95,00") })
        {
            await e.DesplegarYElegirAsync("IVA", opcion);
            await Escenario.HastaAsync(() => e.SeLee(total), $"{opcion}: {editor.Lineas[0].Tratamiento?.Codigo}");
        }

        await e.DesplegarYElegirAsync("Unidad", "Hora");
        await e.DesplegarYElegirAsync("Forma de pago", "Efectivo");
        await Escenario.HastaAsync(() => editor.Vence == new DateOnly(2027, 1, 15)); // Al contado
        editor.Vence = new DateOnly(2027, 1, 20);
        await e.DesplegarYElegirAsync("Forma de pago", "Transferencia");
        Assert.Equal(new DateOnly(2027, 1, 20), editor.Vence); // La que se ha puesto a mano se respeta
        await e.DesplegarYElegirAsync("Forma de pago", "Efectivo");
        await e.PulsarAsync("Más opciones");
        await e.DesplegarYElegirAsync("Retención de IRPF", "7 %");
        await Escenario.HastaAsync(() => e.SeLee("103,00"));
        await e.DesplegarYElegirAsync("Numeración", "OBRA-2027");
        e.Captura("A7-listas");
        await e.PulsarAsync("Vista previa y emitir");
        await e.PulsarAsync("Emitir factura");
        await Escenario.HastaAsync(() => e.SeLee("Emitida y guardada: OBRA-2027-0001"));
        var f = e.Ver(e.P.Facturas.Listar(new FiltroFacturas()).Single().Id);
        Assert.Equal((103m, "HUR", e.Iva("IVA_10"), 2L), (f.TotalPagar, f.Lineas[0].UnidadCodigo, f.Lineas[0].TratamientoId, f.FormaPagoId));
    }

    [AvaloniaFact]
    public async Task Las_listas_de_las_fichas_tambien_se_quedan_con_lo_elegido()
    {
        await using var e = new Escenario().Estrenado();
        await e.AbrirAsync();
        await e.IrAAsync("Productos y servicios");
        await e.PulsarAsync("Añadir");
        await e.EscribirAsync("Nombre", "Mermelada");
        await e.EscribirAsync("Precio sin IVA", "5");
        await e.DesplegarYElegirAsync("Unidad", "Kilogramo");
        await e.DesplegarYElegirAsync("IVA", "IVA 10 %");
        Assert.True(e.SeLee("5,50"), e.Texto);
        await e.PulsarAsync("Guardar");
        await Escenario.HastaAsync(() => e.P.Articulos.Buscar().Count == 1);
        Assert.Equal(("KGM", e.Iva("IVA_10")), (e.P.Articulos.Buscar()[0].UnidadCodigo, e.P.Articulos.Buscar()[0].TratamientoId));

        await e.IrAAsync("Clientes");
        await e.PulsarAsync("Cliente nuevo");
        await e.EscribirAsync("Nombre o razón social", "Frutería Ficticia");
        await e.PulsarAsync("Más datos");
        await e.DesplegarYElegirAsync("IVA", "IVA 21 % + recargo 5,2 %");

        // El recargo es para tiendas de un autónomo. A una sociedad o a un particular ni se le ofrece
        var ficha = (DialogoCliente)e.M.Dialogo!;
        bool SeOfrece() => ficha.Tratamientos.Any(t => t.Valor == e.Iva("IVA_21_RE"));
        await e.EscribirAsync("NIF", "B12345674");
        Assert.Equal((false, null), (SeOfrece(), ficha.Tratamiento?.Valor));
        await e.EscribirAsync("NIF", "X1234567L");
        Assert.True(SeOfrece());
        await e.PulsarAsync("Particular");
        Assert.False(SeOfrece());
        await e.PulsarAsync("Empresa o autónomo");
        await e.DesplegarYElegirAsync("IVA", "IVA 21 % + recargo 5,2 %");
        await e.DesplegarYElegirAsync("Forma de pago", "Domiciliación");
        await e.EscribirAsync("Provincia", "Sevilla");
        await Escenario.HastaAsync(() => e.Visibles<AutoCompleteBox>().Any(a => a.IsDropDownOpen));
        await e.PulsarAsync("Guardar"); // Con las sugerencias abiertas basta con pulsar una vez
        await Escenario.HastaAsync(() => e.P.Clientes.Listar(new FiltroClientes()).Count == 1);
        var c = e.P.Clientes.Obtener(e.P.Clientes.Listar(new FiltroClientes())[0].Id)!;
        Assert.Equal((e.Iva("IVA_21_RE"), 4L, "Sevilla"), (c.TratamientoId, c.FormaPagoId, c.Provincia));
    }

    /// <summary>El IVA de la ficha se usa en sus facturas, también con los productos guardados y al cambiar de cliente a mitad.</summary>
    [AvaloniaFact]
    public async Task Cada_cliente_lleva_su_IVA_y_los_casos_especiales_se_encuentran()
    {
        await using var e = new Escenario().Estrenado();
        var tienda = e.Cliente("Frutería Ficticia", "X1234567L", retiene: false);
        e.P.Clientes.Guardar(tienda with { TratamientoId = e.Iva("IVA_21_RE") });
        e.Cliente(retiene: false);
        e.Articulo("Caja de vasos", 100m);
        e.Articulo("Mermelada casera", 10m, iva: "IVA_10");
        await e.AbrirAsync();
        var editor = await NuevaFacturaAsync(e, "Frutería Ficticia");
        foreach (var producto in (string[])["Caja de vasos", "Mermelada casera"])
        {
            await e.PulsarAsync("Elegir de mis productos y servicios");
            await e.EscribirAsync("Buscar", producto);
            await Escenario.HastaAsync(() => e.Visibles<ListBoxItem>(i => i.DataContext is FilaArticulo).Count() == 1);
            await e.TeclaAsync(Key.Enter);
            await Escenario.HastaAsync(() => !e.M.HayDialogo);
        }

        Assert.Equal(["IVA_21_RE", "IVA_10_RE"], editor.Lineas.Select(l => l.Tratamiento!.Codigo));
        await Escenario.HastaAsync(() => e.SeLee("137,34")); // 126,20 y 11,14

        // Otro cliente que no es una tienda: los mismos tipos, sin recargo
        await e.PulsarAsync("Cambiar de cliente");
        await e.PulsarAsync("Estudio Norte SL");
        await Escenario.HastaAsync(() => editor.Cliente?.Nombre == "Estudio Norte SL" && !editor.EligiendoCliente);
        Assert.Equal(["IVA_21", "IVA_10"], editor.Lineas.Select(l => l.Tratamiento!.Codigo));

        // Una obra en la que el IVA lo declara el cliente
        await e.PulsarAsync("Más opciones");
        Assert.DoesNotContain(editor.Lineas[0].Tratamientos, t => t.Codigo == "ISP");
        await e.PulsarAsync("Ver todos los casos de IVA");
        await Escenario.HastaAsync(() => editor.Lineas[0].Tratamientos.Any(t => t.Codigo == "ISP"));
        Assert.Equal("IVA_21", editor.Lineas[0].Tratamiento?.Codigo); // Cambiar la lista no cambia lo elegido
        await e.DesplegarYElegirAsync("IVA", "El IVA lo declara el cliente (inversión del sujeto pasivo)");
        await EnLaLineaAsync(e, 1, "Borrar la línea");
        e.Captura("A6-inversion");
        await Escenario.HastaAsync(() => e.Visibles<TextBlock>(x => x.Text?.Replace('\u00A0', ' ') == "100,00 €").Count() >= 3, e.Texto);
        await e.PulsarAsync("Vista previa y emitir");
        await e.PulsarAsync("Emitir factura");
        await Escenario.HastaAsync(() => e.SeLee("Emitida y guardada") && e.Aeat.Registro.Count == 1);
        Assert.Equal(100m, e.P.Facturas.Listar(new FiltroFacturas()).Single().TotalFactura);
        Assert.Contains("Inversióndelsujetopasivo", TextoPdf(e, e.P.Facturas.Listar(new FiltroFacturas()).Single().Id), StringComparison.Ordinal);
    }

    /// <summary>Cada uno escribe las fechas a su manera.</summary>
    [AvaloniaFact]
    public async Task Las_fechas_se_escriben_como_cada_uno_quiera()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente();
        await e.AbrirAsync();
        var editor = await NuevaFacturaAsync(e);
        await e.EscribirAsync("Concepto", "Trabajo");
        await e.EscribirAsync("Precio sin IVA", "100");
        await e.PulsarAsync("Otro día");
        foreach (var (escrita, leida) in new[] { ("10/01/2027", new DateOnly(2027, 1, 10)), ("9-1-27", new(2027, 1, 9)), ("08.01.2027", new(2027, 1, 8)), ("7/1", new(2027, 1, 7)), ("060127", new(2027, 1, 6)), ("5 enero", new(2027, 1, 5)) })
        {
            await e.EscribirAsync("Día en que se hizo el trabajo", escrita);
            await e.TeclaAsync(Key.Tab);
            Assert.Equal((escrita, leida), (escrita, editor.FechaTrabajo));
        }

        // Una que no existe no se cambia por otra sin decirlo: se señala, y no deja seguir
        await e.EscribirAsync("Día en que se hizo el trabajo", "31/02/2027");
        await e.TeclaAsync(Key.Tab);
        Assert.Null(editor.FechaTrabajo);
        Assert.Contains("mal", e.Campo<FactuDesk.Escritorio.Controles.CampoFecha>("Día en que se hizo el trabajo").Classes);
        await Task.Delay(250, TestContext.Current.CancellationToken);
        e.Captura("B3-fecha-mal");
        await e.PulsarAsync("Vista previa y emitir");
        Assert.True(e.SeLee("Escribe qué día se hizo el trabajo"), e.Texto);
        await e.EscribirAsync("Día en que se hizo el trabajo", "5/1");
        await e.TeclaAsync(Key.Enter);
        Assert.Equal(new DateOnly(2027, 1, 5), editor.FechaTrabajo);
        await e.EscribirAsync("Vence", "31/1/2027");
        await e.TeclaAsync(Key.Tab);
        Assert.True(e.SeLee("En 16 días"), e.Texto);
        e.Captura("A9-fechas");
        await e.PulsarAsync("Vista previa y emitir");
        await e.PulsarAsync("Emitir factura");
        await Escenario.HastaAsync(() => e.SeLee("Emitida y guardada"));
        var f = e.Ver(e.P.Facturas.Listar(new FiltroFacturas()).Single().Id);
        Assert.Equal((new DateOnly(2027, 1, 5), new DateOnly(2027, 1, 31)), (f.FechaOperacion, f.FechaVencimiento));

        await e.PulsarAsync("Cerrar");
        await e.IrAAsync("Facturas");
        await Escenario.HastaAsync(() => e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura).Any());
        await EnLaFilaAsync<FilaFactura>(e, _ => true, "Registrar cobro…");
        await e.EscribirAsync("Fecha", "14/1");
        await e.PulsarAsync("Efectivo");
        await e.PulsarAsync("Registrar");
        await Escenario.HastaAsync(() => e.P.Cobros.De(f.Id).Count == 1);
        var cobro = e.P.Cobros.De(f.Id).Single();
        Assert.Equal((new DateOnly(2027, 1, 14), 2L), (cobro.Fecha, cobro.FormaPagoId));
    }

    [AvaloniaFact]
    public async Task Los_filtros_y_los_periodos_se_eligen_de_sus_listas()
    {
        await using var e = await Muestrario.ConMedioAnoAsync();
        await e.AbrirAsync();
        await e.IrAAsync("Facturas");
        var m = (ModeloFacturas)e.Pagina;
        await e.DesplegarYElegirAsync("Año", "Todos");
        await Escenario.HastaAsync(() => m.Anio == AnioFiltro.Todos);
        await e.DesplegarYElegirAsync("Año", "2027");
        await Escenario.HastaAsync(() => m.Anio?.Anio == 2027 && m.Filas.Count == 12);
        await e.PulsarAsync("Más filtros");
        await e.EscribirAsync("Desde", "1/5/2027");
        await e.EscribirAsync("Hasta", "31/5/2027");
        await e.TeclaAsync(Key.Tab);
        await Escenario.HastaAsync(() => m.Filas.Count is > 0 and < 12 && m.Filas.All(f => f.F.Fecha is { Month: 5 }));

        await e.IrAAsync("Informes");
        foreach (var periodo in (string[])["1.er trimestre de 2027", "Año 2027", "mayo de 2027", "2.º trimestre de 2027"])
        {
            await e.DesplegarYElegirAsync("Periodo", periodo);
            await Escenario.HastaAsync(() => ((ModeloInformes)e.Pagina).Periodo.Nombre.Equals(periodo, StringComparison.OrdinalIgnoreCase) && e.SeLee(periodo), periodo);
        }

        await e.IrAAsync("Facturas");
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura { EsEmitida: true }).First());
        await Escenario.HastaAsync(() => e.SePuedePulsar("Imprimir"));
        await e.PulsarAsync("Imprimir");
        await e.DesplegarYElegirAsync("Impresora", "PDF");
        await e.EscribirAsync("Copias", "2");
        await e.PulsarAsync("Imprimir");
        await Escenario.HastaAsync(() => e.Impresora.Impresos.Count == 1);
        Assert.Equal(("PDF", 2), (e.Impresora.Impresos[0].Impresora, e.Impresora.Impresos[0].Copias));
    }
}

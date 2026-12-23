using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Escritorio.Controles;
using FactuDesk.Escritorio.Modelos;

namespace FactuDesk.Escritorio.Pruebas;

/// <summary>La factura de cada día, de principio a fin, con el ratón y el teclado.</summary>
public class FacturarPruebas
{
    [AvaloniaFact]
    public async Task Primera_factura_con_cliente_nuevo_hasta_imprimirla()
    {
        await using var e = await new Escenario().Estrenado().AbrirAsync();
        Assert.True(e.SeLee("Aún no tienes facturas."));
        await e.PulsarAsync("Crear la primera");
        Assert.True(e.SeLee("¿Para quién es la factura?"));
        e.Captura("20-elegir-cliente-vacio");

        await e.PulsarAsync("Cliente nuevo");
        await e.EscribirAsync("Nombre o razón social", "Cliente Ficticio SL");
        await e.EscribirAsync("NIF", "B1234567");
        await e.PulsarAsync("Guardar");
        Assert.True(e.SeLee("Este NIF no es correcto"), e.Texto);
        e.Captura("21-cliente-nif-mal");
        await e.EscribirAsync("NIF", "b-12345674");
        Assert.True(e.SeLee("El NIF está bien escrito."), e.Texto);
        await e.EscribirAsync("Código postal", "14002");
        Assert.Equal("Córdoba", e.Campo<AutoCompleteBox>("Provincia").Text);
        await e.EscribirAsync("Dirección", "Avenida Imaginaria, 2");
        await e.EscribirAsync("Localidad", "Córdoba");
        await e.PulsarAsync("Este cliente me retiene IRPF");
        e.Captura("22-cliente-nuevo");
        await e.PulsarAsync("Guardar");

        // Una línea: concepto, cantidad con decimales y precio
        Assert.True(e.SeLee("Cliente Ficticio SL"));
        await e.EscribirAsync("Concepto", "Diseño web");
        await e.EscribirAsync("Cantidad", "12,5");
        await e.EscribirAsync("Precio sin IVA", "48");
        Assert.True(e.SeLee("600,00 €"), e.Texto);
        Assert.True(e.SeLee("Retención IRPF 15 %"));
        Assert.True(e.SeLee("636,00 €"), "Total a pagar: 600 + 126 − 90");
        e.Captura("23-editor");

        await e.PulsarAsync("Vista previa y emitir");
        Assert.True(e.SeLee("Tendrá el número F-2027-0001"), e.Texto);
        Assert.True(e.SeLee("Ya no se podrá modificar"));
        e.Captura("24-vista-previa");
        await e.PulsarAsync("Emitir factura");
        await Escenario.HastaAsync(() => e.SeLee("Emitida y guardada: F-2027-0001"));
        await Escenario.HastaAsync(() => e.SeLee("Hacienda: comunicada"));
        e.Captura("25-emitida");
        Assert.True(File.Exists(Assert.Single(Directory.GetFiles(e.En("Facturas", "2027")))));

        await e.PulsarAsync("Imprimir");
        Assert.True(e.SeLee("Impresora de casa"), e.Texto);
        await e.PulsarAsync("Imprimir");
        var (_, impresora, copias, pdf) = Assert.Single(e.Impresora.Impresos);
        Assert.Equal(("Impresora de casa", 1), (impresora, copias));
        var id = e.P.Facturas.Listar(new FiltroFacturas())[0].Id;
        Assert.Equal(e.P.Facturas.PdfOriginal(id), pdf);
        await e.PulsarAsync("Cerrar");

        Assert.True(e.SeLee("Pendiente"));
        Assert.True(e.SeLee("Factura comunicada a Hacienda"), e.Texto);
        e.Captura("26-detalle");
        Assert.Equal(EstadoFactura.Emitida, e.Ver(id).Estado);
        Assert.Equal(636m, e.Ver(id).TotalPagar);
    }

    [AvaloniaFact]
    public async Task Solo_con_el_teclado_y_un_servicio_guardado()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente("Bar La Plaza SL", "B87654323", retiene: false);
        e.Cliente();
        e.Articulo("Mantenimiento mensual", 89.95m);
        await e.AbrirAsync();

        await e.TeclaAsync(Key.N, RawInputModifiers.Control);
        await Escenario.HastaAsync(() => e.SeLee("¿Para quién es la factura?"));
        await e.CalmaAsync();
        Assert.True(e.Campo<TextBox>("¿Para quién es la factura?").IsFocused);
        e.Ventana.KeyTextInput("pla");
        await Escenario.HastaAsync(() => ((ModeloEditor)e.Pagina).RecienteElegido?.Nombre == "Bar La Plaza SL");
        await e.TeclaAsync(Key.Enter);
        await Escenario.HastaAsync(() => e.Visibles<AutoCompleteBox>().Any(a => a.IsKeyboardFocusWithin));

        e.Ventana.KeyTextInput("mant");
        await Escenario.HastaAsync(() => e.Visibles<AutoCompleteBox>().First().IsDropDownOpen);
        await e.TeclaAsync(Key.Down);
        await e.TeclaAsync(Key.Enter);
        await Escenario.HastaAsync(() => e.SeLee("89,95"));
        var editor = (ModeloEditor)e.Pagina;
        Assert.Equal(("Mantenimiento mensual", 89.95m, 1m), (editor.Lineas[0].Descripcion, editor.Lineas[0].Precio, editor.Lineas[0].Cantidad));
        await Escenario.HastaAsync(() => e.Campo<CampoImporte>("Cantidad").IsFocused);
        e.Ventana.KeyTextInput("2");
        Assert.Equal(179.90m, editor.Lineas[0].ALinea().Cantidad * editor.Lineas[0].Precio);

        await e.TeclaAsync(Key.Enter, RawInputModifiers.Control);
        await Escenario.HastaAsync(() => e.Pagina is ModeloVistaPrevia { SePuede: true });
        await e.TeclaAsync(Key.Enter, RawInputModifiers.Control);
        await Escenario.HastaAsync(() => e.SeLee("Emitida y guardada: F-2027-0001"));
        Assert.Equal(217.68m, e.P.Facturas.Listar(new FiltroFacturas())[0].TotalPagar);
    }

    [AvaloniaFact]
    public async Task Con_el_tabulador_se_pasa_de_una_casilla_a_la_siguiente()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente(retiene: false);
        await e.AbrirAsync();
        await e.TeclaAsync(Key.N, RawInputModifiers.Control);
        e.Ventana.KeyTextInput("est");
        await Escenario.HastaAsync(() => ((ModeloEditor)e.Pagina).RecienteElegido is not null);
        await e.TeclaAsync(Key.Enter);
        await Escenario.HastaAsync(() => e.Visibles<AutoCompleteBox>().Any(a => a.IsKeyboardFocusWithin));
        e.Ventana.KeyTextInput("Trabajo desde el teclado");
        await e.TeclaAsync(Key.Tab);
        e.Ventana.KeyTextInput("2");
        await e.TeclaAsync(Key.Tab);
        await e.TeclaAsync(Key.Tab);
        e.Ventana.KeyTextInput("150");
        var linea = ((ModeloEditor)e.Pagina).Lineas[0];
        Assert.Equal(("Trabajo desde el teclado", 2m, 150m), (linea.Descripcion, linea.Cantidad, linea.Precio));
    }

    /// <summary>Escribir rápido es lo que más se nota cada día. La casilla en la que se escribe siempre está a la vista.</summary>
    [AvaloniaFact]
    public async Task Diez_lineas_seguidas_sin_tocar_el_raton()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente(retiene: false);
        await e.AbrirAsync();
        await e.TeclaAsync(Key.N, RawInputModifiers.Control);
        e.Ventana.KeyTextInput("est");
        await Escenario.HastaAsync(() => ((ModeloEditor)e.Pagina).RecienteElegido is not null);
        await e.TeclaAsync(Key.Enter);
        for (var i = 1; i <= 10; i++)
        {
            await Escenario.HastaAsync(() => ((ModeloEditor)e.Pagina).Lineas.Count == i && e.Visibles<AutoCompleteBox>().LastOrDefault()?.IsKeyboardFocusWithin == true);
            e.Ventana.KeyTextInput($"Trabajo {i}");
            await e.TeclaAsync(Key.Tab);
            e.Ventana.KeyTextInput($"{i}");
            await e.TeclaAsync(Key.Tab);
            await e.TeclaAsync(Key.Tab);
            e.Ventana.KeyTextInput("10,5");
            await e.CalmaAsync();
            var casilla = (Control)e.Ventana.FocusManager!.GetFocusedElement()!;
            var sitio = casilla.TranslatePoint(default, e.Ventana)!.Value;
            Assert.InRange(sitio.Y, 0, e.Ventana.Height - casilla.Bounds.Height);
            if (i < 10) await e.TeclaAsync(Key.Enter);
        }

        e.Captura("27-diez-lineas");
        await e.TeclaAsync(Key.Enter, RawInputModifiers.Control);
        await Escenario.HastaAsync(() => e.Pagina is ModeloVistaPrevia { SePuede: true });
        await e.TeclaAsync(Key.Enter, RawInputModifiers.Control);
        await Escenario.HastaAsync(() => e.SeLee("Emitida y guardada: F-2027-0001"));
        Assert.Equal(698.78m, e.P.Facturas.Listar(new FiltroFacturas())[0].TotalPagar); // 55 × 10,50 más el 21 %
    }

    [AvaloniaFact]
    public async Task Intro_en_el_precio_crea_otra_linea_y_las_cuentas_se_calculan()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente(retiene: false);
        await e.AbrirAsync();
        await e.PulsarAsync("Nueva factura");
        await e.PulsarAsync("Estudio Norte SL");
        await e.EscribirAsync("Concepto", "Manuales");
        await e.EscribirAsync("Precio sin IVA", "3*14,95");
        await e.TeclaAsync(Key.Enter);
        var editor = (ModeloEditor)e.Pagina;
        Assert.Equal(2, editor.Lineas.Count);
        Assert.Equal(44.85m, editor.Lineas[0].Precio);
        await Escenario.HastaAsync(() => e.Visibles<AutoCompleteBox>().Last().IsKeyboardFocusWithin);
        e.Ventana.KeyTextInput("Portes");
        await e.EscribirAsync("Precio sin IVA", "10", cual: 1);
        await e.EscribirAsync("Cantidad", "dos", cual: 1);
        Assert.Contains("mal", e.Campo<CampoImporte>("Cantidad", 1).Classes);
        e.Captura("27-cantidad-mal-escrita");
        Assert.Null(editor.Lineas[1].Cantidad); // No vale la de antes: sin corregirlo no se emite
        await e.EscribirAsync("Cantidad", "2", cual: 1);
        Assert.DoesNotContain("mal", e.Campo<CampoImporte>("Cantidad", 1).Classes);
        Assert.True(e.SeLee("64,85 €"), e.Texto);

        // El menú de la línea: el precio con IVA incluido
        await e.PulsarAsync(e.Visibles<Button>(b => Avalonia.Automation.AutomationProperties.GetName(b) == "Más acciones de esta línea").Last());
        await e.PulsarAsync("Escribir el precio con IVA…");
        await e.EscribirAsync("Precio final, con IVA del 21 %", "121");
        Assert.True(e.SeLee("Sin IVA: 100,00 €"), e.Texto);
        await e.PulsarAsync("Usar este precio");
        Assert.Equal(100m, editor.Lineas[1].Precio);
    }

    [AvaloniaFact]
    public async Task Si_falta_algo_no_deja_emitir_y_dice_que()
    {
        await using var e = new Escenario().Estrenado();
        e.P.Clientes.Guardar(new Cliente { Tipo = TipoCliente.Empresa, Nombre = "Sin Papeles SL" });
        await e.AbrirAsync();
        await e.PulsarAsync("Nueva factura");
        await e.PulsarAsync("Sin Papeles SL");
        Assert.True(e.SeLee("Sin su NIF no podrás emitir"), e.Texto);
        await e.EscribirAsync("Concepto", "Trabajo");
        await e.PulsarAsync("Vista previa y emitir");
        await Escenario.HastaAsync(() => e.Pagina is ModeloVistaPrevia { Revisado: true });
        Assert.False(e.SePuedePulsar("Emitir factura"));
        Assert.True(e.SeLee("NIF"), e.Texto);
        e.Captura("28-no-se-puede-emitir");
        Assert.Empty(e.P.Facturas.Listar(new FiltroFacturas()));

        // Cada pega lleva a donde se arregla: primero la ficha del cliente, después la línea sin precio
        await e.PulsarAsync("Abrir su ficha");
        await e.EscribirAsync("NIF", "B87654323");
        await e.EscribirAsync("Dirección", "C/ Ficticia, 9");
        await e.EscribirAsync("Código postal", "14001");
        await e.EscribirAsync("Localidad", "Córdoba");
        await e.PulsarAsync("Guardar");
        Assert.False(e.SePuedePulsar("Abrir su ficha"), e.Texto);
        await e.PulsarAsync("Volver y corregirlo");
        Assert.Equal("Trabajo", Assert.IsType<ModeloEditor>(e.Pagina).Lineas[0].Descripcion);
        await e.EscribirAsync("Precio sin IVA", "80");
        await e.PulsarAsync("Vista previa y emitir");
        await e.PulsarAsync("Emitir factura");
        await Escenario.HastaAsync(() => e.SeLee("Emitida y guardada: F-2027-0001"));
    }

    [AvaloniaFact]
    public async Task Un_cierre_inesperado_no_pierde_lo_escrito()
    {
        var carpeta = Path.Combine(Path.GetTempPath(), "factudesk-ui-" + Guid.NewGuid().ToString("N"));
        try
        {
            await using (var e = new Escenario(carpeta: carpeta).Estrenado())
            {
                e.Cliente();
                await e.AbrirAsync();
                await e.PulsarAsync("Nueva factura");
                await e.PulsarAsync("Estudio Norte SL");
                await e.EscribirAsync("Concepto", "Trabajo a medias");
                await e.EscribirAsync("Precio sin IVA", "75");
                await Escenario.HastaAsync(() => ((ModeloEditor)e.Pagina).Guardado.Length > 0); // Se guarda solo, sin pulsar nada
            } // Aquí se va la luz

            await using var despues = await new Escenario(carpeta: carpeta).AbrirAsync();
            Assert.True(despues.SeLee("Tienes una factura sin terminar para Estudio Norte SL"), despues.Texto);
            await despues.PulsarAsync("Continuar");
            var editor = Assert.IsType<ModeloEditor>(despues.Pagina);
            Assert.Equal(("Trabajo a medias", 75m), (editor.Lineas[0].Descripcion, editor.Lineas[0].Precio));
        }
        finally
        {
            Directory.Delete(carpeta, recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task Al_irse_a_otra_seccion_el_borrador_se_queda_guardado()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente();
        await e.AbrirAsync();
        await e.PulsarAsync("Nueva factura");
        await e.PulsarAsync("Estudio Norte SL");
        await e.EscribirAsync("Concepto", "Esto no se pierde");
        await e.IrAAsync("Clientes");
        Assert.IsType<ModeloClientes>(e.Pagina);
        await e.IrAAsync("Facturas");
        await e.PulsarAsync("Borradores 1");
        await Escenario.HastaAsync(() => ((ModeloFacturas)e.Pagina).Filas.Count == 1);
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura).Single());
        Assert.Equal("Esto no se pierde", Assert.IsType<ModeloEditor>(e.Pagina).Lineas[0].Descripcion);
        await e.PulsarAsync("Descartar");
        Assert.Empty(e.P.Facturas.Listar(new FiltroFacturas { Vista = VistaFacturas.Borradores }));
        Assert.Single(e.P.Facturas.Listar(new FiltroFacturas { Vista = VistaFacturas.Descartadas }));
    }

    [AvaloniaFact]
    public async Task Sin_conexion_se_factura_igual_y_se_comunica_al_volver()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente();
        e.Aeat.SinConexion = true;
        await e.AbrirAsync();
        await e.PulsarAsync("Nueva factura");
        await e.PulsarAsync("Estudio Norte SL");
        await e.EscribirAsync("Concepto", "Sin red");
        await e.EscribirAsync("Precio sin IVA", "100");
        await e.PulsarAsync("Vista previa y emitir");
        await e.PulsarAsync("Emitir factura");
        await Escenario.HastaAsync(() => e.SeLee("no hay conexión. La comunicaremos en cuanto vuelva"));
        await e.PulsarAsync("Cerrar");
        await Escenario.HastaAsync(() => e.SeLee("1 por comunicar"));
        e.Captura("29-sin-conexion");
        e.Aeat.SinConexion = false;
        e.Reloj.Ahora = e.Reloj.Ahora.AddHours(2);
        e.P.Fondo.Avisar();
        await Escenario.HastaAsync(() => e.SeLee("Hacienda al día"));
        Assert.Single(e.Aeat.Registro);
    }

    [AvaloniaFact]
    public async Task Si_Hacienda_contesta_mientras_se_carga_la_pantalla_la_novedad_no_se_pierde()
    {
        await using var e = new Escenario().Estrenado();
        var id = e.Factura(e.Cliente(), 100);
        e.P.Configuracion.Cambiar(p => p.CertificadoHuella = null); // De momento no se comunica
        await e.AbrirAsync();
        var detalle = new ModeloDetalleFactura(e.P, e.M, id);
        await e.M.IrAsync(detalle);
        Assert.Contains(detalle.Historial, h => h.Texto.StartsWith("Esperando", StringComparison.Ordinal));
        e.P.Configuracion.Cambiar(p => p.CertificadoHuella = "ana");
        detalle.Ocupado = true; // Está cargando
        await e.P.Fondo.UnaVueltaAsync(TestContext.Current.CancellationToken);
        await e.ComunicadoAsync(esperarPantalla: false);
        Assert.DoesNotContain(detalle.Historial, h => h.Texto.Contains("comunicada", StringComparison.Ordinal));
        detalle.Ocupado = false;
        await Escenario.HastaAsync(() => detalle.Historial.Any(h => h.Texto == "Factura comunicada a Hacienda"));
    }

    [AvaloniaFact]
    public async Task Hacer_otra_igual_desde_la_lista()
    {
        await using var e = new Escenario().Estrenado();
        e.Factura(e.Cliente(), 320, "Mantenimiento de enero");
        await e.AbrirAsync();
        await e.IrAAsync("Facturas");
        await e.PulsarAsync("Más acciones");
        e.Captura("30-menu-de-fila");
        await e.PulsarAsync("Hacer otra igual");
        var editor = Assert.IsType<ModeloEditor>(e.Pagina);
        Assert.Equal(("Mantenimiento de enero", 320m), (editor.Lineas[0].Descripcion, editor.Lineas[0].Precio));
        await e.PulsarAsync("Vista previa y emitir");
        await e.PulsarAsync("Emitir factura");
        await Escenario.HastaAsync(() => e.SeLee("F-2027-0002"));
        Assert.Equal(2, e.P.Facturas.Listar(new FiltroFacturas()).Count);
    }
}

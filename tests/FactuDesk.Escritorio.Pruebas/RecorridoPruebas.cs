using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using FactuDesk.Aplicacion.Cobros;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Correo;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Escritorio.Modelos;

namespace FactuDesk.Escritorio.Pruebas;

/// <summary>De un sitio a otro del programa, con el ratón y con el teclado, y qué se dice cuando algo no sale bien.</summary>
public class RecorridoPruebas
{
    [AvaloniaFact]
    public async Task Desde_Inicio_se_llega_a_lo_que_se_ve()
    {
        await using var e = await Muestrario.ConMedioAnoAsync();
        await e.AbrirAsync();
        await e.PulsarAsync("Facturado en 2027");
        await Escenario.HastaAsync(() => e.Pagina is ModeloInformes);
        await e.IrAAsync("Inicio");
        await e.PulsarAsync("Pendiente de cobro");
        await Escenario.HastaAsync(() => e.Pagina is ModeloFacturas { Vista: VistaFacturas.Pendientes } && e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura).Count() == 4);
        await e.IrAAsync("Inicio");
        await e.PulsarAsync("Cobrado en 2027");
        await Escenario.HastaAsync(() => e.Pagina is ModeloInformes { Clase: ClaseInforme.Cobros, Cargado: true } i && i.Periodo.Nombre == "Año 2027");
        await e.IrAAsync("Inicio");
        await e.PulsarAsync("Ver todas");
        await Escenario.HastaAsync(() => e.Pagina is ModeloFacturas { Vista: VistaFacturas.Todas });
        await e.IrAAsync("Inicio");
        await e.PulsarAsync(e.Visibles<Control>(c => c is Button or ListBoxItem && c.DataContext is FilaFactura { Numero: "F-2027-0011" }).First());
        await Escenario.HastaAsync(() => e.Pagina is ModeloDetalleFactura);
        await e.PulsarAsync("Estudio Norte SL");
        await Escenario.HastaAsync(() => e.Pagina is ModeloFichaCliente);
        await e.TeclaAsync(Key.Escape);
        await Escenario.HastaAsync(() => e.Pagina is ModeloDetalleFactura);
    }

    /// <summary>En enero, el año nuevo está vacío. Lo de diciembre se sigue debiendo, se sigue buscando y se cobra.</summary>
    [AvaloniaFact]
    public async Task El_cambio_de_anio_no_esconde_lo_de_diciembre()
    {
        await using var e = new Escenario(fecha: "2026-12-10").Estrenado();
        var norte = e.Cliente(retiene: false);
        e.Factura(norte, 100, "Mesa de pino", vence: 15);
        var silla = e.Factura(norte, 50, "Silla");
        e.Reloj.Poner("2027-01-08");
        e.P.Cobros.Registrar(new PeticionCobro(Guid.NewGuid(), silla, 60.50m, e.Reloj.Hoy, null), confirmado: true);
        await e.AbrirAsync();
        await e.IrAAsync("Facturas");
        await Escenario.HastaAsync(() => e.SeLee("Aún no hay facturas de 2027."));
        Assert.False(e.SePuedePulsar("Crear la primera"));
        Assert.True(e.SePuedePulsar("Ver 2 facturas de otros años"));
        e.Captura("44-enero");
        var m = (ModeloFacturas)e.Pagina;
        await e.PulsarAsync("Vencidas 1");
        await Escenario.HastaAsync(() => m.Filas is [{ Numero: "F-2026-0001" }]);
        Assert.DoesNotContain(e.Visibles<ComboBox>(), c => AutomationProperties.GetName(c) == "Año"); // Aquí no se elige: no cuenta
        await e.PulsarAsync("Pendientes 1");
        await e.PulsarAsync("Cobradas");
        await Escenario.HastaAsync(() => e.SeLee("No hay facturas de 2027 cobradas."));

        await e.PulsarAsync("Todas");
        await e.EscribirAsync("Buscar facturas", "mesa");
        await Escenario.HastaAsync(() => e.SeLee("No hay nada con «mesa» en 2027."));
        Assert.False(e.SePuedePulsar("Es de mi programa anterior y la quiero corregir"));
        await e.PulsarAsync("Ver 1 factura de otros años");
        await Escenario.HastaAsync(() => m.Filas is [{ Numero: "F-2026-0001" }]);
        await e.EscribirAsync("Buscar facturas", "armario");
        await Escenario.HastaAsync(() => e.SePuedePulsar("Es de mi programa anterior y la quiero corregir"));

        // Lo cobrado este año se ve cobro a cobro, aunque la factura sea del anterior
        await e.IrAAsync("Inicio");
        await e.PulsarAsync("Cobrado en 2027");
        await Escenario.HastaAsync(() => e.Pagina is ModeloInformes { Clase: ClaseInforme.Cobros } && e.SeLee("F-2026-0002") && e.SeLee("60,50"));
    }

    /// <summary>El cliente ya había pagado y devuelve una parte: Inicio lo recuerda hasta que se le da su dinero.</summary>
    [AvaloniaFact]
    public async Task Lo_que_hay_que_devolver_no_se_olvida()
    {
        await using var e = new Escenario().Estrenado();
        var pagada = e.Factura(e.Cliente(retiene: false), 100);
        e.P.Cobros.Registrar(new PeticionCobro(Guid.NewGuid(), pagada, 121, e.Reloj.Hoy, null), confirmado: true);
        var abono = e.P.Correcciones.PrepararRectificativa(pagada, Dominio.Correcciones.QueHaPasado.DevolucionODescuento, "Devuelve una parte");
        abono = e.P.Facturas.Guardar(abono with { Lineas = [e.Linea("Devuelto", -1, 20)] });
        e.P.Facturas.Emitir(abono.Id, abono.Revision);
        await e.AbrirAsync();
        await e.IrAAsync("Facturas");
        await e.PulsarAsync("A devolver 1");
        await Escenario.HastaAsync(() => e.Pagina is ModeloFacturas { Filas: [{ Numero: "R-2027-0001" }] });
        e.Captura("45-a-devolver");
        await e.IrAAsync("Inicio");
        await e.CalmaAsync();
        if (e.SePuedePulsar("Ver más avisos")) await e.PulsarAsync("Ver más avisos");
        await Escenario.HastaAsync(() => e.SeLee("Tienes que devolver 24,20 € a Estudio Norte SL."));
        e.Captura("46-aviso-devolver");
        await e.PulsarAsync("Ver la factura");
        await Escenario.HastaAsync(() => e.Pagina is ModeloDetalleFactura && e.SeLee("R-2027-0001"));
        await e.PulsarAsync("Registrar devolución");
        e.Captura("47-devolucion");
        await e.PulsarAsync("Registrar");
        await Escenario.HastaAsync(() => e.P.Cobros.Pendiente(abono.Id) == 0);
        await e.IrAAsync("Facturas");
        await Escenario.HastaAsync(() => e.Pagina is ModeloFacturas { Filas.Count: 2 });
        Assert.False(e.SePuedePulsar("A devolver 1") || e.SePuedePulsar("A devolver")); // Ya no hace falta
    }

    [AvaloniaFact]
    public async Task Los_atajos_y_la_ayuda_de_cada_pantalla()
    {
        await using var e = await Muestrario.ConMedioAnoAsync();
        await e.AbrirAsync();
        foreach (var seccion in (string[])["Inicio", "Facturas", "Clientes", "Presupuestos", "Productos y servicios", "Informes", "Configuración"])
        {
            await e.IrAAsync(seccion);
            await e.TeclaAsync(Key.F1);
            await Escenario.HastaAsync(() => e.M.HayDialogo, $"F1 en {seccion}");
            await e.TeclaAsync(Key.Escape);
            await Escenario.HastaAsync(() => !e.M.HayDialogo);
        }

        await e.TeclaAsync(Key.B, RawInputModifiers.Control); // Desde Configuración, a buscar una factura
        await Escenario.HastaAsync(() => e.Pagina is ModeloFacturas && e.Campo<TextBox>("Buscar facturas").IsFocused);
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura { Numero: "F-2027-0001" }).First());
        await Escenario.HastaAsync(() => e.Pagina is ModeloDetalleFactura && e.SePuedePulsar("Imprimir"));
        await e.TeclaAsync(Key.P, RawInputModifiers.Control);
        await e.PulsarAsync("Imprimir");
        await Escenario.HastaAsync(() => e.Impresora.Impresos.Count == 1);

        // Elegir cliente con las flechas
        await e.TeclaAsync(Key.N, RawInputModifiers.Control);
        await Escenario.HastaAsync(() => e.Pagina is ModeloEditor { Recientes.Count: > 2 });
        var editor = (ModeloEditor)e.Pagina;
        await e.TeclaAsync(Key.Down);
        await e.TeclaAsync(Key.Down);
        await e.TeclaAsync(Key.Up);
        await e.TeclaAsync(Key.Down);
        var elegido = editor.RecienteElegido!;
        Assert.Equal(elegido, editor.Recientes[editor.Recientes.ToList().IndexOf(elegido)]);
        await e.TeclaAsync(Key.Enter);
        await Escenario.HastaAsync(() => editor.Cliente?.Nombre == elegido.Nombre);
    }

    [AvaloniaFact]
    public async Task La_nota_interna_se_guarda_sola_y_no_sale_en_la_factura()
    {
        await using var e = new Escenario().Estrenado();
        var id = e.Factura(e.Cliente(), 100);
        await e.AbrirAsync();
        await e.IrAAsync("Facturas");
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura).Single());
        await Escenario.HastaAsync(() => e.SePuedePulsar("Imprimir"));
        await e.EscribirAsync("Nota interna", "Paga siempre tarde");
        await e.Pagina.PonerAlDiaAsync(); // Hacienda contesta mientras se escribe
        Assert.Equal("Paga siempre tarde", e.Campo<TextBox>("Nota interna").Text);
        await e.IrAAsync("Clientes");
        await Escenario.HastaAsync(() => e.Ver(id).NotaInterna == "Paga siempre tarde");
        using var pdf = UglyToad.PdfPig.PdfDocument.Open(e.P.Facturas.PdfOriginal(id)!);
        Assert.DoesNotContain("tarde", string.Concat(pdf.GetPage(1).Letters.Select(l => l.Value)), StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task Correo_textos_propios_y_quitar_la_cuenta()
    {
        await using var e = new Escenario().Estrenado();
        var id = e.Factura(e.Cliente(email: "norte@ejemplo.example"), 100);
        await e.AbrirAsync();
        await e.IrAAsync("Configuración");
        await e.PulsarAsync("Correo");
        await e.PulsarAsync("Conectar mi correo");
        await e.EscribirAsync("Tu correo", "direccion.inventada@icloud.com");
        Assert.True(e.SeLee("contraseña"), e.Texto);
        await e.EscribirAsync("Contraseña", "abcd-efgh-ijkl-mnop");
        e.Correo.Falla = new CorreoException("El servidor no acepta esa contraseña.");
        await e.PulsarAsync("Probar y guardar");
        Assert.True(e.SeLee("El servidor no acepta esa contraseña"), e.Texto);
        Assert.False(File.Exists(e.En("datos", "secretos.dat")) && e.P.Correo.Cuenta() is not null);
        e.Correo.Falla = null;
        await e.PulsarAsync("Probar y guardar");
        await Escenario.HastaAsync(() => e.SePuedePulsar("Quitar"));

        await e.EscribirAsync("Asunto de las facturas", "");
        await e.PulsarAsync("Guardar los textos");
        Assert.True(e.SeLee("El asunto no puede quedar en blanco"), e.Texto);
        await e.EscribirAsync("Asunto de las facturas", "Tu factura {numero} de {importe}");
        await e.PulsarAsync("Guardar los textos");
        await Escenario.HastaAsync(() => e.SeLee("Textos guardados"));
        e.Captura("B0-correo");
        Assert.Equal("Tu factura F-2027-0001 de 106,00 €", e.P.Correo.PrepararFactura(id).Asunto.Replace('\u00A0', ' '));
        await e.PulsarAsync("Volver a los de siempre");
        await e.PulsarAsync("Guardar los textos");
        await e.PulsarAsync("Quitar");
        await Escenario.HastaAsync(() => e.SeLee("Cuenta quitada, y su contraseña borrada"));
        Assert.Null(e.P.Correo.Cuenta());
    }

    [AvaloniaFact]
    public async Task Comunicar_con_Hacienda_a_mano_dice_que_ha_pasado()
    {
        await using var e = new Escenario().Estrenado();
        e.Aeat.SinConexion = true;
        e.Factura(e.Cliente(), 100);
        await e.AbrirAsync();
        await Escenario.HastaAsync(() => e.SeLeeEntero("Sin conexión") && e.SeLeeEntero("1 por comunicar"));
        await e.PulsarAsync("Estado con Hacienda: Sin conexión · 1 por comunicar");
        await Escenario.HastaAsync(() => e.Pagina is ModeloHacienda);
        await e.PulsarAsync("Comunicar ahora");
        await Escenario.HastaAsync(() => e.SeLee("No hemos podido hablar con Hacienda"));
        e.Captura("B1-hacienda-sin-conexion");
        e.Aeat.SinConexion = false;
        e.Aeat.CodigoHttp = System.Net.HttpStatusCode.Forbidden; // Ahora sí hay conexión, pero no admite el certificado: esperar no lo arregla
        await e.PulsarAsync("Comunicar ahora");
        await Escenario.HastaAsync(() => e.SeLeeEntero("Hacienda no lo admite") && e.SeLeeEntero("1 por comunicar") && !e.SeLee("Sin conexión"));
        e.Captura("B2-hacienda-no-lo-admite");
        e.Aeat.CodigoHttp = null;
        await e.PulsarAsync("Comunicar ahora");
        await Escenario.HastaAsync(() => e.SeLee("1 factura comunicada") && e.SeLee("Hacienda al día"));
        await e.PulsarAsync("Cómo conseguirlo");
        await Escenario.HastaAsync(() => e.M.HayDialogo);
        await e.TeclaAsync(Key.Escape);
    }

    /// <summary>Cuántas faltan por comunicar se ve mientras quede alguna, aunque haya otro aviso (Orden HAC/1177/2024, art. 16.4). Y lo que ya se corrigió no se vuelve a pedir.</summary>
    [AvaloniaFact]
    public async Task Abajo_a_la_izquierda_se_lee_siempre_cuantas_faltan_por_comunicar()
    {
        await using var e = new Escenario().Estrenado();
        e.Aeat.FueraDelCenso.Add("12345678Z");
        var marta = e.Cliente("Marta Gil Pérez", "12345678Z", TipoCliente.Particular);
        var id = e.Factura(marta, 100);
        await e.AbrirAsync();
        await Escenario.HastaAsync(() => e.SeLeeEntero("1 por revisar") && !e.SeLee("por comunicar"));

        e.Aeat.SinConexion = true;
        e.P.Clientes.Guardar(marta with { IdNumero = "87654321X" });
        for (var i = 0; i < 12; i++) e.Factura(e.P.Clientes.Listar(new FiltroClientes()).Count == 1 ? e.Cliente() : e.P.Clientes.Obtener(marta.Id)!, 100);
        e.M.Refrescar();
        await e.CalmaAsync();
        Assert.True(e.SeLeeEntero("1 por revisar") && e.SeLeeEntero("12 por comunicar"), e.Texto);
        e.Captura("B3-por-revisar-y-por-comunicar");
        await e.IrAAsync("Configuración");
        Assert.True(e.SeLee("1 por revisar · 12 por comunicar"), e.Texto);

        // Se corrige: ya no hay nada que revisar, solo que enviar
        await e.IrAAsync("Clientes");
        e.P.Facturas.Emitir(e.P.Correcciones.PrepararRectificativa(id, QueHaPasado.DatosDelCliente, "").Id, 1);
        e.M.Refrescar();
        await e.CalmaAsync();
        Assert.True(e.SeLeeEntero("13 por comunicar") && !e.SeLee("por revisar"), e.Texto);
        e.Aeat.SinConexion = false;
        await e.PulsarAsync("Estado con Hacienda: 13 por comunicar");
        await e.PulsarAsync("Comunicar ahora");
        await Escenario.HastaAsync(() => e.SeLeeEntero("Hacienda al día"));
        await e.M.IrAsync(new ModeloDetalleFactura(e.P, e.M, id));
        Assert.True(e.SeLee("Corregida por la R-2027-0001") && !e.SeLee("Hacienda no encuentra a tu cliente"), e.Texto);
        await e.IrAAsync("Inicio");
        Assert.False(e.SeLee("Hacienda pide revisar"), e.Texto);
    }

    [AvaloniaFact]
    public async Task Sin_hoja_de_recuperacion_se_puede_seguir_pero_se_avisa_siempre()
    {
        await using var e = new Escenario().Estrenado();
        e.P.Configuracion.Cambiar(p => p.HojaComprobada = false);
        await e.AbrirAsync();
        await Escenario.HastaAsync(() => e.SeLee("Aún no has guardado tu hoja de recuperación"));
        await e.PulsarAsync("Imprimirla");
        await Escenario.HastaAsync(() => e.Pagina is ModeloCopias);
        e.Archivos.Respuestas.Enqueue(e.En("hojas.pdf"));
        await e.PulsarAsync("No tengo impresora");
        await Escenario.HastaAsync(() => File.Exists(e.En("hojas.pdf")) && e.SeLee("Coge una de las hojas"));
        using var pdf = UglyToad.PdfPig.PdfDocument.Open(e.En("hojas.pdf"));
        Assert.Equal(2, pdf.NumberOfPages);
    }

    [AvaloniaFact]
    public async Task Lo_inesperado_se_dice_en_cristiano_y_se_apunta_sin_datos_personales()
    {
        await using var e = new Escenario().Estrenado();
        e.Factura(e.Cliente(), 100);
        await e.AbrirAsync();
        await e.IrAAsync("Facturas");
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura).Single());
        await Escenario.HastaAsync(() => e.SePuedePulsar("Imprimir"));
        e.Impresora.Falla = new InvalidOperationException("Fallo raro con Estudio Norte SL, B12345674, ana@ejemplo.example");
        await e.PulsarAsync("Imprimir");
        await e.PulsarAsync("Imprimir");
        await Escenario.HastaAsync(() => e.SeLee("Algo no ha ido bien"));
        e.Captura("B2-inesperado");
        var registro = string.Concat(Directory.GetFiles(e.En("datos", "registros")).Select(File.ReadAllText));
        Assert.Contains("InvalidOperationException", registro, StringComparison.Ordinal);
        foreach (var dato in (string[])["B12345674", "ana@ejemplo.example"]) Assert.DoesNotContain(dato, registro, StringComparison.Ordinal);

        e.Impresora.Falla = null; // Y se puede seguir
        await e.PulsarAsync("Imprimir");
        await Escenario.HastaAsync(() => e.Impresora.Impresos.Count == 1);
    }

    [AvaloniaFact]
    public async Task Al_emitir_se_puede_abrir_y_enviar_desde_el_mismo_sitio()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente(email: "norte@ejemplo.example");
        await e.AbrirAsync();
        await e.TeclaAsync(Key.N, RawInputModifiers.Control);
        await e.PulsarAsync("Estudio Norte SL");
        await e.EscribirAsync("Concepto", "Trabajo");
        await e.EscribirAsync("Precio sin IVA", "100");
        await e.PulsarAsync("Vista previa y emitir");
        await e.PulsarAsync("Seguir editando");
        await Escenario.HastaAsync(() => e.Pagina is ModeloEditor);
        await e.PulsarAsync("Vista previa y emitir");
        await e.PulsarAsync("Emitir factura");
        await Escenario.HastaAsync(() => e.SeLee("Emitida y guardada"));
        await e.PulsarAsync("Abrir PDF");
        await Escenario.HastaAsync(() => e.Escritorio.Abiertos.Count == 1);
        await e.PulsarAsync("Enviar por correo");
        await e.PulsarAsync("Abrir en mi programa de correo");
        await Escenario.HastaAsync(() => e.Escritorio.Correos.Count == 1);
    }
}

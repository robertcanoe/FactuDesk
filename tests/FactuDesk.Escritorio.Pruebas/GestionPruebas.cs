using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Presupuestos;
using FactuDesk.Escritorio.Modelos;
using FactuDesk.Fiscal.Verifactu.Pruebas;

namespace FactuDesk.Escritorio.Pruebas;

/// <summary>Lo que pasa después de la factura: cobrarla, corregirla y enviarla. Y los presupuestos.</summary>
public class GestionPruebas
{
    private static async Task AbrirFacturaAsync(Escenario e, string numero)
    {
        await e.IrAAsync("Facturas");
        await e.ComunicadoAsync();
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura f && f.Numero == numero).Single());
        Assert.Equal(numero, e.Pagina.Titulo);
    }

    [AvaloniaFact]
    public async Task Cobrar_una_parte_despues_el_resto_y_anular_un_cobro_equivocado()
    {
        await using var e = new Escenario().Estrenado();
        var id = e.Factura(e.Cliente(retiene: false), 400);
        await e.AbrirAsync();
        await e.ComunicadoAsync();
        await e.PulsarAsync("Pendiente de cobro");
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura).Single());
        await e.PulsarAsync("Registrar cobro");
        Assert.True(e.SeLee("Pendiente: 484,00 €"), e.Texto);
        await e.EscribirAsync("Importe", "300");
        Assert.True(e.SeLee("184,00 €"), e.Texto);
        e.Captura("31-cobro-parcial");
        await e.PulsarAsync("Registrar");
        await Escenario.HastaAsync(() => e.SeLee("Parcial"));
        Assert.Equal(184m, e.P.Cobros.Pendiente(id));

        await e.PulsarAsync("Registrar cobro");
        await e.EscribirAsync("Importe", "500");
        Assert.True(e.SeLee("Es más de lo que se debe"), e.Texto);
        e.Captura("32-cobro-de-mas");
        await e.EscribirAsync("Importe", "184");
        await e.PulsarAsync("Efectivo");
        await e.PulsarAsync("Registrar");
        await Escenario.HastaAsync(() => e.SeLee("Cobrada"));
        Assert.Equal(0m, e.P.Cobros.Pendiente(id));

        await e.PulsarAsync("Anular este cobro");
        Assert.False(e.SePuedePulsar("Anular el cobro"));
        await e.EscribirAsync("¿Por qué se anula?", "Era de otra factura");
        await e.PulsarAsync("Anular el cobro");
        await Escenario.HastaAsync(() => e.SeLee("Anulado: Era de otra factura"));
        e.Captura("33-cobro-anulado");
        Assert.Equal(300m, e.P.Cobros.Pendiente(id));
    }

    [AvaloniaFact]
    public async Task Corregir_por_una_devolucion_hace_un_abono_enlazado()
    {
        await using var e = new Escenario().Estrenado();
        var id = e.Factura(e.Cliente(retiene: false), 400, "Carteles");
        await e.AbrirAsync();
        await AbrirFacturaAsync(e, "F-2027-0001");
        await e.PulsarAsync("Más acciones");
        await e.PulsarAsync("Corregir…");
        await e.PulsarAsync("El cliente devuelve algo, le hago un descuento o se cancela");
        Assert.True(e.SeLee("R-2027-0001"), e.Texto);
        await e.EscribirAsync("Explícalo en pocas palabras", "Devuelve la mitad");
        e.Captura("34-corregir");
        await e.PulsarAsync("Continuar");
        var editor = Assert.IsType<ModeloEditor>(e.Pagina);
        Assert.True(e.SeLee("Deja solo lo que se devuelve"), e.Texto);
        await e.EscribirAsync("Cantidad", "-0,5");
        e.Captura("35-abono");
        await e.PulsarAsync("Vista previa y emitir");
        await e.PulsarAsync("Emitir factura rectificativa");
        await Escenario.HastaAsync(() => e.SeLee("Emitida y guardada: R-2027-0001"));
        await e.PulsarAsync("Cerrar");
        Assert.True(e.SeLee("Corrige a la F-2027-0001"), e.Texto);
        await e.PulsarAsync("Corrige a la F-2027-0001");
        Assert.True(e.SeLee("Corregida por la R-2027-0001"), e.Texto);
        Assert.Equal(242m, e.P.Cobros.Pendiente(id));
        Assert.Equal("Carteles", editor.Lineas[0].Descripcion);
    }

    /// <summary>Se cancela el trabajo entero: se devuelve también lo que se pagó por cuenta del cliente.</summary>
    [AvaloniaFact]
    public async Task Devolverlo_todo_incluye_el_suplido()
    {
        await using var e = new Escenario().Estrenado();
        var f = e.P.Facturas.Guardar(e.P.Facturas.NuevaPara(e.Cliente(retiene: false).Id) with
        {
            Lineas = [e.Linea("Alta en el registro", 1, 100), new() { Clase = Dominio.Documentos.ClaseLinea.Suplido, Descripcion = "Tasa del registro", Importe = 45.30m }],
        });
        e.P.Facturas.Emitir(f.Id, f.Revision);
        await e.AbrirAsync();
        await AbrirFacturaAsync(e, "F-2027-0001");
        await e.PulsarAsync("Más acciones");
        await e.PulsarAsync("Corregir…");
        await e.PulsarAsync("El cliente devuelve algo, le hago un descuento o se cancela");
        await e.EscribirAsync("Explícalo en pocas palabras", "Se cancela");
        await e.PulsarAsync("Continuar");
        await Escenario.HastaAsync(() => e.Pagina is ModeloEditor { EsRectificativa: true });
        Assert.Equal("−45,30", e.Campo<TextBox>("Importe pagado").Text);
        e.Captura("35-abono-suplido");
        await e.PulsarAsync("Vista previa y emitir");
        e.Captura("35-abono-suplido-previa");
        await e.PulsarAsync("Emitir factura rectificativa");
        await Escenario.HastaAsync(() => e.SeLee("Emitida y guardada: R-2027-0001"));
        Assert.Equal([(-166.30m, 0m), (166.30m, 0m)], e.P.Facturas.Listar(new FiltroFacturas()).OrderBy(x => x.TotalPagar).Select(x => (x.TotalPagar, x.Pendiente)));
    }

    /// <summary>Un precio y un IVA equivocados se corrigen igual, pero a Hacienda se le comunican con claves distintas. El programa no pregunta por ellas.</summary>
    [AvaloniaTheory]
    [InlineData("Puse mal el precio, la cantidad u otro dato", "R4", "Error en los datos de la factura")]
    [InlineData("Puse un IVA que no era", "R1", "Error en el IVA")]
    public async Task Corregir_un_importe_sustituye_la_factura(string respuesta, string clave, string motivo)
    {
        await using var e = new Escenario().Estrenado();
        var id = e.Factura(e.Cliente(retiene: false), 400, "Carteles");
        await e.AbrirAsync();
        await AbrirFacturaAsync(e, "F-2027-0001");
        await e.PulsarAsync("Más acciones");
        await e.PulsarAsync("Corregir…");
        await e.PulsarAsync(respuesta);
        e.Captura($"34-corregir-{clave}");
        await e.PulsarAsync("Continuar");
        await Escenario.HastaAsync(() => e.Pagina is ModeloEditor { EsRectificativa: true });
        if (clave == "R1") await e.DesplegarYElegirAsync("IVA", "IVA 10 %");
        else await e.EscribirAsync("Precio sin IVA", "300");
        await e.PulsarAsync("Vista previa y emitir");
        await e.PulsarAsync("Emitir factura rectificativa");
        await Escenario.HastaAsync(() => e.SeLee("Emitida y guardada: R-2027-0001") && e.Aeat.Registro.Count == 2);
        var nueva = e.P.Facturas.Listar(new FiltroFacturas()).Single(f => f.NumSerie == "R-2027-0001");
        Assert.Equal((clave == "R1" ? 440m : 363m, motivo), (nueva.TotalFactura, e.Ver(nueva.Id).MotivoRectificacion));
        var xml = e.Aeat.Registro.Single(r => r.Key.Num == "R-2027-0001").Value.Xml;
        Assert.Equal((clave, "S", "F-2027-0001"), (xml.Valor("TipoFactura"), xml.Valor("TipoRectificativa"), xml.Valor("FacturasRectificadas/IDFacturaRectificada/NumSerieFactura")));
        Assert.Equal(0m, e.P.Cobros.Pendiente(id));
    }

    [AvaloniaFact]
    public async Task Anular_solo_si_el_cliente_no_la_tiene()
    {
        await using var e = new Escenario().Estrenado();
        var id = e.Factura(e.Cliente(), 100);
        await e.AbrirAsync();
        await AbrirFacturaAsync(e, "F-2027-0001");
        await e.PulsarAsync("Más acciones");
        await e.PulsarAsync("Corregir…");
        await e.PulsarAsync("No me paga o está en concurso de acreedores");
        Assert.True(e.SeLee("Habla con tu asesor"), e.Texto);
        Assert.False(e.SePuedePulsar("Continuar"));
        await e.PulsarAsync("Esta factura no debió existir y el cliente no la tiene");
        Assert.False(e.SePuedePulsar("Anular la factura"));
        await e.EscribirAsync("Explícalo en pocas palabras", "Se hizo dos veces");
        await e.PulsarAsync("Anular la factura");
        await Escenario.HastaAsync(() => e.SeLee("Anulada: Se hizo dos veces"));
        await Escenario.HastaAsync(() => e.SeLee("Anulación comunicada a Hacienda"));
        e.Captura("36-anulada");
        Assert.Equal(EstadoFactura.Anulada, e.Ver(id).Estado);
        Assert.False(e.SePuedePulsar("Registrar cobro"));
    }

    [AvaloniaFact]
    public async Task Hacienda_no_conoce_al_cliente_y_el_nif_es_correcto()
    {
        await using var e = new Escenario().Estrenado();
        e.Aeat.FueraDelCenso.Add("12345678Z");
        e.Factura(e.Cliente("Marta Gil Pérez", "12345678Z", TipoCliente.Particular), 100);
        await e.AbrirAsync();
        await Escenario.HastaAsync(() => e.SeLee("1 por revisar"));
        await e.IrAAsync("Inicio");
        await e.PulsarAsync("Ver qué pasa");
        await e.PulsarAsync("Rechazada");
        Assert.True(e.SeLee("F-2027-0001"), e.Texto);
        e.Captura("37-hacienda-rechaza");
        await e.PulsarAsync("El NIF es correcto");
        await Escenario.HastaAsync(() => e.SeLee("Hacienda aún no tiene a tu cliente en su censo"));
        Assert.Equal(2, e.Aeat.Envios);
    }

    [AvaloniaFact]
    public async Task Presupuesto_que_se_acepta_y_acaba_en_factura()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente();
        await e.AbrirAsync();
        await e.IrAAsync("Presupuestos");
        await e.PulsarAsync("Hacer el primero");
        Assert.True(e.SeLee("¿Para quién es el presupuesto?"));
        await e.PulsarAsync("Estudio Norte SL");
        await e.EscribirAsync("Título del presupuesto", "Reforma de la web");
        await e.EscribirAsync("Concepto", "Rediseño");
        await e.EscribirAsync("Precio sin IVA", "1000");
        e.Captura("38-presupuesto");
        await e.PulsarAsync("Vista previa y entregar");
        Assert.True(e.SeLee("Tendrá el número P-2027-0001"), e.Texto);
        await e.PulsarAsync("Entregar presupuesto");
        await Escenario.HastaAsync(() => e.Pagina is ModeloDetallePresupuesto { Presupuesto: not null, Paginas.Count: > 0 });
        await e.CalmaAsync();
        Assert.True(e.SeLee("Esperando respuesta"), e.Texto);
        e.Captura("39-presupuesto-entregado");

        // Pide un cambio: segunda revisión, con el mismo número
        await e.PulsarAsync("Editar");
        await e.EscribirAsync("Precio sin IVA", "900");
        await e.PulsarAsync("Vista previa y entregar");
        Assert.True(e.SeLee("Seguirá siendo el P-2027-0001, en su revisión 2"), e.Texto);
        await e.PulsarAsync("Entregar presupuesto");
        await Escenario.HastaAsync(() => e.SeLee("revisión 2"));

        await e.PulsarAsync("Aceptado");
        await Escenario.HastaAsync(() => e.SePuedePulsar("Hacer factura"));
        await e.PulsarAsync("Hacer factura");
        var editor = Assert.IsType<ModeloEditor>(e.Pagina);
        Assert.Equal(("Rediseño", 900m), (editor.Lineas[0].Descripcion, editor.Lineas[0].Precio));
        Assert.Contains("P-2027-0001", editor.Observaciones);
        await e.PulsarAsync("Vista previa y emitir");
        await e.PulsarAsync("Emitir factura");
        await Escenario.HastaAsync(() => e.SeLee("Emitida y guardada: F-2027-0001"));
        await e.PulsarAsync("Cerrar");
        Assert.True(e.SeLee("Hecha a partir del presupuesto P-2027-0001"), e.Texto);
        await e.IrAAsync("Presupuestos");
        Assert.True(e.SeLee("Facturado: F-2027-0001"), e.Texto);
        Assert.Equal(EstadoPresupuesto.Facturado, e.P.Presupuestos.Listar(VistaPresupuestos.Todos)[0].Estado);
    }

    [AvaloniaFact]
    public async Task Enviar_por_correo_configurando_la_cuenta_la_primera_vez()
    {
        await using var e = new Escenario().Estrenado();
        e.Factura(e.Cliente(email: "admin@norte.example"), 100);
        await e.AbrirAsync();
        await AbrirFacturaAsync(e, "F-2027-0001");
        await e.PulsarAsync("Enviar");
        Assert.True(e.SeLee("Te adjunto la factura F-2027-0001"), e.Texto);
        Assert.False(e.SePuedePulsar("Enviar"));
        e.Captura("40-correo-sin-cuenta");
        await e.PulsarAsync("Conectar mi correo");
        await e.EscribirAsync("Tu correo", "direccion.inventada@gmail.com");
        Assert.True(e.SeLee("contraseña de aplicación"), e.Texto);
        await e.EscribirAsync("Contraseña", "abcd efgh ijkl mnop");
        e.Captura("41-cuenta-de-correo");
        await e.PulsarAsync("Probar y guardar");
        await e.PulsarAsync("Ya lo ha aceptado");
        await e.PulsarAsync("Enviar");
        await Escenario.HastaAsync(() => e.SeLee("Enviada a admin@norte.example"));
        var m = Assert.Single(e.Correo.Enviados);
        Assert.Equal("admin@norte.example", m.Para);
        Assert.EndsWith(".pdf", m.NombreAdjunto);
        Assert.NotNull(e.P.Clientes.Recientes("")[0] is { } c ? e.P.Clientes.Obtener(c.Id)!.EmailAceptadoEn : null);
        Assert.DoesNotContain("abcd", File.ReadAllText(e.En("datos", "secretos.dat"), System.Text.Encoding.Latin1));
    }

    [AvaloniaFact]
    public async Task A_un_particular_no_se_le_envia_por_correo_sin_su_permiso()
    {
        await using var e = new Escenario().Estrenado();
        e.Factura(e.Cliente("Marta Gil Pérez", "12345678Z", TipoCliente.Particular, email: "marta@ejemplo.example"), 100);
        await e.AbrirAsync();
        await AbrirFacturaAsync(e, "F-2027-0001");
        await e.PulsarAsync("Enviar");
        Assert.True(e.SeLee("la ley exige que acepte expresamente"), e.Texto);
        await e.PulsarAsync("Abrir en mi programa de correo");
        Assert.True(e.SeLee("Falta que tu cliente lo acepte"), e.Texto);
        Assert.Empty(e.Escritorio.Correos);
        await e.PulsarAsync("Pedírselo");
        await e.PulsarAsync("Preparar el correo");
        Assert.Contains("en lugar de en papel", Assert.Single(e.Escritorio.Correos).Mensaje, StringComparison.Ordinal);

        await e.PulsarAsync("Enviar");
        await e.PulsarAsync("Ya lo ha aceptado");
        await e.PulsarAsync("Abrir en mi programa de correo");
        Assert.Equal(2, e.Escritorio.Correos.Count);
        Assert.True(File.Exists(Assert.Single(e.Escritorio.Ensenados)));
        await Escenario.HastaAsync(() => e.SeLee("No sabemos si se envió"));
    }

    [AvaloniaFact]
    public async Task Buscar_filtrar_y_ordenar_facturas()
    {
        await using var e = await Muestrario.ConMedioAnoAsync();
        await e.AbrirAsync();
        await e.TeclaAsync(Key.B, RawInputModifiers.Control);
        await e.EscribirAsync("Buscar una factura", "plaza");
        await e.TeclaAsync(Key.Enter);
        await Escenario.HastaAsync(() => e.Pagina is ModeloFacturas { Filas.Count: 3 });
        var m = (ModeloFacturas)e.Pagina;
        m.Anio = m.Anios[0];
        await e.EscribirAsync("Buscar facturas", "hotel");
        await Escenario.HastaAsync(() => m.Filas.Count == 3 && m.Filas.All(f => f.Cliente == "Hotel Mar SA"));
        await e.EscribirAsync("Buscar facturas", "");
        await Escenario.HastaAsync(() => m.Filas.Count == 12);
        await e.PulsarAsync("Vencidas 2");
        await Escenario.HastaAsync(() => m.Filas.Count == 2);
        await e.PulsarAsync("Todas");
        await e.PulsarAsync("Total");
        Assert.Equal("2.491,00 €", m.Filas[0].Total.Replace('\u00A0', ' '));
        await e.PulsarAsync("Más filtros");
        await e.EscribirAsync("Importe desde", "1000");
        await Escenario.HastaAsync(() => m.Filas.Count == 4);
        e.Captura("42-filtros");
        await e.EscribirAsync("Importe desde", "100000");
        await Escenario.HastaAsync(() => m.Filas.Count == 0);
        await e.PulsarAsync("Pendientes");
        await Escenario.HastaAsync(() => e.SeLee("No hay facturas con estos filtros."));
        Assert.False(e.SeLee("Nadie te debe dinero")); // Se debe, pero el filtro no lo deja ver
        await e.PulsarAsync("Todas");
        await e.PulsarAsync("Quitar los filtros");
        await Escenario.HastaAsync(() => m.Filas.Count == 12);

        // Al volver de un detalle, la lista está como se dejó
        await e.PulsarAsync("Pendientes 4");
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura).First());
        await e.TeclaAsync(Key.Escape);
        Assert.Same(m, e.Pagina);
        Assert.Equal(VistaFacturas.Pendientes, m.Vista);
        e.Archivos.Respuestas.Enqueue(e.En("lista.xlsx"));
        await e.PulsarAsync("Exportar");
        await Escenario.HastaAsync(() => File.Exists(e.En("lista.xlsx")));
    }

    [AvaloniaFact]
    public async Task Clientes_ficha_archivar_bloquear_y_quien_me_debe()
    {
        await using var e = await Muestrario.ConMedioAnoAsync();
        e.Cliente("Sin Facturas SL", "B11111119");
        await e.AbrirAsync();
        await e.IrAAsync("Clientes");
        await e.PulsarAsync("Me deben dinero");
        var m = (ModeloClientes)e.Pagina;
        await Escenario.HastaAsync(() => m.Filas.Count == 3);
        Assert.Equal(m.Filas.OrderByDescending(f => f.C.Pendiente), m.Filas);
        e.Captura("43-me-deben");
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaCliente { Nombre: "Hotel Mar SA" }).Single());
        e.Captura("44-ficha");
        await e.PulsarAsync("Datos");
        Assert.True(e.SeLee("Este cliente me retiene IRPF"), e.Texto);
        await e.PulsarAsync("Más acciones");
        await e.PulsarAsync("Quitar este cliente…");
        Assert.True(e.SeLee("no se borra: se archiva"), e.Texto);
        await e.PulsarAsync("Archivar");
        Assert.Equal(EstadoCliente.Archivado, e.P.Bd.Leer(s => s.Clientes.OtroConNumero("A12345674", 0))!.Estado);

        await e.EscribirAsync("Buscar clientes", "sin fact");
        await Escenario.HastaAsync(() => ((ModeloClientes)e.Pagina).Filas.Count == 1);
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaCliente).Single());
        await e.PulsarAsync("Más acciones");
        await e.PulsarAsync("Quitar este cliente…");
        await e.PulsarAsync("Borrar");
        Assert.Null(e.P.Bd.Leer(s => s.Clientes.OtroConNumero("B11111119", 0)));
    }

    [AvaloniaFact]
    public async Task Productos_se_guardan_desde_la_factura_y_desde_su_lista()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente();
        await e.AbrirAsync();
        await e.PulsarAsync("Nueva factura");
        await e.PulsarAsync("Estudio Norte SL");
        await e.EscribirAsync("Concepto", "Sesión de fotos");
        await e.EscribirAsync("Precio sin IVA", "180");
        await e.PulsarAsync("Más acciones de esta línea");
        await e.PulsarAsync("Guardar en mis productos…");
        e.Captura("45-articulo");
        await e.PulsarAsync("Guardar");
        await e.IrAAsync("Productos y servicios");
        Assert.True(e.SeLee("Sesión de fotos"), e.Texto);
        await e.PulsarAsync("Añadir");
        await e.EscribirAsync("Nombre", "Retoque");
        await e.PulsarAsync("Guardar");
        Assert.True(e.SeLee("Escribe el precio."), e.Texto);
        await e.EscribirAsync("Precio sin IVA", "25");
        await e.PulsarAsync("Guardar");
        await Escenario.HastaAsync(() => ((ModeloArticulos)e.Pagina).Filas.Count == 2);
        Assert.Equal(2, e.P.Articulos.Buscar().Count);
    }

    [AvaloniaFact]
    public async Task Corregir_una_factura_hecha_con_el_programa_anterior()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente(retiene: false);
        await e.AbrirAsync();
        await e.IrAAsync("Facturas");
        await e.EscribirAsync("Buscar facturas", "2026/115");
        await e.PulsarAsync("Es de mi programa anterior y la quiero corregir");
        await e.PulsarAsync("Estudio Norte SL");
        Assert.Equal("2026/115", e.Campo<TextBox>("Número").Text);
        await e.EscribirAsync("Fecha que pone en la factura", "10/12/2026");
        await e.EscribirAsync("Concepto", "Mesa");
        await e.EscribirAsync("Precio sin IVA", "200");
        await Task.Delay(200, TestContext.Current.CancellationToken);
        e.Captura("B5-otro-programa");
        await e.PulsarAsync("Guardar esta factura");
        await Escenario.HastaAsync(() => e.Pagina is ModeloDetalleFactura && e.SeLee("2026/115"));
        Assert.True(e.SeLee("Importada de tu programa anterior"), e.Texto);
        e.Captura("B6-importada");
        await e.PulsarAsync("Más acciones");
        await e.PulsarAsync("Corregir…");
        await e.PulsarAsync("El cliente devuelve algo, le hago un descuento o se cancela");
        await e.EscribirAsync("Explícalo en pocas palabras", "Devuelve la mesa");
        await e.PulsarAsync("Continuar");
        await Escenario.HastaAsync(() => e.Pagina is ModeloEditor { EsRectificativa: true });
        await e.PulsarAsync("Vista previa y emitir");
        await e.PulsarAsync("Emitir factura");
        await Escenario.HastaAsync(() => e.SeLee("Emitida y guardada: R-2027-0001") && e.Aeat.Registro.Count == 1);
        Assert.Contains("2026/115", e.Aeat.Registro.Single().Value.Xml.ToString(), StringComparison.Ordinal); // Hacienda sabe cuál se corrige, aunque la original no se le envió desde aquí
        Assert.Equal(-242m, e.P.Facturas.Listar(new FiltroFacturas()).Single(f => f.NumSerie == "R-2027-0001").TotalPagar);
    }
}

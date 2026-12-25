using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using FactuDesk.Aplicacion.Clientes;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Escritorio.Controles;
using FactuDesk.Escritorio.Modelos;
using FactuDesk.Fiscal.Verifactu.Pruebas;
using FactuDesk.Infraestructura.Seguridad;

namespace FactuDesk.Escritorio.Pruebas;

/// <summary>El primer día, el PIN, las copias y el día en que se rompe el ordenador.</summary>
public class ArranquePruebas
{
    private static async Task RellenarHojaAsync(Escenario e, string clave)
    {
        var grupos = ClaveRecuperacion.Grupos(clave);
        string[] ordinal = ["primer", "segundo", "tercer", "cuarto", "quinto"];
        foreach (var caja in e.Visibles<TextBox>(t => (AutomationProperties.GetName(t) ?? "").StartsWith("Escribe el ", StringComparison.Ordinal)).ToList())
        {
            var titulo = AutomationProperties.GetName(caja)!;
            await e.EscribirAsync(titulo, grupos[Array.FindIndex(ordinal, o => titulo.Contains(o, StringComparison.Ordinal))].ToLowerInvariant());
        }
    }

    [AvaloniaFact]
    public async Task Asistente_completo_hasta_la_primera_factura()
    {
        await using var e = await new Escenario().AbrirAsync();
        Assert.True(e.SeLee("Te damos la bienvenida"), e.Texto);
        e.Captura("50-bienvenida");
        await e.PulsarAsync("Empezar de cero");
        await e.PulsarAsync("Siguiente");
        Assert.True(e.SeLee("Escribe"), e.Texto); // Señala lo que falta
        await e.EscribirAsync("Nombre y apellidos", "Ana Ejemplo Ficticio");
        await e.EscribirAsync("NIF", "89890001K");
        await e.EscribirAsync("Dirección", "Calle Inventada, 1");
        await e.EscribirAsync("Código postal", "35001");
        Assert.True(e.SeLee("En Canarias se aplica el IGIC"), e.Texto);
        await e.EscribirAsync("Código postal", "14001");
        await e.EscribirAsync("Localidad", "Córdoba");
        await e.EscribirAsync("Correo", "ana@ejemplo.example");
        await e.EscribirAsync("IBAN", "ES91 2100 0418 4502 0005 1332");
        Assert.Contains("hojas de quejas", ((ModeloAsistente)e.M.Pantalla!).Datos.TextoPie, StringComparison.Ordinal);
        await Escenario.HastaAsync(() => ((ModeloAsistente)e.M.Pantalla!).Muestra is not null);
        await Task.Delay(900, TestContext.Current.CancellationToken);
        await e.CalmaAsync();
        e.Captura("51-tus-datos");
        await e.PulsarAsync("Siguiente");

        Assert.True(e.SeLee("¿A qué te dedicas?"), e.Texto);
        await e.EscribirAsync("¿A qué te dedicas?", "programador");
        await Escenario.HastaAsync(() => e.Visibles<AutoCompleteBox>().First().IsDropDownOpen);
        await e.TeclaAsync(Key.Down);
        await e.TeclaAsync(Key.Enter);
        Assert.True(e.SeLee("epígrafe 763"), e.Texto);
        await e.EscribirAsync("¿En qué año empezaste?", "2026");
        Assert.True(e.SeLee("7 %"), e.Texto);
        Assert.True(e.SeLee("en 2029 pasará sola al 15 %"), e.Texto);
        e.Captura("52-como-tributas");
        await e.PulsarAsync("Siguiente");

        Assert.True(e.SeLee("Tu próxima factura será la F-2027-0001"), e.Texto);
        await e.PulsarAsync("Sí");
        await e.EscribirAsync("¿Qué número llevaba la última?", "14");
        Assert.True(e.SeLee("Tu próxima factura será la F-2027-0015"), e.Texto);
        e.Captura("53-numeracion");
        await e.PulsarAsync("Siguiente");

        Assert.True(e.SeLee("No hay ningún certificado digital"), e.Texto);
        e.PonerCertificado();
        e.P.Configuracion.Cambiar(p => p.CertificadoHuella = null);
        await e.PulsarAsync("Volver a buscar");
        await e.PulsarAsync("Usar este certificado");
        Assert.True(e.SeLee("Funciona: Hacienda te ha reconocido."), e.Texto);
        e.Captura("54-hacienda");
        await e.PulsarAsync("Siguiente");

        Directory.CreateDirectory(e.En("usb"));
        e.Archivos.Respuestas.Enqueue(e.En("usb"));
        await e.PulsarAsync("Elegir el USB o la carpeta");
        Assert.Single(Directory.GetFiles(e.En("usb"), "*.copia"));
        await e.PulsarAsync("Imprimir las dos hojas");
        await e.PulsarAsync("Imprimir");
        Assert.Single(e.Impresora.Impresos);
        await e.EscribirAsync(AutomationProperties.GetName(e.Visibles<TextBox>(t => (AutomationProperties.GetName(t) ?? "").StartsWith("Escribe el ", StringComparison.Ordinal)).First())!, "AAAAA");
        await e.PulsarAsync("Comprobar");
        Assert.True(e.SeLee("No coincide con la hoja"), e.Texto);
        await RellenarHojaAsync(e, e.P.Configuracion.Preferencia(p => p.ClaveRecuperacion)!);
        e.Captura("55-copias");
        await e.PulsarAsync("Comprobar");
        Assert.True(e.SeLee("Hoja guardada y comprobada"), e.Texto);
        await e.PulsarAsync("Siguiente");
        e.Captura("56-listo");
        await e.PulsarAsync("Crear mi primera factura");
        Assert.True(e.SeLee("¿Para quién es la factura?"), e.Texto);
        Assert.Equal("F-2027-0015", e.P.Configuracion.ProximoNumero(Dominio.Series.UsoSerie.Factura));
    }

    [AvaloniaFact]
    public async Task El_asistente_se_puede_dejar_y_seguir_otro_dia()
    {
        var carpeta = Path.Combine(Path.GetTempPath(), "factudesk-ui-" + Guid.NewGuid().ToString("N"));
        try
        {
            await using (var e = await new Escenario(carpeta: carpeta).AbrirAsync())
            {
                await e.PulsarAsync("Empezar de cero");
                await e.EscribirAsync("Nombre y apellidos", "Ana Ejemplo Ficticio");
                await e.EscribirAsync("NIF", "89890001K");
                await e.EscribirAsync("Dirección", "Calle Inventada, 1");
                await e.EscribirAsync("Código postal", "14001");
                await e.EscribirAsync("Localidad", "Córdoba");
                await e.PulsarAsync("Siguiente");
                Assert.True(e.SeLee("¿A qué te dedicas?"), e.Texto);
            }

            await using var otroDia = await new Escenario(carpeta: carpeta).AbrirAsync();
            Assert.True(otroDia.SeLee("¿A qué te dedicas?"), otroDia.Texto);
            await otroDia.PulsarAsync("Atrás");
            Assert.Equal("Ana Ejemplo Ficticio", otroDia.Campo<TextBox>("Nombre y apellidos").Text);
        }
        finally
        {
            Directory.Delete(carpeta, recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task Se_rompe_el_ordenador_y_se_recupera_todo_en_otro()
    {
        await using var viejo = new Escenario(fecha: "2027-03-01").Estrenado();
        var norte = viejo.Cliente(retiene: false);
        viejo.Factura(norte, 100, "Antes de la copia");
        Directory.CreateDirectory(viejo.En("usb"));
        viejo.P.Copias.GuardarDestino(viejo.En("usb"));
        Assert.True(viejo.P.Copias.Hacer(OrigenCopia.Manual).Correcta);
        viejo.Reloj.Poner("2027-03-05");
        viejo.Factura(norte, 200, "Después de la copia, comunicada");
        await viejo.P.Hacienda.ComunicarAsync(yaMismo: true, TestContext.Current.CancellationToken);
        viejo.Reloj.Poner("2027-03-06");
        viejo.Factura(norte, 300, "Después de la copia, sin comunicar"); // Solo la tiene el cliente

        // Otro ordenador, otro usuario de Windows. Hacienda es la misma.
        await using var e = new Escenario(usuario: "ana en otro ordenador", fecha: "2027-03-10");
        e.PonerCertificado();
        foreach (var r in viejo.Aeat.Registro) e.Aeat.Registro.Add(r.Key, r.Value);
        await e.AbrirAsync();
        await e.PulsarAsync("Recuperar mis datos de una copia");
        e.Archivos.Respuestas.Enqueue(viejo.En("usb"));
        await e.PulsarAsync("Buscar en un USB o carpeta");
        Assert.True(e.SeLee("1 factura"), e.Texto);
        await e.EscribirAsync("Clave de recuperación", "ABCDE-FGHJK-LMNPQ-RSTUV-WXYZ2");
        Assert.False(e.SePuedePulsar("Recuperar mis datos"));
        await e.EscribirAsync("Clave de recuperación", viejo.Hoja.ToLowerInvariant());
        Assert.True(e.SeLee("La clave está bien escrita."), e.Texto);
        e.Captura("60-restaurar");
        await e.PulsarAsync("Recuperar mis datos");
        await Escenario.HastaAsync(() => e.SeLee("Has restaurado una copia del 01/03/2027"));
        e.Captura("61-restaurada");

        // No deja emitir hasta comprobarlo
        await e.PulsarAsync("Nueva factura");
        await e.PulsarAsync("Estudio Norte SL");
        await e.EscribirAsync("Concepto", "Nuevo");
        await e.EscribirAsync("Precio sin IVA", "50");
        await e.PulsarAsync("Vista previa y emitir");
        Assert.False(e.SePuedePulsar("Emitir factura"));

        await e.IrAAsync("Inicio");
        await e.PulsarAsync("Comprobar ahora");
        if (!e.SePuedePulsar("Buscar mis facturas"))
        {
            await e.PulsarAsync("Elegirlo");
            await e.PulsarAsync("Usar este certificado");
            await e.TeclaAsync(Key.Escape);
        }

        await e.PulsarAsync("Buscar mis facturas");
        await Escenario.HastaAsync(() => e.SeLee("Hemos encontrado 1 factura que no estaba en la copia."));
        Assert.True(e.SeLee("F-2027-0002"), e.Texto);
        e.Captura("62-halladas");
        await e.PulsarAsync("Seguir");
        Assert.True(e.SeLee("La última es la F-2027-0002"), e.Texto);
        await e.EscribirAsync("Último número", "3");
        e.Captura("63-ultimas");
        await e.PulsarAsync("Escribir la F-2027-0003");
        Assert.True(e.SeLee("Escribir la F-2027-0003"), e.Texto);
        await e.PulsarAsync("Estudio Norte SL");
        await e.EscribirAsync("Concepto", "Lo que pone en el papel");
        await e.EscribirAsync("Precio sin IVA", "300");
        ((ModeloEditor)e.Pagina).FechaPapel = new DateOnly(2027, 3, 6);
        e.Captura("64-en-papel");
        await e.PulsarAsync("Guardar esta factura");
        Assert.True(e.SeLee("La última es la F-2027-0003"), e.Texto);
        await e.PulsarAsync("Es correcto: volver a facturar");
        await Escenario.HastaAsync(() => e.Pagina is ModeloInicio);
        Assert.Equal("F-2027-0004", e.P.Configuracion.ProximoNumero(Dominio.Series.UsoSerie.Factura));
        Assert.Equal(3, e.P.Facturas.Listar(new FiltroFacturas()).Count);

        // La que se trajo de Hacienda no tiene PDF: lo pasa el cliente
        await e.IrAAsync("Facturas");
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura { Numero: "F-2027-0002" }).Single());
        Assert.False(e.SePuedePulsar("Imprimir"));
        await File.WriteAllTextAsync(e.En("falso.pdf"), "no es un PDF", TestContext.Current.CancellationToken);
        e.Archivos.Respuestas.Enqueue(e.En("falso.pdf"));
        await e.PulsarAsync("Adjuntar el PDF…");
        Assert.True(e.SeLee("Ese archivo no es un PDF"), e.Texto);
        e.Archivos.Respuestas.Enqueue(GuardarPdf(viejo));
        await e.PulsarAsync("Adjuntar el PDF…");
        await Escenario.HastaAsync(() => e.SePuedePulsar("Imprimir"));
        e.Captura("65-pdf-adjuntado");
        Assert.True(e.P.Integridad.Comprobar().Correcto);
    }

    /// <summary>
    /// Lo normal con un NIF equivocado: Hacienda rechaza la factura y se hace otra que la sustituye. Si después se restaura una copia de antes, la primera
    /// solo la tiene el cliente. Y puede haber rectificativas que tampoco llegaran.
    /// </summary>
    [AvaloniaFact]
    public async Task Tras_restaurar_se_echan_en_falta_las_rechazadas_y_se_copian_las_rectificativas()
    {
        await using var viejo = new Escenario(fecha: "2027-03-01").Estrenado();
        var norte = viejo.Cliente(retiene: false);
        viejo.Factura(norte, 100, "Antes de la copia");
        await viejo.P.Hacienda.ComunicarAsync(yaMismo: true, TestContext.Current.CancellationToken);
        Directory.CreateDirectory(viejo.En("usb"));
        viejo.P.Copias.GuardarDestino(viejo.En("usb"));
        Assert.True(viejo.P.Copias.Hacer(OrigenCopia.Manual).Correcta);
        viejo.Reloj.Poner("2027-03-05");
        viejo.Aeat.FueraDelCenso.Add(norte.IdNumero!);
        var rechazada = viejo.Factura(norte, 200, "Rechazada");
        await viejo.P.Hacienda.ComunicarAsync(yaMismo: true, TestContext.Current.CancellationToken);
        viejo.Aeat.FueraDelCenso.Clear();
        var sustituta = viejo.P.Correcciones.PrepararRectificativa(rechazada, Dominio.Correcciones.QueHaPasado.DatosDelCliente, "El NIF estaba mal");
        viejo.P.Facturas.Emitir(sustituta.Id, sustituta.Revision);
        await viejo.P.Hacienda.ComunicarAsync(yaMismo: true, TestContext.Current.CancellationToken);

        await using var e = new Escenario(usuario: "ana en otro ordenador", fecha: "2027-03-10");
        e.PonerCertificado();
        foreach (var r in viejo.Aeat.Registro) e.Aeat.Registro.Add(r.Key, r.Value);
        e.P.Restaurar(viejo.P.Copias.ListarConocidas().First(c => c.Ruta.StartsWith(viejo.En("usb"), StringComparison.Ordinal)).Ruta, viejo.Hoja);
        e.P.Configuracion.Cambiar(p => p.CertificadoHuella = "ana");
        await e.AbrirAsync();
        await e.PulsarAsync("Comprobar ahora");
        await e.PulsarAsync("Buscar mis facturas");
        await Escenario.HastaAsync(() => e.SeLee("Hemos encontrado 1 factura que no estaba en la copia."));
        Assert.True(e.SeLee("R-2027-0001"), e.Texto);
        await e.PulsarAsync("Seguir");
        Assert.True(e.SeLee("Falta la F-2027-0002: Hacienda no la tiene, seguramente porque la rechazó. La última es la F-2027-0001"), e.Texto);
        e.Captura("66-falta-una");

        // Terminar sin ella se puede, pero avisa de lo que supone
        await e.PulsarAsync("Es correcto: volver a facturar");
        Assert.True(e.SeLee("Falta la F-2027-0002"), e.Texto);
        Assert.True(e.SePuedePulsar("Seguir sin ella"));
        e.Captura("67-seguir-sin-ella");
        await e.TeclaAsync(Key.Escape);
        await EscribirDelPapelAsync(e, "Escribir la F-2027-0002", "Rechazada", "1", "200", new DateOnly(2027, 3, 5), norte.Nombre);
        Assert.Equal(["R-2027-0001", "F-2027-0002", "F-2027-0001"], e.P.Facturas.Listar(new FiltroFacturas()).Select(f => f.NumSerie)); // La que esperaba ya ha entrado
        Assert.Equal((300m, 363m), (e.P.Inicio.Resumen().FacturadoAnio, e.P.Inicio.Resumen().Pendiente));

        // Y un abono que solo tiene el cliente
        await e.EscribirAsync("Último número", "2", 1);
        await e.PulsarAsync("Escribir la R-2027-0002");
        await e.EscribirAsync("Número de la factura que corrige", "F-2027-0009");
        await e.PulsarAsync("Seguir");
        Assert.True(e.SeLee("No encontramos la factura «F-2027-0009»"), e.Texto);
        await e.PulsarAsync("Escribir la R-2027-0002");
        e.Captura("68-que-corrige");
        await e.EscribirAsync("Número de la factura que corrige", "F-2027-0001");
        await e.PulsarAsync("Seguir");
        await Escenario.HastaAsync(() => e.Pagina is ModeloEditor { EsRectificativa: true, EsEnPapel: true });
        Assert.True(e.SeLee("Corrige la F-2027-0001. Copia lo que pone en el papel."), e.Texto);
        e.Captura("69-rectificativa-en-papel");
        await EscribirDelPapelAsync(e, null, "Descuento", "-1", "10", new DateOnly(2027, 3, 6), null);
        await e.PulsarAsync("Es correcto: volver a facturar");
        await Escenario.HastaAsync(() => e.Pagina is ModeloInicio);
        await e.ComunicadoAsync();
        Assert.Equal(("R1", "I"), e.Aeat.Registro.Single(r => r.Key.Num == "R-2027-0002").Value.Xml is var x ? (x.Valor("TipoFactura"), x.Valor("TipoRectificativa")) : default);
        Assert.Equal((290m, 350.90m), (e.P.Inicio.Resumen().FacturadoAnio, e.P.Inicio.Resumen().Pendiente));
        Assert.True(e.P.Integridad.Comprobar().Correcto);
    }

    /// <summary>La primera de una numeración también pudo rechazarla Hacienda: se sabe que existió porque otra la corrige.</summary>
    [Fact]
    public void Falta_la_primera_de_una_numeracion()
    {
        var fila = new FilaUltima(new(1, "F-2027", Dominio.Series.UsoSerie.Factura, 0, null, null, 1));
        Assert.StartsWith("Falta la F-2027-0001: Hacienda no la tiene, seguramente porque la rechazó. De la numeración F-2027 no consta ninguna.", fila.Pregunta, StringComparison.Ordinal);
        Assert.Equal((true, "Escribir la F-2027-0001"), (fila.Falta, fila.TextoFalta));
    }

    private static async Task EscribirDelPapelAsync(Escenario e, string? boton, string concepto, string cantidad, string precio, DateOnly fecha, string? cliente)
    {
        if (boton is not null) await e.PulsarAsync(boton);
        if (cliente is not null) await e.PulsarAsync(cliente);
        await e.EscribirAsync("Concepto", concepto);
        await e.EscribirAsync("Cantidad", cantidad);
        await e.EscribirAsync("Precio sin IVA", precio);
        ((ModeloEditor)e.Pagina).FechaPapel = fecha;
        await e.PulsarAsync("Guardar esta factura");
        await Escenario.HastaAsync(() => e.Pagina is ModeloConciliacion);
        await e.CalmaAsync();
    }

    private static string GuardarPdf(Escenario e)
    {
        var ruta = e.En("el-del-cliente.pdf");
        File.WriteAllBytes(ruta, e.P.Facturas.PdfOriginal(e.P.Facturas.Listar(new FiltroFacturas()).First(f => f.NumSerie == "F-2027-0002").Id)!);
        return ruta;
    }

    [AvaloniaFact]
    public async Task Windows_no_puede_abrir_la_clave_y_se_entra_con_la_hoja()
    {
        var carpeta = Path.Combine(Path.GetTempPath(), "factudesk-ui-" + Guid.NewGuid().ToString("N"));
        try
        {
            string hoja;
            await using (var antes = new Escenario(carpeta: carpeta).Estrenado())
            {
                hoja = antes.Hoja;
                antes.Cliente();
            }

            await using var e = await new Escenario(carpeta: carpeta, usuario: "otro usuario").AbrirAsync();
            Assert.True(e.SeLee("Windows no puede abrir tus datos"), e.Texto);
            e.Captura("65-falta-la-clave");
            await e.EscribirAsync("Tu clave de recuperación", "NO-ES-ESTA");
            await e.PulsarAsync("Abrir mis datos");
            Assert.True(e.SeLee("Esa clave no está completa"), e.Texto);
            await e.EscribirAsync("Tu clave de recuperación", hoja);
            await e.PulsarAsync("Abrir mis datos");
            await Escenario.HastaAsync(() => e.M.Principal?.Pagina is ModeloInicio);
            Assert.Single(e.P.Clientes.Recientes(""));
        }
        finally
        {
            Directory.Delete(carpeta, recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task Datos_danados_no_se_tocan_y_se_ofrece_la_copia()
    {
        var carpeta = Path.Combine(Path.GetTempPath(), "factudesk-ui-" + Guid.NewGuid().ToString("N"));
        try
        {
            await using (var antes = new Escenario(carpeta: carpeta).Estrenado()) antes.Cliente();
            var archivo = Path.Combine(carpeta, "datos", "facturacion.db");
            var bytes = await File.ReadAllBytesAsync(archivo, TestContext.Current.CancellationToken);
            for (var i = 0; i < 4096; i++) bytes[i] ^= 0x5A;
            await File.WriteAllBytesAsync(archivo, bytes, TestContext.Current.CancellationToken);

            await using var e = await new Escenario(carpeta: carpeta).AbrirAsync();
            Assert.True(e.SeLee("Hay un problema con tus datos"), e.Texto);
            e.Captura("66-datos-danados");
            e.Archivos.Respuestas.Enqueue(e.En("informe.zip"));
            await e.PulsarAsync("Guardar un informe de errores");
            await Escenario.HastaAsync(() => File.Exists(e.En("informe.zip")));
            Assert.Equal(bytes, await File.ReadAllBytesAsync(archivo, TestContext.Current.CancellationToken)); // Ni un byte cambiado
        }
        finally
        {
            Directory.Delete(carpeta, recursive: true);
        }
    }

    [AvaloniaFact]
    public async Task Pin_se_activa_bloquea_y_se_recupera_con_la_hoja()
    {
        await using var e = await new Escenario().Estrenado().AbrirAsync();
        await e.IrAAsync("Configuración");
        await e.PulsarAsync("Seguridad");
        await e.EscribirAsync("PIN", "123456");
        await e.EscribirAsync("Escríbelo otra vez", "123456");
        await e.PulsarAsync("Activar");
        Assert.True(e.SeLee("demasiado fácil"), e.Texto);
        await e.EscribirAsync("PIN", "482913");
        await e.EscribirAsync("Escríbelo otra vez", "482913");
        await e.PulsarAsync("Activar");
        e.Captura("67-pin");
        await e.PulsarAsync("Comprobar ahora");
        await Escenario.HastaAsync(() => e.SeLee("Todo está como debe"));

        e.M.RevisarInactividad(TimeSpan.FromMinutes(14));
        Assert.IsType<ModeloPrincipal>(e.M.Pantalla);
        e.M.RevisarInactividad(TimeSpan.FromMinutes(16));
        await e.CalmaAsync();
        Assert.IsType<ModeloBloqueo>(e.M.Pantalla);
        Assert.False(e.SeLee("Configuración"));
        e.Captura("68-bloqueo");
        await e.TeclaAsync(Key.N, RawInputModifiers.Control); // Los atajos tampoco sirven
        Assert.IsType<ModeloBloqueo>(e.M.Pantalla);
        await e.EscribirAsync("PIN", "000111");
        await e.PulsarAsync("Entrar");
        Assert.True(e.SeLee("Ese no es el PIN."), e.Texto);
        await e.EscribirAsync("PIN", "482913");
        await e.PulsarAsync("Entrar");
        Assert.Equal("Seguridad", e.Pagina.Titulo); // Donde estaba

        await e.PulsarAsync("Bloquear");
        await e.PulsarAsync("He olvidado mi PIN");
        await e.EscribirAsync("Escribe la clave de tu hoja de recuperación", e.Hoja);
        await e.PulsarAsync("Entrar");
        Assert.IsType<ModeloPrincipal>(e.M.Pantalla);
        Assert.False(e.P.Bloqueo.TienePin);
    }

    [AvaloniaFact]
    public async Task Al_bloquearse_se_tapa_tambien_el_dialogo_que_hubiera_abierto()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente();
        e.P.Bloqueo.Poner("482913");
        await e.AbrirAsync();
        await e.EscribirAsync("PIN", "482913");
        await e.PulsarAsync("Entrar");
        await e.IrAAsync("Clientes");
        await e.PulsarAsync("Cliente nuevo");
        await e.EscribirAsync("Nombre o razón social", "Dato a medias");
        e.M.RevisarInactividad(TimeSpan.FromMinutes(16));
        await e.CalmaAsync();
        Assert.False(e.M.HayDialogo);
        Assert.False(e.SeLee("Dato a medias"), e.Texto);
        Assert.False(e.SePuedePulsar("Guardar"));
        await e.EscribirAsync("PIN", "482913");
        await e.PulsarAsync("Entrar");
        Assert.True(e.M.HayDialogo);
        Assert.Equal("Dato a medias", e.Campo<TextBox>("Nombre o razón social").Text);
        await e.EscribirAsync("NIF", "B87654323");
        await e.PulsarAsync("Guardar");
        Assert.Equal(2, e.P.Clientes.Recientes("").Count);
    }

    [AvaloniaFact]
    public async Task Al_cerrar_hace_la_copia_y_guarda_lo_que_estaba_a_medias()
    {
        await using var e = new Escenario().Estrenado();
        e.Cliente();
        Directory.CreateDirectory(e.En("usb"));
        e.P.Copias.GuardarDestino(e.En("usb"));
        await e.AbrirAsync();
        await e.PulsarAsync("Nueva factura");
        await e.PulsarAsync("Estudio Norte SL");
        await e.EscribirAsync("Concepto", "A medias al cerrar");
        Assert.True(await e.M.DespedirseAsync());
        Assert.Single(Directory.GetFiles(e.En("usb"), "*.copia"));
        Assert.Single(e.P.Facturas.Listar(new FiltroFacturas { Vista = VistaFacturas.Borradores }));
    }

    [AvaloniaFact]
    public async Task La_edicion_real_no_emite_sin_certificado()
    {
        await using var e = new Escenario(dePruebas: false).Estrenado(conCertificado: false);
        e.Cliente();
        await e.AbrirAsync();
        Assert.False(e.SeLee("Edición de pruebas"));
        await e.PulsarAsync("Nueva factura");
        await e.PulsarAsync("Estudio Norte SL");
        await e.EscribirAsync("Concepto", "Trabajo");
        await e.EscribirAsync("Precio sin IVA", "100");
        await e.PulsarAsync("Vista previa y emitir");
        Assert.False(e.SePuedePulsar("Emitir factura"));
        Assert.True(e.SeLee("Falta elegir tu certificado digital"), e.Texto);
        e.Captura("69-real-sin-certificado");

        e.PonerCertificado("2027-01-14"); // Caducó ayer
        await e.PulsarAsync("Seguir editando");
        await e.PulsarAsync("Vista previa y emitir");
        Assert.False(e.SePuedePulsar("Emitir factura"));
        Assert.True(e.SeLee("Tu certificado digital caducó el 14/01/2027") && !e.SeLee("quedará por comunicar"), e.Texto);
        e.Captura("69-real-caducado");
        await e.PulsarAsync("Ir a solucionarlo");
        await Escenario.HastaAsync(() => e.Pagina is ModeloHacienda);
        e.Certificados.Lista.Clear(); // Renovado: es otro
        e.Certificados.Lista.Add(new CertificadoInfo("nuevo", "ANA EJEMPLO FICTICIO", "89890001K", new DateOnly(2031, 1, 14), "AC de prueba"));
        await e.PulsarAsync("Volver a buscar");
        await e.PulsarAsync("Usar este certificado");
        await Escenario.HastaAsync(() => e.SeLee("Hacienda te ha reconocido"));
        await e.PulsarAsync("Volver");
        await Escenario.HastaAsync(() => e.SePuedePulsar("Emitir factura"));
        await e.PulsarAsync("Emitir factura");
        await Escenario.HastaAsync(() => e.SeLee("Emitida y guardada: F-2027-0001") && e.Aeat.Registro.Count == 1);
    }

    [AvaloniaFact]
    public async Task Importar_clientes_y_llevarse_todos_los_datos()
    {
        await using var e = new Escenario().Estrenado();
        e.Factura(e.Cliente(), 100);
        await File.WriteAllTextAsync(e.En("clientes.csv"), "Nombre;NIF;Código postal;Localidad;Correo\nBar La Plaza SL;B87654323;14003;Córdoba;bar@ejemplo.example\nEstudio Norte;B12345674;;;\nMarta Gil;12345678Z;4001;Almería;\nMal NIF;B00;;;\n", TestContext.Current.CancellationToken);
        await e.AbrirAsync();
        await e.IrAAsync("Clientes");
        await e.PulsarAsync("Importar…");
        e.Archivos.Respuestas.Enqueue(e.En("clientes.csv"));
        await e.PulsarAsync("Elegir archivo…");
        Assert.True(e.SeLee("3 clientes nuevos"), e.Texto);
        Assert.True(e.SeLee("1 ya los tenías"), e.Texto);
        e.Captura("70-importar");
        await e.PulsarAsync("Añadirlos");
        await Escenario.HastaAsync(() => ((ModeloClientes)e.Pagina).Filas.Count == 4);
        Assert.Equal(("Almería", "04001", TipoCliente.Particular), e.P.Bd.Leer(s => s.Clientes.OtroConNumero("12345678Z", 0)) is { } marta ? (marta.Provincia, marta.CodigoPostal, marta.Tipo) : default);

        await e.IrAAsync("Configuración");
        await e.PulsarAsync("Copias de seguridad");
        e.Archivos.Respuestas.Enqueue(e.En("todo.zip"));
        await e.PulsarAsync("Exportar todo…");
        await Escenario.HastaAsync(() => File.Exists(e.En("todo.zip")));
        using var zip = System.IO.Compression.ZipFile.OpenRead(e.En("todo.zip"));
        Assert.Contains(zip.Entries, x => x.FullName.StartsWith("pdf/2027/F-2027-0001", StringComparison.Ordinal));
        Assert.Contains(zip.Entries, x => x.FullName.StartsWith("hacienda/", StringComparison.Ordinal));
        Assert.DoesNotContain(zip.Entries, x => x.FullName.Contains("ajuste", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public async Task Ayuda_y_declaracion_responsable_a_mano()
    {
        await using var e = await new Escenario().Estrenado().AbrirAsync();
        await e.TeclaAsync(Key.F1);
        Assert.True(e.SeLee("Para hacer una factura"), e.Texto);
        e.Captura("71-ayuda");
        await e.TeclaAsync(Key.Escape);
        Assert.False(e.M.HayDialogo);
        await e.IrAAsync("Configuración");
        await e.PulsarAsync("Ayuda y versión");
        await e.PulsarAsync("Verla");
        Assert.True(e.SeLee("Real Decreto 1007/2023"), e.Texto);
        e.Captura("72-declaracion");
        e.Archivos.Respuestas.Enqueue(e.En("declaracion.pdf"));
        await e.PulsarAsync("Guardar en PDF");
        await Escenario.HastaAsync(() => File.Exists(e.En("declaracion.pdf")));
    }

    [AvaloniaFact]
    public async Task Cambiar_mis_datos_no_cambia_las_facturas_ya_hechas()
    {
        await using var e = new Escenario().Estrenado();
        var id = e.Factura(e.Cliente(), 100);
        var antes = e.P.Facturas.PdfOriginal(id);
        await e.AbrirAsync();
        await e.IrAAsync("Configuración");
        await e.PulsarAsync("Mis datos");
        await e.EscribirAsync("NIF", "89890001A");
        await e.PulsarAsync("Guardar");
        Assert.True(e.SeLee("NIF"), e.Texto);
        Assert.Equal("Mis datos", e.Pagina.Titulo);
        await e.EscribirAsync("NIF", "89890001K");
        await e.EscribirAsync("Dirección", "Otra calle, 5");
        await e.PulsarAsync("Guardar");
        Assert.IsType<ModeloConfiguracion>(e.Pagina);
        Assert.Equal("Otra calle, 5", e.P.Configuracion.Emisor()!.Direccion);
        Assert.Equal(antes, e.P.Facturas.PdfOriginal(id));
    }
}

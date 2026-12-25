using System.Net;
using System.Text;
using FactuDesk.Enlace.Cifrado;
using FactuDesk.Enlace.Contrato;
using FactuDesk.Enlace.Servidor;

namespace FactuDesk.Enlace.Pruebas;

/// <summary>Lo que se corta a la mitad, y un servidor que no se porta bien. De aquí no puede salir ni un cobro perdido ni una clave vieja en uso.</summary>
public class ResistenciaPruebas : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private readonly ServidorDePrueba _servidor = new();

    public ValueTask InitializeAsync() => _servidor.InitializeAsync();

    public async ValueTask DisposeAsync()
    {
        await _servidor.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task Si_se_corta_al_echar_a_un_movil_la_clave_se_cambia_en_la_orden_siguiente()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        using var perdido = await p.ConectarAsync();
        await perdido.EnviarAsync(perdido.Cobro("F-2027-0007", "407", "2027-04-30"));
        var antes = p.Almacen.Leer()!;

        _servidor.Parar();
        Assert.Equal(1, (await p.OrdenAsync("desconectar")).Salida);
        await _servidor.VolverAsync();
        Assert.Equal(antes.Clave, p.Almacen.Leer()!.Clave);
        Assert.True(p.Almacen.Leer()!.ClavePorCambiar);

        // Le toca a la tarea programada, que es la primera que pasa. Y no se pierde el cobro que dejó
        var (salida, texto) = await p.OrdenAsync("sincronizar");
        Assert.Equal(0, salida);
        Assert.Contains("Móviles desconectados. Cambiando la clave", texto, StringComparison.Ordinal);
        Assert.Equal("DISPOSITIVO_REVOCADO", await perdido.CodigoDeErrorAsync());
        Assert.NotEqual(antes.Clave, p.Almacen.Leer()!.Clave);
        Assert.False(p.Almacen.Leer()!.ClavePorCambiar);
        using var nuevo = await p.ConectarAsync();
        Assert.Equal(78_600, nuevo.Pendiente);
    }

    [Fact]
    public async Task Lo_que_se_estropea_en_el_servidor_se_repara_solo()
    {
        using var pc = await Ordenador.ActivarAsync(_servidor, Escenarios.JuegoDeDatos(new Infraestructura.Pdf.GeneradorPdf()));
        await pc.PasarAsync();
        using var m = await pc.EmparejarAsync();
        await m.DescargarAsync();
        Assert.Equal(0, (await pc.PasarAsync()).Reparados);

        // Unas letras en medio de todo lo que hay, como si fallara el disco. Las sumas que constan siguen igual: mirando la lista, está todo bien
        using (var c = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_servidor.BaseDatos};Pooling=False"))
        {
            c.Open();
            foreach (var tabla in new[] { "paquete", "documento" })
            {
                using var o = c.CreateCommand();
                o.CommandText = $"UPDATE {tabla} SET contenido = substr(contenido, 1, 80) || 'AAAABBBB' || substr(contenido, 89)";
                Assert.True(o.ExecuteNonQuery() >= 4);
            }
        }

        await Assert.ThrowsAnyAsync<Exception>(m.DescargarAsync);
        var reparados = 0;
        for (var i = 0; i < Math.Max(pc.Estado.Paquetes.Count, pc.Estado.Documentos.Count); i++)
        {
            if (i == 2) pc.Reiniciar(); // El turno se recuerda: si no, siempre se miraría lo mismo
            reparados += (await pc.PasarAsync()).Reparados;
        }

        Assert.InRange(reparados, pc.Estado.Documentos.Count + 1, pc.Estado.Documentos.Count + pc.Estado.Paquetes.Count);
        await m.DescargarAsync();
        Assert.Equal(119_300, m.Pendiente);
        var pdf = m.Facturas.Values.Where(f => f.Pdf is not null).Select(f => f.Pdf!).ToList();
        Assert.True(pdf.Count > 5);
        foreach (var d in pdf) Assert.Equal(d.Tamano, (await m.PdfAsync(d)).Length);
        Assert.Equal((0, 0, 0), await pc.PasarAsync() is var r ? (r.Reparados, r.Publicados, r.PdfSubidos) : default);
    }

    [Fact]
    public async Task Que_no_se_pueda_repasar_no_impide_publicar()
    {
        var bajadas = 0;
        using var pc = await Ordenador.ActivarAsync(_servidor, Escenarios.JuegoDeDatos(), () => new LimitesPruebas.RedQueContesta(p =>
            p.Method == HttpMethod.Get && p.RequestUri!.AbsolutePath.StartsWith("/v1/paquetes/", StringComparison.Ordinal) && ++bajadas > 0 ? (HttpStatusCode.InternalServerError, "") : null));
        await pc.PasarAsync();
        pc.F.Cobrar(pc.F.Factura("F-2027-0007").Id, "2027-04-30", "407");
        Assert.Equal((0, 1), await pc.PasarAsync() is var r ? (r.Reparados, r.Publicados) : default);
        Assert.True(bajadas > 0);
        using var m = await pc.EmparejarAsync();
        await m.DescargarAsync();
        Assert.Equal(78_600, m.Pendiente);
    }

    [Fact]
    public async Task Borrar_la_nube_no_pierde_lo_que_el_movil_ya_habia_enviado()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        using (var m = await p.ConectarAsync())
        {
            await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30"));
            Assert.Equal(0, (await p.OrdenAsync("borrar-nube")).Salida);
        }

        Assert.Null(p.Almacen.Leer());
        await p.ActivarAsync(_servidor);
        using var otro = await p.ConectarAsync();
        Assert.Equal(78_600, otro.Pendiente);
    }

    [Fact]
    public async Task Si_queda_una_pregunta_sin_contestar_se_avisa_antes_de_borrar()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        using var m = await p.ConectarAsync();
        await m.EnviarAsync(m.Cobro("F-2027-0007", "500", "2027-04-30")); // Se debían 407
        p.Consola.NoA = "espera una respuesta";
        var (_, texto) = await p.OrdenAsync("borrar-nube");
        Assert.Contains("1 cobro del móvil espera una respuesta y no se apuntará en FactuDesk", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("Borrado", texto, StringComparison.Ordinal);
        Assert.Equal("", await m.CodigoDeErrorAsync()); // El móvil sigue conectado, y se le puede contestar
        p.Consola.NoA = null;
        Assert.Contains("Borrado", (await p.OrdenAsync("borrar-nube")).Texto, StringComparison.Ordinal);
        Assert.Equal("DISPOSITIVO_REVOCADO", await m.CodigoDeErrorAsync());
    }

    [Fact]
    public async Task Se_puede_borrar_la_nube_aunque_FactuDesk_no_se_abra_pero_avisa()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        await File.WriteAllBytesAsync(Path.Combine(p.Local, "FactuDeskPruebasDatos", "clave.dat"), new byte[80], Ct);
        p.Consola.NoA = "se perderá";
        Assert.DoesNotContain("Borrado", (await p.OrdenAsync("borrar-nube")).Texto, StringComparison.Ordinal);
        p.Consola.NoA = null;
        var (salida, texto) = await p.OrdenAsync("borrar-nube");
        Assert.Equal(0, salida);
        Assert.Contains("No se puede abrir la clave de tus datos", texto, StringComparison.Ordinal);
        Assert.Contains("Borrado", texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task El_codigo_no_se_queda_a_la_vista_si_se_corta()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        p.Consola.AlVerElQr = _ =>
        {
            _servidor.Parar();
            return Task.CompletedTask;
        };
        var (salida, texto) = await p.OrdenAsync("emparejar");
        Assert.Equal(1, salida);
        Assert.Contains("No se puede conectar con el servidor", texto, StringComparison.Ordinal);
        Assert.Null(p.Consola.Qr);
    }

    [Fact]
    public async Task Si_hay_mas_de_un_movil_conectado_lo_dice()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        using var uno = await p.ConectarAsync();
        MovilDePrueba? dos = null;
        p.Consola.AlVerElQr = async qr => await (dos = new MovilDePrueba(CodigoConexion.Leer(qr))).RegistrarAsync();
        var (_, texto) = await p.OrdenAsync("emparejar");
        Assert.Contains("Ahora hay 2 móviles conectados: Samsung de Ana, Samsung de Ana", texto, StringComparison.Ordinal);
        dos!.Dispose();
    }

    [Fact]
    public async Task Volver_a_activar_el_mismo_ordenador_no_olvida_lo_ya_decidido()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        using (var m = await p.ConectarAsync()) await m.EnviarAsync(m.Cobro("F-2027-0007", "500", "2027-04-30"));
        await p.OrdenAsync("sincronizar");
        await p.ActivarAsync(_servidor);
        Assert.Contains("1 cobro del móvil espera una respuesta", (await p.OrdenAsync("estado")).Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Las_dudas_se_ven_en_el_ordenador_y_se_contestan_desde_cualquier_movil()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        Operacion o;
        using (var perdido = await p.ConectarAsync()) o = await perdido.EnviarAsync(perdido.Cobro("F-2027-0007", "500", "2027-04-30", nota: "En mano")); // Se debían 407
        await p.OrdenAsync("desconectar");
        var texto = (await p.OrdenAsync("estado")).Texto;
        Assert.Contains("1 cobro del móvil espera una respuesta", texto, StringComparison.Ordinal);
        Assert.Contains("F-2027-0007: 500,00\u00a0€, del 30/04/2027", texto, StringComparison.Ordinal);

        // Al móvil nuevo le llega entero, y puede contestar por el que ya no está
        using var otro = await p.ConectarAsync();
        var duda = otro.Respuestas[o.Uid].Cobro!;
        Assert.Equal((o.Factura, 50_000L, "En mano"), (duda.Factura, duda.Importe!.Value, duda.Nota));
        await otro.EnviarAsync(MovilDePrueba.Contestar(o, DecisionMovil.Aplicar));
        await p.OrdenAsync("sincronizar");
        await otro.DescargarAsync();
        Assert.Equal((50_000, null), (otro.Facturas["F-2027-0007"].Cobrado, otro.Respuestas[o.Uid].Cobro));
    }

    [Fact]
    public async Task Un_cobro_de_la_edicion_de_pruebas_no_llega_a_los_datos_reales()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        using var m = await p.ConectarAsync();
        var o = await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30") with { Edicion = EdicionDatos.Real });
        Assert.Equal(0, (await p.OrdenAsync("sincronizar")).Salida);
        await m.DescargarAsync();
        Assert.Equal((EstadoOperacion.Descartada, MotivoOperacion.NoValida, 119_300), (m.Respuestas[o.Uid].Estado, m.Respuestas[o.Uid].Motivo!.Value, m.Pendiente));
    }

    [Fact]
    public async Task Una_orden_de_la_otra_edicion_se_descarta_y_no_se_cumple_despues()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        using var m = await p.ConectarAsync();
        var cobro = await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30"));
        await p.OrdenAsync("sincronizar");
        var ajena = await m.EnviarAsync(MovilDePrueba.Deshacer(cobro) with { Edicion = EdicionDatos.Real });
        for (var i = 0; i < 2; i++) await p.OrdenAsync("sincronizar");
        await m.DescargarAsync();
        Assert.Equal((EstadoOperacion.Descartada, EstadoOperacion.Aplicada, 78_600), (m.Respuestas[ajena.Uid].Estado, m.Respuestas[cobro.Uid].Estado, m.Pendiente));
    }

    [Theory]
    [InlineData("substr(contenido, 1, length(contenido) - 3)")]
    [InlineData("substr(contenido, 1, 80) || '*' || substr(contenido, 82)")]
    [InlineData("substr(contenido, 1, 80) || 'AAAABBBB' || substr(contenido, 89)")]
    public async Task Un_cobro_estropeado_en_el_servidor_no_para_a_los_demas(string estropicio)
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        using var m = await p.ConectarAsync();
        var malo = await m.EnviarAsync(m.Cobro("F-2027-0008", "100", "2027-04-30"));
        await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30"));
        Estropear();
        Assert.Contains("1 orden nueva del móvil", (await p.OrdenAsync("sincronizar")).Texto, StringComparison.Ordinal);
        await m.DescargarAsync();
        Assert.Equal(78_600, m.Pendiente);
        Assert.False(m.Respuestas.ContainsKey(malo.Uid)); // El móvil verá que no consta, y lo enviará otra vez
        await m.EnviarAsync(malo);

        // Tampoco impide echar a un móvil perdido y cambiar la clave
        Estropear();
        var antes = p.Almacen.Leer()!.Clave;
        Assert.Equal(0, (await p.OrdenAsync("desconectar")).Salida);
        Assert.NotEqual(antes, p.Almacen.Leer()!.Clave);

        void Estropear()
        {
            using var c = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_servidor.BaseDatos};Pooling=False");
            c.Open();
            using var o = c.CreateCommand();
            o.CommandText = $"UPDATE operacion SET contenido = {estropicio} WHERE uid = '{malo.Uid:D}'";
            Assert.Equal(1, o.ExecuteNonQuery());
        }
    }

    [Fact]
    public async Task Con_la_pregunta_del_PIN_en_la_ventana_la_tarea_sigue_trabajando()
    {
        using var p = new Puesto();
        new FactuDesk.Aplicacion.Seguridad.ServicioBloqueo(p.F.Bd, p.F.Reloj).Poner("482915");
        p.Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        p.Consola.Clave = "482915";
        using var m = await p.ConectarAsync();
        await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30"));
        var mientras = "";
        p.Consola.AlPedirSecreto = () => mientras = p.OrdenAsync("sincronizar", "--solo").GetAwaiter().GetResult().Texto;
        using var otro = await p.ConectarAsync();
        Assert.Contains("1 orden nueva del móvil", mientras, StringComparison.Ordinal);
        Assert.Equal(78_600, otro.Pendiente);
    }

    [Fact]
    public async Task Si_no_llega_la_respuesta_a_la_despedida_se_puede_terminar_de_borrar()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        await p.OrdenAsync("programar");
        var e = p.Almacen.Leer()!;
        using (var s = new ClienteServidor(e.Servidor, e.Credencial)) await s.DespedirseAsync(Ct); // Aquí se apaga el ordenador
        Assert.Contains("El servidor ya no conoce a este ordenador", (await p.OrdenAsync("sincronizar")).Texto, StringComparison.Ordinal);
        var (salida, texto) = await p.OrdenAsync("borrar-nube");
        Assert.Equal((0, true), (salida, texto.Contains("El Enlace ha quedado desactivado", StringComparison.Ordinal)));
        Assert.Null(p.Almacen.Leer());
        Assert.Empty(p.Tarea.Puestas);
        Assert.Equal(0, (await p.OrdenAsync("activar", _servidor.Direccion.ToString())).Salida); // Sin sustituir a nadie
    }

    [Fact]
    public async Task Antes_de_sustituir_al_ordenador_avisa_de_las_facturas_que_solo_quedan_en_el_movil()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        using var m = await p.ConectarAsync();
        var e = p.Almacen.Leer()!;
        e.Facturas[Guid.NewGuid()] = "F-2027-0099"; // Se publicó, y no está en la copia que se ha restaurado
        p.Almacen.Guardar(e);
        p.Consola.NoA = "¿Seguir sin ellas?";
        var (_, texto) = await p.ActivarAsync(_servidor);
        Assert.Contains("mira antes en el móvil que su última factura está también en FactuDesk", texto, StringComparison.Ordinal); // En uno nuevo no se sabe cuáles
        Assert.Contains("En FactuDesk faltan facturas que el móvil tiene: F-2027-0099", texto, StringComparison.Ordinal);
        Assert.Contains("No se ha cambiado nada", texto, StringComparison.Ordinal);
        Assert.Equal("", await m.CodigoDeErrorAsync()); // Las sigue teniendo
        p.Consola.NoA = null;
        Assert.Equal(0, (await p.ActivarAsync(_servidor)).Salida);
        Assert.Equal("ORDENADOR_SUSTITUIDO", await m.CodigoDeErrorAsync());
    }

    [Fact]
    public async Task Si_la_tarea_lleva_dias_sin_poder_el_estado_dice_por_que()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        await p.OrdenAsync("programar");
        Assert.DoesNotContain("ATENCIÓN", (await p.OrdenAsync("estado")).Texto, StringComparison.Ordinal);
        await File.WriteAllBytesAsync(Path.Combine(p.Local, "FactuDeskPruebasDatos", "clave.dat"), new byte[80], Ct);
        p.F.Reloj.Ahora = p.F.Reloj.Ahora.AddDays(7);
        var (salida, texto) = await p.OrdenAsync("estado");
        Assert.Equal(0, salida);
        Assert.Contains("ATENCIÓN: hace más de una hora que no se publica nada", texto, StringComparison.Ordinal);
        Assert.Contains("ATENCIÓN: no se puede publicar. No se puede abrir la clave de tus datos", texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sin_FactuDesk_en_el_ordenador_se_puede_echar_a_un_movil_y_borrar_la_nube()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        using var m = await p.ConectarAsync();
        Directory.Delete(Path.Combine(p.Local, "FactuDeskPruebasDatos"), recursive: true);
        Assert.Contains("No hay datos de FactuDesk", (await p.OrdenAsync("desconectar")).Texto, StringComparison.Ordinal);
        Assert.Equal("DISPOSITIVO_REVOCADO", await m.CodigoDeErrorAsync()); // Echado está. La clave se cambiará cuando se puedan apuntar los cobros que dejó
        Assert.Contains("Borrado", (await p.OrdenAsync("borrar-nube")).Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_FactuDesk_pide_PIN_tambien_se_pide_para_conectar_un_movil()
    {
        using var p = new Puesto();
        new FactuDesk.Aplicacion.Seguridad.ServicioBloqueo(p.F.Bd, p.F.Reloj).Poner("482915");
        p.Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        p.Consola.Clave = "111111";
        var (salida, texto) = await p.OrdenAsync("emparejar");
        Assert.Equal(1, salida);
        Assert.Contains("Ese no es el PIN de FactuDesk", texto, StringComparison.Ordinal);
        p.Consola.Clave = "482915";
        using var m = await p.ConectarAsync();
        Assert.Equal(119_300, m.Pendiente);
    }

    [Fact]
    public async Task Tras_restaurar_se_pregunta_antes_de_quitar_facturas_del_movil_y_la_tarea_sola_no_espera_respuesta()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        using var m = await p.ConectarAsync();
        var e = p.Almacen.Leer()!;
        e.Facturas[Guid.NewGuid()] = "F-2027-0099"; // Una que se publicó y ya no está en FactuDesk
        p.Almacen.Guardar(e);
        Assert.Equal(1, (await p.OrdenAsync("sincronizar", "--solo")).Salida);
        p.Consola.Responde = false;
        var (_, texto) = await p.OrdenAsync("sincronizar");
        Assert.Contains("En FactuDesk faltan facturas que el móvil tiene: F-2027-0099", texto, StringComparison.Ordinal);
        Assert.Contains("No se ha publicado nada", texto, StringComparison.Ordinal);
        p.Consola.Responde = true;
        Assert.Equal(0, (await p.OrdenAsync("sincronizar")).Salida);
        Assert.Contains("Todo al día", (await p.OrdenAsync("sincronizar", "--solo")).Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Lo_que_queda_en_el_registro_al_fallar_la_red_no_dice_donde_esta_el_servidor()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(_servidor);
        _servidor.Parar();
        Assert.Equal(1, (await p.OrdenAsync("sincronizar")).Salida);
        var registros = string.Concat(Directory.EnumerateFiles(p.Local, "*.log", SearchOption.AllDirectories).Select(File.ReadAllText));
        Assert.Contains("No se puede conectar", registros, StringComparison.Ordinal);
        Assert.DoesNotContain("127.0.0.1", registros, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("s", true)]
    [InlineData(" Sí ", true)]
    [InlineData("SI", true)]
    [InlineData("salir", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Solo_vale_como_si_quien_dice_que_si(string? respuesta, bool es) => Assert.Equal(es, ConsolaDelSistema.EsSi(respuesta));

    [Fact]
    public void Las_lineas_largas_se_parten_por_palabras_y_con_su_sangria()
    {
        Assert.Equal(["uno dos", "tres"], ConsolaDelSistema.Partir("uno dos tres", 8));
        Assert.Equal(["  1. Entra en", "  la página"], ConsolaDelSistema.Partir("  1. Entra en la página", 14));
        Assert.Equal([""], ConsolaDelSistema.Partir("", 40));
    }

    /// <summary>Un servidor de verdad, con alguien delante que cambia lo que contesta.</summary>
    private sealed class Mentiroso(Func<HttpRequestMessage, HttpResponseMessage, HttpResponseMessage> cambiar) : DelegatingHandler(new SocketsHttpHandler())
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => cambiar(request, await base.SendAsync(request, cancellationToken));
    }

    private static HttpResponseMessage Json(string texto, HttpStatusCode estado = HttpStatusCode.OK, string tipo = "application/json") => new(estado) { Content = new StringContent(texto, Encoding.UTF8, tipo) };

    [Fact]
    public async Task Una_version_imposible_no_deja_sin_publicar_para_siempre()
    {
        var mentir = true;
        using var pc = await Ordenador.ActivarAsync(_servidor, Escenarios.JuegoDeDatos(), () => new Mentiroso((p, r) =>
            mentir && p.Method == HttpMethod.Get && p.RequestUri!.AbsolutePath == "/v1/paquetes" ? Json($$"""{"paquetes":[{"nombre":"clientes","version":{{int.MaxValue - 1}},"suma":"x"}]}""") : r));
        await pc.PasarAsync();
        mentir = false;
        pc.Estado.Paquetes.Clear(); // Que tenga algo que publicar
        await pc.PasarAsync();
        Assert.InRange((await pc.Servidor.PaquetesAsync(Ct)).Single(x => x.Nombre == "clientes").Version, 1, 10);
    }

    [Fact]
    public async Task Un_servidor_que_no_termina_nunca_de_dar_cobros_no_lo_deja_colgado()
    {
        using var pc = await Ordenador.ActivarAsync(_servidor, Escenarios.JuegoDeDatos(), () => new Mentiroso((p, r) =>
            p.Method == HttpMethod.Get && p.RequestUri!.AbsolutePath == "/v1/operaciones" ? Json($$"""{"operaciones":[{"numero":1,"uid":"{{Guid.NewGuid()}}","dispositivo":"x","contenido":"AAAA"}],"hayMas":true}""") : r));
        Assert.Contains("no contesta como debe", (await Assert.ThrowsAsync<EnlaceException>(pc.PasarAsync)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Lo_que_escribe_el_servidor_no_sale_en_la_ventana()
    {
        using var malo = new ClienteServidor(_servidor.Direccion, Credencial.Nueva(), new Mentiroso((_, _) => Json("""{"codigo":"OTRA_COSA","title":"\u001b[2JLlama a este teléfono"}""", HttpStatusCode.Conflict, "application/problem+json")), TimeSpan.Zero);
        var e = await Assert.ThrowsAsync<ServidorException>(() => malo.PaquetesAsync(Ct));
        Assert.Equal(("OTRA_COSA", "El servidor no ha podido hacerlo (OTRA_COSA)."), (e.Codigo, e.Message));
        using var peor = new ClienteServidor(_servidor.Direccion, Credencial.Nueva(), new Mentiroso((_, _) => Json("""{"codigo":"\u001b[2J","title":"x"}""", HttpStatusCode.Conflict, "application/problem+json")), TimeSpan.Zero);
        Assert.DoesNotContain('\u001b', (await Assert.ThrowsAsync<EnlaceException>(() => peor.PaquetesAsync(Ct))).Message);
    }

    [Fact]
    public void Una_direccion_con_acentos_va_en_el_codigo_como_la_entiende_el_movil() =>
        Assert.StartsWith("FACTUDESK1;https://xn--buzn-sqa.example;", new CodigoConexion(new Uri("https://buzón.example/"), Credencial.AlAzar(16), ClavesMovil.Nueva()).Texto, StringComparison.Ordinal);
}

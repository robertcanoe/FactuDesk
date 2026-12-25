using FactuDesk.Enlace.Cifrado;

namespace FactuDesk.Enlace.Pruebas;

/// <summary>Lo que ve quien abre el programa desde el menú Inicio, contra el servidor de verdad.</summary>
public class AsistentePruebas
{
    private static Func<string> Escribe(string texto) => () => texto;

    private static readonly Func<string> Intro = Escribe("");

    private static async Task<(int Salida, string Texto)> AbrirAsync(Puesto p, params Func<string>[] respuestas)
    {
        foreach (var r in respuestas) p.Consola.Respuestas.Enqueue(r);
        return await p.OrdenAsync();
    }

    /// <summary>Pega en el servidor la clave que el asistente ha dejado copiada, como haría el usuario en el panel de Cloudflare.</summary>
    private static Func<string> PegarLaClave(Puesto p, ServidorDePrueba s) => () =>
    {
        s.CambiarClaveAsync(p.Consola.Copiado!).GetAwaiter().GetResult();
        return "";
    };

    private static async Task<ServidorDePrueba> ServidorAsync()
    {
        var s = new ServidorDePrueba();
        await s.InitializeAsync();
        return s;
    }

    [Fact]
    public async Task De_abrirlo_por_primera_vez_a_tener_el_movil_conectado()
    {
        await using var servidor = await ServidorAsync();
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        MovilDePrueba? movil = null;
        p.Consola.AlVerElQr = async qr => await (movil = new MovilDePrueba(CodigoConexion.Leer(qr))).RegistrarAsync();

        var (salida, texto) = await AbrirAsync(p,
            Intro, Escribe("mi servidor"), Escribe("http://buzon.ejemplo.example"), Escribe(servidor.Direccion + "otra/cosa"), Escribe($"  {servidor.Direccion}  "),
            Intro, Intro, PegarLaClave(p, servidor),
            Intro,
            Escribe("1"), Escribe("4"), Escribe("7"), Escribe("4"), Escribe("0"));
        await p.Consola.Escaneo!;

        Assert.Equal(0, salida);
        Assert.Equal("dash.cloudflare.com", p.Consola.Abierta!.Host);
        Assert.Equal(43, p.Consola.Copiado!.Length);
        Assert.DoesNotContain(p.Consola.Copiado, texto, StringComparison.Ordinal);
        Assert.Contains("no es una dirección", texto, StringComparison.Ordinal);
        Assert.Contains("tiene que empezar por «https://»", texto, StringComparison.Ordinal);
        Assert.Contains("sin nada detrás", texto, StringComparison.Ordinal);
        Assert.Contains("El servidor aún no conoce esa clave", texto, StringComparison.Ordinal); // La primera vez que se pulsa Intro no se había puesto
        Assert.Contains("Publicado: 3 listas y 10 PDF", texto, StringComparison.Ordinal);
        Assert.Contains("Conectado: Samsung de Ana", texto, StringComparison.Ordinal);
        Assert.Contains("Se pone al día solo, cada 15 minutos", texto, StringComparison.Ordinal);
        Assert.Contains("ATENCIÓN: no se está poniendo al día solo", texto, StringComparison.Ordinal);
        Assert.Contains("Todo al día", texto, StringComparison.Ordinal);
        Assert.Equal(["pruebas"], p.Tarea.Puestas);
        using var m = movil!;
        await m.DescargarAsync();
        Assert.Equal(119_300, m.Pendiente);

        // Al volver a abrirlo ya no pregunta nada: enseña cómo está
        (salida, texto) = await AbrirAsync(p, Escribe("0"));
        Assert.Equal(0, salida);
        Assert.DoesNotContain("1 de 4", texto, StringComparison.Ordinal);
        Assert.Contains("Samsung de Ana · desde el", texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Se_puede_cerrar_a_medias_y_volver()
    {
        await using var servidor = await ServidorAsync();
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        Assert.Equal(1, (await AbrirAsync(p, Escribe($"{servidor.Direccion}"), Intro)).Salida); // Cierra sin haber puesto la clave
        Assert.Empty(p.Tarea.Puestas);
        Assert.False(File.Exists(Path.Combine(p.Local, "FactuDeskEnlaceDatos", "pruebas", "estado.dat")));

        // Cierra con el QR sin escanear: lo publicado y la tarea se quedan
        Assert.Equal(0, (await AbrirAsync(p, Escribe($"{servidor.Direccion}"), Intro, PegarLaClave(p, servidor))).Salida);
        Assert.Equal(["pruebas"], p.Tarea.Puestas);
        Assert.Contains("No hay ningún móvil conectado", (await AbrirAsync(p, Escribe("0"))).Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task De_la_edicion_de_pruebas_a_la_real()
    {
        await using var servidor = await ServidorAsync();
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await AbrirAsync(p, Escribe($"{servidor.Direccion}"), Intro, PegarLaClave(p, servidor));
        p.Con("FactuDeskDatos");

        // Dice que no, y no cambia nada; dice que sí, y la de pruebas deja de publicar
        p.Consola.Responde = false;
        var (_, texto) = await AbrirAsync(p, Escribe("3"), Escribe("2"), Escribe($"{servidor.Direccion}"), Intro, PegarLaClave(p, servidor), Intro);
        Assert.Contains("ya tenía un ordenador conectado, u otra edición", texto, StringComparison.Ordinal);
        Assert.Contains("No se ha cambiado nada", texto, StringComparison.Ordinal);
        Assert.Equal(["pruebas"], p.Tarea.Puestas);
        p.Consola.Responde = true;
        (_, texto) = await AbrirAsync(p, Escribe("2"), Escribe($"{servidor.Direccion}"), Intro, PegarLaClave(p, servidor), Intro);
        Assert.Contains("Publicado: 3 listas y 10 PDF", texto, StringComparison.Ordinal);
        Assert.Equal(["real"], p.Tarea.Puestas);
        Assert.Contains("Falta activar", (await p.OrdenAsync("sincronizar", "--edicion", "pruebas")).Texto, StringComparison.Ordinal);
        Assert.Contains("Todo al día", (await p.OrdenAsync("sincronizar", "--edicion", "real")).Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_FactuDesk_no_esta_listo_lo_dice_antes_de_pedir_nada()
    {
        using var p = new Puesto();
        var (salida, texto) = await AbrirAsync(p, Intro);
        Assert.Equal(1, salida);
        Assert.Contains("todavía no hay datos de FactuDesk", texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_Windows_no_puede_abrir_lo_que_recordaba_se_vuelve_a_conectar()
    {
        await using var servidor = await ServidorAsync();
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await AbrirAsync(p, Escribe($"{servidor.Direccion}"), Intro, PegarLaClave(p, servidor));
        await File.WriteAllBytesAsync(Path.Combine(p.Local, "FactuDeskEnlaceDatos", "pruebas", "estado.dat"), new byte[500], TestContext.Current.CancellationToken);
        var (salida, texto) = await AbrirAsync(p, Escribe($"{servidor.Direccion}"), Intro, PegarLaClave(p, servidor));
        Assert.Equal(0, salida);
        Assert.Contains("son de otro usuario o de otro ordenador", texto, StringComparison.Ordinal);
        Assert.Contains("Publicado: 3 listas y 10 PDF", texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_el_servidor_ya_no_conoce_a_este_ordenador_se_vuelve_a_conectar_desde_la_ventana()
    {
        await using var servidor = await ServidorAsync();
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await AbrirAsync(p, Escribe($"{servidor.Direccion}"), Intro, PegarLaClave(p, servidor));
        using (var otro = new Puesto().Con("FactuDeskPruebasDatos"))
        {
            otro.Consola.Clave = p.Consola.Copiado!;
            Assert.Equal(0, (await otro.ActivarAsync(servidor)).Salida);
        }

        // Si dice que no, se queda en el menú. Desde allí también se puede salir
        p.Consola.NoA = "volver a conectar este ordenador";
        var (salida, texto) = await AbrirAsync(p, Escribe("1"), Escribe("0"));
        Assert.Equal(0, salida);
        Assert.Contains("Se ha activado otro ordenador en este servidor", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("--sustituir", texto, StringComparison.Ordinal); // En la ventana no se escriben órdenes
        Assert.NotNull(p.Almacen.Leer());

        p.Consola.NoA = null;
        (salida, texto) = await AbrirAsync(p, Escribe($"{servidor.Direccion}"), Intro, PegarLaClave(p, servidor));
        Assert.Equal(0, salida);
        Assert.Contains("¿Quieres volver a conectar este ordenador?", texto, StringComparison.Ordinal);
        Assert.Contains("Publicado: 3 listas y 10 PDF", texto, StringComparison.Ordinal);
        Assert.Contains("Todo al día", (await p.OrdenAsync("sincronizar")).Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Borrarlo_todo_desde_el_menu()
    {
        await using var servidor = await ServidorAsync();
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await AbrirAsync(p, Escribe($"{servidor.Direccion}"), Intro, PegarLaClave(p, servidor));
        var (salida, texto) = await AbrirAsync(p, Escribe("5"), Intro);
        Assert.Equal(0, salida);
        Assert.Contains("El Enlace ha quedado desactivado", texto, StringComparison.Ordinal);
        Assert.Empty(p.Tarea.Puestas);
        Assert.Contains("Falta activar", (await p.OrdenAsync("sincronizar")).Texto, StringComparison.Ordinal);

        // El servidor queda como nuevo: no recuerda a ningún ordenador, y no hay que sustituir a nadie para volver a empezar
        p.Consola.Clave = p.Consola.Copiado!;
        Assert.Equal(0, (await p.OrdenAsync("activar", servidor.Direccion.ToString())).Salida);
    }
}

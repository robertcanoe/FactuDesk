using System.Security.Cryptography;
using System.Text;
using FactuDesk.Enlace.Cifrado;
using FactuDesk.Enlace.Contrato;
using FactuDesk.Enlace.Servidor;
using ZXing;

namespace FactuDesk.Enlace.Pruebas;

internal sealed class ConsolaDePrueba : IConsola
{
    private readonly StringBuilder _texto = new();

    public string Clave { get; set; } = ServidorDePrueba.ClaveInstalacion;
    public bool Responde { get; set; } = true;
    public string? Qr { get; private set; }

    /// <summary>Lo que escribe quien está delante, pregunta a pregunta. Cuando se acaba, es que ha cerrado la ventana.</summary>
    public Queue<Func<string>> Respuestas { get; } = new();
    public string? Copiado { get; private set; }
    public Uri? Abierta { get; private set; }
    public bool EsInteractiva => Respuestas.Count > 0;

    /// <summary>Lo que hace alguien con un móvil al ver el código.</summary>
    public Func<string, Task>? AlVerElQr { get; set; }

    /// <summary>Para contestar que no a una pregunta concreta. A las demás, lo que diga <see cref="Responde"/>.</summary>
    public string? NoA { get; set; }
    public Task? Escaneo { get; private set; }

    public string Tomar()
    {
        var t = _texto.ToString();
        _texto.Clear();
        return t;
    }

    public void Escribir(string texto = "") => _texto.AppendLine(texto);

    public string? Leer(string pregunta)
    {
        Escribir(pregunta);
        return Respuestas.TryDequeue(out var r) ? r() : null;
    }

    /// <summary>Lo que pasa mientras la pregunta está en la ventana.</summary>
    public Action? AlPedirSecreto { get; set; }

    public string LeerSecreto(string pregunta)
    {
        AlPedirSecreto?.Invoke();
        return Clave;
    }

    public void Copiar(string texto) => Copiado = texto;

    public void Abrir(Uri pagina) => Abierta = pagina;

    public bool Confirmar(string pregunta)
    {
        Escribir(pregunta);
        return Responde && !(NoA is { } no && pregunta.Contains(no, StringComparison.Ordinal));
    }

    public void EnsenarQr(string contenido) => (Qr, Escaneo) = (contenido, AlVerElQr?.Invoke(contenido));

    public void QuitarQr() => Qr = null;
}

internal sealed class TareaDePrueba : ITareaProgramada
{
    public HashSet<string> Puestas { get; } = [];

    public bool Esta(string edicion) => Puestas.Contains(edicion);

    public void Poner(string edicion) => Puestas.Add(edicion);

    public void Quitar(string edicion) => Puestas.Remove(edicion);
}

/// <summary>Un ordenador con Windows, visto desde el Enlace: sus carpetas, su ventana y su programador de tareas.</summary>
internal sealed class Puesto : IDisposable
{
    public string Local { get; } = Path.Combine(Path.GetTempPath(), "enlace-" + Guid.NewGuid().ToString("N"));
    public ConsolaDePrueba Consola { get; } = new();
    public TareaDePrueba Tarea { get; } = new();
    public Entorno F { get; } = Escenarios.JuegoDeDatos();

    /// <summary>Deja los datos de FactuDesk donde los guarda el programa.</summary>
    public Puesto Con(string carpeta)
    {
        var destino = Path.Combine(Local, carpeta);
        Directory.CreateDirectory(destino);
        var (ruta, clave) = F.Copiar();
        File.Move(ruta, Path.Combine(destino, "facturacion.db"));
        File.WriteAllBytes(Path.Combine(destino, "clave.dat"), Ordenador.Protector.Proteger(clave));
        return this;
    }

    public AlmacenEstado Almacen => new(Path.Combine(Local, "FactuDeskEnlaceDatos", "pruebas"), Ordenador.Protector);

    /// <summary>Conecta un móvil, como si alguien apuntara con él al código.</summary>
    public async Task<MovilDePrueba> ConectarAsync()
    {
        MovilDePrueba? movil = null;
        Consola.AlVerElQr = async qr => await (movil = new MovilDePrueba(CodigoConexion.Leer(qr))).RegistrarAsync();
        Assert.Equal(0, (await OrdenAsync("emparejar")).Salida);
        await Consola.Escaneo!;
        await movil!.DescargarAsync();
        return movil;
    }

    public async Task<(int Salida, string Texto)> OrdenAsync(params string[] args)
    {
        var salida = await new Ordenes(new EntornoEnlace { CarpetaLocal = Local, Protector = Ordenador.Protector, Consola = Consola, Tarea = Tarea, Reloj = F.Reloj, EntrePreguntas = TimeSpan.FromMilliseconds(20) })
            .EjecutarAsync(args, TestContext.Current.CancellationToken);
        return (salida, Consola.Tomar());
    }

    public Task<(int Salida, string Texto)> ActivarAsync(ServidorDePrueba s) => OrdenAsync("activar", s.Direccion.ToString(), "--sustituir");

    public void Dispose()
    {
        F.Dispose();
        if (Directory.Exists(Local)) Directory.Delete(Local, recursive: true);
    }
}

/// <summary>Las órdenes del programa, como las escribiría el usuario, contra el servidor de verdad.</summary>
public class OrdenesPruebas(ServidorDePrueba servidor) : IClassFixture<ServidorDePrueba>
{
    [Fact]
    public async Task De_no_tener_nada_a_ver_las_facturas_en_el_movil()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        Assert.Contains("Falta activar", (await p.OrdenAsync("sincronizar")).Texto, StringComparison.Ordinal);
        var (salida, texto) = await p.ActivarAsync(servidor);
        Assert.Equal((0, true), (salida, texto.Contains("Publicado: 3 listas y 10 PDF", StringComparison.Ordinal)));
        Assert.Contains("No hay ningún móvil conectado", (await p.OrdenAsync("estado")).Texto, StringComparison.Ordinal);

        MovilDePrueba? movil = null;
        p.Consola.AlVerElQr = async qr => await (movil = new MovilDePrueba(CodigoConexion.Leer(qr))).RegistrarAsync();
        (salida, texto) = await p.OrdenAsync("emparejar");
        await p.Consola.Escaneo!;
        Assert.Equal(0, salida);
        Assert.Contains("Conectado: Samsung de Ana", texto, StringComparison.Ordinal);
        Assert.Null(p.Consola.Qr); // Ya no está a la vista
        using var m = movil!;
        await m.DescargarAsync();
        Assert.Equal(119_300, m.Pendiente);

        await m.EnviarAsync(m.Cobro("F-2027-0003", "300", "2027-04-30"));
        await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30"));
        texto = (await p.OrdenAsync("sincronizar")).Texto;
        Assert.Contains("2 órdenes nuevas del móvil", texto, StringComparison.Ordinal);
        Assert.Contains("1 cobro espera una respuesta", texto, StringComparison.Ordinal);
        Assert.Contains("Todo al día", (await p.OrdenAsync()).Texto + (await p.OrdenAsync("sincronizar")).Texto, StringComparison.Ordinal);
        texto = (await p.OrdenAsync("estado")).Texto;
        Assert.Contains("Samsung de Ana · desde el", texto, StringComparison.Ordinal);
        Assert.Contains("30/04/2027", texto, StringComparison.Ordinal);

        // Se pierde el móvil: deja de entrar, y lo publicado cambia de clave
        (salida, texto) = await p.OrdenAsync("desconectar");
        Assert.Equal(0, salida);
        Assert.Equal("DISPOSITIVO_REVOCADO", await m.CodigoDeErrorAsync());
        Assert.Contains("No hay ningún móvil conectado", (await p.OrdenAsync("estado")).Texto, StringComparison.Ordinal);
        p.Consola.AlVerElQr = async qr => await (movil = new MovilDePrueba(CodigoConexion.Leer(qr))).RegistrarAsync();
        await p.OrdenAsync("emparejar");
        using var nuevo = movil!;
        await nuevo.DescargarAsync();
        Assert.Equal(78_600, nuevo.Pendiente); // Con los cobros que había apuntado el otro

        (salida, texto) = await p.OrdenAsync("borrar-nube");
        Assert.Equal(0, salida);
        Assert.Equal("DISPOSITIVO_REVOCADO", await nuevo.CodigoDeErrorAsync());
        Assert.Contains("Falta activar", (await p.OrdenAsync("estado")).Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Se_rompe_el_ordenador_y_se_pone_otro()
    {
        using var viejo = new Puesto().Con("FactuDeskPruebasDatos");
        await viejo.ActivarAsync(servidor);
        MovilDePrueba? movil = null;
        viejo.Consola.AlVerElQr = async qr => await (movil = new MovilDePrueba(CodigoConexion.Leer(qr))).RegistrarAsync();
        await viejo.OrdenAsync("emparejar");
        using var m = movil!;

        using var nuevo = new Puesto().Con("FactuDeskPruebasDatos");
        var (salida, texto) = await nuevo.OrdenAsync("activar", servidor.Direccion.ToString());
        Assert.Equal(1, salida);
        Assert.Contains("repite con «--sustituir»", texto, StringComparison.Ordinal);
        Assert.Equal(0, (await nuevo.ActivarAsync(servidor)).Salida);
        // El móvil sabe que no le han echado, y el ordenador viejo, que ya no es él
        Assert.Equal("ORDENADOR_SUSTITUIDO", await m.CodigoDeErrorAsync());
        Assert.Contains("Se ha activado otro ordenador", (await viejo.OrdenAsync("sincronizar")).Texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Las_dos_ediciones_no_se_mezclan()
    {
        using var p = new Puesto();
        Assert.Contains("No hay datos de FactuDesk", (await p.OrdenAsync("sincronizar")).Texto, StringComparison.Ordinal);
        p.Con("FactuDeskPruebasDatos");
        Assert.Contains("No hay datos de la edición «real»", (await p.OrdenAsync("sincronizar", "--edicion", "real")).Texto, StringComparison.Ordinal);
        await p.ActivarAsync(servidor);
        p.Con("FactuDeskDatos");
        Assert.Contains("las dos ediciones", (await p.OrdenAsync("sincronizar")).Texto, StringComparison.Ordinal);
        Assert.Contains("Todo al día", (await p.OrdenAsync("sincronizar", "--edicion", "pruebas")).Texto, StringComparison.Ordinal);
        Assert.Contains("Falta activar", (await p.OrdenAsync("sincronizar", "--edicion", "real")).Texto, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("http://buzon.ejemplo.example", "https")]
    [InlineData("https://buzon.ejemplo.example/otra/cosa", "sin nada detrás")]
    [InlineData("buzon", "Escribe la dirección")]
    public async Task Una_direccion_que_no_vale_se_rechaza_antes_de_pedir_la_clave(string direccion, string mensaje)
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        var (salida, texto) = await p.OrdenAsync("activar", direccion);
        Assert.Equal(1, salida);
        Assert.Contains(mensaje, texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Los_errores_se_explican_y_no_se_guarda_ningun_dato_en_el_registro()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        p.Consola.Clave = "una clave equivocada, pero igual de larga";
        Assert.Contains("El servidor no reconoce la clave de instalación", (await p.ActivarAsync(servidor)).Texto, StringComparison.Ordinal);
        Assert.Contains("No conozco la orden «facturar»", (await p.OrdenAsync("facturar")).Texto, StringComparison.Ordinal);
        Assert.Contains("No entiendo «--todo»", (await p.OrdenAsync("sincronizar", "--todo")).Texto, StringComparison.Ordinal);
        p.Consola.Responde = false;
        Assert.DoesNotContain("Activado", (await p.ActivarAsync(servidor)).Texto, StringComparison.Ordinal);
        var registros = string.Concat(Directory.EnumerateFiles(p.Local, "*.log", SearchOption.AllDirectories).Select(File.ReadAllText));
        Assert.Contains("ServidorException", registros, StringComparison.Ordinal);
        foreach (var no in new[] { "equivocada", "Ana", "B12345674", "407" }) Assert.DoesNotContain(no, registros, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Al_llegar_al_limite_de_hoy_dice_a_que_hora_vuelve()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(servidor);
        using var cloudflare = new System.Net.HttpListener { Prefixes = { "http://127.0.0.1:18127/" } };
        cloudflare.Start();
        var atender = Task.Run(async () =>
        {
            var c = await cloudflare.GetContextAsync();
            (c.Response.StatusCode, c.Response.ContentType) = (429, "application/problem+json; charset=utf-8");
            c.Response.Close(Encoding.UTF8.GetBytes(LimitesPruebas.SinPeticionesHoy), willBlock: true);
        }, TestContext.Current.CancellationToken);
        var almacen = new AlmacenEstado(Path.Combine(p.Local, "FactuDeskEnlaceDatos", "pruebas"), Ordenador.Protector);
        var e = almacen.Leer()!;
        almacen.Guardar(new Estado { Servidor = new Uri("http://127.0.0.1:18127"), Credencial = e.Credencial, Clave = e.Clave });

        var (salida, texto) = await p.OrdenAsync("sincronizar");
        await atender;
        Assert.Equal(1, salida);
        // Las 00:00 UTC son las 2:00 en España, porque en el juego de datos es abril
        Assert.Contains("límite gratuito de hoy. Vuelve a funcionar solo a las 2:00", texto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dos_a_la_vez_no_se_pisan()
    {
        using var p = new Puesto().Con("FactuDeskPruebasDatos");
        await p.ActivarAsync(servidor);
        using (new AlmacenEstado(Path.Combine(p.Local, "FactuDeskEnlaceDatos", "pruebas"), Ordenador.Protector).Reservar())
            Assert.Equal((0, "El Enlace ya está trabajando en otra ventana." + Environment.NewLine), await p.OrdenAsync("sincronizar"));
        Assert.Contains("Todo al día", (await p.OrdenAsync("sincronizar")).Texto, StringComparison.Ordinal);
    }

    [Fact]
    public void El_QR_de_la_pantalla_se_puede_leer()
    {
        var lector = new BarcodeReaderGeneric { Options = { PossibleFormats = [BarcodeFormat.QR_CODE], TryHarder = true } };
        for (var vez = 0; vez < 300; vez++) // Son datos al azar: con uno solo, unas veces saldría bien y otras no
        {
            var texto = new CodigoConexion(new Uri("https://mi-buzon.una-cuenta-larga.workers.dev"), Credencial.AlAzar(16), RandomNumberGenerator.GetBytes(32)).Texto;
            var filas = ConsolaDelSistema.DibujarQr(texto).ToList();
            Assert.True(filas.Count <= 30 && filas[0].Length <= 60, $"No cabe en una ventana: {filas.Count} × {filas[0].Length}");

            // Lo que vería la cámara: cada letra, un cuadro de 4 × 8 puntos
            const int punto = 4;
            var (ancho, alto) = (filas[0].Length * punto, filas.Count * 2 * punto);
            var gris = new byte[ancho * alto];
            for (var y = 0; y < alto; y++)
                for (var x = 0; x < ancho; x++)
                {
                    var (letra, arriba) = (filas[y / (2 * punto)][x / punto], y / punto % 2 == 0);
                    gris[y * ancho + x] = letra == '█' || letra == (arriba ? '▀' : '▄') ? (byte)0 : (byte)255;
                }

            // Como la app: si el lector normal se confunde, que le pasa con uno de cada cien, el que prueba todas las combinaciones de marcas
            var fuente = new RGBLuminanceSource(gris, ancho, alto, RGBLuminanceSource.BitmapFormat.Gray8);
            Assert.Equal(texto, (lector.Decode(fuente) ?? lector.DecodeMultiple(fuente)!.First()).Text);
        }
    }

    [Fact]
    public async Task Una_direccion_que_no_es_el_buzon_se_dice()
    {
        using var otra = new ClienteServidor(servidor.Direccion, Credencial.Nueva(), new OtraCosa(), TimeSpan.Zero);
        Assert.Contains("no es el servidor", (await Assert.ThrowsAsync<EnlaceException>(() => otra.PaquetesAsync(TestContext.Current.CancellationToken))).Message, StringComparison.Ordinal);
        Assert.Contains("no es el servidor", (await Assert.ThrowsAsync<EnlaceException>(() => otra.DesconectarAsync("x", TestContext.Current.CancellationToken))).Message, StringComparison.Ordinal);
    }

    private sealed class OtraCosa : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(
            new HttpResponseMessage(request.Method == HttpMethod.Get ? System.Net.HttpStatusCode.OK : System.Net.HttpStatusCode.NotFound) { Content = new StringContent("<html>Una página cualquiera</html>", Encoding.UTF8, "text/html") });
    }
}

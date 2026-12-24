using System.Net;
using System.Text;
using FactuDesk.Enlace.Cifrado;
using FactuDesk.Enlace.Contrato;
using FactuDesk.Enlace.Servidor;

namespace FactuDesk.Enlace.Pruebas;

/// <summary>El servidor es gratuito y tiene límites. Al llegar a uno se para y lo dice; nunca se paga por seguir.</summary>
public class LimitesPruebas(ServidorDePrueba servidor) : IClassFixture<ServidorDePrueba>
{
    /// <summary>Lo que contesta Cloudflare de verdad, copiado de su página <c>/cdn-cgi/error/1027</c> el 24-12-2026.</summary>
    internal const string SinPeticionesHoy = """
        {"type":"https://developers.cloudflare.com/support/troubleshooting/http-status-codes/cloudflare-1xxx-errors/","title":"Error 1027: This website has been temporarily rate limited","status":429,"detail":"The site owner has exceeded their Workers free tier daily request limit. The limit resets at midnight UTC.","error_code":1027,"error_name":"workers_daily_limit","error_category":"rate_limit","cloudflare_error":true,"retryable":false,"owner_action_required":true}
        """;

    private const string DemasiadoCalculo = """{"title":"Error 1102: Worker exceeded resource limits","status":503,"error_code":1102,"error_name":"worker_exceeded_resources","cloudflare_error":true,"retryable":false}""";
    private const string SinSitio = """{"status":507,"codigo":"SIN_SITIO","title":"En el servidor no cabe nada más."}""";
    private const string SinEscriturasHoy = """{"status":503,"codigo":"LIMITE_DIARIO","title":"El servidor ha llegado a su límite gratuito de hoy.","espera":9000}""";

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, SinPeticionesHoy)]
    [InlineData(HttpStatusCode.TooManyRequests, "error code: 1027")] // Así contesta workers.dev cuando bloquea, aunque se le pida otro formato
    [InlineData(HttpStatusCode.ServiceUnavailable, SinEscriturasHoy)]
    public async Task Al_acabarse_lo_gratuito_de_hoy_no_insiste(HttpStatusCode estado, string cuerpo)
    {
        using var red = new RedQueContesta(_ => (estado, cuerpo));
        using var s = new ClienteServidor(servidor.Direccion, Credencial.Nueva(), red, TimeSpan.Zero);
        Assert.Equal("LIMITE_DIARIO", (await Assert.ThrowsAsync<ServidorException>(() => s.PaquetesAsync(TestContext.Current.CancellationToken))).Codigo);
        Assert.Single(red.Contestadas);
    }

    [Fact]
    public async Task Si_Cloudflare_falla_lo_repite_y_despues_lo_dice()
    {
        using var red = new RedQueContesta(_ => (HttpStatusCode.ServiceUnavailable, DemasiadoCalculo));
        using var s = new ClienteServidor(servidor.Direccion, Credencial.Nueva(), red, TimeSpan.Zero);
        Assert.Equal("Cloudflare no ha podido atender la petición (error 1102).", (await Assert.ThrowsAsync<ServidorException>(() => s.PaquetesAsync(TestContext.Current.CancellationToken))).Message);
        Assert.Equal(4, red.Contestadas.Count);
    }

    [Fact]
    public async Task Dice_quien_es_porque_Cloudflare_no_deja_pasar_a_quien_no_lo_dice()
    {
        using var red = new RedQueContesta(_ => (HttpStatusCode.OK, """{"paquetes":[]}"""));
        using var s = new ClienteServidor(servidor.Direccion, Credencial.Nueva(), red, TimeSpan.Zero);
        await s.PaquetesAsync(TestContext.Current.CancellationToken);
        var (_, programa, admite) = Assert.Single(red.Contestadas);
        Assert.Matches(@"^FactuDeskEnlace/\d+\.\d+\.\d+$", programa);
        Assert.StartsWith("application/problem+json", admite, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData((HttpStatusCode)507, SinSitio)]
    [InlineData(HttpStatusCode.ServiceUnavailable, DemasiadoCalculo)]
    public async Task Un_PDF_que_no_se_puede_guardar_no_impide_que_lleguen_las_cifras(HttpStatusCode estado, string cuerpo)
    {
        var averiado = true;
        var red = new RedQueContesta(p => averiado && p.Method == HttpMethod.Put && p.RequestUri!.AbsolutePath.StartsWith("/v1/documentos/", StringComparison.Ordinal) ? (estado, cuerpo) : null);
        using var pc = await Ordenador.ActivarAsync(servidor, Escenarios.JuegoDeDatos(), () => red);
        Assert.Equal(new ResultadoPasada(0, 0, 0, Publicados: 3, PdfSubidos: 0, PdfSinSubir: 10), await pc.PasarAsync());
        Assert.Equal(3, red.Contestadas.Select(c => c.Ruta).Distinct().Count()); // Al tercero seguido lo deja para la próxima
        using var m = await pc.EmparejarAsync();
        await m.DescargarAsync();
        Assert.Equal((10, m.Resumen.Pendiente.Importe), (m.Facturas.Count, m.Pendiente));
        Assert.All(m.Facturas.Values, f => Assert.Null(f.Pdf));

        averiado = false;
        Assert.Equal((10, 0), await pc.PasarAsync() is var r ? (r.PdfSubidos, r.PdfSinSubir) : default);
        await m.DescargarAsync();
        Assert.All(m.Facturas.Values, f => Assert.NotNull(f.Pdf));
    }

    [Fact]
    public async Task Si_no_caben_todos_los_PDF_se_quedan_los_mas_recientes()
    {
        using var pc = await Ordenador.ActivarAsync(servidor, Escenarios.JuegoDeDatos());
        await pc.PasarAsync();
        using var m = await pc.EmparejarAsync();
        await m.DescargarAsync();
        var recientes = m.Facturas.Values.OrderByDescending(f => f.Fecha).Take(4).ToList();
        var justo = new Sincronizador(pc.Datos, pc.Almacen, pc.F.Reloj, EdicionDatos.Pruebas, sitioParaPdf: recientes.Sum(f => f.Pdf!.Tamano));
        Assert.Equal(6, (await justo.PasarAsync(pc.Estado, pc.Servidor, TestContext.Current.CancellationToken)).PdfSinSubir);
        await m.DescargarAsync();
        Assert.Equal(recientes.Select(f => f.Numero).Order(), m.Facturas.Values.Where(f => f.Pdf is not null).Select(f => f.Numero).Order());
        Assert.Equal(4, (await pc.Servidor.DocumentosAsync(TestContext.Current.CancellationToken)).Count); // Los demás se han retirado
    }

    /// <summary>Contesta en lugar del servidor. Si la respuesta es nula, deja pasar la petición al de verdad.</summary>
    internal sealed class RedQueContesta(Func<HttpRequestMessage, (HttpStatusCode Estado, string Cuerpo)?> respuesta) : DelegatingHandler(new SocketsHttpHandler())
    {
        public List<(string Ruta, string Programa, string Admite)> Contestadas { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (respuesta(request) is not var (estado, cuerpo)) return await base.SendAsync(request, cancellationToken);
            Contestadas.Add((request.RequestUri!.AbsolutePath, request.Headers.UserAgent.ToString(), request.Headers.Accept.ToString()));
            return new HttpResponseMessage(estado) { Content = new StringContent(cuerpo, Encoding.UTF8, !cuerpo.StartsWith('{') ? "text/plain" : estado == HttpStatusCode.OK ? "application/json" : "application/problem+json") };
        }
    }
}

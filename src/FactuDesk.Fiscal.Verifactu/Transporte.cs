using System.Net;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace FactuDesk.Fiscal.Verifactu;

/// <param name="FechaServidor">La hora de la AEAT, para saber si el reloj del ordenador va bien.</param>
public sealed record RespuestaHttp(HttpStatusCode Codigo, byte[] Cuerpo, DateTimeOffset? FechaServidor);

/// <summary>Lleva un mensaje a la AEAT y trae su respuesta.</summary>
public interface ITransporteAeat
{
    Task<RespuestaHttp> EnviarAsync(Uri direccion, byte[] sobre, X509Certificate2 certificado, CancellationToken cancelacion);
}

/// <summary>SOAP 1.1 sobre HTTPS, identificándose con el certificado del autónomo. El servidor se comprueba siempre.</summary>
public sealed class TransporteHttps : ITransporteAeat
{
    private const long MaximoRespuesta = 100_000_000;
    private readonly RemoteCertificateValidationCallback? _comprobarServidor;

    public TransporteHttps()
    {
    }

    /// <summary>Solo para las pruebas, que usan un servidor propio con un certificado propio.</summary>
    internal TransporteHttps(RemoteCertificateValidationCallback comprobarServidor) => _comprobarServidor = comprobarServidor;

    public TimeSpan Espera { get; init; } = TimeSpan.FromSeconds(60);

    public async Task<RespuestaHttp> EnviarAsync(Uri direccion, byte[] sobre, X509Certificate2 certificado, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(direccion);
        ArgumentNullException.ThrowIfNull(certificado);
        if (direccion.Scheme != Uri.UriSchemeHttps) throw new ArgumentException("Solo se habla con Hacienda por una conexión cifrada.", nameof(direccion));

        // Un cliente nuevo cada vez: hay un envío por minuto como mucho, y así cambiar de certificado tiene efecto al momento.
        using var manejador = new SocketsHttpHandler
        {
            AllowAutoRedirect = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(20), AutomaticDecompression = DecompressionMethods.All,
            SslOptions = new SslClientAuthenticationOptions { ClientCertificates = [certificado], LocalCertificateSelectionCallback = (_, _, _, _, _) => certificado, RemoteCertificateValidationCallback = _comprobarServidor },
        };
        using var cliente = new HttpClient(manejador) { Timeout = Espera, MaxResponseContentBufferSize = MaximoRespuesta };
        using var peticion = new HttpRequestMessage(HttpMethod.Post, direccion) { Content = new ByteArrayContent(sobre) };
        peticion.Content.Headers.ContentType = new MediaTypeHeaderValue("text/xml") { CharSet = "utf-8" };
        peticion.Headers.TryAddWithoutValidation("SOAPAction", "\"\"");
        peticion.Headers.UserAgent.ParseAdd("FactuDesk");
        using var respuesta = await cliente.SendAsync(peticion, HttpCompletionOption.ResponseContentRead, cancelacion).ConfigureAwait(false);
        return new RespuestaHttp(respuesta.StatusCode, await respuesta.Content.ReadAsByteArrayAsync(cancelacion).ConfigureAwait(false), respuesta.Headers.Date);
    }
}

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using FactuDesk.Enlace.Cifrado;

namespace FactuDesk.Enlace.Servidor;

/// <summary>El servidor ha contestado que no. Los códigos están en movil/contrato/openapi.yaml.</summary>
public sealed class ServidorException : Exception
{
    /// <summary>Se ha gastado lo gratuito de hoy. No sirve insistir: vuelve a funcionar a las 00:00 UTC.</summary>
    public const string LimiteDiario = "LIMITE_DIARIO";

    /// <summary>Ha contestado Cloudflare en lugar del servidor, para decir que no ha podido atender la petición.</summary>
    public const string Cloudflare = "CLOUDFLARE";

    /// <summary>La clave de instalación no es la que tiene el servidor.</summary>
    public const string ClaveNoValida = "CLAVE_NO_VALIDA";

    public ServidorException() : this("ERROR_INTERNO", "Algo ha fallado en el servidor.")
    {
    }

    public ServidorException(string mensaje) : this("ERROR_INTERNO", mensaje)
    {
    }

    public ServidorException(string mensaje, Exception interna) : base(mensaje, interna) => Codigo = "ERROR_INTERNO";

    public ServidorException(string codigo, string mensaje, int? version = null) : base(mensaje) => (Codigo, Version) = (codigo, version);

    public string Codigo { get; }

    /// <summary>Para el servidor, este ordenador ya no es nadie: se dio de alta otro, se vació, o se cortó la conexión justo al despedirse.</summary>
    public bool YaNoNosConoce => Codigo is "CREDENCIAL_NO_VALIDA" or "DISPOSITIVO_REVOCADO" or "ORDENADOR_SUSTITUIDO";

    /// <summary>En <c>VERSION_ANTIGUA</c>, la que tiene el servidor.</summary>
    public int? Version { get; }
}

public sealed record Aparato(string Id, string Papel, string? Nombre, DateTimeOffset CreadoEn, DateTimeOffset? UltimoAcceso, DateTimeOffset? RevocadoEn)
{
    public bool EsMovilConectado => Papel == "MOVIL" && RevocadoEn is null;
}

public sealed record PaqueteEnServidor(string Nombre, int Version, string Suma);

/// <param name="Contenido">En base 64, sin abrir. Uno estropeado no puede impedir que se lean los demás.</param>
public sealed record OperacionRecibida(long Numero, Guid Uid, string Dispositivo, string Contenido);

public sealed record PaginaOperaciones(IReadOnlyList<OperacionRecibida> Operaciones, bool HayMas);

/// <summary>Habla con la API. Repite lo que falla por la red: todo lo que hace se puede repetir sin que pase dos veces.</summary>
public sealed class ClienteServidor : IDisposable
{
    private const int VersionApi = 1;
    private const int Intentos = 4;
    private const int MaximoRespuesta = 16 * 1024 * 1024; // La más grande de las de verdad no llega a la décima parte
    private const int SinPeticionesHoy = 1027; // https://developers.cloudflare.com/workers/observability/errors/
    private const string TextoDeCloudflare = "error code: ";
    private const string OtraCosa = "Lo que hay en esa dirección no es el servidor de FactuDesk Mobile.";
    private readonly HttpClient _http;
    private readonly TimeSpan _espera;

    /// <param name="credencial">Nula solo para dar de alta el ordenador.</param>
    /// <param name="espera">Cuánto se espera antes de repetir. Cada vez el doble.</param>
    public ClienteServidor(Uri servidor, Credencial? credencial, HttpMessageHandler? red = null, TimeSpan? espera = null)
    {
        _http = new HttpClient(red ?? new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(15), PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
        {
            BaseAddress = Comprobar(servidor), Timeout = TimeSpan.FromSeconds(60), MaxResponseContentBufferSize = MaximoRespuesta,
        };
        _espera = espera ?? TimeSpan.FromSeconds(1);
        // Cloudflare no deja pasar a quien no dice quién es. Y si contesta él, que sea con un código y no con una página
        _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("FactuDeskEnlace", typeof(ClienteServidor).Assembly.GetName().Version!.ToString(3)));
        _http.DefaultRequestHeaders.Accept.ParseAdd("application/problem+json, application/json, application/octet-stream");
        if (credencial is not null) _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", $"{credencial.Id}.{credencial.Secreto}");
    }

    /// <summary>Solo HTTPS. Sin cifrar, únicamente un servidor que esté en este mismo ordenador.</summary>
    public static Uri Comprobar(Uri servidor)
    {
        ArgumentNullException.ThrowIfNull(servidor);
        if (!servidor.IsAbsoluteUri || !(servidor.Scheme == Uri.UriSchemeHttps || (servidor.Scheme == Uri.UriSchemeHttp && servidor.IsLoopback)))
            throw new EnlaceException("La dirección del servidor tiene que empezar por «https://».");
        if (servidor.UserInfo.Length > 0 || servidor.Query.Length > 0 || servidor.Fragment.Length > 0 || servidor.AbsolutePath != "/") throw new EnlaceException("Escribe solo la dirección del servidor, sin nada detrás.");
        return servidor;
    }

    /// <exception cref="EnlaceException">En esa dirección hay otra cosa, o una versión que este Enlace no entiende.</exception>
    public async Task ComprobarQueEsAsync(CancellationToken ct)
    {
        var e = await LeerAsync<EstadoServidor>("v1/estado", ct).ConfigureAwait(false);
        if (e.Servicio != "factudesk-movil") throw new EnlaceException(OtraCosa);
        if (e.Api != VersionApi) throw new EnlaceException("Ese servidor es de otra versión. Hay que actualizar el Enlace o el servidor.");
    }

    public async Task AltaAsync(string claveInstalacion, Credencial nueva, bool sustituir, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(nueva);
        try
        {
            using var _ = await PedirAsync(HttpMethod.Post, "v1/alta", () => JsonContent.Create(new { id = nueva.Id, huella = Credencial.Huella(nueva.Secreto), sustituir }), ct, claveInstalacion: claveInstalacion).ConfigureAwait(false);
        }
        catch (ServidorException e) when (e.Codigo == "CREDENCIAL_NO_VALIDA")
        {
            throw new ServidorException(ServidorException.ClaveNoValida, "El servidor no reconoce la clave de instalación.");
        }
    }

    /// <summary>Un código que vale diez minutos y una vez. Al servidor solo llega su huella.</summary>
    public async Task<string> CrearCodigoAsync(CancellationToken ct)
    {
        var codigo = Credencial.AlAzar(16);
        using var _ = await PedirAsync(HttpMethod.Post, "v1/emparejamientos", () => JsonContent.Create(new { huella = Credencial.Huella(codigo) }), ct).ConfigureAwait(false);
        return codigo;
    }

    public async Task<IReadOnlyList<Aparato>> AparatosAsync(CancellationToken ct) => (await LeerAsync<ListaAparatos>("v1/dispositivos", ct).ConfigureAwait(false)).Dispositivos;

    public Task DesconectarAsync(string id, CancellationToken ct) => HacerAsync(HttpMethod.Delete, $"v1/dispositivos/{id}", ct);

    public async Task<IReadOnlyList<PaqueteEnServidor>> PaquetesAsync(CancellationToken ct) => (await LeerAsync<ListaPaquetes>("v1/paquetes", ct).ConfigureAwait(false)).Paquetes;

    /// <exception cref="ServidorException"><c>VERSION_ANTIGUA</c> si ya hay una igual o mayor.</exception>
    public async Task PublicarAsync(string nombre, int version, byte[] sobre, CancellationToken ct)
    {
        using var _ = await PedirAsync(HttpMethod.Put, $"v1/paquetes/{nombre}", () => Sobre(sobre, ("X-Version", version.ToString(System.Globalization.CultureInfo.InvariantCulture))), ct).ConfigureAwait(false);
    }

    public Task<byte[]?> PaqueteAsync(string nombre, CancellationToken ct) => BajarAsync($"v1/paquetes/{nombre}", ct);

    public Task RetirarPaqueteAsync(string nombre, CancellationToken ct) => HacerAsync(HttpMethod.Delete, $"v1/paquetes/{nombre}", ct);

    public async Task<IReadOnlySet<string>> DocumentosAsync(CancellationToken ct)
    {
        var todos = new HashSet<string>(StringComparer.Ordinal);
        for (var despues = ""; ;)
        {
            var pagina = await LeerAsync<ListaDocumentos>($"v1/documentos?limite=1000&despues={despues}", ct).ConfigureAwait(false);
            todos.UnionWith(pagina.Documentos.Select(d => d.Id));
            if (!pagina.HayMas) return todos;
            if (pagina.Documentos.Count == 0 || string.CompareOrdinal(pagina.Documentos[^1].Id, despues) <= 0) throw new EnlaceException("El servidor no contesta como debe.");
            despues = pagina.Documentos[^1].Id;
        }
    }

    public async Task SubirDocumentoAsync(string id, byte[] sobre, CancellationToken ct)
    {
        using var _ = await PedirAsync(HttpMethod.Put, $"v1/documentos/{id}", () => Sobre(sobre), ct).ConfigureAwait(false);
    }

    public Task<byte[]?> DocumentoAsync(string id, CancellationToken ct) => BajarAsync($"v1/documentos/{id}", ct);

    public Task RetirarDocumentoAsync(string id, CancellationToken ct) => HacerAsync(HttpMethod.Delete, $"v1/documentos/{id}", ct);

    public Task<PaginaOperaciones> OperacionesAsync(long desde, CancellationToken ct) => LeerAsync<PaginaOperaciones>($"v1/operaciones?desde={desde}", ct);

    public Task OlvidarOperacionesAsync(long hasta, CancellationToken ct) => HacerAsync(HttpMethod.Delete, $"v1/operaciones?hasta={hasta}", ct);

    /// <summary>Borra todo lo publicado y desconecta los móviles, que borrarán sus datos.</summary>
    public Task VaciarAsync(CancellationToken ct) => HacerAsync(HttpMethod.Delete, "v1/datos", ct);

    /// <summary>Este ordenador deja de serlo. En el servidor no queda ninguna credencial suya, y otro se puede dar de alta sin sustituir a nadie.</summary>
    public Task DespedirseAsync(CancellationToken ct) => DesconectarAsync("yo", ct);

    public void Dispose() => _http.Dispose();

    private static ByteArrayContent Sobre(byte[] sobre, params (string Nombre, string Valor)[] cabeceras)
    {
        var contenido = new ByteArrayContent(sobre);
        contenido.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        contenido.Headers.Add("X-Suma", Convert.ToHexStringLower(SHA256.HashData(sobre)));
        foreach (var (nombre, valor) in cabeceras) contenido.Headers.Add(nombre, valor);
        return contenido;
    }

    private async Task HacerAsync(HttpMethod metodo, string ruta, CancellationToken ct)
    {
        using var _ = await PedirAsync(metodo, ruta, null, ct).ConfigureAwait(false);
    }

    /// <summary>Nulo si no está.</summary>
    private async Task<byte[]?> BajarAsync(string ruta, CancellationToken ct)
    {
        try
        {
            using var respuesta = await PedirAsync(HttpMethod.Get, ruta, null, ct).ConfigureAwait(false);
            return await respuesta.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        }
        catch (ServidorException e) when (e.Codigo == "NO_EXISTE")
        {
            return null;
        }
    }

    private async Task<T> LeerAsync<T>(string ruta, CancellationToken ct)
    {
        using var respuesta = await PedirAsync(HttpMethod.Get, ruta, null, ct).ConfigureAwait(false);
        try
        {
            return await respuesta.Content.ReadFromJsonAsync<T>(JsonSerializerOptions.Web, ct).ConfigureAwait(false) ?? throw new JsonException("Está vacío.");
        }
        catch (JsonException e)
        {
            throw new EnlaceException(OtraCosa, e);
        }
    }

    private async Task<HttpResponseMessage> PedirAsync(HttpMethod metodo, string ruta, Func<HttpContent>? cuerpo, CancellationToken ct, string? claveInstalacion = null)
    {
        for (var intento = 1; ; intento++)
        {
            Exception fallo;
            var espera = _espera * Math.Pow(2, intento - 1);
            try
            {
                using var peticion = new HttpRequestMessage(metodo, ruta) { Content = cuerpo?.Invoke() };
                if (claveInstalacion is not null) peticion.Headers.Authorization = new AuthenticationHeaderValue("Bearer", claveInstalacion);
                var respuesta = await _http.SendAsync(peticion, ct).ConfigureAwait(false);
                if (respuesta.IsSuccessStatusCode) return respuesta;
                using (respuesta) fallo = await ErrorDeAsync(respuesta, ct).ConfigureAwait(false);
                if (respuesta.StatusCode == HttpStatusCode.TooManyRequests || (int)respuesta.StatusCode < 500 || fallo is ServidorException { Codigo: ServidorException.LimiteDiario or "SIN_SITIO" }) throw fallo;
            }
            catch (HttpRequestException e)
            {
                // Su mensaje lleva la dirección del servidor, y esto se anota en el registro: basta con el tipo de fallo
                fallo = new EnlaceException("No se puede conectar con el servidor. Comprueba la conexión a internet.", new InvalidOperationException(e.HttpRequestError.ToString()));
            }
            catch (OperationCanceledException e) when (!ct.IsCancellationRequested)
            {
                fallo = new EnlaceException("El servidor tarda demasiado en contestar.", e);
            }

            if (intento == Intentos) throw fallo;
            await Task.Delay(espera, ct).ConfigureAwait(false);
        }
    }

    private static async Task<Exception> ErrorDeAsync(HttpResponseMessage r, CancellationToken ct)
    {
        var texto = (await r.Content.ReadAsStringAsync(ct).ConfigureAwait(false)).Trim();
        Problema? p = null;
        try
        {
            if (r.Content.Headers.ContentType?.MediaType == "application/problem+json") p = JsonSerializer.Deserialize<Problema>(texto, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
        }

        // Del servidor solo se cree el código. Su texto no se enseña: si alguien lo controlara, escribiría en esta ventana lo que quisiera
        if (p is { Codigo: { Length: <= 40 } codigo } && codigo.All(c => char.IsAsciiLetterUpper(c) || c == '_')) return new ServidorException(codigo, $"El servidor no ha podido hacerlo ({codigo}).", p.Version);
        // Cloudflare no siempre hace caso del formato que se le pide: a veces contesta solo «error code: 1027»
        var n = p?.ErrorDeCloudflare ?? (texto.StartsWith(TextoDeCloudflare, StringComparison.Ordinal) && int.TryParse(texto.AsSpan(TextoDeCloudflare.Length), out var suelto) ? suelto : null);
        if (n == SinPeticionesHoy) return new ServidorException(ServidorException.LimiteDiario, "El servidor ha llegado a su límite gratuito de hoy.");
        if (n is not null) return new ServidorException(ServidorException.Cloudflare, $"Cloudflare no ha podido atender la petición (error {n}).");
        return new EnlaceException($"Lo que hay en esa dirección no es el servidor de FactuDesk Mobile (ha contestado {(int)r.StatusCode}).");
    }

    private sealed record Problema(string? Codigo, int? Version, [property: JsonPropertyName("error_code")] int? ErrorDeCloudflare);

    private sealed record EstadoServidor(string? Servicio, int Api);

    private sealed record ListaAparatos(IReadOnlyList<Aparato> Dispositivos);

    private sealed record ListaPaquetes(IReadOnlyList<PaqueteEnServidor> Paquetes);

    private sealed record DocumentoEnServidor(string Id);

    private sealed record ListaDocumentos(IReadOnlyList<DocumentoEnServidor> Documentos, bool HayMas);
}

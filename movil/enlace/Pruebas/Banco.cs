using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Enlace.Cifrado;
using FactuDesk.Enlace.Contrato;
using FactuDesk.Enlace.Datos;
using FactuDesk.Enlace.Servidor;
using FactuDesk.Infraestructura.Seguridad;

namespace FactuDesk.Enlace.Pruebas;

/// <summary>El servidor de verdad, en marcha en este ordenador. Uno por clase de pruebas.</summary>
public sealed class ServidorDePrueba : IAsyncLifetime
{
    public const string ClaveInstalacion = "clave-de-instalacion-inventada-para-pruebas";
    private static readonly string Raiz = Buscar();
    private readonly string _carpeta = Path.Combine(Path.GetTempPath(), "buzon-" + Guid.NewGuid().ToString("N"));
    private Process? _proceso;

    public static string Movil => Path.Combine(Raiz, "movil");

    public Uri Direccion { get; private set; } = new("http://127.0.0.1");

    public string BaseDatos => Path.Combine(_carpeta, "buzon.db");

    public async ValueTask InitializeAsync()
    {
        Directory.CreateDirectory(_carpeta);
        await ArrancarAsync(ClaveInstalacion, 0);
    }

    /// <summary>Lo que hace el usuario en el panel de Cloudflare: el mismo servidor, con otra clave.</summary>
    public async Task CambiarClaveAsync(string clave)
    {
        Parar();
        await ArrancarAsync(clave, Direccion.Port);
    }

    public Task VolverAsync() => ArrancarAsync(ClaveInstalacion, Direccion.Port);

    private async Task ArrancarAsync(string clave, int en)
    {
        var inicio = new ProcessStartInfo("node", [Path.Combine(Movil, "servidor", "src", "node.ts")]) { RedirectStandardOutput = true, UseShellExecute = false };
        foreach (var (k, v) in new[] { ("CLAVE_INSTALACION", clave), ("DATOS", BaseDatos), ("PUERTO", $"{en}"), ("TRAS_PROXY", "si") }) inicio.Environment[k] = v;
        _proceso = Process.Start(inicio)!;
        while (await _proceso.StandardOutput.ReadLineAsync() is { } linea)
            if (linea.LastIndexOf(':') is var i and > 0 && int.TryParse(linea[(i + 1)..], out var puerto))
            {
                Direccion = new Uri($"http://127.0.0.1:{puerto}");
                return;
            }

        throw new InvalidOperationException("El servidor no se ha puesto en marcha. Hace falta Node 24 o posterior.");
    }

    public ValueTask DisposeAsync()
    {
        Parar();
        Directory.Delete(_carpeta, recursive: true);
        return default;
    }

    /// <summary>Deja de contestar, como cuando se corta internet. <see cref="VolverAsync"/> lo pone otra vez en marcha.</summary>
    public void Parar()
    {
        _proceso?.Kill();
        _proceso?.WaitForExit();
        _proceso?.Dispose();
        _proceso = null;
    }

    private static string Buscar()
    {
        var aqui = new DirectoryInfo(AppContext.BaseDirectory);
        while (aqui is not null && !File.Exists(Path.Combine(aqui.FullName, "FactuDesk.slnx"))) aqui = aqui.Parent;
        return aqui?.FullName ?? throw new InvalidOperationException("No se encuentra la raíz del repositorio.");
    }
}

/// <summary>Un ordenador con FactuDesk y su Enlace ya activado. Cada uno estrena el servidor.</summary>
internal sealed class Ordenador : IDisposable
{
    private readonly ServidorDePrueba _donde;
    private readonly Func<HttpMessageHandler>? _red;

    public Ordenador(ServidorDePrueba donde, Entorno facturacion, Estado? conEstado = null, Func<HttpMessageHandler>? red = null)
    {
        (_donde, _red, F) = (donde, red, facturacion);
        Carpeta = new CarpetaDatos(facturacion.Carpeta);
        File.WriteAllBytes(Carpeta.Clave, Protector.Proteger(facturacion.Clave));
        Almacen = new AlmacenEstado(Path.Combine(facturacion.Carpeta, "enlace"), Protector);
        Datos = new DatosFactuDesk(Carpeta, Protector, facturacion.Reloj);
        Sincronizador = new Sincronizador(Datos, Almacen, facturacion.Reloj, EdicionDatos.Pruebas);
        Estado = conEstado ?? new Estado { Servidor = donde.Direccion, Credencial = Credencial.Nueva(), Clave = ClavesMovil.Nueva() };
        Servidor = new ClienteServidor(donde.Direccion, Estado.Credencial, red?.Invoke(), TimeSpan.FromMilliseconds(1));
    }

    public static IProtectorLocal Protector { get; } = new ProtectorDePrueba("Ana");

    /// <summary>FactuDesk.</summary>
    public Entorno F { get; }
    public CarpetaDatos Carpeta { get; }
    public AlmacenEstado Almacen { get; }
    public DatosFactuDesk Datos { get; }
    public Sincronizador Sincronizador { get; }
    public Estado Estado { get; private set; }
    public ClienteServidor Servidor { get; private set; }

    public static async Task<Ordenador> ActivarAsync(ServidorDePrueba donde, Entorno facturacion, Func<HttpMessageHandler>? red = null)
    {
        var o = new Ordenador(donde, facturacion, red: red);
        using var alta = new ClienteServidor(donde.Direccion, null);
        await alta.AltaAsync(ServidorDePrueba.ClaveInstalacion, o.Estado.Credencial, sustituir: true, TestContext.Current.CancellationToken);
        o.Almacen.Guardar(o.Estado);
        return o;
    }

    public Task<ResultadoPasada> PasarAsync() => Sincronizador.PasarAsync(Estado, Servidor, TestContext.Current.CancellationToken);

    /// <summary>Se cierra a lo bruto y se vuelve a abrir: solo queda lo que estuviera en el disco.</summary>
    public void Reiniciar()
    {
        Servidor.Dispose();
        Estado = Almacen.Leer()!;
        Servidor = new ClienteServidor(_donde.Direccion, Estado.Credencial, _red?.Invoke(), TimeSpan.FromMilliseconds(1));
    }

    public async Task<MovilDePrueba> EmparejarAsync()
    {
        var codigo = new CodigoConexion(_donde.Direccion, await Servidor.CrearCodigoAsync(TestContext.Current.CancellationToken), Estado.Clave);
        var m = new MovilDePrueba(CodigoConexion.Leer(codigo.Texto));
        await m.RegistrarAsync();
        return m;
    }

    public void Dispose()
    {
        Servidor.Dispose();
        F.Dispose();
    }
}

/// <summary>Un móvil escrito aparte, en C#, que solo conoce el contrato. La app de verdad tiene sus propias pruebas con estos mismos datos.</summary>
internal sealed class MovilDePrueba(CodigoConexion codigo) : IDisposable
{
    private readonly HttpClient _http = new() { BaseAddress = codigo.Servidor };
    private readonly ClavesMovil _claves = new(codigo.Clave);
    private readonly Credencial _yo = Credencial.Nueva();

    public string Id => _yo.Id;

    /// <summary>Lo que ve la app: el resumen y, solo si están todos y son los que dice, los demás paquetes.</summary>
    public Resumen Resumen { get; private set; } = null!;
    public Dictionary<string, FacturaPublicada> Facturas { get; } = [];
    public Dictionary<string, PresupuestoPublicado> Presupuestos { get; } = [];
    public Dictionary<string, ClientePublicado> Clientes { get; } = [];
    public Dictionary<Guid, OperacionResuelta> Respuestas { get; } = [];

    public long Pendiente => Facturas.Values.Where(f => f.Estado == EstadoPublicado.Emitida).Sum(f => Math.Max(f.APagar - f.Cobrado, 0));

    public async Task RegistrarAsync()
    {
        var nombre = Convert.ToBase64String(_claves.Cerrar(Uso.Nombres, ClavesMovil.DeNombre(_yo.Id), "Samsung de Ana"u8));
        using var r = await _http.PostAsJsonAsync("v1/dispositivos", new { codigo = codigo.Codigo, id = _yo.Id, huella = Credencial.Huella(_yo.Secreto), nombre }, TestContext.Current.CancellationToken);
        Assert.Equal(System.Net.HttpStatusCode.Created, r.StatusCode);
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", $"{_yo.Id}.{_yo.Secreto}");
    }

    public async Task DescargarAsync()
    {
        Resumen = await LeerAsync<Resumen>(Resumen.Paquete, null);
        foreach (var d in new System.Collections.IDictionary[] { Facturas, Presupuestos, Clientes, Respuestas }) d.Clear();
        foreach (var (nombre, referencia) in Resumen.Paquetes)
        {
            if (nombre.StartsWith("facturas-", StringComparison.Ordinal)) foreach (var f in (await LeerAsync<PaqueteFacturas>(nombre, referencia)).Facturas) Facturas.Add(f.Numero, f);
            else if (nombre.StartsWith("presupuestos-", StringComparison.Ordinal)) foreach (var p in (await LeerAsync<PaquetePresupuestos>(nombre, referencia)).Presupuestos) Presupuestos.Add(p.Numero, p);
            else if (nombre == PaqueteClientes.Paquete) foreach (var c in (await LeerAsync<PaqueteClientes>(nombre, referencia)).Clientes) Clientes.Add(c.Nombre, c);
            else foreach (var o in (await LeerAsync<PaqueteCobrosMovil>(nombre, referencia)).Operaciones) Respuestas.Add(o.Uid, o);
        }
    }

    public async Task<byte[]> PdfAsync(DocumentoPublicado d) =>
        _claves.Abrir(Uso.Documentos, ClavesMovil.DeDocumento(d.Id), await _http.GetByteArrayAsync(new Uri($"v1/documentos/{d.Id}", UriKind.Relative), TestContext.Current.CancellationToken));

    public Operacion Cobro(string numero, string importe, string fecha, long forma = 1, string? nota = null) => new()
    {
        Tipo = TipoOperacion.Cobro, Uid = Guid.NewGuid(), CreadaEn = DateTimeOffset.UtcNow, Factura = Facturas[numero].Uid, Numero = numero, FechaFactura = Facturas[numero].Fecha,
        Importe = Serializacion.Centimos(Entorno.D(importe)), Fecha = Entorno.F(fecha), FormaPago = forma, Nota = nota,
    };

    public static Operacion Deshacer(Operacion cobro) => cobro with { Tipo = TipoOperacion.AnularCobro, Uid = Guid.NewGuid(), Importe = null, Fecha = null, FormaPago = null, Nota = null, Sobre = cobro.Uid };

    /// <param name="pregunta">A cuál contesta. Nula, como una app que no lo dijera.</param>
    public static Operacion Contestar(Operacion cobro, DecisionMovil que, DateTimeOffset? pregunta = null) =>
        new() { Tipo = TipoOperacion.Resolver, Uid = Guid.NewGuid(), CreadaEn = DateTimeOffset.UtcNow, Sobre = cobro.Uid, Decision = que, Pregunta = pregunta };

    public byte[] Cerrar(Operacion o) => _claves.Cerrar(Uso.Operaciones, ClavesMovil.DeOperacion(o.Uid, _yo.Id), Serializacion.Comprimir(Serializacion.AJson(o)));

    public async Task<Operacion> EnviarAsync(Operacion o)
    {
        await EnviarAsync(o.Uid, Cerrar(o));
        return o;
    }

    public async Task EnviarAsync(Guid uid, byte[] sobre)
    {
        using var r = await _http.PutAsync(new Uri($"v1/operaciones/{uid:D}", UriKind.Relative), new ByteArrayContent(sobre), TestContext.Current.CancellationToken);
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    public async Task<string> CodigoDeErrorAsync()
    {
        using var r = await _http.GetAsync(new Uri("v1/paquetes", UriKind.Relative), TestContext.Current.CancellationToken);
        return r.IsSuccessStatusCode ? "" : JsonDocument.Parse(await r.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement.GetProperty("codigo").GetString()!;
    }

    public void Dispose() => _http.Dispose();

    private async Task<T> LeerAsync<T>(string nombre, ReferenciaPaquete? esperado)
    {
        using var r = await _http.GetAsync(new Uri($"v1/paquetes/{nombre}", UriKind.Relative), TestContext.Current.CancellationToken);
        Assert.True(r.IsSuccessStatusCode, $"Falta {nombre}");
        var version = int.Parse(r.Headers.GetValues("X-Version").Single(), null);
        var sobre = await r.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        if (esperado is not null) Assert.Equal(esperado, new ReferenciaPaquete(version, Convert.ToHexStringLower(SHA256.HashData(sobre))));
        return Serializacion.DeJson<T>(Serializacion.Descomprimir(_claves.Abrir(Uso.Paquetes, ClavesMovil.DePaquete(nombre, version), sobre)));
    }
}

/// <summary>Escenarios de docs/TEST_CASES.md.</summary>
internal static class Escenarios
{
    /// <summary>El juego de datos completo de §2, el 30/04/2027: diez facturas, dos correcciones, una anulada y cinco cobros.</summary>
    public static Entorno JuegoDeDatos(IGeneradorPdf? pdf = null)
    {
        var e = new Entorno(pdf: pdf);
        var f1 = e.Emitir("2027-01-12", e.Norte, [e.Linea("1", "600")], "2026-12-20");
        var f2 = e.Emitir("2027-01-20", e.Marta, [e.Linea("1", "250")]);
        e.Cobrar(f2.Id, "2027-01-20", "302.50");
        var f3 = e.Emitir("2027-02-03", e.Sol, [e.Linea("1", "480", "IVA_10")]);
        e.Cobrar(f1.Id, "2027-02-01", "636");
        var f4 = e.Emitir("2027-02-15", e.Mar, [e.Linea("1", "1000")]);
        var f5 = e.Emitir("2027-02-28", e.Marta, [e.Linea("1", "120", "EXENTO")]);
        e.Cobrar(f5.Id, "2027-02-28", "120");
        var f6 = e.Emitir("2027-03-05", e.Norte, [e.Linea("1", "90")]);
        e.Cobrar(f3.Id, "2027-03-01", "200");
        e.Correcciones.Anular(f6.Id, "Se emitió por error");
        e.Emitir("2027-03-10", e.Norte, [e.Linea("1", "300"), e.Linea("1", "100", "IVA_4")]);
        e.Reloj.Poner("2027-03-12");
        var abono = e.Correcciones.PrepararRectificativa(f4.Id, Dominio.Correcciones.QueHaPasado.DevolucionODescuento, "Descuento acordado");
        e.Emitir(e.Facturas.Guardar(abono with { Lineas = [e.Linea("-1", "200")] }));
        e.Cobrar(f4.Id, "2027-03-20", "848");
        e.Reloj.Poner("2027-04-06");
        var sustituta = e.Correcciones.PrepararRectificativa(f2.Id, Dominio.Correcciones.QueHaPasado.ImporteEquivocado, "El IVA correcto era el 10 %");
        e.Emitir(e.Facturas.Guardar(sustituta with { Lineas = [e.Linea("1", "250", "IVA_10")] }));
        e.Emitir("2027-04-15", e.Mar, [e.Linea("1", "500")], "2027-03-30");
        e.Reloj.Poner("2027-04-30");
        return e;
    }

    public static FacturaResumen Factura(this Entorno e, string numero) => e.Facturas.Listar(new FiltroFacturas()).Single(f => f.NumSerie == numero);

    public static decimal Pendiente(this Entorno e) => e.Inicio.Resumen().Pendiente;
}

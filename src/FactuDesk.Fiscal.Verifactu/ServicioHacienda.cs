using System.Globalization;
using System.Net;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Tiempo;

namespace FactuDesk.Fiscal.Verifactu;

public enum FinComunicacion
{
    NadaPendiente,

    /// <summary>La AEAT ha contestado. Puede haber facturas con problemas.</summary>
    Comunicado,

    /// <summary>Hay que esperar: la AEAT marca el ritmo, o el último intento falló hace poco.</summary>
    Esperando,
    SinCertificado,
    SinConexion,

    /// <summary>La AEAT ha rechazado el mensaje entero.</summary>
    Rechazado,
}

/// <param name="Problema">Solo si algo ha ido mal con el envío en conjunto.</param>
/// <param name="ConProblemas">Facturas que la AEAT ha rechazado o aceptado con errores.</param>
public sealed record Comunicacion(FinComunicacion Fin, int Comunicadas, int Pendientes, DateTimeOffset? ProximoIntento, ProblemaHacienda? Problema, IReadOnlyList<long> ConProblemas);

public sealed record FacturaPorResolver(long FacturaId, string NumSerie, string Cliente, bool Rechazada, ProblemaHacienda Problema);

/// <summary>Cómo van las cosas con Hacienda, para la barra lateral y la pantalla de Configuración.</summary>
public sealed record SituacionHaciendaGeneral
{
    public EntornoAeat Entorno { get; init; }
    public CertificadoInfo? Certificado { get; init; }
    public bool CertificadoElegido { get; init; }
    public int Pendientes { get; init; }
    public DateTimeOffset? MasAntiguo { get; init; }
    public DateTimeOffset? UltimaRespuesta { get; init; }
    public ProblemaHacienda? UltimoProblema { get; init; }
    public IReadOnlyList<FacturaPorResolver> PorResolver { get; init; } = [];
}

/// <summary>
/// Comunica a la AEAT lo que esté pendiente, en orden y a su ritmo. La base de datos es la cola: si el programa se cierra a medias, al
/// abrirlo sigue por donde iba. Reglas en docs/LEGAL_REQUIREMENTS.md §6.5 y docs/ARCHITECTURE.md §9.
/// </summary>
public sealed class ServicioHacienda(IBaseDatos bd, ModuloVerifactu modulo, ICertificados certificados, ITransporteAeat transporte, IReloj reloj) : IDisposable
{
    private const int MaximoDeLaAeat = 1000;
    private static readonly TimeSpan[] Reintentos = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(30), TimeSpan.FromHours(1)];
    private static readonly TimeSpan MargenSinIncidencia = TimeSpan.FromMinutes(5);
    private readonly SemaphoreSlim _turno = new(1, 1);

    /// <summary>Registros por mensaje. La AEAT admite mil.</summary>
    public int MaximoPorEnvio { get; init; } = MaximoDeLaAeat;

    private string NombreEntorno => modulo.Entorno == EntornoAeat.Produccion ? "PRODUCCION" : "PRUEBAS";

    public void Dispose() => _turno.Dispose();

    public SituacionHaciendaGeneral Situacion() => bd.Leer(s =>
    {
        var huella = s.Preferencias().CertificadoHuella;
        var ultimo = s.Registros.UltimoEnvio();
        return new SituacionHaciendaGeneral
        {
            Entorno = modulo.Entorno, CertificadoElegido = huella is not null, Certificado = huella is null ? null : certificados.Buscar(huella), Pendientes = s.Registros.ContarPendientes(),
            MasAntiguo = s.Registros.PendienteMasAntiguo(), UltimaRespuesta = ultimo is { Estado: EstadoEnvio.Respondido } ? ultimo.TerminadoEn : null,
            UltimoProblema = ultimo is { Estado: EstadoEnvio.SinRespuesta or EstadoEnvio.Rechazado } && s.Registros.ContarPendientes() > 0 ? ExplicarEnvio(ultimo) : null,
            PorResolver = [.. s.Registros.PorResolver(200).Select(r => Explicar(s, r))],
        };
    });

    /// <summary>Qué pasa con una factura, si Hacienda ha puesto alguna pega. Si otra ya la sustituye, en esta no queda nada que hacer.</summary>
    public FacturaPorResolver? Problema(long facturaId) => bd.Leer(s =>
        s.Registros.DeFactura(facturaId) is { Count: > 0 } r && r[^1].Resultado is ResultadoRegistro.Incorrecto or ResultadoRegistro.AceptadoConErrores
        && !s.Facturas.QueCorrigen(facturaId).Any(c => s.Facturas.Obtener(c.Id)!.Rectificacion == ModoRectificacion.Sustitucion) ? Explicar(s, r[^1]) : null);

    /// <summary>Vuelve a comunicar una factura con problemas, sin cambiarla.</summary>
    /// <param name="nifCorrecto">El usuario ha comprobado que el NIF está bien aunque no figure en el censo.</param>
    public void VolverAComunicar(long facturaId, bool nifCorrecto) => bd.Escribir(s =>
    {
        var f = s.Facturas.Obtener(facturaId) ?? throw new ReglaNegocioException("Esa factura ya no existe.");
        if (modulo.PorQueNoSePuedeEmitir(s) is { } impedimento) throw new ReglaNegocioException(impedimento);
        var emisor = s.Emisores.Version(f.EmisorVersionId!.Value)!;
        s.Registros.Insertar(f.Estado == EstadoFactura.Anulada ? modulo.GenerarAnulacion(s, f, emisor) : modulo.GenerarSubsanacion(s, f, emisor, nifCorrecto));
        s.Auditoria.Anotar("FACTURA_COMUNICADA_DE_NUEVO", "factura", facturaId, new { NifCorrecto = nifCorrecto });
    });

    /// <summary>Hace un envío, si toca. Se llama al emitir y cada cierto tiempo.</summary>
    /// <param name="yaMismo">Lo ha pedido el usuario: no espera al siguiente reintento. El ritmo que marca la AEAT se respeta siempre.</param>
    public async Task<Comunicacion> ComunicarAsync(bool yaMismo, CancellationToken cancelacion = default)
    {
        await _turno.WaitAsync(cancelacion).ConfigureAwait(false);
        try
        {
            bd.Escribir(s => s.Registros.CerrarEnviosInterrumpidos(reloj.Ahora));
            var (pendientes, total, proximo, huella) = bd.Leer(s => (s.Registros.Pendientes(MaximoPorEnvio), s.Registros.ContarPendientes(), ProximoIntento(s, yaMismo), s.Preferencias().CertificadoHuella));
            if (pendientes.Count == 0) return new Comunicacion(FinComunicacion.NadaPendiente, 0, 0, null, null, []);
            if (huella is null) return new Comunicacion(FinComunicacion.SinCertificado, 0, total, null, null, []);
            if (proximo > reloj.Ahora && pendientes.Count < MaximoPorEnvio) return new Comunicacion(FinComunicacion.Esperando, 0, total, proximo, null, []);
            using var certificado = certificados.Abrir(huella);
            return certificado is null ? new Comunicacion(FinComunicacion.SinCertificado, 0, total, null, null, []) : await EnviarAsync(pendientes, certificado, cancelacion).ConfigureAwait(false);
        }
        finally
        {
            _turno.Release();
        }
    }

    /// <summary>Lo que consta en la AEAT de un mes, que es el de la operación. Todas las páginas.</summary>
    public async Task<IReadOnlyList<RegistroAeat>> ConsultarMesAsync(int anio, int mes, string? numSerie = null, DateOnly? desde = null, DateOnly? hasta = null, CancellationToken cancelacion = default)
    {
        var (emisor, huella) = bd.Leer(s => (s.Emisores.Vigente(), s.Preferencias().CertificadoHuella));
        if (emisor is null) throw new ReglaNegocioException("Rellena antes tus datos en Configuración.");
        using var certificado = huella is null ? null : certificados.Abrir(huella);
        if (certificado is null) throw new ReglaNegocioException("Falta elegir tu certificado digital. Está en Configuración, Hacienda.");
        return await ConsultarMesAsync(emisor, certificado, anio, mes, numSerie, desde, hasta, cancelacion).ConfigureAwait(false);
    }

    /// <summary>Pregunta a la AEAT si el NIF y el nombre de un cliente figuran en su censo. Nulo si ahora no se puede saber.</summary>
    public async Task<RespuestaNif?> ComprobarNifAsync(string nif, string nombre, CancellationToken cancelacion = default)
    {
        var huella = bd.Leer(s => s.Preferencias().CertificadoHuella);
        using var certificado = huella is null ? null : certificados.Abrir(huella);
        if (certificado is null || !Dominio.Identificadores.Nif.EsValido(nif)) return null;
        try
        {
            var r = await transporte.EnviarAsync(DireccionesAeat.ComprobarNif, Mensajes.ComprobarNif(nif, nombre), certificado, cancelacion).ConfigureAwait(false);
            return Mensajes.LeerNif(r.Cuerpo);
        }
        catch (Exception e) when (EsDeRed(e, cancelacion) || e is FalloAeatException)
        {
            return null; // Es una ayuda: si no se puede, se sigue
        }
    }

    /// <summary>
    /// Prueba el certificado elegido con una consulta que no cambia nada. Devuelve nulo si la AEAT lo acepta, o el problema.
    /// </summary>
    public async Task<ProblemaHacienda?> ProbarCertificadoAsync(string huella, CancellationToken cancelacion = default)
    {
        var emisor = bd.Leer(s => s.Emisores.Vigente()) ?? throw new ReglaNegocioException("Rellena antes tus datos en Configuración.");
        using var certificado = certificados.Abrir(huella);
        if (certificado is null) return ExplicadorErrores.DeEnvio(4108, "No se ha podido abrir el certificado en este ordenador.");
        try
        {
            await ConsultarMesAsync(emisor, certificado, reloj.Hoy.Year, reloj.Hoy.Month, null, reloj.Hoy, reloj.Hoy, cancelacion).ConfigureAwait(false);
            return null;
        }
        catch (FalloAeatException e)
        {
            return ExplicadorErrores.DeEnvio(e.Codigo, e.Message);
        }
        catch (Exception e) when (EsDeRed(e, cancelacion))
        {
            return ExplicadorErrores.DeEnvio(e.InnerException is AuthenticationException ? 4108 : null, Motivo(e));
        }
    }

    private async Task<Comunicacion> EnviarAsync(IReadOnlyList<RegistroFacturacion> registros, X509Certificate2 certificado, CancellationToken cancelacion)
    {
        var inicio = reloj.Ahora;
        var conIncidencia = DateTimeOffset.Parse(registros[0].FechaHoraHuso, CultureInfo.InvariantCulture) < inicio - MargenSinIncidencia;
        var (envio, emisor) = bd.Escribir(s =>
        {
            var e = new EnvioAeat { Entorno = NombreEntorno, ConIncidencia = conIncidencia, IniciadoEn = inicio };
            return (e with { Id = s.Registros.IniciarEnvio(e, [.. registros.Select(r => r.Id)]) }, s.Emisores.Vigente()!);
        });

        RespuestaHttp http;
        RespuestaEnvio respuesta;
        try
        {
            http = await transporte.EnviarAsync(DireccionesAeat.Registros(modulo.Entorno), Mensajes.Envio(emisor.NombreFiscal, emisor.Nif, registros.Select(r => r.Xml), conIncidencia), certificado, cancelacion).ConfigureAwait(false);
            respuesta = LeerRespuesta(http);
        }
        catch (FalloAeatException e)
        {
            return Fallar(envio, EstadoEnvio.Rechazado, e.Codigo, e.Message, FinComunicacion.Rechazado);
        }
        catch (Exception e) when (EsDeRed(e, cancelacion))
        {
            return Fallar(envio, EstadoEnvio.SinRespuesta, null, Motivo(e), FinComunicacion.SinConexion);
        }
        catch (OperationCanceledException)
        {
            Fallar(envio, EstadoEnvio.SinRespuesta, null, "Envío interrumpido", FinComunicacion.SinConexion);
            throw;
        }

        var resultados = await EmparejarAsync(registros, respuesta, emisor, certificado, cancelacion).ConfigureAwait(false);
        return bd.Escribir(s =>
        {
            s.Registros.TerminarEnvio(envio with { Estado = EstadoEnvio.Respondido, TerminadoEn = reloj.Ahora, Csv = respuesta.Csv, EsperaSegundos = respuesta.EsperaSegundos, RespuestaXml = http.Cuerpo }, resultados);
            if (http.FechaServidor is { } hora) s.Preferencias().DesfaseReloj = Math.Round((reloj.Ahora - hora).TotalSeconds);
            var facturas = registros.ToDictionary(r => r.Id, r => r.FacturaId);
            var malas = resultados.Where(r => r.Resultado is ResultadoRegistro.Incorrecto or ResultadoRegistro.AceptadoConErrores && r.CodigoError != 2004).Select(r => facturas[r.RegistroId]).Distinct().ToList();
            s.Auditoria.Anotar("ENVIO_A_HACIENDA", null, null, new { Registros = registros.Count, respuesta.Estado, respuesta.Csv });
            var quedan = s.Registros.ContarPendientes();
            return new Comunicacion(FinComunicacion.Comunicado, resultados.Count(r => r.Resultado != ResultadoRegistro.Pendiente), quedan, quedan > 0 ? ProximoIntento(s, false) : null, null, malas);
        });
    }

    /// <summary>
    /// Une cada línea de la respuesta con su registro. Si la AEAT dice «duplicado», se averigua si es que ya lo recibió en un intento
    /// anterior cuya respuesta se perdió, o si tiene otra factura distinta con ese número.
    /// </summary>
    private async Task<List<ResultadoLinea>> EmparejarAsync(IReadOnlyList<RegistroFacturacion> registros, RespuestaEnvio respuesta, DatosEmisor emisor, X509Certificate2 certificado, CancellationToken cancelacion)
    {
        var lineas = respuesta.Lineas.GroupBy(l => (l.NumSerie, l.Fecha, l.EsAnulacion)).ToDictionary(g => g.Key, g => new Queue<LineaRespuesta>(g));
        var resultados = new List<ResultadoLinea>(registros.Count);
        foreach (var r in registros)
        {
            var id = RegistroXml.EslabonDe(EsquemasAeat.LeerSeguro(r.Xml).Root!);
            if (!lineas.TryGetValue((id.NumSerie, id.FechaExpedicion, r.Clase == ClaseRegistro.Anulacion), out var cola) || !cola.TryDequeue(out var l)) continue; // Sin noticias: sigue pendiente
            if (l is { Resultado: ResultadoRegistro.Incorrecto, Codigo: 3001 } && r.Clase == ClaseRegistro.Anulacion)
            {
                resultados.Add(new ResultadoLinea(r.Id, ResultadoRegistro.Correcto, null, null)); // Se pedía anularla y anulada está
            }
            else if (l is { Resultado: ResultadoRegistro.Incorrecto, Codigo: 3000 })
            {
                if (await YaConstabaAsync(r, l, emisor, certificado, cancelacion).ConfigureAwait(false) is not { } comprobado) continue; // No se ha podido comprobar: se reintentará
                resultados.Add(comprobado);
            }
            else if (l.Resultado != ResultadoRegistro.Pendiente)
            {
                resultados.Add(new ResultadoLinea(r.Id, l.Resultado, l.Codigo, l.Descripcion));
            }
        }

        return resultados;
    }

    private async Task<ResultadoLinea?> YaConstabaAsync(RegistroFacturacion r, LineaRespuesta l, DatosEmisor emisor, X509Certificate2 certificado, CancellationToken cancelacion)
    {
        var (huboIntento, factura) = bd.Leer(s => (s.Registros.TuvoIntentoSinRespuesta(r.Id), s.Facturas.Obtener(r.FacturaId)!));
        if (!huboIntento) return new ResultadoLinea(r.Id, ResultadoRegistro.Incorrecto, l.Codigo, l.Descripcion);
        RegistroAeat? consta;
        try
        {
            var devengo = factura.FechaDevengo!.Value;
            consta = (await ConsultarMesAsync(emisor, certificado, devengo.Year, devengo.Month, factura.NumSerie, null, null, cancelacion).ConfigureAwait(false)).FirstOrDefault(x => x.NumSerie == factura.NumSerie && x.FechaExpedicion == factura.FechaExpedicion);
        }
        catch (Exception e) when (EsDeRed(e, cancelacion) || e is FalloAeatException)
        {
            return null;
        }

        if (consta is null || consta.Huella != r.Huella) return new ResultadoLinea(r.Id, ResultadoRegistro.Incorrecto, l.Codigo, l.Descripcion);
        return consta.Estado == "AceptadoConErrores" ? new ResultadoLinea(r.Id, ResultadoRegistro.AceptadoConErrores, consta.CodigoError, consta.DescripcionError) : new ResultadoLinea(r.Id, ResultadoRegistro.Correcto, null, null);
    }

    private async Task<IReadOnlyList<RegistroAeat>> ConsultarMesAsync(DatosEmisor emisor, X509Certificate2 certificado, int anio, int mes, string? numSerie, DateOnly? desde, DateOnly? hasta, CancellationToken cancelacion)
    {
        var todos = new List<RegistroAeat>();
        (string, string, string)? pagina = null;
        do
        {
            var http = await transporte.EnviarAsync(DireccionesAeat.Registros(modulo.Entorno), Mensajes.Consulta(emisor.NombreFiscal, emisor.Nif, anio, mes, numSerie, desde, hasta, pagina), certificado, cancelacion).ConfigureAwait(false);
            ComprobarHttp(http);
            var r = Mensajes.LeerConsulta(http.Cuerpo);
            todos.AddRange(r.Registros);
            pagina = r.Siguiente;
        }
        while (pagina is not null);
        return todos;
    }

    private Comunicacion Fallar(EnvioAeat envio, EstadoEnvio estado, int? codigo, string mensaje, FinComunicacion fin) => bd.Escribir(s =>
    {
        s.Registros.TerminarEnvio(envio with { Estado = estado, TerminadoEn = reloj.Ahora, Error = codigo is null ? mensaje : $"[{codigo}] {mensaje}" }, []);
        return new Comunicacion(fin, 0, s.Registros.ContarPendientes(), ProximoIntento(s, false), ExplicadorErrores.DeEnvio(codigo, mensaje), []);
    });

    private DateTimeOffset ProximoIntento(ISesion s, bool yaMismo)
    {
        if (s.Registros.UltimoEnvio() is not { } ultimo) return reloj.Ahora;
        var terminado = ultimo.TerminadoEn ?? ultimo.IniciadoEn;
        if (terminado > reloj.Ahora) return reloj.Ahora; // El reloj se ha atrasado: no se puede medir la espera
        if (ultimo.Estado == EstadoEnvio.Respondido) return terminado.AddSeconds(ultimo.EsperaSegundos ?? 60);
        return yaMismo ? reloj.Ahora : terminado + Reintentos[Math.Clamp(s.Registros.FallosSeguidos() - 1, 0, Reintentos.Length - 1)];
    }

    private static FacturaPorResolver Explicar(ISesion s, SituacionRegistro r)
    {
        var f = s.Facturas.Obtener(r.FacturaId)!;
        var rechazada = r.Resultado == ResultadoRegistro.Incorrecto;
        var yaSeDijoQueEsCorrecto = r.CodigoError == 2001 && EsquemasAeat.LeerSeguro(s.Registros.Obtener(r.RegistroId)!.Xml).Descendants(Espacios.Informacion + "IDType").Any(t => t.Value == "07");
        return new FacturaPorResolver(f.Id, f.NumSerie!, f.Cliente?.Nombre ?? "", rechazada, yaSeDijoQueEsCorrecto
            ? ExplicadorErrores.EsperandoAlCenso(f.Cliente?.Nombre ?? "tu cliente") : ExplicadorErrores.DeFactura(r.CodigoError, r.DescripcionError, f.Cliente?.Nombre ?? "tu cliente", f.Cliente?.IdNumero, rechazada));
    }

    private static ProblemaHacienda ExplicarEnvio(EnvioAeat envio)
    {
        var texto = envio.Error ?? "";
        return texto.StartsWith('[') && texto.IndexOf(']', StringComparison.Ordinal) is > 1 and var fin && int.TryParse(texto[1..fin], NumberStyles.None, CultureInfo.InvariantCulture, out var codigo)
            ? ExplicadorErrores.DeEnvio(codigo, texto[(fin + 2)..]) : ExplicadorErrores.DeEnvio(null, texto);
    }

    private static RespuestaEnvio LeerRespuesta(RespuestaHttp http)
    {
        ComprobarHttp(http);
        return Mensajes.LeerEnvio(http.Cuerpo);
    }

    /// <summary>Un error SOAP llega con código 500 y su explicación dentro. Los demás vienen de un servidor intermedio.</summary>
    private static void ComprobarHttp(RespuestaHttp http)
    {
        if (http.Codigo is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) throw new FalloAeatException(4108, "Hacienda no ha aceptado el certificado.");
        if (http.Codigo is not (HttpStatusCode.OK or HttpStatusCode.InternalServerError)) throw new HttpRequestException($"Hacienda ha contestado con el código {(int)http.Codigo}.");
        if (http.Codigo == HttpStatusCode.InternalServerError && http.Cuerpo.Length == 0) throw new HttpRequestException("El servicio de Hacienda ha fallado sin dar explicación.");
    }

    private static bool EsDeRed(Exception e, CancellationToken cancelacion) =>
        e is HttpRequestException or IOException or AuthenticationException || (e is OperationCanceledException && !cancelacion.IsCancellationRequested);

    private static string Motivo(Exception e) => e switch
    {
        OperationCanceledException => "Hacienda ha tardado demasiado en contestar.",
        HttpRequestException { InnerException: AuthenticationException } => "No se ha podido establecer una conexión segura con Hacienda.",
        HttpRequestException { HttpRequestError: HttpRequestError.NameResolutionError or HttpRequestError.ConnectionError } => "No hay conexión a internet.",
        _ => e.Message,
    };
}

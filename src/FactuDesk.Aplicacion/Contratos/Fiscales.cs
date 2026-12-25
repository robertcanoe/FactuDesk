namespace FactuDesk.Aplicacion.Contratos;

public enum ClaseRegistro
{
    Alta,
    Anulacion,
}

public enum RechazoPrevio
{
    N,
    S,
    X,
}

public enum MotivoInstalacion
{
    Instalacion,
    Reinstalacion,
    Restauracion,
}

/// <summary>Una instalación del programa a efectos de la AEAT. Cada una tiene su propia cadena de registros.</summary>
public sealed record InstalacionSif
{
    public long Id { get; init; }
    public string NumeroInstalacion { get; init; } = "";
    public MotivoInstalacion Motivo { get; init; }
    public string Marca { get; init; } = "";
    public bool Activa { get; init; }
    public DateTimeOffset CreadaEn { get; init; }
    public DateTimeOffset? CerradaEn { get; init; }
}

/// <summary>Registro de facturación guardado byte a byte, tal como se envía.</summary>
public sealed record RegistroFacturacion
{
    public long Id { get; init; }
    public long InstalacionId { get; init; }
    public int Secuencia { get; init; }
    public long FacturaId { get; init; }
    public ClaseRegistro Clase { get; init; }
    public bool Subsanacion { get; init; }
    public RechazoPrevio RechazoPrevio { get; init; }
    public bool SinRegistroPrevio { get; init; }
    public string FechaHoraHuso { get; init; } = "";
    public string? HuellaAnterior { get; init; }
    public string Huella { get; init; } = "";
    public byte[] Xml { get; init; } = [];
    public string? UrlQr { get; init; }
    public string VersionPrograma { get; init; } = "";
}

/// <summary>Resultado de un registro según la AEAT. «Pendiente» si aún no ha contestado.</summary>
public enum ResultadoRegistro
{
    Pendiente,
    Correcto,
    AceptadoConErrores,
    Incorrecto,
}

public sealed record SituacionRegistro
{
    public long RegistroId { get; init; }
    public long FacturaId { get; init; }
    public ClaseRegistro Clase { get; init; }
    public ResultadoRegistro Resultado { get; init; }
    public int? CodigoError { get; init; }
    public string? DescripcionError { get; init; }
    public DateTimeOffset? RespondidoEn { get; init; }
    public string FechaHoraHuso { get; init; } = "";
    public string? Csv { get; init; }
}

public enum EstadoEnvio
{
    EnCurso,
    Respondido,
    SinRespuesta,
    Rechazado,
}

public sealed record EnvioAeat
{
    public long Id { get; init; }
    public string Entorno { get; init; } = "";
    public EstadoEnvio Estado { get; init; }
    public bool ConIncidencia { get; init; }
    public DateTimeOffset IniciadoEn { get; init; }
    public DateTimeOffset? TerminadoEn { get; init; }
    public string? Csv { get; init; }
    public int? EsperaSegundos { get; init; }
    public byte[]? RespuestaXml { get; init; }
    public string? Error { get; init; }
}

public sealed record ResultadoLinea(long RegistroId, ResultadoRegistro Resultado, int? CodigoError, string? DescripcionError);

public interface IRegistrosFiscales
{
    InstalacionSif? InstalacionActiva();

    /// <summary>Todas, de la más antigua a la actual. Cada una con su cadena.</summary>
    IReadOnlyList<InstalacionSif> Instalaciones();
    void AbrirInstalacion(InstalacionSif nueva);
    void CerrarInstalacion(long id, DateTimeOffset cuando);
    RegistroFacturacion? Ultimo(long instalacionId);
    RegistroFacturacion? Obtener(long id);
    long Insertar(RegistroFacturacion registro);

    /// <summary>Los que faltan por comunicar, en orden de generación y de una sola instalación: primero los de la más antigua.</summary>
    IReadOnlyList<RegistroFacturacion> Pendientes(int maximo);
    int ContarPendientes();

    /// <summary>Los que faltan por comunicar de todas las instalaciones.</summary>
    IReadOnlyList<RegistroFacturacion> TodosLosPendientes();
    DateTimeOffset? PendienteMasAntiguo();

    /// <summary>El día en que se empezó a facturar con este programa.</summary>
    DateOnly? PrimerDia();
    IReadOnlyList<SituacionRegistro> DeFactura(long facturaId);

    /// <summary>
    /// Facturas con una pega de Hacienda en la que aún se puede hacer algo. No salen las que otra ya sustituye, porque desde entonces cuenta la
    /// nueva, ni las aceptadas con la hora desajustada, que no necesitan nada más.
    /// </summary>
    IReadOnlyList<SituacionRegistro> PorResolver(int maximo);
    EnvioAeat? UltimoEnvio();

    /// <summary>Envíos seguidos que han acabado sin respuesta o rechazados enteros. Cero si el último fue bien.</summary>
    int FallosSeguidos();

    /// <summary>¿Se intentó enviar antes este registro y no se supo el resultado?</summary>
    bool TuvoIntentoSinRespuesta(long registroId);
    long IniciarEnvio(EnvioAeat envio, IReadOnlyList<long> registros);

    /// <summary>Un envío a medias de una sesión que se cortó queda como «sin respuesta»: sus registros se volverán a enviar.</summary>
    void CerrarEnviosInterrumpidos(DateTimeOffset cuando);
    void TerminarEnvio(EnvioAeat envio, IReadOnlyList<ResultadoLinea> resultados);

    /// <summary>Registros de una instalación, para comprobar su cadena.</summary>
    IReadOnlyList<RegistroFacturacion> Cadena(long instalacionId, int desdeSecuencia, int maximo);
}

public enum ViaCorreo
{
    Smtp,
    ProgramaExterno,
}

public enum EstadoCorreo
{
    Pendiente,
    Enviado,

    /// <summary>Se cortó después de mandarlo: no se sabe si llegó y no se reintenta solo.</summary>
    Dudoso,
    Error,
    Cancelado,

    /// <summary>Se preparó en el programa de correo del usuario; no se sabe si salió.</summary>
    Abierto,
}

public sealed record CorreoEnvio
{
    public long Id { get; init; }
    public long DocumentoId { get; init; }
    public string Destinatario { get; init; } = "";
    public string? Copia { get; init; }
    public string Asunto { get; init; } = "";
    public string Mensaje { get; init; } = "";
    public ViaCorreo Via { get; init; }
    public EstadoCorreo Estado { get; init; }
    public int Intentos { get; init; }
    public string? Error { get; init; }
    public DateTimeOffset CreadoEn { get; init; }
    public DateTimeOffset? EnviadoEn { get; init; }
}

public enum SeguridadCorreo
{
    Tls,
    Starttls,
}

/// <summary>Cuenta de correo. La contraseña no está aquí: se guarda protegida por Windows, fuera de la base de datos.</summary>
public sealed record CuentaCorreo
{
    public string Servidor { get; init; } = "";
    public int Puerto { get; init; } = 465;
    public SeguridadCorreo Seguridad { get; init; }
    public string Usuario { get; init; } = "";
    public string RemitenteNombre { get; init; } = "";
    public string RemitenteEmail { get; init; } = "";
    public string SecretoRef { get; init; } = "correo";
}

public interface ICorreos
{
    CuentaCorreo? Cuenta();
    void GuardarCuenta(CuentaCorreo cuenta);
    void QuitarCuenta();
    long Insertar(CorreoEnvio envio);
    void Actualizar(CorreoEnvio envio);
    IReadOnlyList<CorreoEnvio> DeFactura(long facturaId);
    IReadOnlyList<CorreoEnvio> DePresupuesto(long presupuestoId);
    IReadOnlyList<CorreoEnvio> Pendientes();
}

public sealed record EventoAuditoria
{
    public long Id { get; init; }
    public DateTimeOffset OcurridoEn { get; init; }
    public string Usuario { get; init; } = "local";
    public string Tipo { get; init; } = "";
    public string? Entidad { get; init; }
    public long? EntidadId { get; init; }
    public string Detalle { get; init; } = "{}";
}

/// <summary>Registro voluntario de lo que se hace, encadenado para detectar manipulaciones. No es el «registro de eventos» del RD 1007/2023.</summary>
public interface IAuditoria
{
    void Anotar(string tipo, string? entidad = null, long? entidadId = null, object? detalle = null);
    IReadOnlyList<EventoAuditoria> Listar(string? entidad, long? entidadId, int limite);

    /// <summary>Id del primer evento manipulado, o nulo si la cadena está bien.</summary>
    long? PrimerEventoAlterado();
}

public enum TipoDestino
{
    Local,
    Usb,
    Red,
}

public sealed record DestinoCopia(long Id, string Nombre, string Ruta, TipoDestino Tipo, bool Activo);

public enum OrigenCopia
{
    Automatica,
    Manual,
    AntesDeActualizar,
    AntesDeRestaurar,
}

public sealed record CopiaRealizada
{
    public long Id { get; init; }
    public OrigenCopia Origen { get; init; }
    public long? DestinoId { get; init; }
    public string Ruta { get; init; } = "";
    public long? Tamano { get; init; }
    public string? Sha256 { get; init; }
    public bool Verificada { get; init; }
    public bool Correcta { get; init; }
    public string? Error { get; init; }
    public DateTimeOffset IniciadaEn { get; init; }
    public DateTimeOffset? TerminadaEn { get; init; }
}

public interface IRegistroCopias
{
    IReadOnlyList<DestinoCopia> Destinos();
    long GuardarDestino(DestinoCopia destino);
    void QuitarDestino(long id);
    void Anotar(CopiaRealizada copia);

    /// <summary>La última buena, aunque se quedara en este ordenador porque el USB no estaba.</summary>
    CopiaRealizada? UltimaVerificada();

    /// <summary>La última que llegó a un USB o a otra carpeta elegida: la que salva si se rompe el ordenador.</summary>
    CopiaRealizada? UltimaEnDestino();
    IReadOnlyList<CopiaRealizada> Ultimas(int limite);

    /// <summary>Resumen de cómo están los datos: cambia si se toca cualquier factura, ficha, cobro o presupuesto.</summary>
    string MarcaDeCambios();

    /// <summary>Facturas que la vista de incoherencias señala. Debe estar siempre vacía.</summary>
    IReadOnlyList<string> Incoherencias();
}

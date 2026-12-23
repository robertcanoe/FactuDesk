using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Tiempo;

namespace FactuDesk.Aplicacion.Correo;

public enum MotivoCorreo
{
    /// <summary>No se ha podido conectar: no ha salido nada.</summary>
    SinConexion,
    ContrasenaNoValida,
    DireccionRechazada,
    Rechazado,

    /// <summary>Se cortó cuando el mensaje ya se había entregado al servidor. No se sabe si salió.</summary>
    Dudoso,
}

public sealed class CorreoException : Exception
{
    public CorreoException()
    {
    }

    public CorreoException(string mensaje) : base(mensaje)
    {
    }

    public CorreoException(string mensaje, Exception interna) : base(mensaje, interna)
    {
    }

    public CorreoException(MotivoCorreo motivo, string mensaje, Exception? interna = null) : base(mensaje, interna) => Motivo = motivo;

    public MotivoCorreo Motivo { get; }
}

public sealed record MensajeCorreo(string DeNombre, string DeEmail, string Para, string? Copia, string Asunto, string Texto, string NombreAdjunto, byte[] Adjunto);

/// <summary>Entrega un mensaje al servidor de correo del usuario. Siempre con conexión cifrada.</summary>
public interface IEnviadorCorreo
{
    Task EnviarAsync(CuentaCorreo cuenta, string contrasena, MensajeCorreo mensaje, CancellationToken cancelacion);

    /// <summary>Entra en el servidor sin mandar nada.</summary>
    Task ProbarAsync(CuentaCorreo cuenta, string contrasena, CancellationToken cancelacion);
}

/// <param name="PreguntarConsentimiento">No consta que el cliente haya aceptado recibir facturas por correo.</param>
/// <param name="ExigeConsentimiento">Es un consumidor: la ley exige que lo acepte expresamente (TRLGDCU, art. 63.3).</param>
public sealed record PropuestaCorreo(long DocumentoId, string Para, string Asunto, string Mensaje, string NombreAdjunto, int TamanoAdjunto, bool HayCuenta, bool PreguntarConsentimiento, bool ExigeConsentimiento, long? ClienteId);

/// <summary>Enviar facturas y presupuestos. El adjunto es siempre el PDF guardado, nunca uno nuevo.</summary>
public sealed class ServicioCorreo(IBaseDatos bd, IReloj reloj, ISecretos secretos, IEnviadorCorreo enviador)
{
    public const string TextoConsentimiento = "Hola:\n\n¿Te parece bien que te envíe las facturas por correo, en PDF, en lugar de en papel? Puedes cambiar de opinión cuando quieras contestando a este mismo correo, y pedírmela en papel siempre que la necesites, sin ningún coste.\n\nSi estás de acuerdo, respóndeme a este correo.\n\nGracias,\n";

    public CuentaCorreo? Cuenta() => bd.Leer(s => s.Correos.Cuenta());

    public bool TieneContrasena => Cuenta() is { } c && secretos.Leer(c.SecretoRef) is not null;

    /// <summary>Guarda la cuenta después de comprobar que funciona. La contraseña va aparte, protegida por Windows.</summary>
    public async Task ConfigurarAsync(CuentaCorreo cuenta, string contrasena, CancellationToken cancelacion = default)
    {
        ArgumentNullException.ThrowIfNull(cuenta);
        var errores = new List<ErrorDato>();
        if (string.IsNullOrWhiteSpace(cuenta.Servidor)) errores.Add(new(nameof(cuenta.Servidor), "Escribe el servidor de correo saliente."));
        if (cuenta.Puerto is < 1 or > 65535) errores.Add(new(nameof(cuenta.Puerto), "Revisa el puerto: suele ser 465 o 587."));
        if (!Cliente.CorreoValido(cuenta.RemitenteEmail)) errores.Add(new(nameof(cuenta.RemitenteEmail), "Este correo no parece correcto."));
        if (string.IsNullOrEmpty(contrasena)) errores.Add(new("Contrasena", "Escribe la contraseña."));
        ReglaNegocioException.SiHay(errores);
        await enviador.ProbarAsync(cuenta, contrasena, cancelacion).ConfigureAwait(false);
        secretos.Guardar(cuenta.SecretoRef, contrasena);
        bd.Escribir(s =>
        {
            s.Correos.GuardarCuenta(cuenta);
            s.Auditoria.Anotar("CORREO_CONFIGURADO");
        });
    }

    public void Quitar()
    {
        if (Cuenta() is { } c) secretos.Quitar(c.SecretoRef);
        bd.Escribir(s => s.Correos.QuitarCuenta());
    }

    public PropuestaCorreo PrepararFactura(long facturaId) => bd.Leer(s =>
    {
        var d = s.Documentos.OriginalDeFactura(facturaId) ?? throw new ReglaNegocioException("Esta factura no tiene PDF guardado.");
        var f = s.Facturas.Obtener(facturaId)!;
        return Preparar(s, d, f.ClienteId, s.Preferencias().CorreoFactura, f.NumSerie!, f.TotalPagar, esFactura: true);
    });

    public PropuestaCorreo PrepararPresupuesto(long presupuestoId) => bd.Leer(s =>
    {
        var d = s.Documentos.UltimoDePresupuesto(presupuestoId) ?? throw new ReglaNegocioException("Este presupuesto aún no se ha entregado.");
        var p = s.Presupuestos.Obtener(presupuestoId)!;
        return Preparar(s, d, p.ClienteId, s.Preferencias().CorreoPresupuesto, p.NumSerie!, p.TotalPagar, esFactura: false);
    });

    /// <summary>
    /// Envía y deja constancia. Si se corta después de entregarlo, queda como dudoso y no se repite solo: una factura duplicada en el buzón del
    /// cliente es peor que preguntar.
    /// </summary>
    public async Task<CorreoEnvio> EnviarAsync(long documentoId, string para, string? copia, string asunto, string mensaje, CancellationToken cancelacion = default)
    {
        Validar(para, copia, asunto);
        var (cuenta, documento) = bd.Leer(s => (s.Correos.Cuenta(), s.Documentos.Obtener(documentoId)));
        if (documento is null) throw new ReglaNegocioException("Ese documento ya no existe.");
        if (cuenta is null || secretos.Leer(cuenta.SecretoRef) is not { } contrasena) throw new ReglaNegocioException("Falta configurar tu correo. Está en Configuración, Correo.");

        var envio = new CorreoEnvio { DocumentoId = documentoId, Destinatario = para.Trim(), Copia = Vacio(copia), Asunto = asunto.Trim(), Mensaje = mensaje, Via = ViaCorreo.Smtp, Estado = EstadoCorreo.Pendiente, Intentos = 1, CreadoEn = reloj.Ahora };
        envio = envio with { Id = bd.Escribir(s => s.Correos.Insertar(envio)) };
        try
        {
            await enviador.EnviarAsync(cuenta, contrasena, new MensajeCorreo(cuenta.RemitenteNombre, cuenta.RemitenteEmail, envio.Destinatario, envio.Copia, envio.Asunto, mensaje, documento.NombreArchivo, documento.Contenido), cancelacion).ConfigureAwait(false);
            envio = envio with { Estado = EstadoCorreo.Enviado, EnviadoEn = reloj.Ahora };
        }
        catch (CorreoException e)
        {
            envio = envio with { Estado = e.Motivo == MotivoCorreo.Dudoso ? EstadoCorreo.Dudoso : EstadoCorreo.Error, Error = e.Message };
        }

        bd.Escribir(s =>
        {
            s.Correos.Actualizar(envio);
            s.Auditoria.Anotar("CORREO_" + (envio.Estado == EstadoCorreo.Enviado ? "ENVIADO" : envio.Estado == EstadoCorreo.Dudoso ? "DUDOSO" : "FALLIDO"), documento.FacturaId is null ? "presupuesto" : "factura", documento.FacturaId ?? documento.PresupuestoId);
        });
        return envio;
    }

    /// <summary>Se preparó en el programa de correo del usuario. No se sabe si llegó a enviarse, y así consta.</summary>
    public void AnotarAbierto(long documentoId, string para, string asunto, string mensaje) => bd.Escribir(s =>
        s.Correos.Insertar(new CorreoEnvio { DocumentoId = documentoId, Destinatario = para.Trim(), Asunto = asunto.Trim(), Mensaje = mensaje, Via = ViaCorreo.ProgramaExterno, Estado = EstadoCorreo.Abierto, CreadoEn = reloj.Ahora }));

    /// <summary>Al abrir el programa: lo que quedó a medias en un cierre brusco no se sabe si salió.</summary>
    public void RevisarInterrumpidos() => bd.Escribir(s =>
    {
        foreach (var c in s.Correos.Pendientes()) s.Correos.Actualizar(c with { Estado = EstadoCorreo.Dudoso, Error = "El programa se cerró durante el envío." });
    });

    public IReadOnlyList<CorreoEnvio> DeFactura(long facturaId) => bd.Leer(s => s.Correos.DeFactura(facturaId));

    public IReadOnlyList<CorreoEnvio> DePresupuesto(long presupuestoId) => bd.Leer(s => s.Correos.DePresupuesto(presupuestoId));

    private PropuestaCorreo Preparar(ISesion s, DocumentoGuardado d, long? clienteId, PlantillaCorreo plantilla, string numero, decimal importe, bool esFactura)
    {
        var c = clienteId is { } id ? s.Clientes.Obtener(id) : null;
        var nombre = s.Emisores.Vigente()?.NombreVisible ?? "";
        var cliente = c?.Nombre ?? "";
        return new PropuestaCorreo(d.Id, c?.Email ?? "", plantilla.AsuntoPara(numero, Formato.Euros(importe), cliente, nombre), plantilla.MensajePara(numero, Formato.Euros(importe), cliente, nombre), d.NombreArchivo, d.Contenido.Length,
            s.Correos.Cuenta() is { } cuenta && secretos.Leer(cuenta.SecretoRef) is not null, esFactura && c is { EmailAceptadoEn: null }, esFactura && c is { Tipo: TipoCliente.Particular }, c?.Id);
    }

    private static void Validar(string para, string? copia, string asunto)
    {
        var errores = new List<ErrorDato>();
        if (!Cliente.CorreoValido(para)) errores.Add(new("Para", "Revisa la dirección de correo."));
        if (!string.IsNullOrWhiteSpace(copia) && !Cliente.CorreoValido(copia)) errores.Add(new("Copia", "Revisa la dirección de la copia."));
        if (string.IsNullOrWhiteSpace(asunto) || asunto.Any(char.IsControl)) errores.Add(new("Asunto", "Escribe el asunto, en una sola línea."));
        ReglaNegocioException.SiHay(errores);
    }

    private static string? Vacio(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}

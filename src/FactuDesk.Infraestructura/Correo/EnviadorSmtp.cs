using System.Net.Security;
using System.Net.Sockets;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Correo;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace FactuDesk.Infraestructura.Correo;

/// <summary>
/// SMTP con cifrado obligatorio. Con STARTTLS, si el servidor no ofrece cifrado, no se envía: nunca se manda la contraseña en claro.
/// </summary>
public sealed class EnviadorSmtp : IEnviadorCorreo
{
    private readonly RemoteCertificateValidationCallback? _comprobarServidor;

    public EnviadorSmtp()
    {
    }

    /// <summary>Solo para las pruebas, que usan un servidor propio con un certificado propio.</summary>
    internal EnviadorSmtp(RemoteCertificateValidationCallback comprobarServidor) => _comprobarServidor = comprobarServidor;

    public int EsperaMilisegundos { get; init; } = 60_000;

    public async Task ProbarAsync(CuentaCorreo cuenta, string contrasena, CancellationToken cancelacion)
    {
        using var cliente = Nuevo();
        await EntrarAsync(cliente, cuenta, contrasena, cancelacion).ConfigureAwait(false);
        await SalirAsync(cliente).ConfigureAwait(false);
    }

    public async Task EnviarAsync(CuentaCorreo cuenta, string contrasena, MensajeCorreo mensaje, CancellationToken cancelacion)
    {
        ArgumentNullException.ThrowIfNull(mensaje);
        using var correo = Componer(mensaje);
        using var cliente = Nuevo();
        await EntrarAsync(cliente, cuenta, contrasena, cancelacion).ConfigureAwait(false);
        try
        {
            await cliente.SendAsync(correo, cancelacion).ConfigureAwait(false);
        }
        catch (SmtpCommandException e) when (e.ErrorCode is SmtpErrorCode.RecipientNotAccepted)
        {
            throw new CorreoException(MotivoCorreo.DireccionRechazada, $"El servidor no acepta la dirección {mensaje.Para}. Comprueba que está bien escrita.", e);
        }
        catch (SmtpCommandException e)
        {
            throw new CorreoException(MotivoCorreo.Rechazado, $"El servidor de correo no ha aceptado el mensaje: {e.Message}", e);
        }
        catch (Exception e) when (e is IOException or SmtpProtocolException or ServiceNotConnectedException or OperationCanceledException or SocketException)
        {
            // Pudo llegar a entregarse antes del corte: no se puede saber.
            throw new CorreoException(MotivoCorreo.Dudoso, "La conexión se cortó mientras se enviaba. No sabemos si llegó: mira en la carpeta de enviados antes de repetirlo.", e);
        }

        await SalirAsync(cliente).ConfigureAwait(false); // Un fallo al despedirse no cambia que ya está enviado
    }

    internal static MimeMessage Componer(MensajeCorreo m)
    {
        var correo = new MimeMessage { Subject = m.Asunto };
        correo.From.Add(new MailboxAddress(m.DeNombre, m.DeEmail));
        correo.To.Add(MailboxAddress.Parse(m.Para));
        if (!string.IsNullOrWhiteSpace(m.Copia)) correo.Cc.Add(MailboxAddress.Parse(m.Copia));
        var cuerpo = new BodyBuilder { TextBody = m.Texto };
        cuerpo.Attachments.Add(m.NombreAdjunto, m.Adjunto, new ContentType("application", "pdf"));
        correo.Body = cuerpo.ToMessageBody();
        return correo;
    }

    private SmtpClient Nuevo()
    {
        var cliente = new SmtpClient { Timeout = EsperaMilisegundos };
        if (_comprobarServidor is null) return cliente;
        cliente.ServerCertificateValidationCallback = _comprobarServidor;
        cliente.CheckCertificateRevocation = false;
        return cliente;
    }

    private static async Task EntrarAsync(SmtpClient cliente, CuentaCorreo cuenta, string contrasena, CancellationToken cancelacion)
    {
        try
        {
            await cliente.ConnectAsync(cuenta.Servidor.Trim(), cuenta.Puerto, cuenta.Seguridad == SeguridadCorreo.Tls ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, cancelacion).ConfigureAwait(false);
            await cliente.AuthenticateAsync(cuenta.Usuario, contrasena, cancelacion).ConfigureAwait(false);
        }
        catch (AuthenticationException e)
        {
            throw new CorreoException(MotivoCorreo.ContrasenaNoValida, Contrasena(cuenta), e);
        }
        catch (SslHandshakeException e)
        {
            throw new CorreoException(MotivoCorreo.SinConexion, "No se ha podido abrir una conexión segura con el servidor de correo. Comprueba el nombre del servidor y el puerto.", e);
        }
        catch (NotSupportedException e)
        {
            throw new CorreoException(MotivoCorreo.SinConexion, "Ese servidor no permite una conexión cifrada, así que no le vamos a dar tu contraseña. Prueba con el puerto 465.", e);
        }
        catch (OperationCanceledException e) when (!cancelacion.IsCancellationRequested)
        {
            throw new CorreoException(MotivoCorreo.SinConexion, "El servidor de correo no contesta. Comprueba el nombre, el puerto y tu conexión.", e);
        }
        catch (Exception e) when (e is IOException or SocketException or TimeoutException or SmtpProtocolException or SmtpCommandException)
        {
            throw new CorreoException(MotivoCorreo.SinConexion, "No hemos podido conectar con el servidor de correo. Comprueba el nombre, el puerto y tu conexión.", e);
        }
    }

    private static string Contrasena(CuentaCorreo cuenta)
    {
        var servidor = cuenta.Servidor.ToLowerInvariant();
        if (servidor.Contains("gmail", StringComparison.Ordinal) || servidor.Contains("google", StringComparison.Ordinal)) return "Gmail no acepta la contraseña. Necesitas una «contraseña de aplicación», que se crea en tu cuenta de Google.";
        return servidor.Contains("outlook", StringComparison.Ordinal) || servidor.Contains("office365", StringComparison.Ordinal) || servidor.Contains("hotmail", StringComparison.Ordinal)
            ? "Outlook y Hotmail ya no admiten contraseña en otros programas. Usa «Abrir en mi programa de correo»." : "El servidor no acepta el usuario o la contraseña.";
    }

    private static async Task SalirAsync(SmtpClient cliente)
    {
        try
        {
            await cliente.DisconnectAsync(true, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or SmtpProtocolException or SmtpCommandException or SocketException)
        {
        }
    }
}

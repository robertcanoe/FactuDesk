using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;

namespace FactuDesk.Escritorio.Modelos;

/// <param name="Pasos">Qué hay que hacer antes, en el lenguaje de cada proveedor.</param>
public sealed record ProveedorCorreo(string Nombre, string Servidor, int Puerto, SeguridadCorreo Seguridad, string Pasos, bool SePuede = true)
{
    public static IReadOnlyList<ProveedorCorreo> Todos { get; } =
    [
        new("Gmail", "smtp.gmail.com", 465, SeguridadCorreo.Tls, "Gmail no acepta tu contraseña normal. Necesitas una «contraseña de aplicación»:\n1. Entra en myaccount.google.com, Seguridad, y activa la verificación en dos pasos.\n2. Busca «Contraseñas de aplicaciones», crea una con el nombre FactuDesk y copia las 16 letras aquí."),
        new("Yahoo", "smtp.mail.yahoo.com", 465, SeguridadCorreo.Tls, "Yahoo pide una «contraseña de aplicación»: en tu cuenta, Seguridad, «Generar contraseña de aplicación». Cópiala aquí."),
        new("iCloud", "smtp.mail.me.com", 587, SeguridadCorreo.Starttls, "Apple pide una «contraseña específica para apps»: en account.apple.com, Inicio de sesión y seguridad. Cópiala aquí."),
        new("Outlook.com o Hotmail", "", 0, SeguridadCorreo.Starttls, "Outlook.com y Hotmail ya no dejan que otros programas envíen correo con una contraseña. Puedes mandar las facturas desde tu programa de correo de siempre: al enviar, elige «Abrir en mi programa de correo».", SePuede: false),
        new("Mi propio dominio u otro", "", 465, SeguridadCorreo.Tls, "Pide a quien te lleva el correo el «servidor de correo saliente (SMTP)» y el puerto. Suele ser algo como smtp.tudominio.es y 465."),
    ];

    public override string ToString() => Nombre;
}

/// <summary>Conectar una cuenta de correo. Se prueba antes de guardarla; la contraseña la protege Windows.</summary>
public sealed partial class DialogoCuentaCorreo : Dialogo<bool>
{
    public DialogoCuentaCorreo(Programa programa, IAnfitrion ventana) : base(programa, ventana)
    {
        var emisor = programa.Configuracion.Emisor();
        var cuenta = programa.Correo.Cuenta();
        Nombre = cuenta?.RemitenteNombre ?? emisor?.NombreVisible ?? "";
        Email = cuenta?.RemitenteEmail ?? emisor?.Email ?? "";
        Proveedor = cuenta is null ? PorDominio(Email) : Proveedores.FirstOrDefault(p => p.Servidor == cuenta.Servidor) ?? Proveedores[^1];
        Servidor = cuenta?.Servidor ?? Proveedor.Servidor;
        Puerto = cuenta?.Puerto ?? Proveedor.Puerto;
        Usuario = cuenta?.Usuario ?? Email;
        Starttls = (cuenta?.Seguridad ?? Proveedor.Seguridad) == SeguridadCorreo.Starttls;
    }

    public override string Titulo => "Configurar mi correo";

    public override double Ancho => 640;

    public static IReadOnlyList<ProveedorCorreo> Proveedores => ProveedorCorreo.Todos;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SePuede), nameof(NoSePuede), nameof(EsOtro))]
    public partial ProveedorCorreo Proveedor { get; set; }

    [ObservableProperty]
    public partial string Nombre { get; set; }

    [ObservableProperty]
    public partial string Email { get; set; }

    [ObservableProperty]
    public partial string Contrasena { get; set; } = "";

    [ObservableProperty]
    public partial string Servidor { get; set; }

    [ObservableProperty]
    public partial decimal? Puerto { get; set; }

    [ObservableProperty]
    public partial string Usuario { get; set; }

    [ObservableProperty]
    public partial bool Starttls { get; set; }

    public bool SePuede => Proveedor.SePuede;
    public bool NoSePuede => !Proveedor.SePuede;
    public bool EsOtro => Proveedor == Proveedores[^1];

    partial void OnEmailChanged(string oldValue, string newValue)
    {
        if (Proveedor is null) return; // Aún se está creando
        if (Usuario == oldValue) Usuario = newValue;
        if (!EsOtro || Servidor.Length == 0) Proveedor = PorDominio(newValue);
    }

    partial void OnProveedorChanged(ProveedorCorreo oldValue, ProveedorCorreo newValue)
    {
        if (oldValue is null) return;
        Servidor = newValue.Servidor;
        Puerto = newValue.Puerto;
        Starttls = newValue.Seguridad == SeguridadCorreo.Starttls;
    }

    [RelayCommand]
    private Task Guardar() => IntentarAsync(async () =>
    {
        var cuenta = new CuentaCorreo { Servidor = Servidor.Trim(), Puerto = (int)(Puerto ?? 0), Seguridad = Starttls ? SeguridadCorreo.Starttls : SeguridadCorreo.Tls, Usuario = Usuario.Trim(), RemitenteNombre = Nombre.Trim(), RemitenteEmail = Email.Trim() };
        await P.Correo.ConfigurarAsync(cuenta, Contrasena.Trim());
        Contrasena = "";
        Ventana.Avisar("Correo listo: hemos entrado en tu cuenta sin problemas.");
        Responder(true);
    });

    private static ProveedorCorreo PorDominio(string email) => email[(email.IndexOf('@', StringComparison.Ordinal) + 1)..].ToLowerInvariant() switch
    {
        "gmail.com" or "googlemail.com" => Proveedores[0],
        var d when d.StartsWith("yahoo.", StringComparison.Ordinal) => Proveedores[1],
        "icloud.com" or "me.com" or "mac.com" => Proveedores[2],
        var d when d.StartsWith("outlook.", StringComparison.Ordinal) || d.StartsWith("hotmail.", StringComparison.Ordinal) || d.StartsWith("live.", StringComparison.Ordinal) || d == "msn.com" => Proveedores[3],
        _ => Proveedores[^1],
    };
}

public sealed partial class ModeloCorreo(Programa programa, IAnfitrion ventana) : Pagina(programa, ventana)
{
    public override string Titulo => "Correo";

    public override string Ayuda => "correo";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hay), nameof(NoHay), nameof(Texto))]
    public partial CuentaCorreo? Cuenta { get; set; }

    [ObservableProperty]
    public partial string AsuntoFactura { get; set; } = "";

    [ObservableProperty]
    public partial string MensajeFactura { get; set; } = "";

    [ObservableProperty]
    public partial string AsuntoPresupuesto { get; set; } = "";

    [ObservableProperty]
    public partial string MensajePresupuesto { get; set; } = "";

    public bool Hay => Cuenta is not null;
    public bool NoHay => !Hay;
    public string Texto => Cuenta is { } c ? $"Tus facturas salen desde {c.RemitenteEmail}{(P.Correo.TieneContrasena ? "" : ". Falta la contraseña: Windows ya no puede leer la que había")}" : "Aún no has conectado ninguna cuenta. Mientras tanto puedes enviar desde tu programa de correo de siempre.";

    public override Task CargarAsync() => IntentarAsync(async () =>
    {
        var (cuenta, factura, presupuesto) = await Hacer(() => (P.Correo.Cuenta(), P.Configuracion.Preferencia(p => p.CorreoFactura), P.Configuracion.Preferencia(p => p.CorreoPresupuesto)));
        Cuenta = cuenta;
        (AsuntoFactura, MensajeFactura) = (factura.Asunto, factura.Mensaje);
        (AsuntoPresupuesto, MensajePresupuesto) = (presupuesto.Asunto, presupuesto.Mensaje);
    });

    [RelayCommand]
    private async Task Configurar()
    {
        if (await Ventana.PreguntarAsync(new DialogoCuentaCorreo(P, Ventana))) await CargarAsync();
    }

    [RelayCommand]
    private Task Quitar() => IntentarAsync(async () =>
    {
        await Hacer(P.Correo.Quitar);
        Cuenta = null;
        Ventana.Avisar("Cuenta quitada, y su contraseña borrada");
    });

    [RelayCommand]
    private void TextosDeFabrica()
    {
        (AsuntoFactura, MensajeFactura) = (PlantillaCorreo.Factura.Asunto, PlantillaCorreo.Factura.Mensaje);
        (AsuntoPresupuesto, MensajePresupuesto) = (PlantillaCorreo.Presupuesto.Asunto, PlantillaCorreo.Presupuesto.Mensaje);
    }

    [RelayCommand]
    private Task Guardar() => IntentarAsync(async () =>
    {
        var (f, p) = (new PlantillaCorreo(AsuntoFactura.Trim(), MensajeFactura.TrimEnd()), new PlantillaCorreo(AsuntoPresupuesto.Trim(), MensajePresupuesto.TrimEnd()));
        if (f.Asunto.Length == 0 || p.Asunto.Length == 0) throw new Dominio.ReglaNegocioException("El asunto no puede quedar en blanco.");
        await Hacer(() => P.Configuracion.Cambiar(x => (x.CorreoFactura, x.CorreoPresupuesto) = (f, p)));
        Ventana.Avisar("Textos guardados");
    });
}

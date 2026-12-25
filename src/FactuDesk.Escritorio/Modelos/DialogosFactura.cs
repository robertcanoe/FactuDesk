using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Cobros;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Correcciones;
using FactuDesk.Aplicacion.Correo;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Aplicacion.Facturas;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Dominio.Series;
using FactuDesk.Fiscal.Verifactu;

namespace FactuDesk.Escritorio.Modelos;

/// <summary>Apuntar un cobro o una devolución. Viene relleno con todo lo pendiente.</summary>
public sealed partial class DialogoCobro : Dialogo<bool>
{
    private readonly long _facturaId;
    private readonly bool _esDevolucion;
    private readonly Guid _uid = Guid.NewGuid();

    public DialogoCobro(Programa programa, IAnfitrion ventana, long facturaId) : base(programa, ventana)
    {
        _facturaId = facturaId;
        var f = programa.Facturas.Obtener(facturaId)!;
        var pendiente = programa.Cobros.Pendiente(facturaId);
        _esDevolucion = pendiente < 0;
        Numero = f.NumSerie!;
        TextoPendiente = _esDevolucion ? $"Hay que devolver: {Formato.Euros(-pendiente)}" : $"Pendiente: {Formato.Euros(pendiente)}";
        FormasPago = programa.Configuracion.FormasPago();
        FormaPago = FormasPago.FirstOrDefault(x => x.Id == f.FormaPagoId) ?? FormasPago[0];
        Fecha = Hoy;
        Importe = Math.Abs(pendiente);
    }

    public string Numero { get; }

    public override string Titulo => $"{(_esDevolucion ? "Registrar devolución" : "Registrar cobro")} · {Numero}";

    public string TextoPendiente { get; }

    public IReadOnlyList<FormaPago> FormasPago { get; }

    [ObservableProperty]
    public partial decimal? Importe { get; set; }

    [ObservableProperty]
    public partial DateOnly? Fecha { get; set; }

    [ObservableProperty]
    public partial FormaPago? FormaPago { get; set; }

    [ObservableProperty]
    public partial string Nota { get; set; } = "";

    [ObservableProperty]
    public partial string Resultado { get; set; } = "";

    /// <summary>Algo poco habitual que se avisa antes: cobrar de más, o en efectivo por encima del límite.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Boton))]
    public partial IReadOnlyList<string> Preguntas { get; set; } = [];

    public string Boton => Preguntas.Count > 0 ? "Sí, registrar" : "Registrar";

    partial void OnImporteChanged(decimal? value) => Prever();

    partial void OnFormaPagoChanged(FormaPago? value) => Prever();

    [RelayCommand]
    private Task Registrar() => IntentarAsync(async () =>
    {
        var peticion = Peticion();
        await Hacer(() => P.Cobros.Registrar(peticion, confirmado: true)); // Las preguntas ya están a la vista
        Responder(true);
    });

    private void Prever()
    {
        if (FormaPago is null) return; // Aún se está creando
        var efecto = P.Cobros.Prever(Peticion());
        Resultado = efecto.Resultado;
        Preguntas = efecto.Preguntas;
    }

    private PeticionCobro Peticion() => new(_uid, _facturaId, _esDevolucion ? -(Importe ?? 0) : Importe ?? 0, Fecha ?? Hoy, FormaPago?.Id, Nota);
}

/// <param name="BorradorId">La rectificativa preparada para revisar; nulo si se ha anulado la factura.</param>
public sealed record ResultadoCorreccion(long? BorradorId);

/// <summary>«¿Qué ha pasado?». El programa elige el procedimiento legal y lo explica antes de hacerlo.</summary>
public sealed partial class DialogoCorregir : Dialogo<ResultadoCorreccion>
{
    private readonly long _facturaId;
    private PropuestaCorreccion? _propuesta;

    public DialogoCorregir(Programa programa, IAnfitrion ventana, long facturaId) : base(programa, ventana)
    {
        _facturaId = facturaId;
        Numero = programa.Facturas.Obtener(facturaId)!.NumSerie!;
    }

    public string Numero { get; }

    public override string Titulo => $"Corregir {Numero} · ¿Qué ha pasado?";

    public override double Ancho => 620;

    public static IReadOnlyList<Opcion<QueHaPasado>> Motivos { get; } =
    [
        new(QueHaPasado.DevolucionODescuento, "El cliente devuelve algo, le hago un descuento o se cancela"), new(QueHaPasado.ImporteEquivocado, "Puse mal el precio, la cantidad u otro dato"),
        new(QueHaPasado.IvaEquivocado, "Puse un IVA que no era"), new(QueHaPasado.DatosDelCliente, "El nombre, el NIF o la dirección del cliente están mal"),
        new(QueHaPasado.NoDebioExistir, "Esta factura no debió existir y el cliente no la tiene"),
        new(QueHaPasado.NoPaga, "No me paga o está en concurso de acreedores"),
    ];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ContinuarCommand))]
    [NotifyPropertyChangedFor(nameof(Boton), nameof(PideMotivo), nameof(EsPeligro), nameof(EsCliente))]
    public partial Opcion<QueHaPasado>? Motivo { get; set; }

    [ObservableProperty]
    public partial string Consecuencia { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoSePuede))]
    public partial string? PorQueNo { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ContinuarCommand))]
    public partial string Explicacion { get; set; } = "";

    public bool NoSePuede => PorQueNo is not null;
    public bool PideMotivo => _propuesta is { PorQueNo: null, Decision.Via: not ViaCorreccion.ConsultarAsesor };
    public bool EsPeligro => _propuesta?.Decision.Via == ViaCorreccion.Anulacion;
    public bool EsCliente => Motivo?.Valor == QueHaPasado.DatosDelCliente && PorQueNo is null;
    public string Boton => EsPeligro ? "Anular la factura" : "Continuar";

    private bool PuedeContinuar => PideMotivo && (!EsPeligro || Explicacion.Trim().Length > 2);

    partial void OnMotivoChanged(Opcion<QueHaPasado>? value)
    {
        if (value is null) return;
        _propuesta = P.Correcciones.Proponer(_facturaId, value.Valor);
        PorQueNo = _propuesta.PorQueNo;
        Consecuencia = _propuesta.Decision.Explicacion + (_propuesta is { PorQueNo: null, NumeroNuevo: { } n } ? $" Será la {n}, y tu cliente debe recibirla." : "");
    }

    [RelayCommand(CanExecute = nameof(PuedeContinuar))]
    private Task Continuar() => IntentarAsync(async () =>
    {
        var (motivo, explicacion) = (Motivo!.Valor, Explicacion);
        if (EsPeligro)
        {
            await Hacer(() => P.Correcciones.Anular(_facturaId, explicacion));
            Ventana.Avisar($"La factura {Numero} queda anulada");
            Responder(new ResultadoCorreccion(null));
            return;
        }

        var borrador = await Hacer(() => P.Correcciones.PrepararRectificativa(_facturaId, motivo, explicacion));
        Responder(new ResultadoCorreccion(borrador.Id));
    });
}

/// <summary>Enviar una factura o un presupuesto. Todo viene puesto; se puede cambiar.</summary>
public sealed partial class DialogoCorreo : Dialogo<bool>
{
    private readonly PropuestaCorreo _propuesta;
    private readonly bool _esFactura;

    public DialogoCorreo(Programa programa, IAnfitrion ventana, PropuestaCorreo propuesta, bool esFactura) : base(programa, ventana)
    {
        _propuesta = propuesta;
        _esFactura = esFactura;
        Para = propuesta.Para;
        Asunto = propuesta.Asunto;
        Mensaje = propuesta.Mensaje;
        HayCuenta = propuesta.HayCuenta;
    }

    public override string Titulo => $"Enviar {(_esFactura ? "la factura" : "el presupuesto")} por correo";

    public override double Ancho => 640;

    public string Adjunto => $"{_propuesta.NombreAdjunto} ({Math.Max(1, _propuesta.TamanoAdjunto / 1024)} KB)";

    [ObservableProperty]
    public partial string Para { get; set; }

    [ObservableProperty]
    public partial string Asunto { get; set; }

    [ObservableProperty]
    public partial string Mensaje { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinCuenta))]
    public partial bool HayCuenta { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FaltaConsentimiento))]
    public partial bool Acepta { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FaltaConsentimiento))]
    public partial bool PidiendoPermiso { get; set; }

    public bool SinCuenta => !HayCuenta;
    public bool PreguntaConsentimiento => _propuesta.PreguntarConsentimiento;

    /// <summary>A un consumidor no se le puede mandar la factura por correo sin que lo haya aceptado expresamente.</summary>
    public bool FaltaConsentimiento => _propuesta.PreguntarConsentimiento && _propuesta.ExigeConsentimiento && !Acepta && !PidiendoPermiso;

    public string TextoConsentimiento => _propuesta.ExigeConsentimiento
        ? "Es un particular: la ley exige que acepte expresamente recibir las facturas por correo. Puede cambiar de opinión cuando quiera, y siempre puede pedirla en papel."
        : "Aún no consta que este cliente acepte recibir las facturas por correo.";

    [RelayCommand]
    private void PedirPermiso()
    {
        PidiendoPermiso = true;
        Asunto = "¿Te envío las facturas por correo?";
        Mensaje = ServicioCorreo.TextoConsentimiento + (P.Configuracion.Emisor()?.NombreVisible ?? "");
    }

    [RelayCommand]
    private async Task Configurar()
    {
        if (await Ventana.PreguntarAsync(new DialogoCuentaCorreo(P, Ventana))) HayCuenta = true;
    }

    [RelayCommand]
    private Task Enviar() => IntentarAsync(async () =>
    {
        ComprobarConsentimiento();
        if (PidiendoPermiso)
        {
            // Solo se pregunta: la factura no va adjunta. Se hace desde el programa de correo, que no necesita adjunto.
            P.Entorno.Escritorio.PrepararCorreo(Para, Asunto, Mensaje);
            Ventana.Avisar("Mándalo desde tu programa de correo. Cuando te responda que sí, márcalo en su ficha.");
            Responder(false);
            return;
        }

        var envio = await P.Correo.EnviarAsync(_propuesta.DocumentoId, Para, null, Asunto, Mensaje);
        if (envio.Estado != EstadoCorreo.Enviado) throw new CorreoException(envio.Error ?? "No se ha podido enviar.");
        Ventana.Avisar($"Enviado a {envio.Destinatario}");
        Responder(true);
    });

    /// <summary>Sin configurar nada: se abre el programa de correo con el texto escrito y la carpeta con el PDF, para arrastrarlo.</summary>
    [RelayCommand]
    private Task EnMiPrograma() => IntentarAsync(async () =>
    {
        ComprobarConsentimiento();
        var ruta = await Hacer(() =>
        {
            var d = P.Bd.Leer(s => s.Documentos.Obtener(_propuesta.DocumentoId))!;
            var anio = d.FacturaId is { } f ? P.Facturas.Obtener(f)!.FechaExpedicion!.Value.Year : Hoy.Year;
            P.Correo.AnotarAbierto(_propuesta.DocumentoId, Para, Asunto, Mensaje);
            return P.CarpetaFacturas.Guardar(anio, d.NombreArchivo, d.Contenido);
        });
        P.Entorno.Escritorio.EnsenarEnCarpeta(ruta);
        P.Entorno.Escritorio.PrepararCorreo(Para, Asunto, Mensaje);
        Ventana.Avisar("Arrastra el PDF a tu correo: te hemos abierto la carpeta.");
        Responder(true);
    });

    private void ComprobarConsentimiento()
    {
        if (FaltaConsentimiento) throw new Dominio.ReglaNegocioException("Falta que tu cliente lo acepte. Marca la casilla si ya te lo ha dicho, o pídeselo.");
        if (Acepta && _propuesta.ClienteId is { } id) P.Clientes.AceptaCorreo(id, Hoy);
    }
}

/// <summary>Imprimir a tamaño real en la impresora elegida, que se recuerda.</summary>
public sealed partial class DialogoImprimir : Dialogo<bool>
{
    private readonly byte[] _pdf;
    private readonly string _nombre;

    public DialogoImprimir(Programa programa, IAnfitrion ventana, string nombre, byte[] pdf) : base(programa, ventana)
    {
        _pdf = pdf;
        _nombre = nombre;
        Impresoras = programa.Entorno.Impresora.Disponibles();
        var habitual = programa.Bd.HayDatos ? programa.Configuracion.Preferencia(p => p.ImpresoraHabitual) : null;
        Impresora = Impresoras.FirstOrDefault(i => i == habitual) ?? Impresoras.FirstOrDefault(i => i == programa.Entorno.Impresora.Predeterminada()) ?? Impresoras.FirstOrDefault();
    }

    public override string Titulo => "Imprimir";

    public override double Ancho => 460;

    public IReadOnlyList<string> Impresoras { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ImprimirCommand))]
    public partial string? Impresora { get; set; }

    [ObservableProperty]
    public partial decimal? Ejemplares { get; set; } = 1;

    public bool HayImpresoras => Impresoras.Count > 0;
    public bool NoHayImpresoras => !HayImpresoras;

    private bool HayImpresora => Impresora is not null;

    [RelayCommand(CanExecute = nameof(HayImpresora))]
    private Task Imprimir() => IntentarAsync(async () =>
    {
        var (impresora, copias) = (Impresora!, (int)Math.Clamp(Ejemplares ?? 1, 1, 20));
        await Hacer(() =>
        {
            P.Entorno.Impresora.Imprimir(_pdf, Path.GetFileNameWithoutExtension(_nombre), impresora, copias);
            if (P.Bd.HayDatos) P.Configuracion.Cambiar(p => p.ImpresoraHabitual = impresora);
        });
        Ventana.Avisar("Enviado a la impresora");
        Responder(true);
    });
}

/// <summary>Recién emitida: ya está guardada para siempre. Solo queda darle una copia al cliente.</summary>
public sealed partial class DialogoEmitida : Dialogo<bool>
{
    private readonly AccionesFactura _acciones;
    private readonly FacturaEmitida _f;

    public DialogoEmitida(Programa programa, IAnfitrion ventana, FacturaEmitida emitida, string? carpeta) : base(programa, ventana)
    {
        _f = emitida;
        _acciones = new AccionesFactura(programa, ventana);
        Carpeta = carpeta is null ? "No hemos podido dejar una copia en tu carpeta Facturas, pero la tienes en el programa." : $"También tienes el PDF en {Path.GetDirectoryName(carpeta)}";
        programa.Fondo.Comunicado += AlComunicar;
        // La respuesta puede haber llegado antes de abrir esta ventana
        var situacion = programa.Hacienda.Situacion();
        Hacienda = !situacion.CertificadoElegido ? "Hacienda: se comunicará cuando elijas tu certificado en Configuración." : Contar(haContestado: situacion.UltimoProblema is not null);
    }

    public override string Titulo => "Factura emitida";

    public override double Ancho => 640;

    public string Resumen => $"Emitida y guardada: {_f.NumSerie} · {_f.ClienteNombre} · {Formato.Euros(_f.TotalPagar)}";

    public string Carpeta { get; }

    [ObservableProperty]
    public partial string Hacienda { get; set; }

    [RelayCommand]
    private Task Imprimir() => IntentarAsync(() => _acciones.ImprimirAsync(_f.Id));

    [RelayCommand]
    private Task Enviar() => IntentarAsync(() => _acciones.EnviarAsync(_f.Id));

    [RelayCommand]
    private Task AbrirPdf() => IntentarAsync(() => _acciones.AbrirPdfAsync(_f.Id));

    [RelayCommand]
    private void Listo()
    {
        P.Fondo.Comunicado -= AlComunicar;
        Responder(true);
    }

    public override void Cancelar() => Listo();

    private void AlComunicar(object? origen, Comunicacion c) => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
    {
        if (P.Bd.HayDatos) Hacienda = Contar(haContestado: true);
    });

    private string Contar(bool haContestado) => P.Bd.Leer(s => s.Registros.DeFactura(_f.Id).LastOrDefault())?.Resultado switch
    {
        ResultadoRegistro.Correcto => "Hacienda: comunicada ✓",
        ResultadoRegistro.AceptadoConErrores or ResultadoRegistro.Incorrecto => "Hacienda pide revisar un dato. Lo verás al cerrar esta ventana.",
        _ => haContestado ? "Hacienda: no hay conexión. La comunicaremos en cuanto vuelva; no tienes que hacer nada." : "Hacienda: comunicando…",
    };
}

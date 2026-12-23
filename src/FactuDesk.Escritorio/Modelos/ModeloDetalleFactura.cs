using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio.Cobros;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Fiscal.Verifactu;

namespace FactuDesk.Escritorio.Modelos;

/// <param name="CobroId">Si es un cobro que se puede anular.</param>
/// <param name="FacturaId">Si enlaza con otra factura.</param>
public sealed record Hito(DateTimeOffset Momento, string Texto, string Icono, Tono Tono = Tono.Neutro, long? CobroId = null, long? FacturaId = null)
{
    public string Cuando => Momento.TimeOfDay == TimeSpan.Zero ? Momento.ToString("dd/MM/yyyy", null) : Momento.ToString("dd/MM/yyyy  HH:mm", null);
    public Etiqueta Marca => new("", Icono, Tono);
    public bool SePuedeAnular => CobroId is not null;
    public bool EsEnlace => FacturaId is not null;
}

public sealed record Salida(SalidaHacienda Que, string Texto);

public sealed partial class ModeloDetalleFactura(Programa programa, IAnfitrion ventana, long id) : Pagina(programa, ventana)
{
    private readonly AccionesFactura _acciones = new(programa, ventana);
    private string _notaGuardada = "";

    public override string Titulo => Factura?.NumSerie ?? "Factura";

    public override string Ayuda => "detalle";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Titulo), nameof(Cliente), nameof(Emitida), nameof(SePuedeCobrar), nameof(EsEmitida), nameof(TextoCobro), nameof(EsPropia), nameof(TextoSinPdf))]
    public partial Factura? Factura { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Estado), nameof(TotalPagar), nameof(Cobrado), nameof(Pendiente), nameof(SePuedeCobrar), nameof(TextoCobro), nameof(Vencimiento))]
    public partial FacturaResumen? Resumen { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<Bitmap> Paginas { get; set; } = [];

    [ObservableProperty]
    public partial bool SinPdf { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<Hito> Historial { get; set; } = [];

    [ObservableProperty]
    public partial string Nota { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayProblema), nameof(Salidas))]
    public partial FacturaPorResolver? Problema { get; set; }

    [ObservableProperty]
    public partial bool VerDetalleTecnico { get; set; }

    public string Cliente => Factura?.Cliente?.Nombre ?? "";
    public string Emitida => Factura?.FechaExpedicion is { } f ? $"Emitida el {Formato.Fecha(f)}" : "";
    public Etiqueta? Estado => Resumen is { } r ? Etiquetas.De(r, Hoy) : null;
    public string TotalPagar => Formato.Euros(Resumen?.TotalPagar ?? 0);
    public string Cobrado => Formato.Euros(Resumen?.Cobrado ?? 0);
    public string Pendiente => Formato.Euros(Resumen?.Pendiente ?? 0);
    public string Vencimiento => Resumen is { Vencimiento: { } v, Estado: EstadoFactura.Emitida } r && r.Pendiente > 0 ? v < Hoy ? $"Venció hace {Formato.Plural(Hoy.DayNumber - v.DayNumber, "día", "días")}" : v == Hoy ? "Vence hoy" : $"Vence el {Formato.Fecha(v)}" : "";
    public bool EsEmitida => Factura?.Estado == EstadoFactura.Emitida;
    public bool SePuedeCobrar => EsEmitida && Resumen?.Pendiente != 0;
    public string TextoCobro => Resumen?.Pendiente < 0 ? "Registrar devolución" : "Registrar cobro";
    public bool EsPropia => Factura?.Procedencia == Procedencia.Propia;
    public string TextoSinPdf => Factura?.Procedencia == Procedencia.Importada ? "La hiciste con tu programa anterior. Si tienes su PDF, puedes guardarlo aquí."
        : "El PDF de esta factura no está en el programa: se recuperó de Hacienda después de restaurar una copia, y Hacienda no lo tiene. Pídeselo a tu cliente.";
    public bool HayProblema => Problema is not null;
    public IReadOnlyList<Salida> Salidas => Problema is null ? [] : [.. Problema.Problema.Salidas.Select(s => new Salida(s, s switch
    {
        SalidaHacienda.ElNifEsCorrecto => "El NIF es correcto", SalidaHacienda.CorregirFactura => "Corregir factura", SalidaHacienda.ElegirCertificado => "Elegir certificado", SalidaHacienda.RevisarMisDatos => "Revisar mis datos", _ => "Volver a comunicar",
    }))];

    public override Task CargarAsync() => IntentarAsync(async () =>
    {
        var (f, r, pdf, historial, problema) = await Hacer(() => (P.Facturas.Obtener(id) ?? throw new Dominio.ReglaNegocioException("Esa factura ya no existe."), P.Facturas.Resumen(id)!, P.Facturas.PdfOriginal(id), Contar(), P.Hacienda.Problema(id)));
        Factura = f;
        Resumen = r;
        Historial = historial;
        Problema = problema;
        // Se carga otra vez cuando contesta Hacienda: si se está escribiendo la nota, no se toca
        var escribiendo = Nota.Trim() != _notaGuardada;
        _notaGuardada = f.NotaInterna ?? "";
        if (!escribiendo) Nota = _notaGuardada;
        SinPdf = pdf is null;
        if (pdf is not null && Paginas.Count == 0) Paginas = await Hacer(() => VisorPdf.Paginas(pdf));
    });

    public override async Task<bool> PuedeSalirAsync()
    {
        await GuardarNota();
        return true;
    }

    public override Task ImprimirAsync() => IntentarAsync(() => _acciones.ImprimirAsync(id));

    [RelayCommand]
    private Task Imprimir() => ImprimirAsync();

    [RelayCommand]
    private Task Cobrar() => TrasAsync(async () => { if (await _acciones.CobrarAsync(id)) Ventana.Avisar("Registrado"); });

    [RelayCommand]
    private Task Enviar() => TrasAsync(() => _acciones.EnviarAsync(id));

    [RelayCommand]
    private Task AbrirPdf() => IntentarAsync(() => _acciones.AbrirPdfAsync(id));

    [RelayCommand]
    private Task GuardarPdf() => IntentarAsync(() => _acciones.GuardarPdfAsync(id));

    /// <summary>El PDF que tiene el cliente de una factura que se recuperó de Hacienda.</summary>
    [RelayCommand]
    private Task Adjuntar() => TrasAsync(async () =>
    {
        if (await Ventana.Archivos.ElegirArchivoAsync("Elige el PDF que tiene el cliente", "PDF", "pdf") is not { } ruta) return;
        var contenido = await File.ReadAllBytesAsync(ruta);
        await Hacer(() => P.Facturas.AdjuntarPdf(id, contenido));
        Ventana.Avisar("PDF guardado con la factura");
    });

    [RelayCommand]
    private Task OtraIgual() => IntentarAsync(() => _acciones.OtraIgualAsync(id));

    [RelayCommand]
    private Task Duplicado() => IntentarAsync(() => _acciones.DuplicadoAsync(id));

    [RelayCommand]
    private Task Corregir() => TrasAsync(() => _acciones.CorregirAsync(id));

    [RelayCommand]
    private Task VerCliente() => Factura?.ClienteId is { } c ? Ventana.IrAsync(new ModeloFichaCliente(P, Ventana, c)) : Task.CompletedTask;

    [RelayCommand]
    private Task VerOtra(Hito hito) => hito.FacturaId is { } otra ? Ventana.IrAsync(new ModeloDetalleFactura(P, Ventana, otra)) : Task.CompletedTask;

    [RelayCommand]
    private Task AnularCobro(Hito hito) => TrasAsync(async () =>
    {
        if (await Ventana.PreguntarAsync(new DialogoConfirmar(P, Ventana, "Anular este cobro", "El cobro queda tachado en el historial, con tu motivo, y la factura vuelve a estar pendiente. No se borra.", "Anular el cobro", pide: "¿Por qué se anula?")) is not { } motivo) return;
        await Hacer(() => P.Cobros.Anular(hito.CobroId!.Value, motivo));
        Ventana.Avisar("Cobro anulado");
    });

    [RelayCommand]
    private async Task Resolver(Salida salida)
    {
        switch (salida.Que)
        {
            case SalidaHacienda.CorregirFactura:
                await Corregir();
                break;
            case SalidaHacienda.ElegirCertificado:
                await Ventana.IrAsync(new ModeloHacienda(P, Ventana));
                break;
            case SalidaHacienda.RevisarMisDatos:
                await Ventana.IrAsync(new ModeloMisDatos(P, Ventana));
                break;
            default:
                await TrasAsync(async () =>
                {
                    await Hacer(() => P.Hacienda.VolverAComunicar(id, salida.Que == SalidaHacienda.ElNifEsCorrecto));
                    P.Fondo.Avisar();
                    Ventana.Refrescar();
                    Ventana.Avisar("La volvemos a comunicar a Hacienda");
                });
                break;
        }
    }

    [RelayCommand]
    private async Task GuardarNota()
    {
        if (Nota.Trim() == _notaGuardada) return;
        var nota = Nota;
        await Hacer(() => P.Facturas.CambiarNota(id, nota));
        _notaGuardada = nota.Trim();
    }

    private async Task TrasAsync(Func<Task> accion)
    {
        if (await IntentarAsync(accion)) await CargarAsync();
    }

    /// <summary>Todo lo que ha pasado con la factura, en orden.</summary>
    private List<Hito> Contar() => P.Bd.Leer(s =>
    {
        var f = s.Facturas.Obtener(id)!;
        var hitos = new List<Hito>();
        if (f.EmitidaEn is { } emitida) hitos.Add(new(emitida, f.Procedencia == Procedencia.Propia ? "Emitida" : f.Procedencia == Procedencia.Importada ? "Importada de tu programa anterior" : "Recuperada después de restaurar una copia", "Factura"));
        foreach (var r in s.Registros.DeFactura(id))
        {
            var que = r.Clase == ClaseRegistro.Anulacion ? "Anulación" : "Factura";
            hitos.Add(r.Resultado switch
            {
                ResultadoRegistro.Correcto => new(r.RespondidoEn!.Value, $"{que} comunicada a Hacienda", "Hecho", Tono.Bien),
                ResultadoRegistro.AceptadoConErrores => new(r.RespondidoEn!.Value, $"{que} comunicada a Hacienda, con algo que revisar", "Aviso", Tono.Ojo),
                ResultadoRegistro.Incorrecto => new(r.RespondidoEn!.Value, "Hacienda no la ha aceptado", "Error", Tono.Mal),
                _ => new(DateTimeOffset.Parse(r.FechaHoraHuso, null), "Esperando para comunicarla a Hacienda", "Reloj"),
            });
        }

        foreach (var c in s.Correos.DeFactura(id))
        {
            hitos.Add(new(c.EnviadoEn ?? c.CreadoEn, c.Estado switch
            {
                EstadoCorreo.Enviado => $"Enviada a {c.Destinatario}",
                EstadoCorreo.Abierto => "Preparada en tu programa de correo. No sabemos si se envió",
                EstadoCorreo.Dudoso => $"No sabemos si llegó a {c.Destinatario}. Mira en tus enviados",
                _ => $"No se pudo enviar: {c.Error}",
            }, "Correo", c.Estado == EstadoCorreo.Enviado ? Tono.Bien : c.Estado == EstadoCorreo.Abierto ? Tono.Neutro : Tono.Ojo));
        }

        foreach (var c in s.Cobros.DeFactura(id))
        {
            var momento = c.CreadoEn;
            var importe = Formato.Euros(Math.Abs(c.Importe));
            var dia = c.Fecha == DateOnly.FromDateTime(momento.DateTime) ? "" : $", el {Formato.Fecha(c.Fecha)}";
            if (c.Clase == ClaseCobro.Compensacion) hitos.Add(new(momento, $"Ajuste de {importe} con la {s.Facturas.Obtener(c.FacturaOrigenId!.Value)!.NumSerie}", "Deshacer", FacturaId: c.FacturaOrigenId));
            else hitos.Add(new(momento, $"{(c.Importe < 0 ? "Devueltos" : "Cobrados")} {importe}{dia}{(c.Anulado ? $". Anulado: {c.MotivoAnulacion}" : "")}", "Cobro", c.Anulado ? Tono.Neutro : Tono.Bien, c.Anulado || f.Estado == EstadoFactura.Anulada ? null : c.Id));
        }

        foreach (var r in f.Relaciones) hitos.Add(new(f.EmitidaEn ?? f.CreadaEn, $"Corrige a la {r.NumSerie}", "Editar", FacturaId: r.RelacionadaId));
        foreach (var r in s.Facturas.QueCorrigen(id)) hitos.Add(new(s.Facturas.Obtener(r.Id)!.EmitidaEn!.Value, $"Corregida por la {r.NumSerie}", "Editar", Tono.Ojo, FacturaId: r.Id));
        if (f.PresupuestoId is { } p && s.Presupuestos.Obtener(p) is { } presupuesto) hitos.Add(new(f.CreadaEn, $"Hecha a partir del presupuesto {presupuesto.NumSerie}", "Presupuesto"));
        if (f.AnuladaEn is { } anulada) hitos.Add(new(anulada, $"Anulada: {f.MotivoAnulacion}", "Anulada"));
        return hitos.OrderBy(h => h.Momento).ToList();
    });
}

using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio.Presupuestos;

namespace FactuDesk.Escritorio.Modelos;

public sealed record FilaPresupuesto(PresupuestoResumen R, DateOnly Hoy)
{
    public string Numero => R.NumSerie ?? "Sin número";
    public string Fecha => Formato.Fecha(R.Fecha);
    public string Cliente => R.ClienteNombre.Length == 0 ? "Sin cliente" : R.ClienteNombre;
    public string TituloCorto => R.Titulo ?? "";
    public string Total => Formato.Euros(R.TotalPagar);
    public Etiqueta Estado => Etiquetas.De(R, Hoy);
    public bool SePuedeFacturar => R.Estado == EstadoPresupuesto.Aceptado;
    public string Leida => $"{Numero}, {Cliente}, {Total}, {Estado.Texto}";
}

public sealed partial class ModeloPresupuestos(Programa programa, IAnfitrion ventana) : Pagina(programa, ventana)
{
    public override string Titulo => "Presupuestos";

    public override string Ayuda => "presupuestos";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EnTodos), nameof(EnEsperando), nameof(EnAceptados), nameof(EnFacturados), nameof(EnRechazados), nameof(EnBorradores), nameof(TextoVacia))]
    public partial VistaPresupuestos Vista { get; set; }

    [ObservableProperty]
    public partial string Texto { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Vacia), nameof(NoHayNinguno), nameof(TextoVacia))]
    public partial IReadOnlyList<FilaPresupuesto> Filas { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoEsperando), nameof(TextoAceptados), nameof(TextoBorradores), nameof(NoHayNinguno), nameof(TextoVacia))]
    public partial IReadOnlyDictionary<VistaPresupuestos, int> Recuento { get; set; } = new Dictionary<VistaPresupuestos, int>();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Vacia), nameof(NoHayNinguno), nameof(TextoVacia))]
    public partial bool Cargada { get; set; }

    public bool EnTodos { get => Vista == VistaPresupuestos.Todos; set => Cambiar(VistaPresupuestos.Todos, value); }
    public bool EnEsperando { get => Vista == VistaPresupuestos.Esperando; set => Cambiar(VistaPresupuestos.Esperando, value); }
    public bool EnAceptados { get => Vista == VistaPresupuestos.Aceptados; set => Cambiar(VistaPresupuestos.Aceptados, value); }
    public bool EnFacturados { get => Vista == VistaPresupuestos.Facturados; set => Cambiar(VistaPresupuestos.Facturados, value); }
    public bool EnRechazados { get => Vista == VistaPresupuestos.Rechazados; set => Cambiar(VistaPresupuestos.Rechazados, value); }
    public bool EnBorradores { get => Vista == VistaPresupuestos.Borradores; set => Cambiar(VistaPresupuestos.Borradores, value); }
    public string TextoEsperando => ConNumero("Esperando respuesta", VistaPresupuestos.Esperando);
    public string TextoAceptados => ConNumero("Aceptados", VistaPresupuestos.Aceptados);
    public string TextoBorradores => ConNumero("Borradores", VistaPresupuestos.Borradores);
    public bool Vacia => Cargada && Filas.Count == 0;
    public bool NoHayNinguno => Vacia && Texto.Length == 0 && Recuento.Values.Sum() == 0;
    public string TextoVacia => NoHayNinguno ? "Aún no tienes presupuestos. Cuando te acepten uno, la factura se hace sola con lo que ya has escrito." : Texto.Length > 0 ? $"No hay nada con «{Texto}»." : "No hay presupuestos en esta situación.";

    internal static Pagina PantallaDe(Programa p, IAnfitrion ventana, PresupuestoResumen r) =>
        r.Estado == EstadoPresupuesto.Borrador ? new ModeloEditor(p, ventana, p.Presupuestos.Obtener(r.Id)!) : new ModeloDetallePresupuesto(p, ventana, r.Id);

    public override Task CargarAsync() => IntentarAsync(LeerAsync);

    partial void OnTextoChanged(string value) => _ = LeerAsync();

    [RelayCommand]
    private Task Nuevo() => Ventana.IrAsync(new ModeloEditor(P, Ventana, new Presupuesto()));

    [RelayCommand]
    private Task Abrir(FilaPresupuesto? fila) => fila is null ? Task.CompletedTask : Ventana.IrAsync(PantallaDe(P, Ventana, fila.R));

    [RelayCommand]
    private Task HacerFactura(FilaPresupuesto fila) => IntentarAsync(() => FacturarAsync(P, Ventana, fila.R.Id));

    internal static async Task FacturarAsync(Programa p, IAnfitrion ventana, long id)
    {
        var r = await Task.Run(() => p.Presupuestos.HacerFactura(id));
        await ventana.IrASeccionAsync(Seccion.Facturas, new ModeloEditor(p, ventana, r.Factura.Id) { Avisos = r.Avisos });
    }

    private async Task LeerAsync()
    {
        var (vista, texto) = (Vista, Texto);
        var (filas, recuento) = await Hacer(() => (P.Presupuestos.Listar(vista, texto, limite: int.MaxValue), P.Presupuestos.Contar()));
        if (vista != Vista || texto != Texto) return;
        Cargada = true;
        Recuento = recuento;
        Filas = [.. filas.Select(f => new FilaPresupuesto(f, Hoy))];
    }

    private void Cambiar(VistaPresupuestos vista, bool elegida)
    {
        if (!elegida || Vista == vista) return;
        Vista = vista;
        _ = LeerAsync();
    }

    private string ConNumero(string texto, VistaPresupuestos vista) => Recuento.GetValueOrDefault(vista) is var n and > 0 ? $"{texto} {n}" : texto;
}

public sealed partial class ModeloDetallePresupuesto(Programa programa, IAnfitrion ventana, long id) : Pagina(programa, ventana)
{
    private DocumentoGuardado? _documento;

    public override string Titulo => Presupuesto?.NumSerie ?? "Presupuesto";

    public override string Ayuda => "presupuestos";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Titulo), nameof(EstaEsperando), nameof(EstaAceptado), nameof(EstaRechazado), nameof(EstaFacturado), nameof(SePuedeEditar), nameof(Entregado))]
    public partial Presupuesto? Presupuesto { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Estado), nameof(Cliente), nameof(Total))]
    public partial PresupuestoResumen? Resumen { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<Bitmap> Paginas { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<Hito> Historial { get; set; } = [];

    public Etiqueta? Estado => Resumen is { } r ? Etiquetas.De(r, Hoy) : null;
    public string Cliente => Resumen?.ClienteNombre ?? "";
    public string Total => Formato.Euros(Resumen?.TotalPagar ?? 0);
    public string Entregado => Presupuesto is { } p ? $"{Formato.Fecha(p.Fecha)}{(p.ValidoHasta is { } v ? $" · válido hasta el {Formato.Fecha(v)}" : "")}{(p.RevisionDocumento > 1 ? $" · revisión {p.RevisionDocumento}" : "")}" : "";
    public bool EstaEsperando => Presupuesto?.Estado == EstadoPresupuesto.Entregado;
    public bool EstaAceptado => Presupuesto?.Estado == EstadoPresupuesto.Aceptado;
    public bool EstaRechazado => Presupuesto?.Estado == EstadoPresupuesto.Rechazado;
    public bool EstaFacturado => Presupuesto?.Estado == EstadoPresupuesto.Facturado;
    public bool SePuedeEditar => Presupuesto?.Editable == true;

    public override Task CargarAsync() => IntentarAsync(async () =>
    {
        var anterior = _documento?.Id;
        var (p, r, d, historial) = await Hacer(() =>
        {
            var p = P.Presupuestos.Obtener(id) ?? throw new Dominio.ReglaNegocioException("Ese presupuesto ya no existe.");
            var todos = P.Presupuestos.Listar(VistaPresupuestos.Todos, "", p.ClienteId, int.MaxValue);
            return (p, todos.First(x => x.Id == id), P.Presupuestos.UltimoPdf(id), Contar(p));
        });
        Presupuesto = p;
        Resumen = r;
        Historial = historial;
        _documento = d;
        if (d is not null && d.Id != anterior) Paginas = await Hacer(() => VisorPdf.Paginas(d.Contenido));
    });

    public override Task ImprimirAsync() => IntentarAsync(async () =>
    {
        if (_documento is { } d) await Ventana.PreguntarAsync(new DialogoImprimir(P, Ventana, d.NombreArchivo, d.Contenido));
    });

    [RelayCommand]
    private Task Imprimir() => ImprimirAsync();

    [RelayCommand]
    private Task Enviar() => TrasAsync(async () => await Ventana.PreguntarAsync(new DialogoCorreo(P, Ventana, await Hacer(() => P.Correo.PrepararPresupuesto(id)), esFactura: false)));

    [RelayCommand]
    private Task GuardarPdf() => IntentarAsync(async () =>
    {
        if (_documento is not { } d || await Ventana.Archivos.GuardarComoAsync("Guardar el PDF", d.NombreArchivo, "PDF", "pdf") is not { } ruta) return;
        await File.WriteAllBytesAsync(ruta, d.Contenido);
        Ventana.Avisar("PDF guardado");
    });

    [RelayCommand]
    private Task Editar() => Ventana.IrAsync(new ModeloEditor(P, Ventana, Presupuesto!));

    [RelayCommand]
    private Task Aceptar() => TrasAsync(() => Hacer(() => P.Presupuestos.Aceptar(id)));

    [RelayCommand]
    private Task Rechazar() => TrasAsync(() => Hacer(() => P.Presupuestos.Rechazar(id)));

    [RelayCommand]
    private Task Reabrir() => TrasAsync(() => Hacer(() => P.Presupuestos.Reabrir(id)));

    [RelayCommand]
    private Task HacerFactura() => IntentarAsync(() => ModeloPresupuestos.FacturarAsync(P, Ventana, id));

    [RelayCommand]
    private Task VerFactura() => Resumen?.FacturaId is { } f ? Ventana.IrAsync(new ModeloDetalleFactura(P, Ventana, f)) : Task.CompletedTask;

    [RelayCommand]
    private Task VerCliente() => Presupuesto?.ClienteId is { } c ? Ventana.IrAsync(new ModeloFichaCliente(P, Ventana, c)) : Task.CompletedTask;

    private async Task TrasAsync(Func<Task> accion)
    {
        if (await IntentarAsync(accion)) await CargarAsync();
    }

    private List<Hito> Contar(Presupuesto p) => P.Bd.Leer(s =>
    {
        var hitos = new List<Hito>();
        foreach (var e in s.Auditoria.Listar("presupuesto", id, 100))
        {
            var texto = e.Tipo switch
            {
                "PRESUPUESTO_ENTREGADO" => "Preparado para entregar",
                "PRESUPUESTO_ACEPTADO" => "Aceptado",
                "PRESUPUESTO_RECHAZADO" => "Rechazado",
                "PRESUPUESTO_REABIERTO" => "Vuelve a esperar respuesta",
                "PRESUPUESTO_A_FACTURA" => "Factura preparada",
                _ => null,
            };
            if (texto is not null) hitos.Add(new(e.OcurridoEn, texto, e.Tipo == "PRESUPUESTO_ACEPTADO" ? "Hecho" : "Presupuesto", e.Tipo == "PRESUPUESTO_ACEPTADO" ? Tono.Bien : Tono.Neutro));
        }

        hitos.AddRange(s.Correos.DePresupuesto(id).Select(c => new Hito(c.EnviadoEn ?? c.CreadoEn, c.Estado == EstadoCorreo.Enviado ? $"Enviado a {c.Destinatario}" : c.Estado == EstadoCorreo.Abierto ? "Preparado en tu programa de correo. No sabemos si se envió" : $"No se pudo enviar: {c.Error}", "Correo", c.Estado == EstadoCorreo.Enviado ? Tono.Bien : Tono.Neutro)));
        if (p.Estado == EstadoPresupuesto.Facturado && s.Facturas.DePresupuesto(id) is { } f && s.Facturas.Obtener(f) is { EmitidaEn: { } t } factura) hitos.Add(new(t, $"Facturado en la {factura.NumSerie}", "Factura", Tono.Bien, FacturaId: f));
        return hitos.OrderBy(h => h.Momento).ToList();
    });
}

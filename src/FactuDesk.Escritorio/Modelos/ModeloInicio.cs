using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Aplicacion.Informes;
using FactuDesk.Aplicacion.Inicio;

namespace FactuDesk.Escritorio.Modelos;

/// <param name="Alto">De 0 a 1, respecto al mes con más facturación.</param>
public sealed record BarraMes(string Inicial, string Nombre, decimal Importe, double Alto, bool EsActual)
{
    public string Texto => $"{Nombre}: {Formato.Euros(Importe)}";

    public double AltoVisible => Importe > 0 ? Math.Max(3, Alto * ModeloInicio.AltoGrafico) : 0;
}

/// <summary>Una factura en una lista, con todo ya escrito.</summary>
public sealed record FilaFactura(FacturaResumen F, DateOnly Hoy)
{
    public string Numero => F.NumSerie ?? "Sin número";
    public string Fecha => F.Fecha is { } f ? Formato.Fecha(f) : "";
    public string Cliente => F.ClienteNombre.Length == 0 ? "Sin cliente" : F.ClienteNombre;
    public string Total => Formato.Euros(F.TotalPagar);
    public string Pendiente => Formato.Euros(F.Pendiente);
    public Etiqueta Estado => Etiquetas.De(F, Hoy);
    public Etiqueta? Hacienda => F.Procedencia == Dominio.Facturas.Procedencia.Propia ? Etiquetas.De(F.Hacienda) : new Etiqueta(F.Procedencia == Dominio.Facturas.Procedencia.Importada ? "Importada" : "Recuperada", "Restaurar", Tono.Neutro);
    public bool EsBorrador => F.Estado is Dominio.Facturas.EstadoFactura.Borrador;
    public bool EsEmitida => F.Estado == Dominio.Facturas.EstadoFactura.Emitida;
    public bool TienePdf => F.Estado is Dominio.Facturas.EstadoFactura.Emitida or Dominio.Facturas.EstadoFactura.Anulada;
    public bool EsPropia => TienePdf && F.Procedencia == Dominio.Facturas.Procedencia.Propia;
    public bool SePuedeCobrar => EsEmitida && F.Pendiente != 0;

    /// <summary>Lo que lee un lector de pantalla.</summary>
    public string Leida => $"{Numero}, {Cliente}, {Total}, {Estado.Texto}";
}

public sealed partial class ModeloInicio(Programa programa, IAnfitrion ventana) : Pagina(programa, ventana)
{
    public const double AltoGrafico = 214;
    private const int AvisosALaVista = 2;

    public override string Titulo => "Inicio";

    public override string Ayuda => "inicio";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FacturadoAnio), nameof(FacturasAnio), nameof(TituloAnio), nameof(TituloMes), nameof(FacturadoMes), nameof(FacturasMes), nameof(Pendiente), nameof(Pendientes), nameof(TituloCobrado), nameof(Cobrado), nameof(Cobros), nameof(SinFacturas), nameof(Leyenda))]
    public partial ResumenInicio Resumen { get; set; } = new();

    [ObservableProperty]
    public partial IReadOnlyList<BarraMes> Barras { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<FilaFactura> Ultimas { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayMasAvisos), nameof(TextoMasAvisos))]
    public partial IReadOnlyList<AvisoInicio> Avisos { get; set; } = [];

    [ObservableProperty]
    public partial bool Cargado { get; set; }

    [ObservableProperty]
    public partial string Texto { get; set; } = "";

    public string TituloAnio => $"Facturado en {Resumen.Anio}";
    public string FacturadoAnio => Formato.Euros(Resumen.FacturadoAnio);
    public string FacturasAnio => Formato.Plural(Resumen.FacturasAnio, "factura", "facturas");
    public string TituloMes => Resumen.Mes == 0 ? "" : Mayuscula(Formato.Mes(Resumen.Mes));
    public string FacturadoMes => Formato.Euros(Resumen.FacturadoMes);
    public string FacturasMes => Formato.Plural(Resumen.FacturasMes, "factura", "facturas");
    public string Pendiente => Formato.Euros(Resumen.Pendiente);
    public string Pendientes => Resumen.FacturasPendientes == 0 ? "Nadie te debe dinero" : Formato.Plural(Resumen.FacturasPendientes, "factura", "facturas") + (Resumen.FacturasVencidas > 0 ? $" · {Formato.Plural(Resumen.FacturasVencidas, "vencida", "vencidas")}" : "");
    public string TituloCobrado => $"Cobrado en {Resumen.Anio}";
    public string Cobrado => Formato.Euros(Resumen.CobradoAnio);
    public string Cobros => Formato.Plural(Resumen.CobrosAnio, "cobro", "cobros");
    public bool SinFacturas => Cargado && Resumen.Ultimas.Count == 0;
    public string Leyenda => $"Facturación por meses, {Resumen.Anio}";
    public bool HayMasAvisos => Resumen.Avisos.Count > Avisos.Count;
    public string TextoMasAvisos => $"Ver {Formato.Plural(Resumen.Avisos.Count - Avisos.Count, "aviso más", "avisos más")}";

    public override Task CargarAsync() => IntentarAsync(async () =>
    {
        var r = await Hacer(P.Inicio.Resumen);
        var maximo = Math.Max(r.PorMeses.Max(), 1);
        Cargado = true;
        Resumen = r;
        Barras = [.. r.PorMeses.Select((importe, i) => new BarraMes(Formato.Mes(i + 1)[..1].ToUpperInvariant(), Mayuscula(Formato.Mes(i + 1)), importe, (double)(Math.Max(importe, 0) / maximo), i + 1 == r.Mes))];
        FilaFactura[] ultimas = [.. r.Ultimas.Select(f => new FilaFactura(f, Hoy))];
        if (!ultimas.SequenceEqual(Ultimas)) Ultimas = ultimas;
        Avisos = [.. r.Avisos.Take(AvisosALaVista)];
    });

    /// <summary>Busca en las facturas de todos los años.</summary>
    [RelayCommand]
    private Task Buscar() => Texto.Trim().Length == 0 ? Task.CompletedTask : Ventana.IrASeccionAsync(Seccion.Facturas, new ModeloFacturas(P, Ventana) { Texto = Texto.Trim(), Anio = AnioFiltro.Todos });

    [RelayCommand]
    private void VerMasAvisos()
    {
        Avisos = Resumen.Avisos;
    }

    [RelayCommand]
    private Task NuevaFactura() => Ventana.IrASeccionAsync(Seccion.Facturas, new ModeloEditor(P, Ventana));

    [RelayCommand]
    private Task AbrirFactura(FilaFactura fila) => Ventana.IrAsync(AccionesFactura.PantallaDe(P, Ventana, fila.F));

    [RelayCommand]
    private Task VerTodas() => Ventana.IrASeccionAsync(Seccion.Facturas);

    [RelayCommand]
    private Task VerPendientes() => Ventana.IrASeccionAsync(Seccion.Facturas, new ModeloFacturas(P, Ventana) { Vista = VistaFacturas.Pendientes });

    /// <summary>Los cobros del año uno a uno: suman la cifra que se ha pulsado, aunque sean de facturas del año anterior.</summary>
    [RelayCommand]
    private Task VerCobros() => Ventana.IrASeccionAsync(Seccion.Informes, new ModeloInformes(P, Ventana) { Clase = ClaseInforme.Cobros, Periodo = Periodo.Anio(Hoy.Year) });

    [RelayCommand]
    private Task VerInformes() => Ventana.IrASeccionAsync(Seccion.Informes);

    [RelayCommand]
    private async Task Atender(AvisoInicio aviso)
    {
        switch (aviso.Accion)
        {
            case AccionAviso.ComprobarFacturasTrasRestaurar:
                await Ventana.IrAsync(new ModeloConciliacion(P, Ventana));
                break;
            case AccionAviso.VerHacienda or AccionAviso.ElegirCertificado:
                await Ventana.IrAsync(new ModeloHacienda(P, Ventana));
                break;
            case AccionAviso.HacerCopia or AccionAviso.ConfigurarCopias or AccionAviso.ImprimirHoja:
                await Ventana.IrAsync(new ModeloCopias(P, Ventana));
                break;
            case AccionAviso.ContinuarBorrador when aviso.Id is { } id:
                await Ventana.IrAsync(new ModeloEditor(P, Ventana, id));
                break;
            case AccionAviso.ContinuarBorrador:
                await Ventana.IrASeccionAsync(Seccion.Facturas, new ModeloFacturas(P, Ventana) { Vista = VistaFacturas.Borradores });
                break;
            case AccionAviso.Devolver when aviso.Id is { } id:
                await Ventana.IrAsync(new ModeloDetalleFactura(P, Ventana, id));
                break;
            case AccionAviso.Devolver:
                await Ventana.IrASeccionAsync(Seccion.Facturas, new ModeloFacturas(P, Ventana) { Vista = VistaFacturas.ADevolver });
                break;
            case AccionAviso.RevisarRetencion:
                await Hacer(() => P.Configuracion.Cambiar(p => p.AvisoRetencionVisto = Hoy.Year));
                await CargarAsync();
                break;
        }
    }

    internal static string Mayuscula(string texto) => texto.Length == 0 ? texto : char.ToUpperInvariant(texto[0]) + texto[1..];
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Fiscal.Verifactu;

namespace FactuDesk.Escritorio.Modelos;

public sealed record EntradaMenu(Seccion Seccion, string Texto, string Icono)
{
    public Avalonia.Media.Geometry? Dibujo => Etiqueta.Recurso<Avalonia.Media.Geometry>("Icono." + Icono);
}

/// <summary>Barra lateral, navegación y estado de Hacienda.</summary>
public sealed partial class ModeloPrincipal : ObservableObject
{
    private const int MaximoHistorial = 20;
    private readonly Programa _programa;
    private readonly IAnfitrion _ventana;
    private readonly List<Pagina> _historial = [];

    public ModeloPrincipal(Programa programa, IAnfitrion ventana)
    {
        _programa = programa;
        _ventana = ventana;
        Refrescar();
    }

    public IReadOnlyList<EntradaMenu> Menu { get; } =
    [
        new(Seccion.Inicio, "Inicio", "Casa"), new(Seccion.Facturas, "Facturas", "Factura"), new(Seccion.Clientes, "Clientes", "Clientes"), new(Seccion.Presupuestos, "Presupuestos", "Presupuesto"),
        new(Seccion.Articulos, "Productos y servicios", "Producto"), new(Seccion.Informes, "Informes", "Informes"), new(Seccion.Configuracion, "Configuración", "Ajustes"),
    ];

    [ObservableProperty]
    public partial EntradaMenu? Elegida { get; set; }

    [ObservableProperty]
    public partial Pagina? Pagina { get; set; }

    [ObservableProperty]
    public partial string Negocio { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HaciendaLeida))]
    public partial Etiqueta? Hacienda { get; set; }

    /// <summary>
    /// Cuántas quedan por comunicar, si la etiqueta dice otra cosa. Tiene que verse mientras quede alguna, haya o no otro aviso (Orden
    /// HAC/1177/2024, art. 16.4).
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HaciendaLeida))]
    public partial string PorComunicar { get; set; } = "";

    public string HaciendaLeida => $"Estado con Hacienda: {Hacienda?.Texto}{(PorComunicar.Length > 0 ? $" · {PorComunicar}" : "")}";

    public bool SePuedeBloquear => _programa.Bloqueo.TienePin;

    public void Refrescar()
    {
        Negocio = _programa.Configuracion.Emisor()?.NombreVisible ?? "";
        OnPropertyChanged(nameof(SePuedeBloquear));
        var s = _programa.Hacienda.Situacion();
        var pendientes = $"{s.Pendientes} por comunicar";
        Hacienda = s switch
        {
            { PorResolver.Count: > 0 } => new($"{s.PorResolver.Count} por revisar", "Aviso", s.PorResolver.Any(p => p.Rechazada) ? Tono.Mal : Tono.Ojo),
            { Pendientes: > 0, CertificadoElegido: false } => new(pendientes, "Reloj", Tono.Ojo),
            { UltimoProblema: { SeArreglaSolo: false } } => new("Hacienda no lo admite", "Aviso", Tono.Mal),
            { UltimoProblema: not null } => new("Sin conexión", "SinConexion", Tono.Neutro),
            { Pendientes: > 0 } => new(pendientes, "Reloj", Tono.Neutro),
            { CertificadoElegido: false } => new("Sin certificado", "Info", Tono.Neutro),
            _ => new("Hacienda al día", "Hecho", Tono.Bien),
        };
        PorComunicar = s.Pendientes > 0 && Hacienda.Texto != pendientes ? pendientes : "";
    }

    public async Task IrASeccionAsync(Seccion seccion, Pagina? pagina = null)
    {
        if (!await SalirAsync()) return;
        _historial.Clear();
        Elegida = Menu.First(m => m.Seccion == seccion);
        var primera = Portada(seccion);
        if (pagina is null)
        {
            await PonerAsync(primera);
            return;
        }

        _historial.Add(primera);
        await PonerAsync(pagina);
    }

    public async Task IrAsync(Pagina pagina)
    {
        if (!await SalirAsync()) return;
        if (Pagina is not null) _historial.Add(Pagina);
        if (_historial.Count > MaximoHistorial) _historial.RemoveAt(0);
        await PonerAsync(pagina);
    }

    public async Task VolverAsync()
    {
        if (_historial.Count == 0 || !await SalirAsync()) return;
        var anterior = _historial[^1];
        _historial.RemoveAt(_historial.Count - 1);
        await PonerAsync(anterior);
    }

    internal void AlComunicar(Comunicacion c)
    {
        Refrescar();
        if (c.ConProblemas.Count > 0) _ventana.Avisar(c.ConProblemas.Count == 1 ? "Hacienda pide revisar una factura." : $"Hacienda pide revisar {c.ConProblemas.Count} facturas.", problema: true);
        if (Pagina is ModeloInicio or ModeloFacturas or ModeloDetalleFactura or ModeloHacienda) _ = Pagina.PonerAlDiaAsync();
    }

    /// <summary>Pulsar una sección lleva siempre a su portada, también si ya se está dentro de ella.</summary>
    [RelayCommand]
    private async Task Ir(EntradaMenu entrada)
    {
        await IrASeccionAsync(entrada.Seccion);
        OnPropertyChanged(nameof(Elegida)); // Si no se ha podido salir de la pantalla, la marca vuelve a su sitio
    }

    [RelayCommand]
    private async Task NuevaFactura()
    {
        if (await SalirAsync()) await IrASeccionAsync(Seccion.Facturas, new ModeloEditor(_programa, _ventana));
    }

    [RelayCommand]
    private Task Buscar() => IrASeccionAsync(Seccion.Facturas);

    [RelayCommand]
    private Task VerHacienda() => IrASeccionAsync(Seccion.Configuracion, new ModeloHacienda(_programa, _ventana));

    [RelayCommand]
    private Task Volver() => VolverAsync();

    [RelayCommand]
    private Task Adelante() => Pagina?.AdelanteAsync() ?? Task.CompletedTask;

    [RelayCommand]
    private Task Imprimir() => Pagina?.ImprimirAsync() ?? Task.CompletedTask;

    [RelayCommand]
    private Task Ayuda() => _ventana.PreguntarAsync(new DialogoAyuda(_programa, _ventana, Pagina?.Ayuda ?? ""));

    private Task<bool> SalirAsync() => Pagina?.PuedeSalirAsync() ?? Task.FromResult(true);

    private async Task PonerAsync(Pagina pagina)
    {
        pagina.SePuedeVolver = _historial.Count > 0;
        Pagina = pagina;
        await pagina.CargarAsync();
    }

    private Pagina Portada(Seccion seccion) => seccion switch
    {
        Seccion.Facturas => new ModeloFacturas(_programa, _ventana),
        Seccion.Clientes => new ModeloClientes(_programa, _ventana),
        Seccion.Presupuestos => new ModeloPresupuestos(_programa, _ventana),
        Seccion.Articulos => new ModeloArticulos(_programa, _ventana),
        Seccion.Informes => new ModeloInformes(_programa, _ventana),
        Seccion.Configuracion => new ModeloConfiguracion(_programa, _ventana),
        _ => new ModeloInicio(_programa, _ventana),
    };
}

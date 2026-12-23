using System.Globalization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio.Facturas;

namespace FactuDesk.Escritorio.Modelos;

/// <param name="Anio">Nulo: todos los años.</param>
public sealed record AnioFiltro(int? Anio)
{
    public static readonly AnioFiltro Todos = new((int?)null);

    public override string ToString() => Anio?.ToString(CultureInfo.InvariantCulture) ?? "Todos";
}

public sealed partial class ModeloFacturas : Pagina
{
    private readonly DispatcherTimer _espera;
    private readonly AccionesFactura _acciones;

    public ModeloFacturas(Programa programa, IAnfitrion ventana) : base(programa, ventana)
    {
        _acciones = new AccionesFactura(programa, ventana);
        Anio = new AnioFiltro(Hoy.Year);
        Anios = [Anio, AnioFiltro.Todos];
        _espera = new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Background, (_, _) =>
        {
            _espera?.Stop();
            _ = CargarAsync();
        });
        _espera.Stop();
    }

    public override string Titulo => "Facturas";

    public override string Ayuda => "facturas";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EnTodas), nameof(EnPendientes), nameof(EnVencidas), nameof(EnADevolver), nameof(HayADevolver), nameof(EnCobradas), nameof(EnBorradores), nameof(EnDescartadas), nameof(EligeAnio))]
    public partial VistaFacturas Vista { get; set; }

    [ObservableProperty]
    public partial string Texto { get; set; } = "";

    [ObservableProperty]
    public partial AnioFiltro? Anio { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<AnioFiltro> Anios { get; set; }

    [ObservableProperty]
    public partial bool MasFiltros { get; set; }

    [ObservableProperty]
    public partial DateOnly? Desde { get; set; }

    [ObservableProperty]
    public partial DateOnly? Hasta { get; set; }

    [ObservableProperty]
    public partial decimal? Minimo { get; set; }

    [ObservableProperty]
    public partial decimal? Maximo { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FlechaFecha), nameof(FlechaNumero), nameof(FlechaCliente), nameof(FlechaTotal))]
    public partial OrdenFacturas Orden { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FlechaFecha), nameof(FlechaNumero), nameof(FlechaCliente), nameof(FlechaTotal))]
    public partial bool Ascendente { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Vacia), nameof(TextoVacia), nameof(Pie), nameof(Suma), nameof(NoHayNinguna), nameof(PuedeSerDeOtroPrograma), nameof(TextoOtrosAnios), nameof(HayDeOtrosAnios))]
    public partial IReadOnlyList<FilaFactura> Filas { get; set; } = [];

    [ObservableProperty]
    public partial FilaFactura? Seleccionada { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoPendientes), nameof(TextoVencidas), nameof(TextoADevolver), nameof(HayADevolver), nameof(TextoBorradores), nameof(NoHayNinguna), nameof(TextoVacia), nameof(PuedeSerDeOtroPrograma), nameof(TextoOtrosAnios), nameof(HayDeOtrosAnios))]
    public partial RecuentoFacturas Recuento { get; set; } = new(0, 0, 0, 0, 0, 0, 0);

    [ObservableProperty]
    public partial bool Cargada { get; set; }

    public bool EnTodas { get => Vista == VistaFacturas.Todas; set => Cambiar(VistaFacturas.Todas, value); }
    public bool EnPendientes { get => Vista == VistaFacturas.Pendientes; set => Cambiar(VistaFacturas.Pendientes, value); }
    public bool EnVencidas { get => Vista == VistaFacturas.Vencidas; set => Cambiar(VistaFacturas.Vencidas, value); }
    public bool EnADevolver { get => Vista == VistaFacturas.ADevolver; set => Cambiar(VistaFacturas.ADevolver, value); }
    public bool EnCobradas { get => Vista == VistaFacturas.Cobradas; set => Cambiar(VistaFacturas.Cobradas, value); }
    public bool EnBorradores { get => Vista == VistaFacturas.Borradores; set => Cambiar(VistaFacturas.Borradores, value); }
    public bool EnDescartadas { get => Vista == VistaFacturas.Descartadas; set => Cambiar(VistaFacturas.Descartadas, value); }

    public string TextoPendientes => ConNumero("Pendientes", Recuento.Pendientes);
    public string TextoVencidas => ConNumero("Vencidas", Recuento.Vencidas);
    public string TextoADevolver => ConNumero("A devolver", Recuento.ADevolver);

    /// <summary>Pasa pocas veces: solo ocupa sitio cuando hace falta.</summary>
    public bool HayADevolver => Recuento.ADevolver > 0 || Vista == VistaFacturas.ADevolver;
    public string TextoBorradores => ConNumero("Borradores", Recuento.Borradores);
    public string FlechaFecha => Flecha(OrdenFacturas.Fecha);
    public string FlechaNumero => Flecha(OrdenFacturas.Numero);
    public string FlechaCliente => Flecha(OrdenFacturas.Cliente);
    public string FlechaTotal => Flecha(OrdenFacturas.Total);
    public bool Vacia => Cargada && Filas.Count == 0;

    /// <summary>En las demás listas el año no cuenta: en enero hay que seguir viendo lo que se debe de diciembre.</summary>
    public bool EligeAnio => Vista is VistaFacturas.Todas or VistaFacturas.Cobradas;

    /// <summary>Primera vez: no es que el filtro no encuentre nada, es que aún no hay facturas.</summary>
    public bool NoHayNinguna => Vacia && Recuento is { Todas: 0, Borradores: 0, DeOtrosAnios: 0 } && Texto.Length == 0 && !HayMasFiltros && Anio?.Anio == Hoy.Year;

    /// <summary>Se ha buscado y no está en ningún año: quien viene a corregir una factura antigua llega justo aquí.</summary>
    public bool PuedeSerDeOtroPrograma => Vacia && Vista == VistaFacturas.Todas && Texto.Trim().Length > 0 && Recuento.DeOtrosAnios == 0;

    /// <summary>Al buscar, o si este año aún no hay nada, conviene saber que en otros sí.</summary>
    public bool HayDeOtrosAnios => Cargada && Recuento.DeOtrosAnios > 0 && (Vacia || Texto.Trim().Length > 0);

    public string TextoOtrosAnios => $"Ver {(Vacia ? "" : "también ")}{Formato.Plural(Recuento.DeOtrosAnios, "factura", "facturas")} de otros años";

    public string TextoVacia => NoHayNinguna ? "Aún no tienes facturas." : Texto.Length > 0 ? $"No hay nada con «{Texto}»{(EligeAnio && Anio?.Anio is { } a ? $" en {a}" : "")}." : HayMasFiltros ? "No hay facturas con estos filtros." : Vista switch
    {
        VistaFacturas.Todas when Recuento.DeOtrosAnios > 0 && Anio?.Anio == Hoy.Year => $"Aún no hay facturas de {Anio}.",
        VistaFacturas.Cobradas when Recuento.DeOtrosAnios > 0 => $"No hay facturas de {Anio} cobradas.",
        VistaFacturas.Pendientes => "Nadie te debe dinero ahora mismo.",
        VistaFacturas.Vencidas => "No hay ninguna factura vencida.",
        VistaFacturas.ADevolver => "No tienes que devolver nada.",
        VistaFacturas.Borradores => "No tienes facturas a medias.",
        VistaFacturas.Descartadas => "No has descartado ninguna.",
        _ => "No hay facturas.",
    };

    private bool HayMasFiltros => Desde is not null || Hasta is not null || Minimo is not null || Maximo is not null;

    public string Pie => Formato.Plural(Filas.Count, "factura", "facturas");

    /// <summary>Las anuladas aparecen en la lista, pero no suman.</summary>
    public string Suma => $"Total {Formato.Euros(Filas.Where(f => f.F.Estado is EstadoFactura.Emitida or EstadoFactura.Borrador).Sum(f => f.F.TotalPagar))}";

    public override Task CargarAsync() => IntentarAsync(async () =>
    {
        _espera.Stop();
        var filtro = Filtro();
        var (filas, recuento, anios) = await Hacer(() => (P.Facturas.Listar(filtro), P.Facturas.Contar(filtro), P.Facturas.Ejercicios()));
        Cargada = true;
        Recuento = recuento;
        // Si nada ha cambiado no se toca la lista: ni parpadea ni se pierde el sitio
        FilaFactura[] nuevas = [.. filas.Select(f => new FilaFactura(f, Hoy))];
        if (!nuevas.SequenceEqual(Filas)) Filas = nuevas;
        else foreach (var depende in (string[])[nameof(Vacia), nameof(TextoVacia), nameof(NoHayNinguna), nameof(PuedeSerDeOtroPrograma), nameof(TextoOtrosAnios), nameof(HayDeOtrosAnios)]) OnPropertyChanged(depende); // Lo que se dice con la lista vacía depende también de lo que se busca
        var elegido = Anio;
        IReadOnlyList<AnioFiltro> opciones = [.. anios.Append(Hoy.Year).Distinct().OrderDescending().Select(a => new AnioFiltro(a)), AnioFiltro.Todos];
        if (opciones.SequenceEqual(Anios)) return;
        Anios = opciones;
        Anio = elegido;
    });

    partial void OnTextoChanged(string value) => Esperar();

    partial void OnAnioChanged(AnioFiltro? value) => Esperar(value is not null);

    partial void OnDesdeChanged(DateOnly? value) => Esperar();

    partial void OnHastaChanged(DateOnly? value) => Esperar();

    partial void OnMinimoChanged(decimal? value) => Esperar();

    partial void OnMaximoChanged(decimal? value) => Esperar();

    [RelayCommand]
    private Task Ordenar(OrdenFacturas orden)
    {
        Ascendente = Orden == orden ? !Ascendente : orden == OrdenFacturas.Cliente;
        Orden = orden;
        return CargarAsync();
    }

    [RelayCommand]
    private void QuitarFiltros()
    {
        (Desde, Hasta, Minimo, Maximo, MasFiltros) = (null, null, null, null, false);
    }

    [RelayCommand]
    private void VerOtrosAnios() => Anio = AnioFiltro.Todos;

    [RelayCommand]
    private Task Nueva() => Ventana.IrAsync(new ModeloEditor(P, Ventana));

    [RelayCommand]
    private Task DeOtroPrograma() => Ventana.IrAsync(new ModeloEditor(P, Ventana) { DeOtroPrograma = true, NumeroAjeno = Texto.Any(char.IsDigit) ? Texto.Trim() : "" });

    [RelayCommand]
    private async Task Abrir(FilaFactura? fila)
    {
        if (fila is null) return;
        if (fila.F.Estado == EstadoFactura.Descartada)
        {
            await RecuperarAsync(fila);
            return;
        }

        await Ventana.IrAsync(AccionesFactura.PantallaDe(P, Ventana, fila.F));
    }

    [RelayCommand]
    private Task Cobrar(FilaFactura fila) => TrasAsync(async () => { if (await _acciones.CobrarAsync(fila.F.Id)) Ventana.Avisar("Cobro registrado"); });

    [RelayCommand]
    private Task Pdf(FilaFactura fila) => IntentarAsync(() => _acciones.AbrirPdfAsync(fila.F.Id));

    [RelayCommand]
    private Task GuardarPdf(FilaFactura fila) => IntentarAsync(() => _acciones.GuardarPdfAsync(fila.F.Id));

    [RelayCommand]
    private Task ImprimirFactura(FilaFactura fila) => IntentarAsync(() => _acciones.ImprimirAsync(fila.F.Id));

    [RelayCommand]
    private Task Enviar(FilaFactura fila) => IntentarAsync(() => _acciones.EnviarAsync(fila.F.Id));

    [RelayCommand]
    private Task OtraIgual(FilaFactura fila) => IntentarAsync(() => _acciones.OtraIgualAsync(fila.F.Id));

    [RelayCommand]
    private Task Corregir(FilaFactura fila) => TrasAsync(() => _acciones.CorregirAsync(fila.F.Id));

    [RelayCommand]
    private Task Duplicado(FilaFactura fila) => IntentarAsync(() => _acciones.DuplicadoAsync(fila.F.Id));

    [RelayCommand]
    private Task Descartar(FilaFactura fila) => TrasAsync(async () =>
    {
        await Hacer(() => P.Facturas.Descartar(fila.F.Id));
        Ventana.Avisar("Borrador descartado. Sigue en «Descartadas».");
    });

    [RelayCommand]
    private Task Exportar() => IntentarAsync(async () =>
    {
        var nombre = Vista switch { VistaFacturas.Pendientes => "Facturas pendientes", VistaFacturas.Vencidas => "Facturas vencidas", VistaFacturas.ADevolver => "Facturas a devolver", _ when EligeAnio && Anio?.Anio is { } a => $"Facturas {a}", _ => "Facturas" };
        if (await Ventana.Archivos.GuardarComoAsync("Exportar a Excel", nombre + ".xlsx", "Excel", "xlsx") is not { } ruta) return;
        var filtro = Filtro();
        await Hacer(() => File.WriteAllBytes(ruta, P.Exportador.Excel(P.Informes.Facturas(filtro))));
        Ventana.Avisar("Excel guardado");
    });

    private Task RecuperarAsync(FilaFactura fila) => TrasAsync(async () =>
    {
        await Hacer(() => P.Facturas.RecuperarDescartada(fila.F.Id));
        await Ventana.IrAsync(new ModeloEditor(P, Ventana, fila.F.Id));
    });

    private async Task TrasAsync(Func<Task> accion)
    {
        if (await IntentarAsync(accion) && Ventana is not null) await CargarAsync();
    }

    private FiltroFacturas Filtro() => new()
    {
        Vista = Vista, Texto = Texto, Anio = Anio?.Anio, Desde = Desde, Hasta = Hasta, ImporteMinimo = Minimo, ImporteMaximo = Maximo, Orden = Orden, Ascendente = Ascendente,
        Limite = int.MaxValue, // Cortarla en silencio daría un total equivocado. Con cinco mil facturas tarda menos de una décima
    };

    private void Cambiar(VistaFacturas vista, bool elegida)
    {
        if (!elegida || Vista == vista) return;
        Vista = vista;
        _ = CargarAsync();
    }

    private void Esperar(bool deVerdad = true)
    {
        if (!deVerdad || !Cargada) return;
        _espera.Stop();
        _espera.Start();
    }

    private string Flecha(OrdenFacturas orden) => Orden != orden ? "" : Ascendente ? " ↑" : " ↓";

    private static string ConNumero(string texto, int n) => n == 0 ? texto : $"{texto} {n}";
}

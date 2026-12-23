using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Aplicacion.Informes;

namespace FactuDesk.Escritorio.Modelos;

/// <summary>Una celda ya escrita. Los importes van a la derecha.</summary>
public sealed record Celda(string Texto, bool ALaDerecha, bool Fuerte);

public sealed record FilaInforme(IReadOnlyList<Celda> Celdas);

public enum ClaseInforme
{
    Ventas,
    PorCliente,
    Iva,
    Retenciones,
    Cobros,
    Pendiente,
}

public sealed partial class ModeloInformes : Pagina
{
    private Informe? _informe;

    public ModeloInformes(Programa programa, IAnfitrion ventana) : base(programa, ventana)
    {
        var anios = programa.Facturas.Ejercicios().Append(Hoy.Year).Distinct().OrderDescending().ToList();
        Periodos = [.. anios.SelectMany(a => PeriodosDe(a).Where(p => p.Desde <= Hoy))];
        // El trimestre que se está declarando: el anterior durante el primer mes del siguiente.
        var actual = Periodo.TrimestreDe(Hoy.Day <= 30 && Hoy.Month is 1 or 4 or 7 or 10 ? Hoy.AddMonths(-1) : Hoy);
        Periodo = Periodos.FirstOrDefault(p => p.Desde == actual.Desde && p.Hasta == actual.Hasta) ?? Periodos[0];
    }

    public override string Titulo => "Informes";

    public override string Ayuda => "informes";

    public IReadOnlyList<Periodo> Periodos { get; }

    [ObservableProperty]
    public partial Periodo Periodo { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EnVentas), nameof(EnPorCliente), nameof(EnIva), nameof(EnRetenciones), nameof(EnCobros), nameof(EnPendiente), nameof(TienePeriodo))]
    public partial ClaseInforme Clase { get; set; }

    [ObservableProperty]
    public partial string TituloInforme { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<Celda> Cabecera { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Vacio))]
    public partial IReadOnlyList<FilaInforme> Filas { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayTotales))]
    public partial IReadOnlyList<Celda> Totales { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<string> Notas { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Vacio))]
    public partial bool Cargado { get; set; }

    public bool Vacio => Cargado && Filas.Count == 0;
    public bool HayTotales => Totales.Count > 0;

    /// <summary>Lo que se debe hoy no depende de un periodo.</summary>
    public bool TienePeriodo => Clase != ClaseInforme.Pendiente;
    public bool EnVentas { get => Clase == ClaseInforme.Ventas; set => Cambiar(ClaseInforme.Ventas, value); }
    public bool EnPorCliente { get => Clase == ClaseInforme.PorCliente; set => Cambiar(ClaseInforme.PorCliente, value); }
    public bool EnIva { get => Clase == ClaseInforme.Iva; set => Cambiar(ClaseInforme.Iva, value); }
    public bool EnRetenciones { get => Clase == ClaseInforme.Retenciones; set => Cambiar(ClaseInforme.Retenciones, value); }
    public bool EnCobros { get => Clase == ClaseInforme.Cobros; set => Cambiar(ClaseInforme.Cobros, value); }
    public bool EnPendiente { get => Clase == ClaseInforme.Pendiente; set => Cambiar(ClaseInforme.Pendiente, value); }

    public override Task CargarAsync() => IntentarAsync(LeerAsync);

    partial void OnPeriodoChanged(Periodo value)
    {
        if (Cargado && value is not null) _ = LeerAsync();
    }

    [RelayCommand]
    private Task Excel() => GuardarAsync("Excel", "xlsx", () => P.Exportador.Excel(_informe!));

    [RelayCommand]
    private Task Csv() => GuardarAsync("CSV", "csv", () => P.Exportador.Csv(_informe!));

    /// <summary>El libro registro de facturas expedidas, en el formato que publica la AEAT. Siempre desde el 1 de enero.</summary>
    [RelayCommand]
    private Task Libro() => IntentarAsync(async () =>
    {
        var libro = await Hacer(() => P.Informes.Libro(Periodo));
        if (await Ventana.Archivos.GuardarComoAsync("Guardar el libro de facturas", libro.NombreArchivo, "Excel", "xlsx") is not { } ruta) return;
        await Hacer(() => File.WriteAllBytes(ruta, P.Exportador.LibroExpedidas(libro)));
        Ventana.Avisar("Libro guardado. Va desde el 1 de enero, como lo pide Hacienda.");
    });

    private static IEnumerable<Periodo> PeriodosDe(int anio) =>
        Enumerable.Range(1, 4).Reverse().Select(t => Periodo.Trimestre(anio, t)).Append(Periodo.Anio(anio)).Concat(Enumerable.Range(1, 12).Reverse().Select(m => Periodo.Mes(anio, m)));

    private Task GuardarAsync(string tipo, string extension, Func<byte[]> generar) => IntentarAsync(async () =>
    {
        if (_informe is null || await Ventana.Archivos.GuardarComoAsync("Guardar el informe", $"{_informe.Titulo} {(TienePeriodo ? Periodo.Nombre : Hoy.ToString("yyyy-MM-dd", null))}.{extension}", tipo, extension) is not { } ruta) return;
        await Hacer(() => File.WriteAllBytes(ruta, generar()));
        Ventana.Avisar($"{tipo} guardado");
    });

    private async Task LeerAsync()
    {
        var (clase, periodo) = (Clase, Periodo);
        var i = await Hacer(() => clase switch
        {
            ClaseInforme.Ventas => P.Informes.Ventas(periodo),
            ClaseInforme.PorCliente => P.Informes.PorCliente(periodo),
            ClaseInforme.Iva => P.Informes.Iva(periodo),
            ClaseInforme.Retenciones => P.Informes.Retenciones(periodo),
            ClaseInforme.Cobros => P.Informes.Cobros(periodo),
            _ => P.Informes.Pendiente(),
        });
        if (clase != Clase || periodo != Periodo) return;
        _informe = i;
        TituloInforme = string.IsNullOrEmpty(i.Periodo) ? i.Titulo : $"{i.Titulo}, {MinusculaInicial(i.Periodo)}";
        Cabecera = [.. i.Columnas.Select(c => new Celda(c.Titulo, c.Tipo is TipoColumna.Importe or TipoColumna.Entero, false))];
        Totales = i.Totales is null ? [] : Escribir(i.Totales, i.Columnas, fuerte: true);
        Notas = i.Notas;
        Cargado = true;
        Filas = [.. i.Filas.Select(f => new FilaInforme(Escribir(f, i.Columnas, fuerte: false)))];
    }

    private void Cambiar(ClaseInforme clase, bool elegida)
    {
        if (!elegida || Clase == clase) return;
        Clase = clase;
        _ = LeerAsync();
    }

    private static Celda[] Escribir(IReadOnlyList<object?> fila, IReadOnlyList<ColumnaInforme> columnas, bool fuerte) =>
        [.. fila.Zip(columnas).Select(x => new Celda(Texto(x.First, x.Second.Tipo), x.Second.Tipo is TipoColumna.Importe or TipoColumna.Entero, fuerte))];

    private static string Texto(object? valor, TipoColumna tipo) => valor switch
    {
        null => tipo is TipoColumna.Texto or TipoColumna.Fecha ? "" : "—",
        decimal d when tipo == TipoColumna.Importe => Formato.Euros(d),
        decimal d => Formato.Cantidad(d),
        DateOnly f => Formato.Fecha(f),
        int n => n.ToString("#,##0", new System.Globalization.CultureInfo("es-ES")),
        _ => valor.ToString() ?? "",
    };

    private static string MinusculaInicial(string texto) => texto.StartsWith("Año", StringComparison.Ordinal) ? "año" + texto[3..] : char.ToLowerInvariant(texto[0]) + texto[1..];
}

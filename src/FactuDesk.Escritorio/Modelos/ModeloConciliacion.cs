using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio.Series;
using FactuDesk.Fiscal.Verifactu;

namespace FactuDesk.Escritorio.Modelos;

public sealed partial class FilaHallada(FacturaHallada f) : ObservableObject
{
    public string Numero => f.Registro.NumSerie;
    public string Detalle => $"{Formato.Fecha(f.Registro.FechaExpedicion)} · {f.Registro.ClienteNombre ?? "sin cliente"}{(f.Registro.Anulado ? " · anulada" : "")}";
    public string TextoRetencion => $"Llevaba retención del {f.PorcentajeRetencion:0.##} %";
    public bool PreguntaRetencion => f.PorcentajeRetencion > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Total))]
    public partial bool LlevaRetencion { get; set; } = f.LlevaRetencion;

    public string Total => Formato.Euros(Leer().TotalPagar);

    public FacturaHallada Leer() => f with { LlevaRetencion = LlevaRetencion };
}

public sealed partial class FilaUltima(UltimaDeSerie u) : ObservableObject
{
    public UltimaDeSerie U => u;
    public string Pregunta => (u.Hueco is null ? "" : $"Falta la {Siguiente.NumSerie}: Hacienda no la tiene, seguramente porque la rechazó. ")
        + (u.NumSerie is null ? $"De la numeración {u.Codigo} no consta ninguna. ¿Cuál fue el último número que usaste?" : $"La última es la {u.NumSerie}{(u.Fecha is { } f ? $", del {Formato.Fecha(f)}" : "")}. ¿Cuál fue la última que hiciste?");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Falta), nameof(TextoFalta))]
    public partial decimal? Declarado { get; set; } = u.UltimoNumero;

    public bool Falta => u.Hueco is not null || Declarado > u.UltimoNumero;
    public string TextoFalta => $"Escribir la {Siguiente.NumSerie}";
    public FacturaEnPapel Siguiente => new(u.SerieId, Primera, new Serie { Codigo = u.Codigo }.Numerar(Primera));

    /// <summary>La primera que falta: una en medio o, si no hay ninguna, la que sigue a la última.</summary>
    private int Primera => u.Hueco ?? u.UltimoNumero + 1;
}

/// <summary>
/// Después de restaurar una copia: busca en Hacienda lo que se hizo después y pregunta por lo que no llegó a comunicarse. Hasta terminar no se
/// puede emitir: repetir un número sería el peor error posible.
/// </summary>
public sealed partial class ModeloConciliacion(Programa programa, IAnfitrion ventana) : Pagina(programa, ventana)
{
    public override string Titulo => "Comprobar qué facturas faltan";

    public override string Ayuda => "restaurar";

    [ObservableProperty]
    public partial string Fecha { get; set; } = "";

    /// <summary>1: buscar en Hacienda. 2: revisar lo hallado. 3: preguntar por las últimas.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EnBuscar), nameof(EnRevisar), nameof(EnUltimas))]
    public partial int Paso { get; set; } = 1;

    [ObservableProperty]
    public partial double Progreso { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoHalladas))]
    public partial IReadOnlyList<FilaHallada> Halladas { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<string> PorRevisar { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<FilaUltima> Ultimas { get; set; } = [];

    public bool EnBuscar => Paso == 1;
    public bool EnRevisar => Paso == 2;
    public bool EnUltimas => Paso == 3;
    public string TextoHalladas => Halladas.Count == 0 ? "Hacienda no tiene ninguna factura que no estuviera en la copia." : $"Hemos encontrado {Formato.Plural(Halladas.Count, "factura que no estaba", "facturas que no estaban")} en la copia.";
    public bool SinCertificado => !P.Hacienda.Situacion().CertificadoElegido || P.Hacienda.Situacion().Certificado is null;

    public override Task CargarAsync() => IntentarAsync(async () =>
    {
        if (await Hacer(() => P.Conciliacion.Pendiente) is not { } desde)
        {
            await Ventana.IrASeccionAsync(Seccion.Inicio);
            return;
        }

        Fecha = Formato.Fecha(desde);
        OnPropertyChanged(nameof(SinCertificado));
        if (Paso == 3) await LeerUltimasAsync();
    });

    [RelayCommand]
    private Task ElegirCertificado() => Ventana.IrAsync(new ModeloHacienda(P, Ventana));

    [RelayCommand]
    private Task Buscar() => IntentarAsync(async () =>
    {
        Progreso = 0;
        var h = await P.Conciliacion.BuscarAsync(new Progress<double>(p => Progreso = p * 100));
        Halladas = [.. h.Nuevas.Select(n => new FilaHallada(n))];
        PorRevisar = h.PorRevisar;
        Paso = 2;
    });

    [RelayCommand]
    private Task Incorporar() => IntentarAsync(async () =>
    {
        var lista = Halladas.Select(h => h.Leer()).ToList();
        await Hacer(() => P.Conciliacion.Incorporar(lista));
        await LeerUltimasAsync();
        Paso = 3;
    });

    /// <summary>Falta una que nunca llegó a Hacienda: se escribe mirando la que tiene el cliente.</summary>
    [RelayCommand]
    private Task EscribirFaltante(FilaUltima fila) => IntentarAsync(async () =>
    {
        if (fila.U.Uso != UsoSerie.Rectificativa)
        {
            await Ventana.IrAsync(new ModeloEditor(P, Ventana) { EnPapel = fila.Siguiente });
            return;
        }

        var pregunta = new DialogoConfirmar(P, Ventana, $"¿Qué factura corrige la {fila.Siguiente.NumSerie}?", "Lo pone en ella, donde dice «Rectifica la factura».", "Seguir", pide: "Número de la factura que corrige");
        if (await Ventana.PreguntarAsync(pregunta) is not { } corrige) return;
        await Ventana.IrAsync(new ModeloEditor(P, Ventana, await Hacer(() => P.Conciliacion.RectificativaEnPapel(corrige))) { EnPapel = fila.Siguiente });
    });

    [RelayCommand]
    private Task Terminar() => IntentarAsync(async () =>
    {
        var numeros = Ultimas.ToDictionary(u => u.U.SerieId, u => (int)(u.Declarado ?? u.U.UltimoNumero));
        var faltan = Ultimas.All(u => u.Declarado is null || u.Declarado <= u.U.UltimoNumero) ? await Hacer(P.Conciliacion.QueFaltan) : [];
        if (faltan.Count > 0 && await Ventana.PreguntarAsync(SeguirSin(faltan)) is null) return;
        await Hacer(() => P.Conciliacion.Terminar(numeros, sinLasQueFaltan: faltan.Count > 0));
        P.Fondo.Avisar();
        Ventana.Refrescar();
        Ventana.Avisar("Todo en orden. Ya puedes volver a facturar.");
        await Ventana.IrASeccionAsync(Seccion.Inicio);
    });

    private DialogoConfirmar SeguirSin(IReadOnlyList<string> faltan) => faltan.Count == 1
        ? new(P, Ventana, $"Falta la {faltan[0]}", "Si no la escribes, no estará en tus libros ni en Hacienda, aunque la tenga tu cliente. Búscala en tus correos enviados y en la carpeta Facturas, o pídesela. Si no aparece, habla con tu asesor.", "Seguir sin ella", peligro: true)
        : new(P, Ventana, $"Faltan {faltan.Count} facturas", $"Son la {string.Join(", la ", faltan)}. Si no las escribes, no estarán en tus libros ni en Hacienda, aunque las tengan tus clientes. Búscalas en tus correos enviados y en la carpeta Facturas, o pídeselas. Si no aparecen, habla con tu asesor.", "Seguir sin ellas", peligro: true);

    private async Task LeerUltimasAsync()
    {
        var declarados = Ultimas.ToDictionary(u => u.U.SerieId, u => u.Declarado);
        Ultimas = [.. (await Hacer(P.Conciliacion.Ultimas)).Select(u => new FilaUltima(u) { Declarado = declarados.GetValueOrDefault(u.SerieId) is { } d && d > u.UltimoNumero ? d : u.UltimoNumero })];
    }
}

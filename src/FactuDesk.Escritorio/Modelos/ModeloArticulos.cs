using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio.Articulos;

namespace FactuDesk.Escritorio.Modelos;

public sealed partial class ModeloArticulos(Programa programa, IAnfitrion ventana) : Pagina(programa, ventana)
{
    public override string Titulo => "Productos y servicios";

    public override string Ayuda => "articulos";

    [ObservableProperty]
    public partial string Texto { get; set; } = "";

    [ObservableProperty]
    public partial bool Archivados { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Vacia), nameof(NoHayNinguno), nameof(TextoVacia), nameof(Pie))]
    public partial IReadOnlyList<FilaArticulo> Filas { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Vacia), nameof(NoHayNinguno))]
    public partial bool Cargada { get; set; }

    public bool Vacia => Cargada && Filas.Count == 0;
    public bool NoHayNinguno => Vacia && Texto.Length == 0 && !Archivados;
    public string TextoVacia => NoHayNinguno ? "Guarda aquí lo que facturas a menudo y no tendrás que volver a escribirlo." : Texto.Length > 0 ? $"No hay nada con «{Texto}»." : "No hay ninguno archivado.";
    public string Pie => Formato.Plural(Filas.Count, "producto o servicio", "productos y servicios");

    public override Task CargarAsync() => IntentarAsync(LeerAsync);

    partial void OnTextoChanged(string value) => _ = LeerAsync();

    partial void OnArchivadosChanged(bool value) => _ = LeerAsync();

    [RelayCommand]
    private async Task Nuevo()
    {
        if (await Ventana.PreguntarAsync(new DialogoArticulo(P, Ventana, new Articulo { Nombre = ModeloInicio.Mayuscula(Texto) })) is null) return;
        Texto = "";
        await LeerAsync();
    }

    [RelayCommand]
    private async Task Abrir(FilaArticulo? fila)
    {
        if (fila is not null && await Ventana.PreguntarAsync(new DialogoArticulo(P, Ventana, fila.A)) is not null) await LeerAsync();
    }

    [RelayCommand]
    private Task Quitar(FilaArticulo fila) => IntentarAsync(async () =>
    {
        var borrado = await Hacer(() => P.Articulos.QuitarOArchivar(fila.A.Id));
        Ventana.Avisar(borrado ? "Borrado" : "Archivado. Las facturas que lo usan no cambian.");
        await LeerAsync();
    });

    [RelayCommand]
    private Task Recuperar(FilaArticulo fila) => IntentarAsync(async () =>
    {
        await Hacer(() => P.Articulos.Recuperar(fila.A.Id));
        await LeerAsync();
    });

    private async Task LeerAsync()
    {
        var (texto, archivados) = (Texto, Archivados);
        var (lista, unidades, tratamientos) = await Hacer(() => (P.Articulos.Buscar(texto, archivados, int.MaxValue), P.Configuracion.Unidades(), P.Configuracion.Tratamientos()));
        if (texto != Texto || archivados != Archivados) return;
        Cargada = true;
        Filas = [.. lista.Select(a => DialogoElegirArticulo.Fila(a, unidades, tratamientos))];
    }
}

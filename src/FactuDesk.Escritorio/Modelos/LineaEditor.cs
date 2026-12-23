using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio.Articulos;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Impuestos;

namespace FactuDesk.Escritorio.Modelos;

/// <summary>Una línea mientras se escribe.</summary>
public sealed partial class LineaEditor : ObservableObject
{
    private readonly ModeloEditor _editor;
    private readonly bool _cargando;

    public LineaEditor(ModeloEditor editor, LineaDocumento linea)
    {
        _editor = editor;
        _cargando = true;
        Clase = linea.Clase;
        ArticuloId = linea.ArticuloId;
        Descripcion = linea.Descripcion;
        Cantidad = linea.Cantidad;
        Precio = linea.Precio;
        Descuento = linea.Descuento == 0 ? null : linea.Descuento;
        LlevaRetencion = linea.LlevaRetencion;
        Suplido = linea.Clase == ClaseLinea.Suplido ? linea.Importe : null;
        PonerIva(editor.TodosLosTratamientos.FirstOrDefault(t => t.Id == linea.TratamientoId));
        Unidad = editor.Unidades.FirstOrDefault(u => u.Codigo == (linea.UnidadCodigo ?? Dominio.Articulos.Unidad.PorDefecto));
        Larga = linea.Descripcion.Contains('\n', StringComparison.Ordinal) || linea.Clase == ClaseLinea.Texto;
        _cargando = false;
    }

    public ClaseLinea Clase { get; }

    public long? ArticuloId { get; private set; }

    public bool EsConcepto => Clase == ClaseLinea.Concepto;

    public bool EsSuplido => Clase == ClaseLinea.Suplido;

    public bool EsTexto => Clase == ClaseLinea.Texto;

    [ObservableProperty]
    public partial string Descripcion { get; set; } = "";

    /// <summary>La descripción ocupa varias líneas.</summary>
    [ObservableProperty]
    public partial bool Larga { get; set; }

    [ObservableProperty]
    public partial decimal? Cantidad { get; set; }

    [ObservableProperty]
    public partial Unidad? Unidad { get; set; }

    [ObservableProperty]
    public partial decimal? Precio { get; set; }

    [ObservableProperty]
    public partial decimal? Descuento { get; set; }

    [ObservableProperty]
    public partial TratamientoFiscal? Tratamiento { get; set; }

    [ObservableProperty]
    public partial bool LlevaRetencion { get; set; }

    /// <summary>Importe de un suplido: lo escribe el usuario.</summary>
    [ObservableProperty]
    public partial decimal? Suplido { get; set; }

    [ObservableProperty]
    public partial string Importe { get; set; } = "";

    /// <summary>
    /// Lo que se puede elegir. Solo cambia si de verdad es otra: al recibir una lista nueva, el desplegable olvida lo que tenía elegido.
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<TratamientoFiscal> Tratamientos { get; set; } = [];

    public IReadOnlyList<Unidad> Unidades => _editor.Unidades;

    public bool HayRetencion => _editor.Retencion?.Porcentaje > 0;

    /// <summary>Productos y servicios guardados que coinciden con lo que se escribe.</summary>
    public Func<string?, CancellationToken, Task<IEnumerable<object>>> Sugerencias => _editor.SugerirAsync;

    /// <summary>¿Está sin tocar? Una línea vacía al final no se guarda ni molesta.</summary>
    public bool EstaVacia => string.IsNullOrWhiteSpace(Descripcion) && Precio is null && Suplido is null;

    public LineaDocumento ALinea() => new()
    {
        Clase = Clase, ArticuloId = ArticuloId, Descripcion = Descripcion.Trim(), Cantidad = EsConcepto ? Cantidad : null, UnidadCodigo = EsConcepto ? Unidad?.Codigo : null, Precio = EsConcepto ? Precio : null,
        Descuento = EsConcepto ? Math.Clamp(Descuento ?? 0, 0, 100) : 0, TratamientoId = EsConcepto ? Tratamiento?.Id : null, LlevaRetencion = EsConcepto && LlevaRetencion, Importe = EsSuplido ? Suplido ?? 0 : 0,
    };

    /// <summary>Rellena la línea con un producto o servicio guardado. Todo se puede cambiar después.</summary>
    public void Poner(Articulo a)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArticuloId = a.Id;
        Descripcion = a.Descripcion.Length > 0 ? a.Descripcion : a.Nombre;
        Larga = Descripcion.Contains('\n', StringComparison.Ordinal);
        Precio = a.Precio;
        Cantidad ??= 1;
        Unidad = _editor.Unidades.FirstOrDefault(u => u.Codigo == a.UnidadCodigo) ?? Unidad;
        if (_editor.TodosLosTratamientos.FirstOrDefault(t => t.Id == a.TratamientoId) is { } suyo) PonerIva(CasosIva.ParaElCliente(suyo, _editor.IvaDelCliente, _editor.TratamientosEnVigor));
        LlevaRetencion = a.LlevaRetencion;
    }

    internal void RetencionCambiada() => OnPropertyChanged(nameof(HayRetencion));

    /// <summary>Primero la lista y después lo elegido, que tiene que estar en ella.</summary>
    internal void PonerIva(TratamientoFiscal? tratamiento)
    {
        var lista = _editor.TratamientosPara(tratamiento);
        if (!lista.SequenceEqual(Tratamientos)) Tratamientos = lista;
        Tratamiento = tratamiento;
    }

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (!_cargando && e?.PropertyName is nameof(Descripcion) or nameof(Cantidad) or nameof(Unidad) or nameof(Precio) or nameof(Descuento) or nameof(Tratamiento) or nameof(LlevaRetencion) or nameof(Suplido)) _editor.Cambiado();
    }

    [RelayCommand]
    private void Repetir() => _editor.Insertar(new LineaEditor(_editor, ALinea()), this);

    [RelayCommand]
    private void Subir() => _editor.Mover(this, -1);

    [RelayCommand]
    private void Bajar() => _editor.Mover(this, 1);

    [RelayCommand]
    private void Borrar() => _editor.Quitar(this);

    [RelayCommand]
    private void Alargar() => Larga = true;

    [RelayCommand]
    private void CambiarRetencion() => LlevaRetencion = !LlevaRetencion;

    [RelayCommand]
    private Task PrecioConIva() => _editor.PedirPrecioConIvaAsync(this);

    [RelayCommand]
    private Task GuardarComoArticulo() => _editor.GuardarComoArticuloAsync(this);

    [RelayCommand]
    private Task ElegirArticulo() => _editor.ElegirArticuloAsync(this);

    internal void PonerImporte(decimal importe) => Importe = EsTexto ? "" : Formato.Euros(importe);
}

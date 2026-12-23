using FactuDesk.Dominio.Articulos;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Impuestos;
using FactuDesk.Dominio.Series;

namespace FactuDesk.Aplicacion.Contratos;

/// <summary>Fila de la lista de clientes. Lo facturado va sin IVA; lo pendiente, como lo paga el cliente.</summary>
public sealed record ClienteResumen
{
    public long Id { get; init; }
    public string Nombre { get; init; } = "";
    public string? IdNumero { get; init; }
    public TipoCliente Tipo { get; init; }
    public EstadoCliente Estado { get; init; }
    public decimal FacturadoAnio { get; init; }
    public decimal FacturadoTotal { get; init; }
    public decimal Pendiente { get; init; }
    public int FacturasPendientes { get; init; }
    public int FacturasVencidas { get; init; }
    public DateOnly? DebeDesde { get; init; }
}

public sealed record ClienteReciente(long Id, string Nombre, string? IdNumero, DateOnly? UltimaFecha, decimal? UltimoTotal);

/// <param name="SoloDeudores">Todos los que deben algo, también los archivados: una deuda no se puede perder de vista.</param>
/// <param name="Archivados">Solo los archivados y los bloqueados, en lugar de los de siempre.</param>
public sealed record FiltroClientes(string Texto = "", bool SoloDeudores = false, bool Archivados = false, int Limite = 200);

public interface IClientes
{
    Cliente? Obtener(long id);
    long Insertar(Cliente cliente);
    void Actualizar(Cliente cliente);
    void Eliminar(long id);
    bool TieneDocumentos(long id);
    Cliente? OtroConNumero(string idNumero, long exceptoId);
    IReadOnlyList<ClienteResumen> Listar(FiltroClientes filtro, DateOnly hoy);
    ClienteResumen? Resumen(long id, DateOnly hoy);

    /// <summary>Los últimos a los que se facturó. Si se da un texto, los que coinciden, con los más recientes primero.</summary>
    IReadOnlyList<ClienteReciente> Recientes(string texto, int limite);
}

public interface IArticulos
{
    Articulo? Obtener(long id);
    long Insertar(Articulo articulo);
    void Actualizar(Articulo articulo);
    void Eliminar(long id);
    bool TieneUsos(long id);
    void SumarUso(long id);
    IReadOnlyList<Articulo> Buscar(string texto, bool archivados, int limite);
}

public interface ICatalogos
{
    IReadOnlyList<TratamientoFiscal> Tratamientos();
    void CambiarVisibilidad(long tratamientoId, bool visible);
    IReadOnlyList<Unidad> Unidades();
    IReadOnlyList<FormaPago> FormasPago();
    void GuardarFormaPago(FormaPago forma);
}

public interface IEmisores
{
    DatosEmisor? Vigente();
    DatosEmisor? Version(long id);
    long Insertar(DatosEmisor datos);
}

public interface ISeries
{
    Serie? Obtener(long id);
    IReadOnlyList<Serie> Listar();
    Serie? Predeterminada(UsoSerie uso, int ejercicio);
    long Insertar(Serie serie);
    void Actualizar(Serie serie);
    void CambiarSiguiente(long id, int siguiente);
    bool Usada(long id);
}

/// <summary>Preferencias sueltas, por clave. Los valores compuestos se guardan en JSON.</summary>
public interface IAjustes
{
    string? Leer(string clave);
    void Guardar(string clave, string valor);
    void Quitar(string clave);
}

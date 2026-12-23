namespace FactuDesk.Aplicacion.Contratos;

public sealed record VentasMes(int Anio, int Mes, decimal Base, int Facturas);

public sealed record VentaCliente(long? ClienteId, string Nombre, string? IdNumero, decimal Base, decimal Cuota, int Facturas);

/// <summary>IVA de un periodo, por tipo. <c>Tipo</c> es nulo en lo exento y lo no sujeto.</summary>
public sealed record IvaTipo(string? Calificacion, string? Exencion, decimal? Tipo, decimal? PorcentajeRecargo, decimal Base, decimal Cuota, decimal Recargo);

public sealed record RetencionCliente(long? ClienteId, string Nombre, string? IdNumero, decimal BaseRetencion, decimal Retencion);

public sealed record CobroInforme(DateOnly Fecha, string NumSerie, string ClienteNombre, string? FormaPago, decimal Importe);

/// <summary>Fila del libro de facturas expedidas: una por factura y tipo de IVA.</summary>
public sealed record FilaLibro
{
    public DateOnly FechaExpedicion { get; init; }
    public DateOnly? FechaOperacion { get; init; }
    public string NumSerie { get; init; } = "";
    public string TipoFactura { get; init; } = "";
    public string ClienteNombre { get; init; } = "";
    public string? ClienteIdTipo { get; init; }
    public string? ClienteIdNumero { get; init; }
    public string? ClienteIdPais { get; init; }
    public string ClaveRegimen { get; init; } = "";
    public string? Calificacion { get; init; }
    public string? Exencion { get; init; }
    public decimal? Tipo { get; init; }
    public decimal? PorcentajeRecargo { get; init; }
    public decimal Base { get; init; }
    public decimal Cuota { get; init; }
    public decimal Recargo { get; init; }
    public decimal TotalFactura { get; init; }
    public decimal Retencion { get; init; }
    public decimal PorcentajeRetencion { get; init; }
    public bool PrimeraFila { get; init; }

    /// <summary>
    /// Fila de la factura sustituida, en negativo: la AEAT pide anotar las dos, la errónea con el signo cambiado y la que la corrige.
    /// </summary>
    public bool EsContrapartida { get; init; }

    /// <summary>Periodo en que se declara. En las rectificativas, el de la expedición.</summary>
    public DateOnly FechaDeclaracion { get; init; }
}

/// <summary>
/// Cifras de los informes. Qué fecha cuenta en cada uno está en docs/ARCHITECTURE.md §8: ventas y retenciones, la de expedición;
/// IVA, la del trabajo; cobros, la del cobro.
/// </summary>
public interface IInformes
{
    IReadOnlyList<VentasMes> VentasPorMes(DateOnly desde, DateOnly hasta);
    IReadOnlyList<VentaCliente> VentasPorCliente(DateOnly desde, DateOnly hasta);
    IReadOnlyList<IvaTipo> Iva(DateOnly desde, DateOnly hasta);
    IReadOnlyList<RetencionCliente> Retenciones(DateOnly desde, DateOnly hasta);
    IReadOnlyList<CobroInforme> Cobros(DateOnly desde, DateOnly hasta);
    decimal Cobrado(DateOnly desde, DateOnly hasta);
    IReadOnlyList<FilaLibro> Libro(DateOnly desde, DateOnly hasta);
}

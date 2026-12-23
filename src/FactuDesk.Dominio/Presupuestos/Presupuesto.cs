using FactuDesk.Dominio.Documentos;

namespace FactuDesk.Dominio.Presupuestos;

public enum EstadoPresupuesto
{
    Borrador,

    /// <summary>Ya lo tiene el cliente. Cambiarlo crea una revisión.</summary>
    Entregado,
    Aceptado,
    Rechazado,
    Facturado,
    Descartado,
}

public sealed record Presupuesto
{
    public long Id { get; init; }
    public Guid Uid { get; init; }
    public EstadoPresupuesto Estado { get; init; }
    public long? SerieId { get; init; }
    public int? Numero { get; init; }
    public string? NumSerie { get; init; }

    /// <summary>Sube con cada PDF entregado. Los anteriores se conservan.</summary>
    public int RevisionDocumento { get; init; }
    public DateOnly Fecha { get; init; }
    public DateOnly? ValidoHasta { get; init; }
    public long? EmisorVersionId { get; init; }
    public long? ClienteId { get; init; }
    public string? Titulo { get; init; }
    public string? Observaciones { get; init; }
    public string? NotaInterna { get; init; }
    public decimal PorcentajeRetencion { get; init; }
    public decimal Base { get; init; }
    public decimal Cuota { get; init; }
    public decimal Recargo { get; init; }
    public decimal Total { get; init; }
    public decimal Retencion { get; init; }
    public decimal Suplidos { get; init; }
    public decimal TotalPagar { get; init; }
    public DateTimeOffset? DecididoEn { get; init; }
    public DateTimeOffset CreadoEn { get; init; }
    public DateTimeOffset ActualizadoEn { get; init; }
    public int Revision { get; init; } = 1;
    public IReadOnlyList<LineaDocumento> Lineas { get; init; } = [];

    public bool Editable => Estado is EstadoPresupuesto.Borrador or EstadoPresupuesto.Entregado;

    /// <summary>Entregado y con la validez pasada. Se calcula; no se guarda.</summary>
    public bool Caducado(DateOnly hoy) => Estado == EstadoPresupuesto.Entregado && ValidoHasta is { } v && v < hoy;

    public bool PuedePasarA(EstadoPresupuesto nuevo) => (Estado, nuevo) switch
    {
        (EstadoPresupuesto.Borrador, EstadoPresupuesto.Entregado or EstadoPresupuesto.Descartado) => true,
        (EstadoPresupuesto.Entregado, EstadoPresupuesto.Entregado or EstadoPresupuesto.Aceptado or EstadoPresupuesto.Rechazado) => true,
        (EstadoPresupuesto.Aceptado, EstadoPresupuesto.Rechazado or EstadoPresupuesto.Facturado or EstadoPresupuesto.Entregado) => true,
        (EstadoPresupuesto.Rechazado, EstadoPresupuesto.Aceptado or EstadoPresupuesto.Entregado) => true,
        (EstadoPresupuesto.Descartado, EstadoPresupuesto.Borrador) => true,
        _ => false,
    };
}

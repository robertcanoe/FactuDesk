using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Documentos;

namespace FactuDesk.Dominio.Facturas;

public enum EstadoFactura
{
    Borrador,

    /// <summary>Borrador que el usuario descartó. Se conserva y se puede recuperar.</summary>
    Descartada,
    Emitida,
    Anulada,
}

public enum Procedencia
{
    Propia,

    /// <summary>Reconstruida con los datos de la AEAT después de restaurar una copia.</summary>
    Recuperada,

    /// <summary>De un programa anterior.</summary>
    Importada,
}

/// <summary>Claves de la AEAT. No se enseñan nunca en pantalla.</summary>
public enum TipoFactura
{
    F1,
    F2,
    F3,
    R1,
    R2,
    R3,
    R4,
    R5,
}

public enum ModoRectificacion
{
    /// <summary>La nueva ocupa el lugar de la original, con los importes correctos.</summary>
    Sustitucion,

    /// <summary>Solo lleva la diferencia, normalmente en negativo.</summary>
    Diferencias,
}

/// <summary>Copia de los datos del cliente que queda dentro de la factura: cambiar su ficha no altera lo emitido.</summary>
public sealed record DatosCliente
{
    public TipoCliente Tipo { get; init; }
    public string Nombre { get; init; } = "";
    public string IdTipo { get; init; } = Cliente.TipoIdNif;
    public string? IdNumero { get; init; }
    public string IdPais { get; init; } = "ES";
    public string? Direccion { get; init; }
    public string? CodigoPostal { get; init; }
    public string? Localidad { get; init; }
    public string? Provincia { get; init; }
    public string Pais { get; init; } = "ES";

    public static DatosCliente De(Cliente c) => new()
    {
        Tipo = c.Tipo, Nombre = c.Nombre, IdTipo = c.IdTipo, IdNumero = c.IdNumero, IdPais = c.IdPais, Direccion = c.Direccion,
        CodigoPostal = c.CodigoPostal, Localidad = c.Localidad, Provincia = c.Provincia, Pais = c.Pais,
    };
}

/// <summary>Una factura corrige o sustituye a otra.</summary>
public sealed record RelacionFactura(ClaseRelacion Clase, long RelacionadaId, string NumSerie, DateOnly FechaExpedicion);

public enum ClaseRelacion
{
    Rectifica,
    Sustituye,
}

/// <summary>Fila del desglose de IVA, con las claves ya fijadas.</summary>
public sealed record DesgloseImpuesto
{
    public string Impuesto { get; init; } = "01";
    public string ClaveRegimen { get; init; } = "01";
    public string? Calificacion { get; init; }
    public string? Exencion { get; init; }
    public decimal? Tipo { get; init; }
    public decimal? PorcentajeRecargo { get; init; }
    public decimal Base { get; init; }
    public decimal Cuota { get; init; }
    public decimal Recargo { get; init; }
    public string? Mencion { get; init; }
    public string? CategoriaEn16931 { get; init; }
    public string? MotivoVatex { get; init; }
}

public sealed record Factura
{
    public long Id { get; init; }
    public Guid Uid { get; init; }
    public EstadoFactura Estado { get; init; }
    public Procedencia Procedencia { get; init; }
    public TipoFactura Tipo { get; init; }
    public long? SerieId { get; init; }
    public int? Numero { get; init; }
    public string? NumSerie { get; init; }
    public DateOnly? FechaExpedicion { get; init; }

    /// <summary>Cuándo se hizo el trabajo, si no fue el día en que se emite.</summary>
    public DateOnly? FechaOperacion { get; init; }
    public DateOnly? FechaVencimiento { get; init; }
    public long? EmisorVersionId { get; init; }
    public long? ClienteId { get; init; }
    public DatosCliente? Cliente { get; init; }
    public string? DescripcionOperacion { get; init; }
    public string? Observaciones { get; init; }
    public long? FormaPagoId { get; init; }
    public string? FormaPagoTexto { get; init; }
    public string? IbanTexto { get; init; }
    public ModoRectificacion? Rectificacion { get; init; }
    public string? MotivoRectificacion { get; init; }
    public decimal? BaseRectificada { get; init; }
    public decimal? CuotaRectificada { get; init; }
    public decimal? RecargoRectificado { get; init; }
    public decimal PorcentajeRetencion { get; init; }
    public decimal Base { get; init; }
    public decimal Cuota { get; init; }
    public decimal Recargo { get; init; }
    public decimal TotalFactura { get; init; }
    public decimal BaseRetencion { get; init; }
    public decimal Retencion { get; init; }
    public decimal Suplidos { get; init; }
    public decimal TotalPagar { get; init; }
    public long? PresupuestoId { get; init; }
    public long? CopiadaDeId { get; init; }
    public string? Plantilla { get; init; }
    public string? HuellaContenido { get; init; }
    public DateTimeOffset? EmitidaEn { get; init; }
    public string? NotaInterna { get; init; }
    public DateTimeOffset? AnuladaEn { get; init; }
    public string? MotivoAnulacion { get; init; }
    public DateTimeOffset CreadaEn { get; init; }
    public DateTimeOffset ActualizadaEn { get; init; }
    public int Revision { get; init; } = 1;

    /// <summary>Días hasta el vencimiento elegidos en el borrador. La fecha se fija al emitir.</summary>
    public int? DiasVencimiento { get; init; }

    public IReadOnlyList<LineaDocumento> Lineas { get; init; } = [];
    public IReadOnlyList<DesgloseImpuesto> Impuestos { get; init; } = [];
    public IReadOnlyList<RelacionFactura> Relaciones { get; init; } = [];

    public bool EsBorrador => Estado == EstadoFactura.Borrador;

    public bool EsRectificativa => Rectificacion is not null;

    public bool EsSimplificada => Tipo is TipoFactura.F2 or TipoFactura.R5;

    /// <summary>La fecha que manda para el IVA: cuándo se hizo el trabajo.</summary>
    public DateOnly? FechaDevengo => FechaOperacion ?? FechaExpedicion;
}

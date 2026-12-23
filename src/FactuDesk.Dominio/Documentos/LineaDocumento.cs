namespace FactuDesk.Dominio.Documentos;

public enum ClaseLinea
{
    Concepto,
    Texto,

    /// <summary>Gasto pagado en nombre del cliente. No lleva IVA ni entra en el total de la factura.</summary>
    Suplido,
}

/// <summary>Línea de una factura o de un presupuesto.</summary>
public sealed record LineaDocumento
{
    public ClaseLinea Clase { get; init; } = ClaseLinea.Concepto;
    public long? ArticuloId { get; init; }
    public string Descripcion { get; init; } = "";
    public decimal? Cantidad { get; init; }
    public string? UnidadCodigo { get; init; }

    /// <summary>Precio unitario sin IVA, con hasta cuatro decimales.</summary>
    public decimal? Precio { get; init; }

    /// <summary>Descuento en porcentaje, de 0 a 100.</summary>
    public decimal Descuento { get; init; }

    public long? TratamientoId { get; init; }
    public bool LlevaRetencion { get; init; } = true;

    /// <summary>En un suplido lo escribe el usuario. En un concepto lo pone <see cref="CalculadoraDocumento"/>.</summary>
    public decimal Importe { get; init; }
}

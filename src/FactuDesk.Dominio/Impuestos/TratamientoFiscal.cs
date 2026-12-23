namespace FactuDesk.Dominio.Impuestos;

/// <summary>
/// Traduce «IVA 21 %» o «El IVA lo declara el cliente» a las claves de la AEAT. Los porcentajes son nulos cuando la norma
/// exige no informarlos (exentas y no sujetas).
/// </summary>
public sealed record TratamientoFiscal
{
    public required long Id { get; init; }
    public required string Codigo { get; init; }
    public required string Nombre { get; init; }
    public string Impuesto { get; init; } = "01";
    public required string ClaveRegimen { get; init; }
    public string? Calificacion { get; init; }
    public string? Exencion { get; init; }
    public decimal? Tipo { get; init; }
    public decimal? Recargo { get; init; }
    public string? Mencion { get; init; }
    public string? CategoriaEn16931 { get; init; }
    public string? MotivoVatex { get; init; }
    public DateOnly VigenteDesde { get; init; }
    public DateOnly? VigenteHasta { get; init; }
    public bool Visible { get; init; } = true;
    public int Orden { get; init; }

    public bool EsExenta => Exencion is not null;

    public bool EsInversionSujetoPasivo => Calificacion == "S2";

    public bool EsNoSujeta => Calificacion is "N1" or "N2";

    public bool VigenteEn(DateOnly fecha) => fecha >= VigenteDesde && (VigenteHasta is null || fecha <= VigenteHasta);

    /// <summary>Texto corto para tablas y desgloses: «21 %», «Exento», «21 % + 5,2 %».</summary>
    public string Etiqueta => EsExenta ? "Exento"
        : EsNoSujeta ? "No sujeto"
        : EsInversionSujetoPasivo ? "Inv. sujeto pasivo"
        : Recargo is { } r ? $"{Porcentaje.Texto(Tipo ?? 0)} + {Porcentaje.Texto(r)}"
        : Porcentaje.Texto(Tipo ?? 0);
}

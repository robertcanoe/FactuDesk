using FactuDesk.Dominio.Dinero;
using FactuDesk.Dominio.Impuestos;

namespace FactuDesk.Dominio.Documentos;

/// <summary>Base y cuotas de un mismo tratamiento fiscal.</summary>
public sealed record GrupoImpuesto(TratamientoFiscal Tratamiento, decimal Base, decimal Cuota, decimal Recargo);

public sealed record ResultadoCalculo
{
    /// <summary>Las líneas recibidas, en el mismo orden y con su importe calculado.</summary>
    public required IReadOnlyList<LineaDocumento> Lineas { get; init; }
    public required IReadOnlyList<GrupoImpuesto> Grupos { get; init; }
    public decimal Base { get; init; }
    public decimal Cuota { get; init; }
    public decimal Recargo { get; init; }

    /// <summary>Bases, cuotas y recargos. Es lo que ve la AEAT y lo que lleva el QR.</summary>
    public decimal TotalFactura => Base + Cuota + Recargo;
    public decimal BaseRetencion { get; init; }
    public decimal PorcentajeRetencion { get; init; }
    public decimal Retencion { get; init; }
    public decimal Suplidos { get; init; }

    /// <summary>Lo que paga el cliente.</summary>
    public decimal TotalPagar => TotalFactura - Retencion + Suplidos;
}

/// <summary>El único cálculo de facturas y presupuestos del programa. Reglas en docs/ARCHITECTURE.md §8.</summary>
public static class CalculadoraDocumento
{
    public static ResultadoCalculo Calcular(
        IEnumerable<LineaDocumento> lineas, Func<long, TratamientoFiscal> tratamiento, decimal porcentajeRetencion)
    {
        ArgumentNullException.ThrowIfNull(lineas);
        ArgumentNullException.ThrowIfNull(tratamiento);

        var calculadas = new List<LineaDocumento>();
        var grupos = new List<(TratamientoFiscal Tratamiento, decimal Base)>();
        decimal baseRetencion = 0, suplidos = 0;

        foreach (var linea in lineas)
        {
            switch (linea.Clase)
            {
                case ClaseLinea.Texto:
                    calculadas.Add(linea with { Importe = 0 });
                    break;
                case ClaseLinea.Suplido:
                    suplidos += linea.Importe;
                    calculadas.Add(linea);
                    break;
                default:
                    var importe = ImporteLinea(linea.Cantidad ?? 0, linea.Precio ?? 0, linea.Descuento);
                    calculadas.Add(linea with { Importe = importe });
                    if (linea.LlevaRetencion) baseRetencion += importe;
                    if (linea.TratamientoId is { } id) Acumular(grupos, tratamiento(id), importe);
                    break;
            }
        }

        // La cuota se calcula por grupo, no por línea: es también la regla de la factura electrónica europea.
        var desglose = grupos
            .Select(g => new GrupoImpuesto(g.Tratamiento, g.Base, Cuota(g.Base, g.Tratamiento.Tipo), Cuota(g.Base, g.Tratamiento.Recargo)))
            .ToList();

        return new ResultadoCalculo
        {
            Lineas = calculadas,
            Grupos = desglose,
            Base = desglose.Sum(g => g.Base),
            Cuota = desglose.Sum(g => g.Cuota),
            Recargo = desglose.Sum(g => g.Recargo),
            BaseRetencion = porcentajeRetencion == 0 ? 0 : baseRetencion,
            PorcentajeRetencion = porcentajeRetencion,
            Retencion = Cuota(baseRetencion, porcentajeRetencion),
            Suplidos = suplidos,
        };
    }

    public static decimal ImporteLinea(decimal cantidad, decimal precio, decimal descuento) =>
        Redondeo.DosDecimales(cantidad * precio * (1 - descuento / 100m));

    /// <summary>Precio sin IVA a partir de uno con IVA y recargo incluidos. Se guarda con cuatro decimales.</summary>
    public static decimal PrecioSinImpuestos(decimal precioConImpuestos, TratamientoFiscal tratamiento)
    {
        ArgumentNullException.ThrowIfNull(tratamiento);
        return Redondeo.CuatroDecimales(precioConImpuestos / (1 + ((tratamiento.Tipo ?? 0) + (tratamiento.Recargo ?? 0)) / 100m));
    }

    /// <summary>Lo que pagará el cliente por una unidad. Solo para enseñarlo: en la factura el IVA se calcula sobre la suma, no línea a línea.</summary>
    public static decimal PrecioConImpuestos(decimal precio, TratamientoFiscal tratamiento)
    {
        ArgumentNullException.ThrowIfNull(tratamiento);
        return Redondeo.DosDecimales(precio * (1 + ((tratamiento.Tipo ?? 0) + (tratamiento.Recargo ?? 0)) / 100m));
    }

    private static decimal Cuota(decimal importeBase, decimal? porcentaje) =>
        Redondeo.DosDecimales(importeBase * (porcentaje ?? 0) / 100m);

    private static void Acumular(List<(TratamientoFiscal Tratamiento, decimal Base)> grupos, TratamientoFiscal t, decimal importe)
    {
        var i = grupos.FindIndex(g => MismaFila(g.Tratamiento, t));
        if (i < 0) grupos.Add((t, importe));
        else grupos[i] = (grupos[i].Tratamiento, grupos[i].Base + importe);
    }

    /// <summary>Dos tratamientos van juntos si la AEAT los vería como la misma línea de desglose.</summary>
    private static bool MismaFila(TratamientoFiscal a, TratamientoFiscal b) =>
        (a.Impuesto, a.ClaveRegimen, a.Calificacion, a.Exencion, a.Tipo, a.Recargo) == (b.Impuesto, b.ClaveRegimen, b.Calificacion, b.Exencion, b.Tipo, b.Recargo);
}

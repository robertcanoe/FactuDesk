namespace FactuDesk.Dominio.Cobros;

public enum ClaseCobro
{
    Cobro,

    /// <summary>Dinero que se devuelve al cliente. Importe negativo.</summary>
    Devolucion,

    /// <summary>Saldo que pasa de una factura a otra al rectificar. No es dinero recibido y no cuenta como cobrado.</summary>
    Compensacion,
}

public sealed record Cobro
{
    public long Id { get; init; }

    /// <summary>Se crea al abrir la ventana de cobro: pulsar dos veces no cobra dos veces.</summary>
    public Guid Uid { get; init; }
    public long FacturaId { get; init; }
    public ClaseCobro Clase { get; init; }
    public DateOnly Fecha { get; init; }
    public decimal Importe { get; init; }
    public long? FormaPagoId { get; init; }
    public string? Referencia { get; init; }
    public string? Nota { get; init; }
    public long? FacturaOrigenId { get; init; }
    public DateTimeOffset? AnuladoEn { get; init; }
    public string? MotivoAnulacion { get; init; }
    public DateTimeOffset CreadoEn { get; init; }

    public bool Anulado => AnuladoEn is not null;
}

/// <summary>Lo que se ve en la columna «Cobro». Se calcula siempre; nunca se guarda.</summary>
public enum SituacionCobro
{
    Pendiente,
    Parcial,
    Vencida,
    Cobrada,

    /// <summary>Hay que devolver dinero al cliente.</summary>
    ADevolver,
}

public static class ReglasCobro
{
    /// <summary>Límite legal de los pagos en efectivo en los que interviene un empresario o profesional (Ley 7/2012, art. 7).</summary>
    public const decimal LimiteEfectivo = 1000m;

    public static SituacionCobro Situacion(decimal totalPagar, decimal cobrado, DateOnly? vencimiento, DateOnly hoy)
    {
        var pendiente = totalPagar - cobrado;
        return pendiente switch
        {
            0 => SituacionCobro.Cobrada,
            < 0 => SituacionCobro.ADevolver,
            _ when vencimiento is { } v && v < hoy => SituacionCobro.Vencida,
            _ when cobrado != 0 => SituacionCobro.Parcial,
            _ => SituacionCobro.Pendiente,
        };
    }

    /// <summary>Se mira el importe de la operación, no el del cobro: la ley suma los pagos fraccionados.</summary>
    public static bool SuperaLimiteEfectivo(bool enEfectivo, decimal totalFactura) => enEfectivo && Math.Abs(totalFactura) >= LimiteEfectivo;
}

/// <summary>
/// Movimientos de saldo que el programa crea solo al rectificar, para que nadie deba lo que ya no debe.
/// Reglas en docs/DATABASE_DESIGN.md §8.2.
/// </summary>
public static class Compensaciones
{
    public sealed record Resultado(decimal EnLaOriginal, decimal EnLaNueva);

    /// <summary>Abono de importe negativo: se descuenta de lo que aún se debe de la original.</summary>
    public static Resultado PorDiferencias(decimal totalPagarAbono, decimal pendienteOriginal)
    {
        var x = Math.Min(-totalPagarAbono, Math.Max(pendienteOriginal, 0));
        return x > 0 ? new(x, -x) : new(0, 0);
    }

    /// <summary>La original queda saldada y la nueva hereda lo ya cobrado.</summary>
    public static Resultado PorSustitucion(decimal pendienteOriginal, decimal cobradoOriginal) => new(pendienteOriginal, cobradoOriginal);
}

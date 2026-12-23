namespace FactuDesk.Dominio.Tiempo;

/// <summary>La hora del programa. Se sustituye en las pruebas.</summary>
public interface IReloj
{
    /// <summary>Hora local, con su huso.</summary>
    DateTimeOffset Ahora { get; }

    DateOnly Hoy => DateOnly.FromDateTime(Ahora.DateTime);
}

public sealed class RelojDelSistema : IReloj
{
    private static readonly TimeZoneInfo Madrid = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");

    /// <summary>Siempre hora peninsular, aunque el ordenador esté en otro huso: es la del domicilio fiscal.</summary>
    public DateTimeOffset Ahora => TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Madrid);
}

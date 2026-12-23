namespace FactuDesk.Dominio.Emisor;

public enum ClaseRetencion
{
    Ninguna,

    /// <summary>Actividad profesional: 15 %, o 7 % en el año de inicio y los dos siguientes.</summary>
    Profesional,

    /// <summary>Determinadas actividades en módulos (albañilería, fontanería, transporte…): 1 %.</summary>
    Modulos,

    /// <summary>Agrícolas y ganaderas: 2 %.</summary>
    Agricola,
}

public enum RegimenIva
{
    General,

    /// <summary>Módulos. Solo cambia la clave de régimen que se comunica.</summary>
    Simplificado,

    /// <summary>Criterio de caja, bienes usados, agencias de viajes…: el programa no los cubre y no deja emitir.</summary>
    NoCubierto,
}

/// <summary>Cómo tributa el autónomo. Decide las retenciones y las claves que propone el programa.</summary>
public sealed record PerfilFiscal
{
    public const decimal RetencionGeneral = 15m;
    public const decimal RetencionInicio = 7m;

    public ClaseRetencion Retencion { get; init; } = ClaseRetencion.Profesional;
    public int? AnioInicio { get; init; }

    /// <summary>Para el 7 % hace falta no haber ejercido ninguna actividad profesional el año anterior al inicio.</summary>
    public bool SinActividadPrevia { get; init; } = true;
    public RegimenIva RegimenIva { get; init; } = RegimenIva.General;
    public string TratamientoHabitual { get; init; } = "IVA_21";

    /// <summary>Clase de actividad según la AEAT: «A05» profesional, «A04» artística o deportiva, «A03» empresarial, «B01» agrícola… Va en el libro registro.</summary>
    public string? Actividad { get; init; }

    /// <summary>Grupo o epígrafe del IAE, hasta cuatro cifras.</summary>
    public string? Epigrafe { get; init; }

    /// <summary>¿Atiende en un local abierto al público? Si no, el pie informa de las hojas de quejas (Decreto andaluz 82/2022, art. 7.3).</summary>
    public bool TieneLocal { get; init; }

    /// <summary>«No lo sé» es una respuesta válida: queda apuntado para preguntarlo al asesor.</summary>
    public IReadOnlyList<string> DudasParaElAsesor { get; init; } = [];

    /// <summary>Retención que corresponde ese año a un cliente que retiene (RIRPF, art. 95).</summary>
    public decimal PorcentajeRetencion(int anio) => Retencion switch
    {
        ClaseRetencion.Profesional => EnPeriodoDeInicio(anio) ? RetencionInicio : RetencionGeneral,
        ClaseRetencion.Modulos => 1m,
        ClaseRetencion.Agricola => 2m,
        _ => 0m,
    };

    public bool EnPeriodoDeInicio(int anio) => SinActividadPrevia && AnioInicio is { } inicio && anio >= inicio && anio <= inicio + 2;

    /// <summary>Verdadero el primer año en que deja de corresponder el 7 %.</summary>
    public bool AcabaElPeriodoDeInicio(int anio) =>
        Retencion == ClaseRetencion.Profesional && SinActividadPrevia && AnioInicio is { } inicio && anio == inicio + 3;
}

/// <summary>Textos que el programa propone para el pie de presupuestos y facturas. Se pueden cambiar.</summary>
public static class TextoAlPie
{
    public const string HojasDeQuejas =
        "Hay hojas de quejas y reclamaciones, en papel y en formato electrónico, a disposición de quien las solicite. "
        + "Más información: www.consumoresponde.es · 900 21 50 80";

    public static string ProteccionDeDatos(string nombre, string? correo) =>
        $"Responsable de tus datos: {nombre}. Los usamos para gestionar presupuestos y facturas y cumplir las obligaciones fiscales. "
        + "Puedes ejercer tus derechos de acceso, rectificación, supresión y otros, y pedir más información"
        + (string.IsNullOrWhiteSpace(correo) ? "." : $", en {correo}.");

    public static string Proponer(string nombre, string? correo, bool tieneLocal) =>
        tieneLocal ? ProteccionDeDatos(nombre, correo) : HojasDeQuejas + Environment.NewLine + ProteccionDeDatos(nombre, correo);
}

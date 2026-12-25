using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Facturas;

namespace FactuDesk.Dominio.Correcciones;

/// <summary>Lo que el usuario responde a «¿Qué ha pasado?».</summary>
public enum QueHaPasado
{
    /// <summary>El cliente devuelve algo, se le hace un descuento o se cancela el trabajo.</summary>
    DevolucionODescuento,

    /// <summary>Precio, cantidad u otro dato mal escritos. Para la AEAT no es un error de derecho: va con el «resto de causas».</summary>
    ImporteEquivocado,

    /// <summary>Se puso un IVA que no correspondía: un error de derecho.</summary>
    IvaEquivocado,

    /// <summary>Nombre, NIF o dirección del cliente equivocados.</summary>
    DatosDelCliente,

    /// <summary>La factura no debió existir y el cliente no la tiene.</summary>
    NoDebioExistir,

    /// <summary>El cliente no paga o está en concurso. Requisitos y plazos que necesitan un asesor.</summary>
    NoPaga,
}

public enum ViaCorreccion
{
    Rectificativa,
    Anulacion,

    /// <summary>El programa lo explica y remite al asesor.</summary>
    ConsultarAsesor,
}

public sealed record DecisionCorreccion(ViaCorreccion Via, TipoFactura? Tipo, ModoRectificacion? Modo, string Explicacion);

/// <summary>De «¿qué ha pasado?» al procedimiento legal (docs/LEGAL_REQUIREMENTS.md §7).</summary>
public static class DecisorCorreccion
{
    /// <summary>Máximo para rectificar desde el devengo (LIVA, art. 89.Uno).</summary>
    public const int AniosParaRectificar = 4;

    public static DecisionCorreccion Decidir(QueHaPasado motivo, bool esSimplificada) => motivo switch
    {
        QueHaPasado.DevolucionODescuento => new(ViaCorreccion.Rectificativa, esSimplificada ? TipoFactura.R5 : TipoFactura.R1, ModoRectificacion.Diferencias,
            "Haremos una factura rectificativa en negativo por la parte que se devuelve o se descuenta. La original se conserva."),
        QueHaPasado.ImporteEquivocado => new(ViaCorreccion.Rectificativa, esSimplificada ? TipoFactura.R5 : TipoFactura.R4, ModoRectificacion.Sustitucion,
            "Haremos una factura rectificativa que sustituye a esta, con los datos correctos. La original se conserva."),
        QueHaPasado.IvaEquivocado => new(ViaCorreccion.Rectificativa, esSimplificada ? TipoFactura.R5 : TipoFactura.R1, ModoRectificacion.Sustitucion,
            "Haremos una factura rectificativa que sustituye a esta, con el IVA correcto. La original se conserva."),
        QueHaPasado.DatosDelCliente => new(ViaCorreccion.Rectificativa, esSimplificada ? TipoFactura.R5 : TipoFactura.R4, ModoRectificacion.Sustitucion,
            "Haremos una factura rectificativa que sustituye a esta, con los datos correctos del cliente. La original se conserva."),
        QueHaPasado.NoDebioExistir => new(ViaCorreccion.Anulacion, null, null,
            "Se comunicará a Hacienda que esta factura queda anulada. Su número no se volverá a usar."),
        _ => new(ViaCorreccion.ConsultarAsesor, null, null,
            "Recuperar el IVA de una factura impagada tiene requisitos y plazos: haber reclamado el pago, esperar entre seis meses y un año, "
            + "y comunicarlo a Hacienda. Si hay concurso de acreedores, los plazos son otros. Habla con tu asesor antes de hacer nada."),
    };

    /// <summary>Explica por qué no se puede anular, o devuelve nulo si se puede.</summary>
    public static string? PorQueNoSePuedeAnular(Factura f, bool tieneCobros, bool enviadaAlCliente, bool tieneRectificativas)
    {
        ArgumentNullException.ThrowIfNull(f);
        if (f.Estado != EstadoFactura.Emitida) return "Solo se anulan facturas emitidas.";
        if (f.Procedencia == Procedencia.Importada) return "Esta factura es de tu programa anterior: hay que anularla allí.";
        if (tieneRectificativas) return "Esta factura ya está corregida por otra. No se puede anular.";
        if (tieneCobros) return "Esta factura tiene cobros: el trabajo existió. Hay que rectificarla, no anularla.";
        if (enviadaAlCliente) return "Esta factura se ha enviado al cliente. Hay que rectificarla, no anularla.";
        return null;
    }

    public static string? PorQueNoSePuedeRectificar(Factura f, bool sustituida, DateOnly hoy)
    {
        ArgumentNullException.ThrowIfNull(f);
        if (f.Estado == EstadoFactura.Anulada) return "Esta factura está anulada: no hay nada que corregir.";
        if (f.Estado != EstadoFactura.Emitida) return "Aún es un borrador: puedes cambiarla directamente.";
        if (sustituida) return "Esta factura ya se sustituyó por otra. Corrige la nueva.";
        if (f.FechaDevengo is { } d && d.AddYears(AniosParaRectificar) < hoy) return "Han pasado más de cuatro años: ya no se puede rectificar. Consulta con tu asesor.";
        return null;
    }

    /// <summary>
    /// LIVA, art. 89.Tres.1.º: si se cobró IVA de menos por error a quien no es empresa ni profesional, no se le puede repercutir después.
    /// </summary>
    public static bool SubeElIvaAQuienNoSeLePuedeSubir(TipoCliente tipo, decimal cuotaOriginal, decimal cuotaNueva) =>
        tipo is TipoCliente.Particular or TipoCliente.Entidad && cuotaNueva > cuotaOriginal;
}

using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Identificadores;

namespace FactuDesk.Dominio.Impuestos;

/// <summary>
/// Qué casos especiales de IVA encajan con cada cliente. Con lo mismo se propone en la pantalla y se impide al emitir. La regla general de los
/// servicios a empresas de otros países está en los artículos 69 y 84 de la Ley 37/1992; la de las ventas de bienes, en el 21 y el 25; la del
/// recargo de equivalencia, en el 148 y el 156.
/// </summary>
public static class CasosIva
{
    public const string ServicioUe = "UE_SERVICIO";
    public const string BienesUe = "UE_BIENES";
    public const string ServicioFueraUe = "FUERA_UE_SERVICIO";
    public const string Exportacion = "EXPORTACION";
    public const string InversionSujetoPasivo = "ISP";

    /// <summary>Por qué no se puede usar con ese cliente, o nulo si encaja.</summary>
    public static string? PorQueNo(TratamientoFiscal t, TipoCliente tipo, string idTipo, string idPais, string? idNumero)
    {
        ArgumentNullException.ThrowIfNull(t);
        return t.Codigo switch
        {
            ServicioUe or BienesUe when idTipo != Cliente.TipoIdNifIva => $"«{t.Nombre}» exige un cliente identificado con NIF-IVA de otro país.",
            ServicioFueraUe or Exportacion when idTipo is Cliente.TipoIdNif or Cliente.TipoIdNifIva || NifIva.EsDeLaUnion(idPais) => $"«{t.Nombre}» es para clientes de fuera de la Unión Europea.",
            InversionSujetoPasivo when tipo == TipoCliente.Particular => "El IVA solo lo puede declarar el cliente si es empresa o profesional.",
            _ when t.Recargo is not null && (tipo is TipoCliente.Particular or TipoCliente.Administracion || idTipo != Cliente.TipoIdNif || Nif.EsSociedadMercantil(idNumero)) =>
                $"«{t.Nombre}» es solo para tiendas de un autónomo o de una comunidad de bienes, con NIF español. Elige otro IVA.",
            _ => null,
        };
    }

    /// <summary>
    /// El IVA de un producto al venderlo a un cliente que siempre lleva otro. Manda el del cliente; si compra con recargo de equivalencia, se
    /// respeta el tipo del producto y se le añade el recargo que le toca.
    /// </summary>
    public static TratamientoFiscal ParaElCliente(TratamientoFiscal delProducto, TratamientoFiscal? delCliente, IEnumerable<TratamientoFiscal> vigentes)
    {
        ArgumentNullException.ThrowIfNull(delProducto);
        ArgumentNullException.ThrowIfNull(vigentes);
        if (delCliente is null) return delProducto;
        return delCliente.Recargo is null ? delCliente : delProducto is { Calificacion: "S1", Recargo: null } ? vigentes.FirstOrDefault(t => t.Recargo is not null && t.Tipo == delProducto.Tipo) ?? delCliente : delProducto;
    }

    /// <summary>Solo tienen sentido con clientes de otros países: a los demás no se les ofrecen.</summary>
    public static bool EsParaOtrosPaises(TratamientoFiscal t)
    {
        ArgumentNullException.ThrowIfNull(t);
        return t.Codigo is ServicioUe or BienesUe or ServicioFueraUe or Exportacion;
    }

    /// <summary>Lo normal al hacerle un servicio a una empresa de otro país. Nulo si lleva el IVA de siempre, como un particular.</summary>
    public static string? Propuesto(TipoCliente tipo, string idTipo, string idPais) => tipo switch
    {
        not TipoCliente.Empresa => null,
        _ when idTipo == Cliente.TipoIdNifIva => ServicioUe,
        _ when idTipo != Cliente.TipoIdNif && !NifIva.EsDeLaUnion(idPais) => ServicioFueraUe,
        _ => null,
    };
}

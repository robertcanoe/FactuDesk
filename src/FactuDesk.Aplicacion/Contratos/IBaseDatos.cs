namespace FactuDesk.Aplicacion.Contratos;

/// <summary>
/// Acceso a los datos por unidades de trabajo. Un solo escritor a la vez, y cada escritura es una transacción: o todo o nada.
/// </summary>
public interface IBaseDatos
{
    /// <summary>Lee con una foto fija de los datos. No bloquea a quien escribe.</summary>
    T Leer<T>(Func<ISesion, T> consulta);

    /// <summary>Escribe dentro de una transacción. Si algo falla, no queda nada a medias.</summary>
    T Escribir<T>(Func<ISesion, T> trabajo);
}

public static class BaseDatosExtensiones
{
    public static void Escribir(this IBaseDatos bd, Action<ISesion> trabajo) => bd.Escribir(s =>
    {
        trabajo(s);
        return true;
    });
}

/// <summary>Los repositorios, unidos por la misma transacción.</summary>
public interface ISesion
{
    IClientes Clientes { get; }
    IArticulos Articulos { get; }
    ICatalogos Catalogos { get; }
    IEmisores Emisores { get; }
    ISeries Series { get; }
    IFacturas Facturas { get; }
    ICobros Cobros { get; }
    IPresupuestos Presupuestos { get; }
    IDocumentos Documentos { get; }
    IRegistrosFiscales Registros { get; }
    ICorreos Correos { get; }
    IAjustes Ajustes { get; }
    IAuditoria Auditoria { get; }
    IInformes Informes { get; }
    IRegistroCopias Copias { get; }
}

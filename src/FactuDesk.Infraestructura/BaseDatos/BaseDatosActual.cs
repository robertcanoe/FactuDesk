using FactuDesk.Aplicacion.Contratos;

namespace FactuDesk.Infraestructura.BaseDatos;

/// <summary>
/// La base de datos que está abierta. Los casos de uso hablan siempre con esta: al restaurar una copia se cambia la de dentro sin
/// reiniciar el programa.
/// </summary>
public sealed class BaseDatosActual : IBaseDatos, IDisposable
{
    private BaseDatosSqlite? _abierta;

    public bool HayDatos => _abierta is not null;

    public BaseDatosSqlite Abierta => _abierta ?? throw new InvalidOperationException("Todavía no hay datos abiertos.");

    public void Poner(BaseDatosSqlite? nueva)
    {
        var anterior = Interlocked.Exchange(ref _abierta, nueva);
        if (!ReferenceEquals(anterior, nueva)) anterior?.Dispose();
    }

    public T Leer<T>(Func<ISesion, T> consulta) => Abierta.Leer(consulta);

    public T Escribir<T>(Func<ISesion, T> trabajo) => Abierta.Escribir(trabajo);

    public void Dispose() => Poner(null);
}

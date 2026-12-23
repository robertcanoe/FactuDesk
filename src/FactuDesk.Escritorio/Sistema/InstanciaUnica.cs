namespace FactuDesk.Escritorio.Sistema;

/// <summary>Una sola ventana por usuario. Abrirlo otra vez trae al frente la que ya está: dos escribiendo a la vez confundirían.</summary>
public sealed class InstanciaUnica : IDisposable
{
    private readonly Mutex _cerrojo;
    private readonly EventWaitHandle _llamada;
    private readonly RegisteredWaitHandle? _escucha;

    public InstanciaUnica(string nombre, Action alLlamar)
    {
        _cerrojo = new Mutex(initiallyOwned: true, $"Local\\{nombre}.abierto", out var primera);
        _llamada = new EventWaitHandle(false, EventResetMode.AutoReset, $"Local\\{nombre}.al-frente");
        EsLaPrimera = primera;
        if (primera) _escucha = ThreadPool.RegisterWaitForSingleObject(_llamada, (_, _) => alLlamar(), null, Timeout.Infinite, executeOnlyOnce: false);
        else _llamada.Set();
    }

    public bool EsLaPrimera { get; }

    public void Dispose()
    {
        _escucha?.Unregister(null);
        if (EsLaPrimera) _cerrojo.ReleaseMutex();
        _cerrojo.Dispose();
        _llamada.Dispose();
    }
}

using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Copias;
using FactuDesk.Fiscal.Verifactu;

namespace FactuDesk.Escritorio.Sistema;

/// <summary>
/// Lo que el programa hace solo: comunicar a Hacienda y copiar los datos. No guarda ninguna cola: mira en la base de datos qué falta. Un
/// fallo aquí se anota y se vuelve a intentar; nunca interrumpe a quien está trabajando.
/// </summary>
public sealed class TareasDeFondo(Programa programa) : IDisposable
{
    private static readonly TimeSpan Ritmo = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan RitmoCopias = TimeSpan.FromMinutes(15);
    private readonly SemaphoreSlim _aviso = new(0, 1);
    private readonly SemaphoreSlim _turno = new(1, 1);
    private CancellationTokenSource _fin = new();
    private Task? _bucle;
    private DateTimeOffset _proximaCopia;

    /// <summary>Hacienda ha contestado, o no se ha podido. Llega desde otro hilo.</summary>
    public event EventHandler<Comunicacion>? Comunicado;
    public event EventHandler<ResultadoCopia>? CopiaHecha;

    public void Empezar()
    {
        if (_bucle is { IsCompleted: false } && !_fin.IsCancellationRequested) return;
        if (_fin.IsCancellationRequested) _fin = new CancellationTokenSource(); // Se iba a cerrar y al final no
        _proximaCopia = programa.Reloj.Ahora + TimeSpan.FromMinutes(5);
        _bucle = Task.Run(BucleAsync);
    }

    /// <summary>Acaba de emitirse algo: no hace falta esperar al siguiente turno.</summary>
    public void Avisar()
    {
        try
        {
            _aviso.Release();
        }
        catch (SemaphoreFullException)
        {
            // Ya estaba avisado.
        }
    }

    /// <summary>Hace algo que cambia los datos por completo, como restaurar, sin que el trabajo de fondo se cruce.</summary>
    public async Task SinInterferirAsync(Action trabajo)
    {
        await _turno.WaitAsync().ConfigureAwait(false);
        try
        {
            await Task.Run(trabajo).ConfigureAwait(false);
        }
        finally
        {
            _turno.Release();
        }
    }

    /// <summary>Una vuelta: lo que toque ahora mismo.</summary>
    public async Task UnaVueltaAsync(CancellationToken cancelacion)
    {
        await _turno.WaitAsync(cancelacion).ConfigureAwait(false);
        try
        {
            await VueltaAsync(cancelacion).ConfigureAwait(false);
        }
        finally
        {
            _turno.Release();
        }
    }

    private async Task VueltaAsync(CancellationToken cancelacion)
    {
        if (!programa.Bd.HayDatos) return;
        var c = await programa.Hacienda.ComunicarAsync(yaMismo: false, cancelacion).ConfigureAwait(false);
        if (c.Fin is not (FinComunicacion.NadaPendiente or FinComunicacion.Esperando)) Comunicado?.Invoke(this, c);
        if (programa.Reloj.Ahora < _proximaCopia) return;
        _proximaCopia = programa.Reloj.Ahora + RitmoCopias;
        if (programa.Copias.Toca(alCerrar: false)) CopiaHecha?.Invoke(this, programa.Copias.Hacer(OrigenCopia.Automatica));
    }

    /// <summary>Deja de trabajar. Lo que esté a medias con Hacienda se corta: se volverá a intentar la próxima vez.</summary>
    public async Task PararAsync()
    {
        await _fin.CancelAsync().ConfigureAwait(false);
        if (_bucle is not null) await Task.WhenAny(_bucle, Task.Delay(3000)).ConfigureAwait(false);
    }

    /// <summary>Al cerrar: unos segundos para comunicar lo último y la copia, si toca.</summary>
    /// <returns>Lo que conviene decir antes de cerrar, o nulo.</returns>
    public async Task<string?> DespedirseAsync()
    {
        await PararAsync().ConfigureAwait(false);
        if (!programa.Bd.HayDatos) return null;
        var avisos = new List<string>();
        try
        {
            if (programa.Copias.Toca(alCerrar: true) && programa.Copias.Hacer(OrigenCopia.Automatica) is { Correcta: false } fallida) avisos.Add("No se ha podido hacer la copia de seguridad: " + string.Join(" ", fallida.Problemas));
            var quedan = programa.Bd.Leer(s => s.Registros.ContarPendientes());
            if (quedan > 0 && programa.Hacienda.Situacion().CertificadoElegido) avisos.Add(quedan == 1 ? "Queda 1 factura por comunicar a Hacienda. Se enviará cuando vuelvas a abrir el programa." : $"Quedan {quedan} facturas por comunicar a Hacienda. Se enviarán cuando vuelvas a abrir el programa.");
        }
        catch (Exception e)
        {
            programa.Registro.Anotar("Al cerrar", e);
            avisos.Add("No se ha podido hacer la copia de seguridad al cerrar. Tus datos siguen bien en este ordenador.");
        }

        return avisos.Count == 0 ? null : string.Join("\n\n", avisos);
    }

    public void Dispose()
    {
        _fin.Cancel();
        _fin.Dispose();
        _aviso.Dispose();
        _turno.Dispose();
    }

    private async Task BucleAsync()
    {
        var fin = _fin.Token;
        while (!fin.IsCancellationRequested)
        {
            try
            {
                await UnaVueltaAsync(fin).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (fin.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e)
            {
                programa.Registro.Anotar("Tareas de fondo", e);
            }

            try
            {
                await _aviso.WaitAsync(Ritmo, fin).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}

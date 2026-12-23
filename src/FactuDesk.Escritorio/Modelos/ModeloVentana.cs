using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Infraestructura.BaseDatos;
using FactuDesk.Infraestructura.Seguridad;

namespace FactuDesk.Escritorio.Modelos;

/// <summary>
/// La ventana entera. Decide qué se ve al abrir —asistente, bloqueo, recuperación o el programa— y enseña encima los diálogos y los avisos.
/// </summary>
public sealed partial class ModeloVentana : ObservableObject, IAnfitrion
{
    private static readonly TimeSpan DuracionAviso = TimeSpan.FromSeconds(5);
    private const double LetrasPorSegundo = 10;
    private readonly Programa _programa;
    private readonly Stack<Dialogo> _debajo = new();
    private readonly DispatcherTimer _quitarAviso;
    private object? _antesDeBloquear;
    private Dialogo? _dialogoTapado;
    private bool _despidiendo;

    public ModeloVentana(Programa programa, IArchivos archivos)
    {
        ArgumentNullException.ThrowIfNull(programa);
        _programa = programa;
        Archivos = archivos;
        _quitarAviso = new DispatcherTimer(DuracionAviso, DispatcherPriority.Background, (_, _) => QuitarAviso());
        _quitarAviso.Stop();
        programa.Fondo.Comunicado += (_, c) => Dispatcher.UIThread.Post(() =>
        {
            if (programa.Bd.HayDatos) Principal?.AlComunicar(c); // Puede llegar cuando ya se está cerrando
        });
        programa.Fondo.CopiaHecha += (_, r) => Dispatcher.UIThread.Post(() =>
        {
            if (!r.Correcta || r.Problemas.Count > 0) Avisar("No se ha podido guardar la copia de seguridad en tu disco. Mira el aviso de Inicio.", problema: true);
        });
    }

    public IArchivos Archivos { get; }

    /// <summary>«FactuDesk», o «FactuDesk (pruebas)».</summary>
    public string Titulo => _programa.Edicion.NombrePrograma;

    public bool EsDePruebas => _programa.Edicion.EsDePruebas;

    /// <summary>Lo que ocupa la ventana: el asistente, el bloqueo o el programa.</summary>
    [ObservableProperty]
    public partial object? Pantalla { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayDialogo))]
    public partial Dialogo? Dialogo { get; set; }

    [ObservableProperty]
    public partial string? Aviso { get; set; }

    [ObservableProperty]
    public partial bool AvisoEsProblema { get; set; }

    public bool HayDialogo => Dialogo is not null;

    public ModeloPrincipal? Principal => Pantalla as ModeloPrincipal ?? _antesDeBloquear as ModeloPrincipal;

    /// <summary>Primer paso al abrir.</summary>
    public async Task ArrancarAsync()
    {
        switch (await Task.Run(_programa.Almacen.Revisar))
        {
            case EstadoDatos.SinEstrenar:
                Pantalla = new ModeloAsistente(_programa, this);
                return;
            case EstadoDatos.FaltaLaClave:
                Pantalla = new ModeloDatosCerrados(_programa, this, danados: false);
                return;
        }

        try
        {
            await Task.Run(_programa.Almacen.Abrir);
        }
        catch (Exception e) when (e is DatosDanadosException or ClaveIncorrectaException or MigracionException)
        {
            _programa.Registro.Anotar("Al abrir los datos", e);
            Pantalla = new ModeloDatosCerrados(_programa, this, danados: true) { Error = e is MigracionException ? e.Message : null };
            return;
        }

        await EntrarAsync();
    }

    /// <summary>Los datos ya están abiertos: sigue por donde toque.</summary>
    public async Task EntrarAsync()
    {
        _programa.Correo.RevisarInterrumpidos();
        if (!_programa.Configuracion.Preferencia(p => p.AsistenteTerminado))
        {
            Pantalla = new ModeloAsistente(_programa, this, _programa.Configuracion.Preferencia(p => p.AsistentePaso));
            return;
        }

        var principal = new ModeloPrincipal(_programa, this);
        if (_programa.Bloqueo.TienePin)
        {
            _antesDeBloquear = principal;
            Pantalla = new ModeloBloqueo(_programa, this);
        }
        else
        {
            Pantalla = principal;
        }

        await principal.IrASeccionAsync(Seccion.Inicio);
        _programa.Fondo.Empezar();
    }

    /// <summary>Tapa todo hasta que se escriba el PIN. Lo que estuviera a medias sigue ahí.</summary>
    [RelayCommand]
    public void Bloquear()
    {
        if (Pantalla is not ModeloPrincipal || !_programa.Bloqueo.TienePin) return;
        _antesDeBloquear = Pantalla;
        (_dialogoTapado, Dialogo) = (Dialogo, null); // Un diálogo abierto también enseña datos: se guarda y vuelve al entrar
        Aviso = null;
        Pantalla = new ModeloBloqueo(_programa, this);
    }

    /// <summary>Un rato sin tocar nada: se bloquea solo, si hay PIN.</summary>
    public void RevisarInactividad(TimeSpan sinTocar)
    {
        if (Pantalla is ModeloPrincipal && _programa.Bloqueo.TienePin && sinTocar >= TimeSpan.FromMinutes(_programa.Configuracion.Preferencia(p => p.MinutosBloqueo))) Bloquear();
    }

    /// <summary>Antes de cerrar: guarda lo que esté a medias, comunica lo último y hace la copia. Falso si la persona prefiere quedarse.</summary>
    public async Task<bool> DespedirseAsync()
    {
        if (_despidiendo) return false; // Segunda pulsación en el aspa: ya está en ello
        _despidiendo = true;
        try
        {
            if (Principal?.Pagina is { } pagina && !await pagina.PuedeSalirAsync()) return false;
            if (_programa.Bd.HayDatos) Avisar("Guardando antes de cerrar…");
            if (await _programa.Fondo.DespedirseAsync() is not { } problema) return true;
            return await PreguntarAsync(new DialogoConfirmar(_programa, this, "Antes de cerrar", problema, "Cerrar igualmente")) is not null || Reanudar();
        }
        finally
        {
            _despidiendo = false;
        }

        bool Reanudar()
        {
            _programa.Fondo.Empezar();
            return false;
        }
    }

    public void Desbloquear()
    {
        Pantalla = _antesDeBloquear;
        _antesDeBloquear = null;
        (Dialogo, _dialogoTapado) = (_dialogoTapado, null);
    }

    public Task IrAsync(Pagina pagina) => Principal?.IrAsync(pagina) ?? Task.CompletedTask;

    public Task VolverAsync() => Principal?.VolverAsync() ?? Task.CompletedTask;

    public Task IrASeccionAsync(Seccion seccion, Pagina? pagina = null) => Principal?.IrASeccionAsync(seccion, pagina) ?? Task.CompletedTask;

    public void Refrescar() => Principal?.Refrescar();

    public Task EmpezarDeNuevoAsync()
    {
        _antesDeBloquear = null;
        return EntrarAsync();
    }

    public async Task<T?> PreguntarAsync<T>(Dialogo<T> dialogo)
    {
        ArgumentNullException.ThrowIfNull(dialogo);
        if (Dialogo is { } actual) _debajo.Push(actual);
        Dialogo = dialogo;
        try
        {
            return await dialogo.Respuesta;
        }
        finally
        {
            Dialogo = _debajo.TryPop(out var anterior) ? anterior : null;
        }
    }

    /// <summary>Se va solo cuando ha dado tiempo a leerlo. Si es un problema, se queda hasta que se cierre o llegue otro.</summary>
    public void Avisar(string texto, bool problema = false)
    {
        ArgumentNullException.ThrowIfNull(texto);
        Aviso = texto;
        AvisoEsProblema = problema;
        _quitarAviso.Stop();
        if (problema) return;
        _quitarAviso.Interval = TimeSpan.FromSeconds(Math.Max(DuracionAviso.TotalSeconds, texto.Length / LetrasPorSegundo));
        _quitarAviso.Start();
    }

    [RelayCommand]
    private void QuitarAviso()
    {
        _quitarAviso.Stop();
        Aviso = null;
    }

    [RelayCommand]
    private void CerrarDialogo()
    {
        if (Dialogo is { Ocupado: false } d) d.Cancelar();
    }
}

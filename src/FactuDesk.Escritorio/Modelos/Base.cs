using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Copias;
using FactuDesk.Aplicacion.Correo;
using FactuDesk.Dominio;
using FactuDesk.Fiscal.Verifactu;
using FactuDesk.Infraestructura.BaseDatos;
using FactuDesk.Infraestructura.Pdf;
using FactuDesk.Infraestructura.Seguridad;

namespace FactuDesk.Escritorio.Modelos;

/// <summary>Elegir archivos y carpetas. Lo pone la ventana; en las pruebas, una imitación.</summary>
public interface IArchivos
{
    Task<string?> ElegirCarpetaAsync(string titulo);
    Task<string?> ElegirArchivoAsync(string titulo, string tipo, params string[] extensiones);
    Task<string?> GuardarComoAsync(string titulo, string nombre, string tipo, string extension);
}

/// <summary>Lo que una pantalla puede pedir a la ventana que la contiene.</summary>
public interface IAnfitrion
{
    IArchivos Archivos { get; }

    /// <summary>Abre una pantalla. «Volver» regresa a la anterior.</summary>
    Task IrAsync(Pagina pagina);
    Task VolverAsync();

    /// <summary>Cambia de sección, como si se pulsara en la barra lateral.</summary>
    Task IrASeccionAsync(Seccion seccion, Pagina? pagina = null);
    Task<T?> PreguntarAsync<T>(Dialogo<T> dialogo);

    /// <summary>Mensaje breve que desaparece solo.</summary>
    void Avisar(string texto, bool problema = false);

    /// <summary>Ha cambiado algo que se ve fuera de la pantalla actual: Hacienda, el nombre del negocio…</summary>
    void Refrescar();

    /// <summary>Los datos son otros: se acaba de restaurar una copia. Vuelve a entrar desde el principio.</summary>
    Task EmpezarDeNuevoAsync();
}

public enum Seccion
{
    Inicio,
    Facturas,
    Clientes,
    Presupuestos,
    Articulos,
    Informes,
    Configuracion,
}

/// <summary>Errores por campo, para enseñarlos junto a cada uno.</summary>
public sealed class ErroresPorCampo : ObservableObject
{
    private Dictionary<string, string> _errores = [];

    public string? this[string campo] => _errores.GetValueOrDefault(campo);

    public bool Hay => _errores.Count > 0;

    /// <summary>Se ha vuelto a escribir en ese campo: su error ya no vale.</summary>
    public void Quitar(string campo)
    {
        if (_errores.Remove(campo)) Avisar();
    }

    public void Poner(IReadOnlyList<ErrorDato> errores)
    {
        _errores = errores.GroupBy(e => e.Campo).ToDictionary(g => g.Key, g => g.First().Mensaje);
        Avisar();
    }

    private void Avisar()
    {
        OnPropertyChanged("Item");
        OnPropertyChanged("Item[]");
        OnPropertyChanged(nameof(Hay));
    }
}

/// <summary>Parte de una pantalla que se usa en dos sitios, como en Configuración y en el asistente. Los problemas los enseña la pantalla que la contiene.</summary>
public abstract class Apartado(Modelo dueno) : ObservableObject
{
    public ErroresPorCampo Errores => dueno.Errores;

    protected Task<bool> IntentarAsync(Func<Task> accion) => dueno.IntentarAsync(accion);

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        dueno.Corregido(e.PropertyName);
    }
}

public abstract partial class Modelo(Programa programa, IAnfitrion anfitrion) : ObservableObject
{
    private const string Inesperado = "Algo no ha ido bien y no se ha guardado ningún cambio. Prueba otra vez. Si se repite, guarda un informe de errores en Configuración, Ayuda y versión.";

    /// <summary>Hay algo en marcha: los botones que empiezan otra cosa esperan.</summary>
    [ObservableProperty]
    public partial bool Ocupado { get; set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    public ErroresPorCampo Errores { get; } = new();

    protected Programa P { get; } = programa;

    protected IAnfitrion Ventana { get; } = anfitrion;

    protected DateOnly Hoy => P.Reloj.Hoy;

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        Corregido(e.PropertyName);
    }

    /// <summary>Al volver a escribir en un campo desaparece su error, y con el último, el de arriba.</summary>
    internal void Corregido(string? campo)
    {
        if (campo is null || Errores?[campo] is null) return;
        Errores.Quitar(campo);
        if (!Errores.Hay) Error = null;
    }

    /// <summary>Ha terminado lo que estaba haciendo.</summary>
    protected virtual void AlQuedarLibre()
    {
    }

    partial void OnOcupadoChanged(bool value)
    {
        if (!value) AlQuedarLibre();
    }

    /// <summary>Fuera del hilo de la pantalla, para que no se quede parada.</summary>
    protected static Task<T> Hacer<T>(Func<T> trabajo) => Task.Run(trabajo);

    protected static Task Hacer(Action trabajo) => Task.Run(trabajo);

    /// <summary>
    /// Ejecuta algo que puede fallar. Los problemas que tienen explicación se enseñan tal cual; los demás se anotan y se dice sin tecnicismos.
    /// </summary>
    protected internal async Task<bool> IntentarAsync(Func<Task> accion)
    {
        ArgumentNullException.ThrowIfNull(accion);
        if (Ocupado) return false;
        var porDetras = _porDetras;
        _porDetras = false;
        Ocupado = true;
        if (!porDetras || Error == _errorPorDetras)
        {
            Error = null;
            Errores.Poner([]);
        }

        _errorPorDetras = null;
        try
        {
            await accion();
            return true;
        }
        catch (ReglaNegocioException e)
        {
            Errores.Poner(e.Errores);
            Error = e.Message;
        }
        catch (Exception e) when (e is CopiaException or CorreoException or ImpresionException or ClaveIncorrectaException or PdfDanadoException or FalloAeatException or DatosDanadosException)
        {
            Error = e.Message;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            P.Registro.Anotar(GetType().Name, e);
            Error = "No se ha podido leer o escribir en el disco. Comprueba que está conectado y que queda espacio.";
        }
        catch (HttpRequestException)
        {
            Error = "No hay conexión con Hacienda. Prueba más tarde.";
        }
        catch (Exception e)
        {
            P.Registro.Anotar(GetType().Name, e);
            Error = Inesperado;
        }
        finally
        {
            Ocupado = false;
        }

        if (porDetras) _errorPorDetras = Error;
        return false;
    }

    private bool _porDetras;
    private string? _errorPorDetras;

    /// <summary>
    /// Para lo que el programa hace por su cuenta, como guardar solo o ponerse al día: no borra lo que le acaba de decir a la persona. Solo quita
    /// los errores suyos de la vez anterior.
    /// </summary>
    protected TTarea PorDetras<TTarea>(Func<TTarea> accion) where TTarea : Task
    {
        ArgumentNullException.ThrowIfNull(accion);
        _porDetras = true;
        try
        {
            return accion();
        }
        finally
        {
            _porDetras = false;
        }
    }
}

/// <summary>Una pantalla dentro de la ventana principal.</summary>
public abstract partial class Pagina(Programa programa, IAnfitrion anfitrion) : Modelo(programa, anfitrion)
{
    public abstract string Titulo { get; }

    /// <summary>Se puede volver a la pantalla anterior.</summary>
    [ObservableProperty]
    public partial bool SePuedeVolver { get; set; }

    /// <summary>Se llama al entrar y al volver: lee otra vez los datos.</summary>
    public virtual Task CargarAsync() => Task.CompletedTask;

    private bool _hayNovedades;
    private int _retenciones;

    /// <summary>Algo ha cambiado por detrás. Si la pantalla está ocupada, se pone al día en cuanto acabe: ninguna novedad se pierde.</summary>
    public Task PonerAlDiaAsync()
    {
        _hayNovedades = Ocupado || _retenciones > 0;
        return _hayNovedades ? Task.CompletedTask : PorDetras(CargarAsync);
    }

    /// <summary>
    /// Mientras se pulsa una fila o se elige en su menú no se cambia lo que hay debajo: el menú se cerraría en la cara, y la pulsación se
    /// perdería. Se libera con lo que devuelve.
    /// </summary>
    internal IDisposable Retener()
    {
        _retenciones++;
        return new Retencion(this);
    }

    private sealed class Retencion(Pagina pagina) : IDisposable
    {
        private bool _liberada;

        public void Dispose()
        {
            if (_liberada) return;
            _liberada = true;
            if (--pagina._retenciones == 0) pagina.AlQuedarLibre();
        }
    }

    protected override void AlQuedarLibre()
    {
        if (_hayNovedades) _ = PonerAlDiaAsync();
    }

    /// <summary>Antes de irse: guardar lo que esté a medias. Falso para quedarse.</summary>
    public virtual Task<bool> PuedeSalirAsync() => Task.FromResult(true);

    /// <summary>Ctrl+Intro: el paso siguiente de esta pantalla.</summary>
    public virtual Task AdelanteAsync() => Task.CompletedTask;

    /// <summary>Ctrl+P.</summary>
    public virtual Task ImprimirAsync() => Task.CompletedTask;

    /// <summary>Tema de la ayuda (F1).</summary>
    public virtual string Ayuda => "";

    [RelayCommand]
    private Task Volver() => Ventana.VolverAsync();
}

/// <summary>Una pregunta que se resuelve sin salir de la pantalla.</summary>
public abstract partial class Dialogo(Programa programa, IAnfitrion anfitrion) : Modelo(programa, anfitrion)
{
    public abstract string Titulo { get; }

    public virtual double Ancho => 560;

    /// <summary>A un lado y de arriba abajo, para formularios largos.</summary>
    public virtual bool EsPanel => false;

    /// <summary>Esc o el aspa.</summary>
    public abstract void Cancelar();

    [RelayCommand]
    private void Cerrar() => Cancelar();
}

public abstract class Dialogo<T>(Programa programa, IAnfitrion anfitrion) : Dialogo(programa, anfitrion)
{
    private readonly TaskCompletionSource<T?> _respuesta = new();

    public Task<T?> Respuesta => _respuesta.Task;

    public override void Cancelar() => _respuesta.TrySetResult(default);

    protected void Responder(T valor) => _respuesta.TrySetResult(valor);
}

/// <summary>Confirmar algo importante, diciendo qué va a pasar. Con un texto opcional que escribir.</summary>
public sealed partial class DialogoConfirmar(Programa programa, IAnfitrion anfitrion, string titulo, string texto, string si, bool peligro = false, string? pide = null) : Dialogo<string>(programa, anfitrion)
{
    public override string Titulo => titulo;

    public string Texto => texto;

    public string Si => si;

    public bool Peligro => peligro;

    /// <summary>Si no es nulo, hay que escribir algo: un motivo, por ejemplo.</summary>
    public string? Pide => pide;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AceptarCommand))]
    public partial string Escrito { get; set; } = "";

    private bool PuedeAceptar => pide is null || !string.IsNullOrWhiteSpace(Escrito);

    [RelayCommand(CanExecute = nameof(PuedeAceptar))]
    private void Aceptar() => Responder(Escrito);
}

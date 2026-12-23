using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Copias;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Infraestructura.Copias;
using FactuDesk.Infraestructura.Seguridad;

namespace FactuDesk.Escritorio.Modelos;

public sealed record FilaDestino(DestinoCopia D, string? Ahora)
{
    public string Nombre => D.Nombre;
    public string Ruta => Ahora ?? D.Ruta;
    public string Situacion => Ahora is null ? "No está conectado" : "Conectado";
    public bool Conectado => Ahora is not null;
}

/// <summary>Hojas de recuperación: imprimirlas y comprobar que se han guardado. La usan Copias y el asistente inicial.</summary>
public sealed partial class HojasRecuperacion(Modelo dueno, Programa programa, IAnfitrion ventana) : Apartado(dueno)
{
    private int[] _grupos = [];

    [ObservableProperty]
    public partial bool Comprobando { get; set; }

    [ObservableProperty]
    public partial string Pregunta1 { get; set; } = "";

    [ObservableProperty]
    public partial string Pregunta2 { get; set; } = "";

    [ObservableProperty]
    public partial string Respuesta1 { get; set; } = "";

    [ObservableProperty]
    public partial string Respuesta2 { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Texto))]
    public partial bool Comprobada { get; set; }

    public string Texto => Comprobada ? "Guardada y comprobada." : "Aún no has comprobado que la tienes.";

    [RelayCommand]
    private Task Imprimir() => IntentarAsync(ImprimirAsync);

    [RelayCommand]
    private Task Guardar() => IntentarAsync(GuardarAsync);

    [RelayCommand]
    private void Preguntar() => PreguntarDosGrupos();

    [RelayCommand]
    private Task Comprobar() => IntentarAsync(async () =>
    {
        await Task.Run(ComprobarGrupos);
        (Comprobada, Comprobando) = (true, false);
        ventana.Avisar("Perfecto. Guarda una en casa y la otra en otro sitio.");
    });

    public void Leer() => Comprobada = programa.Configuracion.Preferencia(p => p.HojaComprobada);

    /// <summary>Las dos hojas en un PDF. No se deja ninguna copia en el disco: solo va a la impresora.</summary>
    public async Task ImprimirAsync()
    {
        var pdf = await Task.Run(Generar);
        if (await ventana.PreguntarAsync(new DialogoImprimir(programa, ventana, "Hojas de recuperación", pdf))) PreguntarDosGrupos();
    }

    /// <summary>Quien no tiene impresora la copia a mano, o la guarda en un USB que no sea el de las copias.</summary>
    private async Task GuardarAsync()
    {
        if (await ventana.Archivos.GuardarComoAsync("Guardar las hojas de recuperación en un USB", "Hojas de recuperación.pdf", "PDF", "pdf") is not { } ruta) return;
        await File.WriteAllBytesAsync(ruta, await Task.Run(Generar));
        ventana.Avisar("Guárdala en un sitio distinto de las copias, y no la dejes en este ordenador.");
        PreguntarDosGrupos();
    }

    /// <summary>Pide dos grupos al azar: la única forma de saber que la hoja existe de verdad.</summary>
    private void PreguntarDosGrupos()
    {
        var a = Random.Shared.Next(5);
        _grupos = [a, (a + Random.Shared.Next(1, 5)) % 5];
        Array.Sort(_grupos);
        string[] ordinal = ["primer", "segundo", "tercer", "cuarto", "quinto"];
        (Pregunta1, Pregunta2) = ($"Escribe el {ordinal[_grupos[0]]} grupo de letras", $"Escribe el {ordinal[_grupos[1]]} grupo");
        (Respuesta1, Respuesta2, Comprobando) = ("", "", true);
    }

    private void ComprobarGrupos()
    {
        var grupos = ClaveRecuperacion.Grupos(Clave());
        if (ClaveRecuperacion.Limpiar(Respuesta1) != grupos[_grupos[0]] || ClaveRecuperacion.Limpiar(Respuesta2) != grupos[_grupos[1]]) throw new Dominio.ReglaNegocioException("No coincide con la hoja. Míralo otra vez: no hay ninguna letra O ni I, ni ceros ni unos.");
        programa.Configuracion.Cambiar(p => p.HojaComprobada = true);
    }

    private string Clave() => programa.Configuracion.Preferencia(p => p.ClaveRecuperacion) ?? throw new Dominio.ReglaNegocioException("No encontramos la clave de recuperación. Crea una hoja nueva.");

    private byte[] Generar()
    {
        var nombre = programa.Configuracion.Emisor()?.NombreVisible ?? "";
        var clave = string.Join('-', ClaveRecuperacion.Grupos(Clave()));
        var una = HojaRecuperacion.Redactar(nombre, clave, programa.Reloj.Hoy, 1);
        var otra = HojaRecuperacion.Redactar(nombre, clave, programa.Reloj.Hoy, 2);
        return programa.Pdf.Generar([una, otra]);
    }
}

public sealed partial class ModeloCopias : Pagina
{
    private bool _leyendo;

    public ModeloCopias(Programa programa, IAnfitrion ventana) : base(programa, ventana) => Hojas = new HojasRecuperacion(this, programa, ventana);

    public override string Titulo => "Copias de seguridad";

    public override string Ayuda => "copias";

    public HojasRecuperacion Hojas { get; }

    public static IReadOnlyList<Opcion<FrecuenciaCopia>> Frecuencias { get; } =
        [new(FrecuenciaCopia.AlCerrar, "Al cerrar el programa (recomendado)"), new(FrecuenciaCopia.CadaDia, "Una vez al día"), new(FrecuenciaCopia.CadaSemana, "Una vez a la semana"), new(FrecuenciaCopia.Nunca, "Nunca: las hago yo")];

    [ObservableProperty]
    public partial string Ultima { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinDestinos))]
    public partial IReadOnlyList<FilaDestino> Destinos { get; set; } = [];

    [ObservableProperty]
    public partial Opcion<FrecuenciaCopia>? Frecuencia { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<string> Problemas { get; set; } = [];

    public bool SinDestinos => Destinos.Count == 0;

    public override Task CargarAsync() => IntentarAsync(LeerAsync);

    partial void OnFrecuenciaChanged(Opcion<FrecuenciaCopia>? value)
    {
        if (!_leyendo && value is not null) P.Configuracion.Cambiar(p => p.FrecuenciaCopia = value.Valor);
    }

    [RelayCommand]
    private Task HacerAhora() => IntentarAsync(() => CopiarAsync(null));

    /// <summary>En un sitio distinto de los habituales, solo esta vez.</summary>
    [RelayCommand]
    private Task HacerEn() => IntentarAsync(async () =>
    {
        if (await Ventana.Archivos.ElegirCarpetaAsync("¿Dónde guardamos la copia?") is not { } carpeta) return;
        if (P.Copias.PorQueNoVale(carpeta) is { } motivo) throw new CopiaException(motivo);
        await CopiarAsync(carpeta);
    });

    [RelayCommand]
    private Task Anadir() => IntentarAsync(async () =>
    {
        if (await Ventana.Archivos.ElegirCarpetaAsync("Elige el USB o la carpeta para las copias") is not { } carpeta) return;
        await Hacer(() => P.Copias.GuardarDestino(carpeta));
        await CopiarAsync(null); // Se estrena en el momento: así se sabe que funciona
    });

    [RelayCommand]
    private Task Quitar(FilaDestino fila) => IntentarAsync(async () =>
    {
        await Hacer(() => P.Copias.QuitarDestino(fila.D.Id));
        await LeerAsync();
        Ventana.Avisar("Ya no se harán copias ahí. Las que hay no se borran.");
    });

    [RelayCommand]
    private Task HojaNueva() => IntentarAsync(async () =>
    {
        if (await Ventana.PreguntarAsync(new DialogoConfirmar(P, Ventana, "Hacer una hoja de recuperación nueva", "Hazlo si has perdido una de las hojas o alguien la ha visto.\n\nLas copias nuevas se abrirán con la hoja nueva. Las que ya tienes se siguen abriendo con la antigua: no la tires hasta que hagas una copia nueva.", "Hacer una nueva")) is null) return;
        await Hacer(P.Almacen.CambiarRecuperacion);
        Hojas.Leer();
        await CopiarAsync(null);
        await Hojas.ImprimirAsync();
    });

    [RelayCommand]
    private Task Restaurar() => IntentarAsync(async () =>
    {
        if (await Ventana.PreguntarAsync(new DialogoRestaurar(P, Ventana, await Hacer(P.Copias.ListarConocidas), hayDatos: true))) await Ventana.EmpezarDeNuevoAsync();
    });

    /// <summary>Un ensayo: abre la copia con la hoja y dice qué hay, sin cambiar nada.</summary>
    [RelayCommand]
    private Task Ensayar() => IntentarAsync(async () => await Ventana.PreguntarAsync(new DialogoRestaurar(P, Ventana, await Hacer(P.Copias.ListarConocidas), hayDatos: true, soloComprobar: true)));

    [RelayCommand]
    private Task Exportar() => IntentarAsync(async () =>
    {
        if (await Ventana.Archivos.GuardarComoAsync("Exportar todo", $"{P.Edicion.NombrePrograma} {Hoy:yyyy-MM-dd}.zip", "ZIP", "zip") is not { } ruta) return;
        await Hacer(() => P.Exportacion.Todo(ruta));
        Ventana.Avisar("Exportado. No va cifrado: guárdalo en un sitio seguro.");
    });

    private async Task CopiarAsync(string? otraCarpeta)
    {
        var r = await Hacer(() => P.Copias.Hacer(OrigenCopia.Manual, otraCarpeta));
        await LeerAsync();
        Problemas = [.. r.Problemas, .. r.SoloEnEsteDisco && r.Correcta ? ["La copia está en el mismo disco que tus datos: si se rompe, lo pierdes todo. Añade un USB."] : Array.Empty<string>()];
        if (r.Correcta) Ventana.Avisar("Copia hecha y comprobada");
    }

    private static string Contar(CopiaRealizada? ultima, CopiaRealizada? fuera, IReadOnlyList<FilaDestino> destinos)
    {
        if (ultima?.TerminadaEn is not { } cuando) return "Aún no has hecho ninguna copia.";
        if (destinos.Count == 0 || ultima.IniciadaEn == fuera?.IniciadaEn) return $"Última copia comprobada: {Formato.FechaHora(cuando)} ({Math.Max(1, (ultima.Tamano ?? 0) / 1024):#,##0} KB)";
        var salio = fuera?.TerminadaEn is { } antes ? $"En {destinos.FirstOrDefault(d => d.D.Id == fuera.DestinoId)?.D.Nombre ?? "tu USB"}, la última es del {Formato.FechaHora(antes)}." : "Fuera de él aún no hay ninguna.";
        return $"La última copia, del {Formato.FechaHora(cuando)}, está solo en este ordenador. {salio}";
    }

    private async Task LeerAsync()
    {
        var (ultima, fuera, frecuencia, destinos) = await Hacer(() => (P.Bd.Leer(s => s.Copias.UltimaVerificada()), P.Bd.Leer(s => s.Copias.UltimaEnDestino()), P.Configuracion.Preferencia(p => p.FrecuenciaCopia), P.Copias.Destinos().Where(d => d.Activo).Select(d => new FilaDestino(d, P.Copias.Localizar(d))).ToList()));
        _leyendo = true;
        Ultima = Contar(ultima, fuera, destinos);
        Frecuencia = Frecuencias.First(f => f.Valor == frecuencia);
        Destinos = destinos;
        Hojas.Leer();
        _leyendo = false;
    }
}

public sealed record FilaCopia(ResumenCopia R)
{
    public string Fecha => Formato.FechaHora(R.Manifiesto.CreadaEn);
    public string Detalle => $"{Formato.Plural(R.Manifiesto.Facturas, "factura", "facturas")}{(R.Manifiesto.UltimosNumeros.Count > 0 ? $" · la última, {string.Join(" y ", R.Manifiesto.UltimosNumeros)}" : "")} · versión {R.Manifiesto.Version}";
}

/// <summary>Recuperar los datos de una copia: elegirla, ver qué lleva, escribir la clave y confirmar.</summary>
public sealed partial class DialogoRestaurar(Programa programa, IAnfitrion ventana, IReadOnlyList<ResumenCopia> conocidas, bool hayDatos, bool soloComprobar = false) : Dialogo<bool>(programa, ventana)
{
    private const string Palabra = "RESTAURAR";

    public override string Titulo => soloComprobar ? "Comprobar que una copia se puede abrir" : "Recuperar mis datos de una copia";

    public override double Ancho => 680;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayLista))]
    public partial IReadOnlyList<FilaCopia> Copias { get; set; } = [.. conocidas.Select(c => new FilaCopia(c))];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayElegida))]
    [NotifyCanExecuteChangedFor(nameof(SeguirCommand))]
    public partial FilaCopia? Elegida { get; set; } = conocidas.Count > 0 ? new FilaCopia(conocidas[0]) : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AyudaClave))]
    [NotifyCanExecuteChangedFor(nameof(SeguirCommand))]
    public partial string Clave { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SeguirCommand))]
    public partial string Confirmacion { get; set; } = "";

    [ObservableProperty]
    public partial string Correcto { get; set; } = "";

    public bool HayLista => Copias.Count > 0;
    public bool HayElegida => Elegida is not null;

    /// <summary>Sustituir datos que ya hay es de las pocas cosas que piden escribir una palabra.</summary>
    public bool PideConfirmar => hayDatos && !soloComprobar;
    public string Boton => soloComprobar ? "Comprobar" : "Recuperar mis datos";
    public string AyudaClave => Clave.Trim().Length == 0 ? "Está en tu hoja de recuperación. Da igual con guiones o sin ellos." : ClaveRecuperacion.EsValida(Clave) ? "La clave está bien escrita." : ClaveRecuperacion.Limpiar(Clave).Length >= ClaveRecuperacion.Longitud ? "Hay alguna letra mal: vuelve a mirarla en la hoja." : "";

    private bool SePuede => Elegida is not null && ClaveRecuperacion.EsValida(Clave) && (!PideConfirmar || Confirmacion.Trim().Equals(Palabra, StringComparison.OrdinalIgnoreCase));

    [RelayCommand]
    private Task ElegirArchivo() => IntentarAsync(async () =>
    {
        if (await Ventana.Archivos.ElegirArchivoAsync("Elige la copia", "Copia de FactuDesk", "copia") is not { } ruta) return;
        var una = await Hacer(() => ServicioCopias.Leer(ruta));
        Copias = [new FilaCopia(una)];
        Elegida = Copias[0];
    });

    [RelayCommand]
    private Task ElegirCarpeta() => IntentarAsync(async () =>
    {
        if (await Ventana.Archivos.ElegirCarpetaAsync("Elige el USB o la carpeta donde están tus copias") is not { } carpeta) return;
        var lista = await Hacer(() => ServicioCopias.Listar(carpeta));
        if (lista.Count == 0) throw new CopiaException("Ahí no hay ninguna copia de FactuDesk. Prueba con otra carpeta.");
        Copias = [.. lista.Select(c => new FilaCopia(c))];
        Elegida = Copias[0]; // La más reciente
    });

    [RelayCommand(CanExecute = nameof(SePuede))]
    private Task Seguir() => IntentarAsync(async () =>
    {
        var (ruta, clave) = (Elegida!.R.Ruta, Clave);
        if (soloComprobar)
        {
            await Hacer(() => P.Copias.Comprobar(ruta, clave));
            Correcto = "Esta copia está entera y se abre con tu hoja. No se ha cambiado nada.";
            return;
        }

        await P.Fondo.SinInterferirAsync(() => P.Restaurar(ruta, clave));
        Responder(true);
    });
}

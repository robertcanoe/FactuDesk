using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Fiscal.Verifactu;

namespace FactuDesk.Escritorio.Modelos;

public sealed partial class ModeloSeguridad(Programa programa, IAnfitrion ventana) : Pagina(programa, ventana)
{
    private bool _leyendo = true;

    public override string Titulo => "Seguridad";

    public override string Ayuda => "seguridad";

    public static IReadOnlyList<Opcion<int>> Esperas { get; } = [new(5, "5 minutos"), new(15, "15 minutos"), new(30, "30 minutos"), new(60, "1 hora")];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoTienePin))]
    public partial bool TienePin { get; set; }

    [ObservableProperty]
    public partial string Pin { get; set; } = "";

    [ObservableProperty]
    public partial string Repetido { get; set; } = "";

    [ObservableProperty]
    public partial Opcion<int>? Espera { get; set; }

    [ObservableProperty]
    public partial string Resultado { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<string> Problemas { get; set; } = [];

    public bool NoTienePin => !TienePin;

    public override Task CargarAsync() => IntentarAsync(async () =>
    {
        var (pin, minutos) = await Hacer(() => (P.Bloqueo.TienePin, P.Configuracion.Preferencia(p => p.MinutosBloqueo)));
        TienePin = pin;
        _leyendo = true;
        Espera = Esperas.FirstOrDefault(e => e.Valor == minutos) ?? Esperas[1];
        _leyendo = false;
    });

    partial void OnEsperaChanged(Opcion<int>? value)
    {
        if (!_leyendo && value is not null) P.Configuracion.Cambiar(p => p.MinutosBloqueo = value.Valor);
    }

    [RelayCommand]
    private Task PonerPin() => IntentarAsync(async () =>
    {
        if (Pin != Repetido) throw new Dominio.ReglaNegocioException("Los dos no coinciden. Escríbelo otra vez.");
        var pin = Pin;
        await Hacer(() => P.Bloqueo.Poner(pin));
        (Pin, Repetido, TienePin) = ("", "", true);
        Ventana.Refrescar();
        Ventana.Avisar("PIN activado. Si lo olvidas, sirve tu hoja de recuperación.");
    });

    [RelayCommand]
    private Task QuitarPin() => IntentarAsync(async () =>
    {
        await Hacer(P.Bloqueo.Quitar);
        TienePin = false;
        Ventana.Refrescar();
        Ventana.Avisar("PIN quitado");
    });

    /// <summary>Repasa que nadie haya cambiado nada por fuera del programa.</summary>
    [RelayCommand]
    private Task Comprobar() => IntentarAsync(async () =>
    {
        (Resultado, Problemas) = ("Comprobando…", []);
        var r = await Hacer(P.Integridad.Comprobar);
        Resultado = r.Correcto ? $"Todo está como debe: {Formato.Plural(r.Facturas, "factura comprobada", "facturas comprobadas")}, con sus PDF y sus registros." : "Hay algo que no cuadra. No sigas facturando y habla con quien te mantiene el programa. Guarda antes una copia.";
        Problemas = r.Problemas;
    });
}

public sealed record Componente(string Nombre, string Licencia);

public sealed partial class ModeloVersion(Programa programa, IAnfitrion ventana) : Pagina(programa, ventana)
{
    public override string Titulo => "Ayuda y versión";

    public override string Ayuda => "";

    public string Version => $"{P.Edicion.NombrePrograma} {P.Edicion.Version}";
    public bool EsDePruebas => P.Edicion.EsDePruebas;
    public string TextoDeclaracion => DeclaracionResponsable.EstaSuscrita(P.Entorno.Productor, P.Entorno.Aeat) ? "La ley obliga a que el programa la lleve dentro. Dice quién lo ha hecho y que cumple la normativa." : "Esta edición es de pruebas: su declaración no está firmada por nadie y no vale para facturar.";

    [ObservableProperty]
    public partial string? VersionNueva { get; set; }

    [ObservableProperty]
    public partial string TextoVersionNueva { get; set; } = "";

    private string? _carpetaVersion;

    public static IReadOnlyList<TemaAyuda> Temas => Escritorio.Ayuda.Temas;

    /// <summary>Programas de otras personas que van dentro, con su licencia. El texto completo está en LICENCIAS.txt.</summary>
    public static IReadOnlyList<Componente> Componentes { get; } =
    [
        new(".NET", "MIT · Microsoft y colaboradores"), new("Avalonia", "MIT · AvaloniaUI OÜ"), new("CommunityToolkit.Mvvm", "MIT · .NET Foundation"), new("SQLite3 Multiple Ciphers", "MIT · Ulrich Telle"), new("QuestPDF", "Licencia Community · QuestPDF"),
        new("PDFium", "BSD y Apache 2.0 · The PDFium Authors"), new("QRCoder", "MIT · Raffael Herrmann"), new("ClosedXML", "MIT · ClosedXML"), new("MailKit y MimeKit", "MIT · .NET Foundation"), new("Velopack", "MIT · Velopack Ltd."),
        new("Inter", "SIL Open Font License 1.1 · The Inter Project"), new("Lato", "SIL Open Font License 1.1 · Łukasz Dziedzic"), new("Lucide", "ISC · Lucide"),
    ];

    [RelayCommand]
    private Task AbrirTema(TemaAyuda tema) => Ventana.PreguntarAsync(new DialogoAyuda(P, Ventana, tema.Clave));

    [RelayCommand]
    private Task VerDeclaracion() => Ventana.PreguntarAsync(new DialogoDeclaracion(P, Ventana));

    [RelayCommand]
    private Task BuscarVersion() => IntentarAsync(async () =>
    {
        if (await Ventana.Archivos.ElegirCarpetaAsync("Elige la carpeta donde está la versión nueva") is not { } carpeta) return;
        (VersionNueva, _carpetaVersion) = (await P.Entorno.Actualizador.BuscarAsync(carpeta), carpeta);
        TextoVersionNueva = VersionNueva is null ? "Ahí no hay ninguna versión más nueva que la tuya." : $"Se va a instalar la versión {VersionNueva}. Antes haremos una copia de seguridad.";
    });

    [RelayCommand]
    private Task InstalarVersion() => IntentarAsync(async () =>
    {
        if (_carpetaVersion is not { } carpeta) return;
        var copia = await Hacer(() => P.Copias.Hacer(Aplicacion.Contratos.OrigenCopia.AntesDeActualizar));
        if (!copia.Correcta) throw new Dominio.ReglaNegocioException("No se ha podido hacer la copia de seguridad, así que no se actualiza. " + string.Join(" ", copia.Problemas));
        await P.Entorno.Actualizador.InstalarAsync(carpeta);
    });

    [RelayCommand]
    private Task GuardarInforme() => IntentarAsync(async () =>
    {
        if (await Ventana.Archivos.GuardarComoAsync("Guardar el informe de errores", $"FactuDesk informe {Hoy:yyyy-MM-dd}.zip", "ZIP", "zip") is not { } ruta) return;
        await Hacer(() =>
        {
            File.Delete(ruta);
            P.Registro.GuardarInforme(ruta);
        });
        Ventana.Avisar("Informe guardado. No lleva nombres, NIF ni facturas.");
    });
}

/// <summary>La declaración responsable, a la vista desde el propio programa, como exige la norma.</summary>
public sealed partial class DialogoDeclaracion(Programa programa, IAnfitrion ventana) : Dialogo<bool>(programa, ventana)
{
    public override string Titulo => "Declaración responsable";

    public override double Ancho => 760;

    public IReadOnlyList<Aplicacion.Documentos.BloqueHoja> Apartados => Hoja.Bloques;

    public string Cabecera => Hoja.Titulo;

    private HojaImprimible Hoja => DeclaracionResponsable.Hoja(P.Entorno.Productor, P.Entorno.Aeat);

    [RelayCommand]
    private Task GuardarPdf() => IntentarAsync(async () =>
    {
        if (await Ventana.Archivos.GuardarComoAsync("Guardar la declaración", $"Declaración responsable {P.Edicion.NombrePrograma} {P.Edicion.Version}.pdf", "PDF", "pdf") is not { } ruta) return;
        await Hacer(() => File.WriteAllBytes(ruta, P.Pdf.Generar(Hoja)));
        Ventana.Avisar("Guardada");
    });

    [RelayCommand]
    private Task Imprimir() => IntentarAsync(async () => await Ventana.PreguntarAsync(new DialogoImprimir(P, Ventana, "Declaración responsable", await Hacer(() => P.Pdf.Generar(Hoja)))));
}

/// <summary>Ayuda de la pantalla en la que se está (F1).</summary>
public sealed partial class DialogoAyuda : Dialogo<bool>
{
    public DialogoAyuda(Programa programa, IAnfitrion ventana, string clave) : base(programa, ventana) => Tema = Escritorio.Ayuda.De(clave);

    public override string Titulo => Tema.Titulo;

    public override double Ancho => 620;

    public override bool EsPanel => true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Titulo))]
    public partial TemaAyuda Tema { get; set; }

    public static IReadOnlyList<TemaAyuda> Otros => Escritorio.Ayuda.Temas;

    [RelayCommand]
    private void Ver(TemaAyuda tema) => Tema = tema;
}

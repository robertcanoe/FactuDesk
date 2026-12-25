using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Aplicacion.Seguridad;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Impuestos;
using FactuDesk.Dominio.Series;
using FactuDesk.Escritorio.Sistema;

namespace FactuDesk.Escritorio.Modelos;

/// <summary>Una línea de Configuración. Enseña cómo está, no solo cómo se llama.</summary>
public sealed record FilaConfiguracion(string Nombre, string Icono, string Situacion, bool Ojo, Func<Pagina> Abrir)
{
    public Avalonia.Media.Geometry? Dibujo => Etiqueta.Recurso<Avalonia.Media.Geometry>("Icono." + Icono);
}

public sealed partial class ModeloConfiguracion(Programa programa, IAnfitrion ventana) : Pagina(programa, ventana)
{
    public override string Titulo => "Configuración";

    public override string Ayuda => "configuracion";

    [ObservableProperty]
    public partial IReadOnlyList<FilaConfiguracion> Filas { get; set; } = [];

    public override Task CargarAsync() => IntentarAsync(async () => Filas = await Hacer(Leer));

    [RelayCommand]
    private Task Abrir(FilaConfiguracion? fila) => fila is null ? Task.CompletedTask : Ventana.IrAsync(fila.Abrir());

    private List<FilaConfiguracion> Leer()
    {
        var hacienda = P.Hacienda.Situacion();
        var perfil = P.Configuracion.Perfil();
        var cuenta = P.Correo.Cuenta();
        var (destinos, frecuencia) = P.Bd.Leer(s => (s.Copias.Destinos().Where(d => d.Activo).ToList(), s.Preferencias().FrecuenciaCopia));
        var ultima = P.Bd.Leer(s => destinos.Count == 0 ? s.Copias.UltimaVerificada() : s.Copias.UltimaEnDestino());
        var dias = ultima?.TerminadaEn is { } t ? (int)(P.Reloj.Ahora - t).TotalDays : -1;
        var malCopias = dias is < 0 or >= 7 || frecuencia == FrecuenciaCopia.Nunca || destinos.Count == 0;
        var copias = dias < 0 ? "Aún no hay ninguna" : $"Última {(dias == 0 ? "hoy" : dias == 1 ? "ayer" : $"hace {dias} días")}{(destinos.Count == 0 ? " · solo en este ordenador" : $" · {string.Join(", ", destinos.Select(d => d.Nombre))}")}";
        var certificado = !hacienda.CertificadoElegido ? "Falta elegir el certificado" : hacienda.Certificado is not { } c ? "No encontramos tu certificado" : c.Caducado(Hoy) ? $"Certificado caducado el {Formato.Fecha(c.CaducaEl)}" : $"Certificado hasta el {Formato.Fecha(c.CaducaEl)}";
        List<string> quedan = [];
        if (hacienda.PorResolver.Count > 0) quedan.Add($"{hacienda.PorResolver.Count} por revisar");
        if (hacienda.Pendientes > 0) quedan.Add($"{hacienda.Pendientes} por comunicar");
        var comunicado = quedan.Count > 0 ? string.Join(" · ", quedan) : "Todo comunicado";
        return
        [
            new("Mis datos", "Persona", "Nombre, NIF, dirección, logotipo, IBAN y texto al pie", false, () => new ModeloMisDatos(P, Ventana)),
            new("Impuestos", "Euro", $"{(perfil.PorcentajeRetencion(Hoy.Year) is var r and > 0 ? $"Retención del {Porcentaje.Texto(r)}" : "Sin retención")}{(perfil.DudasParaElAsesor.Count > 0 ? $" · {Formato.Plural(perfil.DudasParaElAsesor.Count, "duda", "dudas")} para tu asesor" : "")}", perfil.DudasParaElAsesor.Count > 0, () => new ModeloImpuestos(P, Ventana)),
            new("Numeración", "Lista", $"Próxima factura: {P.Configuracion.ProximoNumero(UsoSerie.Factura)}", false, () => new ModeloNumeracion(P, Ventana)),
            new("Formas de pago", "Cobro", string.Join(", ", P.Configuracion.FormasPago().Select(f => f.Nombre)), false, () => new ModeloFormasPago(P, Ventana)),
            new("Hacienda", "Hacienda", $"{certificado} · {comunicado}", hacienda.PorResolver.Count > 0 || !hacienda.CertificadoElegido || hacienda.Certificado?.Caducado(Hoy) != false, () => new ModeloHacienda(P, Ventana)),
            new("Correo", "Correo", cuenta is null ? "Sin configurar. Puedes enviar desde tu programa de correo" : cuenta.RemitenteEmail, false, () => new ModeloCorreo(P, Ventana)),
            new("Copias de seguridad", "Usb", copias, malCopias, () => new ModeloCopias(P, Ventana)),
            new("Seguridad", "Escudo", P.Bloqueo.TienePin ? $"PIN activado · Se bloquea a los {P.Configuracion.Preferencia(p => p.MinutosBloqueo)} minutos" : "Sin PIN. Los datos van cifrados", false, () => new ModeloSeguridad(P, Ventana)),
            new("Historial", "Historial", "Qué se ha hecho y cuándo", false, () => new ModeloHistorial(P, Ventana)),
            new("Ayuda y versión", "Ayuda", $"Versión {P.Edicion.Version} · Declaración responsable", false, () => new ModeloVersion(P, Ventana)),
        ];
    }
}

/// <summary>Los datos que salen en las facturas. Los usan esta pantalla y el asistente inicial.</summary>
public sealed partial class EditorEmisor : Apartado
{
    private readonly IArchivos _archivos;
    private readonly DatosEmisor _original;
    private readonly bool _creado;
    private string _pieAutomatico;

    public EditorEmisor(Modelo dueno, IArchivos archivos, DatosEmisor? datos, bool tieneLocal) : base(dueno)
    {
        _archivos = archivos;
        _original = datos ?? new DatosEmisor();
        NombreFiscal = _original.NombreFiscal;
        NombreComercial = _original.NombreComercial ?? "";
        Nif = _original.Nif;
        Direccion = _original.Direccion;
        CodigoPostal = _original.CodigoPostal;
        Localidad = _original.Localidad;
        Provincia = _original.Provincia;
        Telefono = _original.Telefono ?? "";
        Email = _original.Email ?? "";
        Web = _original.Web ?? "";
        Iban = Dominio.Identificadores.Iban.Agrupar(_original.Iban);
        Logo = _original.Logo;
        LogoMime = _original.LogoMime;
        TieneLocal = tieneLocal;
        _pieAutomatico = Proponer();
        TextoPie = datos is null ? _pieAutomatico : _original.TextoPie ?? "";
        _creado = true;
    }

    public static IReadOnlyList<string> Provincias => Territorio.Provincias;

    [ObservableProperty]
    public partial string NombreFiscal { get; set; }

    [ObservableProperty]
    public partial string NombreComercial { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NifMal))]
    public partial string Nif { get; set; }

    [ObservableProperty]
    public partial string Direccion { get; set; }

    [ObservableProperty]
    public partial string CodigoPostal { get; set; }

    [ObservableProperty]
    public partial string Localidad { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoCubierto))]
    public partial string? Provincia { get; set; }

    [ObservableProperty]
    public partial string Telefono { get; set; }

    [ObservableProperty]
    public partial string Email { get; set; }

    [ObservableProperty]
    public partial string Web { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IbanMal))]
    public partial string Iban { get; set; }

    [ObservableProperty]
    public partial string TextoPie { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayLogo), nameof(VistaLogo))]
    public partial byte[]? Logo { get; set; }

    public string? LogoMime { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoTieneLocal))]
    public partial bool TieneLocal { get; set; }

    public bool NoTieneLocal { get => !TieneLocal; set => TieneLocal = !value; }
    public bool NifMal => Nif.Trim().Length >= 9 && !Dominio.Identificadores.Nif.EsValido(Nif);
    public bool IbanMal => Iban.Trim().Length >= 15 && !Dominio.Identificadores.Iban.EsValido(Iban);
    public string? NoCubierto => Territorio.NoCubierto(Provincia ?? "");
    public bool HayLogo => Logo is not null;
    public Avalonia.Media.Imaging.Bitmap? VistaLogo => Logo is null ? null : new(new MemoryStream(Logo));

    public DatosEmisor Leer() => _original with
    {
        NombreFiscal = NombreFiscal,
        NombreComercial = NombreComercial,
        Nif = Nif,
        Direccion = Direccion,
        CodigoPostal = CodigoPostal,
        Localidad = Localidad,
        Provincia = Provincia ?? "",
        Telefono = Telefono,
        Email = Email,
        Web = Web,
        Iban = Iban,
        TextoPie = TextoPie,
        Logo = Logo,
        LogoMime = LogoMime,
    };

    [RelayCommand]
    private Task ElegirLogo() => IntentarAsync(async () =>
    {
        if (await _archivos.ElegirArchivoAsync("Elige tu logotipo", "Imagen", "png", "jpg", "jpeg") is not { } ruta) return;
        var (contenido, mime) = await Task.Run(() => Imagenes.PrepararLogo(ruta, ServicioConfiguracion.AnchoMaximoLogo));
        LogoMime = mime;
        Logo = contenido;
    });

    [RelayCommand]
    private void QuitarLogo() => (LogoMime, Logo) = (null, null);

    partial void OnCodigoPostalChanged(string value)
    {
        if (_creado && Territorio.DeCodigoPostal(value) is { } provincia) Provincia = provincia;
    }

    partial void OnNombreFiscalChanged(string value) => RehacerPie();

    partial void OnEmailChanged(string value) => RehacerPie();

    partial void OnTieneLocalChanged(bool value) => RehacerPie();

    partial void OnProvinciaChanged(string? value) => RehacerPie();

    [RelayCommand]
    private void PieRecomendado() => TextoPie = _pieAutomatico = Proponer();

    /// <summary>El texto legal del pie se va completando solo, mientras no se haya cambiado a mano.</summary>
    private void RehacerPie()
    {
        if (!_creado) return;
        var nuevo = Proponer();
        if (TextoPie == _pieAutomatico) TextoPie = nuevo;
        _pieAutomatico = nuevo;
    }

    private string Proponer() => TextoAlPie.Proponer(NombreFiscal.Trim().Length == 0 ? "(tu nombre)" : NombreFiscal.Trim(), Email.Trim(), TieneLocal || !Territorio.EsAndalucia(Provincia ?? ""));
}

public sealed partial class ModeloMisDatos : Pagina
{
    public ModeloMisDatos(Programa programa, IAnfitrion ventana) : base(programa, ventana) => Datos = new EditorEmisor(this, ventana.Archivos, programa.Configuracion.Emisor(), programa.Configuracion.Perfil().TieneLocal);

    public override string Titulo => "Mis datos";

    public override string Ayuda => "configuracion";

    public EditorEmisor Datos { get; }

    [RelayCommand]
    private Task Guardar() => IntentarAsync(async () =>
    {
        var datos = Datos.Leer();
        var local = Datos.TieneLocal;
        await Hacer(() =>
        {
            P.Configuracion.GuardarEmisor(datos);
            if (P.Configuracion.Perfil() is var perfil && perfil.TieneLocal != local) P.Configuracion.GuardarPerfil(perfil with { TieneLocal = local });
        });
        Ventana.Refrescar();
        Ventana.Avisar("Guardado. Se usará en las próximas facturas; las ya emitidas no cambian.");
        await Ventana.VolverAsync();
    });
}

public sealed partial class FilaTratamiento(Programa programa, TratamientoFiscal t, bool visible, Action<string> avisar) : ObservableObject
{
    public string Nombre => t.Nombre;

    public string Detalle => t.Mencion ?? "";

    [ObservableProperty]
    public partial bool Visible { get; set; } = visible;

    partial void OnVisibleChanged(bool value)
    {
        try
        {
            programa.Configuracion.MostrarTratamiento(t.Id, value);
        }
        catch (Dominio.ReglaNegocioException e)
        {
            avisar(e.Message);
            Avalonia.Threading.Dispatcher.UIThread.Post(() => Visible = !value);
        }
    }
}

/// <summary>Cómo tributa. Preguntas, no claves. Las usan esta pantalla y el asistente inicial.</summary>
public sealed partial class EditorPerfil : Apartado
{
    private readonly PerfilFiscal _original;
    private readonly int _anioActual;

    public EditorPerfil(Modelo dueno, PerfilFiscal perfil, IReadOnlyList<TratamientoFiscal> tratamientos, int anioActual, bool estrenar) : base(dueno)
    {
        _original = perfil;
        _anioActual = anioActual;
        Tratamientos = [.. tratamientos.Where(t => t.Visible || t.Codigo == perfil.TratamientoHabitual)];
        Actividad = Epigrafes.Obtener(perfil.Actividad, perfil.Epigrafe);
        TextoActividad = Actividad?.Descripcion ?? "";
        Retencion = estrenar ? null : Retenciones.First(r => r.Valor == perfil.Retencion);
        AnioInicio = perfil.AnioInicio;
        SinActividadPrevia = perfil.SinActividadPrevia;
        Regimen = Regimenes.First(r => r.Valor == perfil.RegimenIva);
        Habitual = Tratamientos.FirstOrDefault(t => t.Codigo == perfil.TratamientoHabitual) ?? Tratamientos[0];
        NoSeRetencion = perfil.DudasParaElAsesor.Contains(DudaRetencion);
        NoSeRegimen = perfil.DudasParaElAsesor.Contains(DudaRegimen);
        NoSeIva = perfil.DudasParaElAsesor.Contains(DudaIva);
    }

    private const string DudaRetencion = "¿Mis clientes me tienen que retener IRPF? ¿Qué porcentaje?";
    private const string DudaRegimen = "¿Estoy en algún régimen especial de IVA?";
    private const string DudaIva = "¿Qué IVA lleva mi trabajo? ¿Está exento?";

    public static IReadOnlyList<Opcion<ClaseRetencion>> Retenciones { get; } =
    [
        new(ClaseRetencion.Profesional, "Sí: soy profesional (diseño, asesoría, formación, arte…)"), new(ClaseRetencion.Modulos, "Sí, el 1 %: estoy en módulos (albañilería, fontanería, transporte…)"),
        new(ClaseRetencion.Agricola, "Sí, el 2 %: agricultura o ganadería"), new(ClaseRetencion.Ninguna, "No me retienen (comercio, talleres, la mayoría de las empresas)"),
    ];

    public static IReadOnlyList<Opcion<RegimenIva>> Regimenes { get; } =
    [
        new(RegimenIva.General, "No, o no me ha dicho nada. Es lo normal"), new(RegimenIva.Simplificado, "Sí: módulos (régimen simplificado)"), new(RegimenIva.NoCubierto, "Sí: recargo de equivalencia, criterio de caja, bienes usados, agencias de viajes u otro"),
    ];

    public IReadOnlyList<TratamientoFiscal> Tratamientos { get; }

    [ObservableProperty]
    public partial string TextoActividad { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoEpigrafe))]
    public partial Epigrafe? Actividad { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreguntaInicio), nameof(Resultado))]
    public partial Opcion<ClaseRetencion>? Retencion { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Resultado))]
    public partial decimal? AnioInicio { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Resultado))]
    public partial bool SinActividadPrevia { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoCubierto))]
    public partial Opcion<RegimenIva> Regimen { get; set; }

    [ObservableProperty]
    public partial TratamientoFiscal? Habitual { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Resultado))]
    public partial bool NoSeRetencion { get; set; }

    [ObservableProperty]
    public partial bool NoSeRegimen { get; set; }

    [ObservableProperty]
    public partial bool NoSeIva { get; set; }

    public bool PreguntaInicio => Retencion?.Valor == ClaseRetencion.Profesional;
    public bool NoCubierto => Regimen.Valor == RegimenIva.NoCubierto;
    public string TextoEpigrafe => Actividad is { } a ? $"Actividad {a.Clase.ToLowerInvariant()}, epígrafe {(a.Numero.Length == 0 ? "sin número" : a.Numero)}" : "Si no la encuentras, déjala en blanco y pregúntale a tu asesor el epígrafe del IAE.";
    public string Resultado => Retencion is null ? "" : Leer(false).PorcentajeRetencion(_anioActual) is var p and > 0
        ? $"A tus clientes que retienen, el programa les pondrá un {Porcentaje.Texto(p)}.{(Leer(false).EnPeriodoDeInicio(_anioActual) ? $" Es la de inicio de actividad: en {(int)AnioInicio! + 3} pasará sola al 15\u00A0%." : "")}" : "Tus facturas no llevarán retención.";

    public PerfilFiscal Leer(bool tieneLocal) => _original with
    {
        Actividad = Actividad?.Codigo,
        Epigrafe = Actividad?.Numero,
        Retencion = Retencion?.Valor ?? ClaseRetencion.Profesional,
        AnioInicio = PreguntaInicio ? (int?)AnioInicio : null,
        SinActividadPrevia = SinActividadPrevia,
        RegimenIva = Regimen.Valor,
        TratamientoHabitual = Habitual?.Codigo ?? "IVA_21",
        TieneLocal = tieneLocal,
        DudasParaElAsesor = [.. new[] { NoSeRetencion ? DudaRetencion : null, NoSeRegimen ? DudaRegimen : null, NoSeIva ? DudaIva : null }.OfType<string>()],
    };

    public static Func<string?, CancellationToken, Task<IEnumerable<object>>> Sugerencias => BuscarActividadAsync;

    private static Task<IEnumerable<object>> BuscarActividadAsync(string? texto, CancellationToken cancelacion) => Task.FromResult<IEnumerable<object>>(texto is { Length: >= 3 } ? Epigrafes.Buscar(texto, 12) : []);

    partial void OnActividadChanged(Epigrafe? value)
    {
        // La actividad ya dice casi siempre si hay retención. Se propone; la persona decide.
        if (value is not null && Retencion is null) Retencion = Retenciones.First(r => r.Valor == value.RetencionHabitual);
    }
}

public sealed partial class ModeloImpuestos : Pagina
{
    public ModeloImpuestos(Programa programa, IAnfitrion ventana) : base(programa, ventana)
    {
        var todos = programa.Configuracion.Tratamientos().Where(t => t.VigenteEn(Hoy)).ToList();
        Perfil = new EditorPerfil(this, programa.Configuracion.Perfil(), todos, Hoy.Year, estrenar: false);
        Tratamientos = [.. todos.Select(t => new FilaTratamiento(programa, t, t.Visible, m => Error = m))];
    }

    public override string Titulo => "Impuestos";

    public override string Ayuda => "impuestos";

    public EditorPerfil Perfil { get; }

    public IReadOnlyList<FilaTratamiento> Tratamientos { get; }

    [RelayCommand]
    private Task Guardar() => IntentarAsync(async () =>
    {
        var perfil = Perfil.Leer(P.Configuracion.Perfil().TieneLocal);
        await Hacer(() => P.Configuracion.GuardarPerfil(perfil));
        Ventana.Avisar("Guardado. Se aplicará a las facturas nuevas.");
        await Ventana.VolverAsync();
    });
}

public sealed record FilaSerie(Serie S)
{
    public string Uso => S.Uso switch { UsoSerie.Factura => "Facturas", UsoSerie.Rectificativa => "Facturas rectificativas", _ => "Presupuestos" };
    public string Nombre => S.Codigo;
    public string Siguiente => S.Siguiente;
    public string Situacion => S.Predeterminada ? "Habitual" : S.Activa ? "" : "Retirada";
    public bool SePuedeMarcar => S is { Predeterminada: false, Activa: true };
    public bool SePuedeRetirar => S is { Predeterminada: false, Activa: true };
    public bool SePuedeRecuperar => !S.Activa;
}

public sealed partial class ModeloNumeracion(Programa programa, IAnfitrion ventana) : Pagina(programa, ventana)
{
    public override string Titulo => "Numeración";

    public override string Ayuda => "numeracion";

    [ObservableProperty]
    public partial IReadOnlyList<FilaSerie> Series { get; set; } = [];

    [ObservableProperty]
    public partial bool Creando { get; set; }

    [ObservableProperty]
    public partial Opcion<UsoSerie>? Uso { get; set; } = Usos[0];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Muestra))]
    public partial string Prefijo { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Muestra))]
    public partial decimal? Primero { get; set; } = 1;

    public static IReadOnlyList<Opcion<UsoSerie>> Usos { get; } = [new(UsoSerie.Factura, "Facturas"), new(UsoSerie.Rectificativa, "Facturas rectificativas"), new(UsoSerie.Presupuesto, "Presupuestos")];

    public string Muestra => Serie.PrefijoValido(Prefijo.Trim().ToUpperInvariant()) && Primero is >= 1 and <= 999_999 ? "La primera será la " + new Serie { Codigo = Serie.ComponerCodigo(Prefijo.Trim().ToUpperInvariant(), Hoy.Year), SiguienteNumero = (int)Primero }.Siguiente : "";

    public override Task CargarAsync() => IntentarAsync(LeerAsync);

    [RelayCommand]
    private void Nueva() => Creando = true;

    [RelayCommand]
    private Task Crear() => IntentarAsync(async () =>
    {
        var (uso, prefijo, primero) = (Uso!.Valor, Prefijo, (int)(Primero ?? 0));
        await Hacer(() => P.Configuracion.CrearSerie(uso, prefijo, primero));
        (Creando, Prefijo, Primero) = (false, "", 1);
        await LeerAsync();
    });

    [RelayCommand]
    private Task Marcar(FilaSerie f) => CambiarAsync(() => P.Configuracion.CambiarSerie(f.S.Id, predeterminada: true, activa: true));

    [RelayCommand]
    private Task Retirar(FilaSerie f) => CambiarAsync(() => P.Configuracion.CambiarSerie(f.S.Id, predeterminada: false, activa: false));

    [RelayCommand]
    private Task Recuperar(FilaSerie f) => CambiarAsync(() => P.Configuracion.CambiarSerie(f.S.Id, predeterminada: false, activa: true));

    private Task CambiarAsync(Action cambio) => IntentarAsync(async () =>
    {
        await Hacer(cambio);
        await LeerAsync();
    });

    private async Task LeerAsync() => Series = [.. (await Hacer(P.Configuracion.Series)).OrderByDescending(s => s.Ejercicio).ThenBy(s => s.Uso).ThenByDescending(s => s.Predeterminada).Select(s => new FilaSerie(s))];
}

public sealed partial class FilaFormaPago(FormaPago f, bool habitual) : ObservableObject
{
    public FormaPago Original => f;

    [ObservableProperty]
    public partial string Nombre { get; set; } = f.Nombre;

    [ObservableProperty]
    public partial string TextoFactura { get; set; } = f.TextoFactura;

    [ObservableProperty]
    public partial decimal? Dias { get; set; } = f.DiasVencimiento;

    [ObservableProperty]
    public partial bool MuestraIban { get; set; } = f.MuestraIban;

    [ObservableProperty]
    public partial bool Activa { get; set; } = f.Activa;

    [ObservableProperty]
    public partial bool Habitual { get; set; } = habitual;

    public FormaPago Leer() => f with { Nombre = Nombre, TextoFactura = TextoFactura, DiasVencimiento = (int)Math.Clamp(Dias ?? 0, 0, 366), MuestraIban = MuestraIban, Activa = Activa };
}

public sealed partial class ModeloFormasPago(Programa programa, IAnfitrion ventana) : Pagina(programa, ventana)
{
    public override string Titulo => "Formas de pago";

    public override string Ayuda => "configuracion";

    public ObservableCollection<FilaFormaPago> Formas { get; } = [];

    [ObservableProperty]
    public partial decimal? DiasPresupuesto { get; set; }

    public override Task CargarAsync() => IntentarAsync(async () =>
    {
        var (formas, habitual, dias) = await Hacer(() => (P.Configuracion.FormasPago(soloActivas: false), P.Configuracion.Preferencia(p => p.FormaPagoHabitual), P.Configuracion.Preferencia(p => p.DiasValidezPresupuesto)));
        Formas.Clear();
        foreach (var f in formas) Formas.Add(new FilaFormaPago(f, f.Id == habitual));
        DiasPresupuesto = dias;
    });

    [RelayCommand]
    private void Anadir() => Formas.Add(new FilaFormaPago(new FormaPago { Orden = Formas.Count + 1 }, false));

    [RelayCommand]
    private Task Guardar() => IntentarAsync(async () =>
    {
        var formas = Formas.Where(f => f.Nombre.Trim().Length > 0 || f.Original.Id != 0).ToList();
        var habitual = formas.FirstOrDefault(f => f.Habitual) ?? throw new Dominio.ReglaNegocioException("Marca cuál es la habitual.");
        if (!habitual.Activa) throw new Dominio.ReglaNegocioException("La forma de pago habitual tiene que estar en uso.");
        var dias = (int)Math.Clamp(DiasPresupuesto ?? 30, 1, 365);
        await Hacer(() =>
        {
            P.Configuracion.Cambiar(p => (p.FormaPagoHabitual, p.DiasValidezPresupuesto) = (habitual.Original.Id == 0 ? p.FormaPagoHabitual : habitual.Original.Id, dias));
            foreach (var f in formas) P.Configuracion.GuardarFormaPago(f.Leer());
            if (habitual.Original.Id == 0 && P.Configuracion.FormasPago().FirstOrDefault(f => f.Nombre == habitual.Nombre.Trim()) is { } creada) P.Configuracion.Cambiar(p => p.FormaPagoHabitual = creada.Id);
        });
        Ventana.Avisar("Guardado");
        await Ventana.VolverAsync();
    });
}

public sealed record FilaEvento(string Cuando, string Texto);

/// <summary>Registro voluntario de lo que se hace. No es una obligación de VERI*FACTU: sirve para aclarar dudas.</summary>
public sealed partial class ModeloHistorial(Programa programa, IAnfitrion ventana) : Pagina(programa, ventana)
{
    private int _limite = 200;

    public override string Titulo => "Historial";

    public override string Ayuda => "configuracion";

    [ObservableProperty]
    public partial IReadOnlyList<FilaEvento> Eventos { get; set; } = [];

    [ObservableProperty]
    public partial bool HayMas { get; set; }

    public override Task CargarAsync() => IntentarAsync(async () =>
    {
        var limite = _limite;
        var lista = await Hacer(() => P.Bd.Leer(s => s.Auditoria.Listar(null, null, limite).Select(e => new FilaEvento(Formato.FechaHora(e.OcurridoEn), Texto(s, e))).ToList()));
        HayMas = lista.Count == limite;
        Eventos = lista;
    });

    [RelayCommand]
    private Task VerMas()
    {
        _limite += 500;
        return CargarAsync();
    }

    private static string Texto(ISesion s, EventoAuditoria e)
    {
        var de = e.EntidadId is not { } id ? "" : e.Entidad switch
        {
            "factura" => s.Facturas.Obtener(id)?.NumSerie is { } n ? $" · {n}" : "",
            "presupuesto" => s.Presupuestos.Obtener(id)?.NumSerie is { } n ? $" · {n}" : "",
            "cliente" => s.Clientes.Obtener(id)?.Nombre is { } n ? $" · {n}" : "",
            _ => "",
        };
        return (Nombre(e.Tipo) ?? ModeloInicio.Mayuscula(e.Tipo.Replace('_', ' ').ToLowerInvariant())) + de;
    }

    internal static string? Nombre(string tipo) => tipo switch
    {
        "BORRADOR_DESCARTADO" => "Borrador descartado",
        "BORRADOR_RECUPERADO" => "Borrador recuperado",
        "CADENA_CON_DUDAS" => "Se empezó una serie de registros nueva por seguridad",
        "CLAVE_DE_RECUPERACION_CAMBIADA" => "Hoja de recuperación nueva",
        "CLIENTE_ACEPTA_CORREO" => "El cliente acepta facturas por correo",
        "CLIENTE_ARCHIVADO" => "Cliente archivado",
        "CLIENTE_BLOQUEADO" => "Cliente bloqueado a petición suya",
        "CLIENTE_CAMBIADO" => "Ficha de cliente cambiada",
        "CLIENTE_CREADO" => "Cliente nuevo",
        "CLIENTE_ELIMINADO" => "Cliente borrado",
        "CLIENTE_RECUPERADO" => "Cliente recuperado",
        "COBRO_ANULADO" => "Cobro anulado",
        "COBRO_REGISTRADO" => "Cobro registrado",
        "COPIA_RESTAURADA" => "Copia de seguridad restaurada",
        "CORRECCION_PREPARADA" => "Corrección preparada",
        "CORREO_CONFIGURADO" => "Correo configurado",
        "CORREO_ENVIADO" => "Correo enviado",
        "CORREO_DUDOSO" => "Correo interrumpido: no se sabe si llegó",
        "CORREO_FALLIDO" => "No se pudo enviar un correo",
        "DATOS_CREADOS" => "Primer uso del programa",
        "DATOS_EMISOR_CAMBIADOS" => "Cambio en mis datos",
        "DESTINO_DE_COPIA_AÑADIDO" => "Nuevo sitio para las copias",
        "DESTINO_DE_COPIA_QUITADO" => "Se quita un sitio para las copias",
        "DEVOLUCION_REGISTRADA" => "Devolución registrada",
        "DUPLICADO_GENERADO" => "Duplicado generado",
        "ENVIO_A_HACIENDA" => "Comunicación con Hacienda",
        "FACTURA_ANULADA" => "Factura anulada",
        "FACTURA_COMUNICADA_DE_NUEVO" => "Factura comunicada de nuevo",
        "FACTURA_DE_OTRO_PROGRAMA" => "Factura traída de otro programa",
        "FACTURA_EMITIDA" => "Factura emitida",
        "FACTURA_RECUPERADA" => "Factura recuperada tras restaurar",
        "INSTALACION_ABIERTA" => "Serie de registros iniciada",
        "NUMERACION_PREPARADA" => "Numeración preparada",
        "PDF_ADJUNTADO" => "PDF adjuntado a una factura recuperada",
        "PERFIL_FISCAL_CAMBIADO" => "Cambio en los impuestos",
        "PIN_ACTIVADO" => "PIN activado",
        "PIN_FALLADO" => "PIN equivocado varias veces",
        "PIN_QUITADO" => "PIN quitado",
        "PRESUPUESTO_ACEPTADO" => "Presupuesto aceptado",
        "PRESUPUESTO_A_FACTURA" => "Factura hecha desde un presupuesto",
        "PRESUPUESTO_DESCARTADO" => "Presupuesto descartado",
        "PRESUPUESTO_ENTREGADO" => "Presupuesto entregado",
        "PRESUPUESTO_REABIERTO" => "Presupuesto reabierto",
        "PRESUPUESTO_RECHAZADO" => "Presupuesto rechazado",
        "RESTAURACION_COMPROBADA" => "Restauración comprobada",
        "SERIE_CREADA" => "Numeración nueva",
        _ => null,
    };
}

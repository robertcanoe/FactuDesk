using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Copias;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio.Identificadores;
using FactuDesk.Dominio.Series;

namespace FactuDesk.Escritorio.Modelos;

/// <summary>
/// La primera vez. Siete pasos con preguntas, no con claves. Cada paso se guarda al avanzar: se puede cerrar y seguir otro día.
/// </summary>
public sealed partial class ModeloAsistente : Modelo
{
    private const int PasoDatos = 2, PasoImpuestos = 3, PasoNumeracion = 4, PasoHacienda = 5, PasoCopias = 6, PasoListo = 7;
    private readonly ModeloVentana _ventana;
    private readonly DispatcherTimer _dibujar;

    public ModeloAsistente(Programa programa, ModeloVentana ventana, int pasoGuardado = 0) : base(programa, ventana)
    {
        _ventana = ventana;
        Certificado = new SelectorCertificado(this, programa, ventana);
        Hojas = new HojasRecuperacion(this, programa, ventana);
        Hojas.PropertyChanged += (_, _) => OnPropertyChanged(nameof(TextoSiguiente));
        _dibujar = new DispatcherTimer(TimeSpan.FromMilliseconds(700), DispatcherPriority.Background, (_, _) => _ = DibujarAsync());
        _dibujar.Stop();
        Datos = new EditorEmisor(this, ventana.Archivos, null, tieneLocal: false);
        if (programa.Bd.HayDatos) Preparar(Math.Clamp(pasoGuardado, PasoDatos, PasoListo));
    }

    public string Programa => P.Edicion.NombrePrograma;
    public bool EsDePruebas => P.Edicion.EsDePruebas;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EnBienvenida), nameof(EnDatos), nameof(EnImpuestos), nameof(EnNumeracion), nameof(EnHacienda), nameof(EnCopias), nameof(EnListo), nameof(TextoPaso), nameof(TituloPaso), nameof(SePuedeVolver), nameof(HaySiguiente), nameof(TextoSiguiente))]
    public partial int Paso { get; set; } = 1;

    public bool EnBienvenida => Paso == 1;
    public bool EnDatos => Paso == PasoDatos;
    public bool EnImpuestos => Paso == PasoImpuestos;
    public bool EnNumeracion => Paso == PasoNumeracion;
    public bool EnHacienda => Paso == PasoHacienda;
    public bool EnCopias => Paso == PasoCopias;
    public bool EnListo => Paso == PasoListo;
    public bool SePuedeVolver => Paso is > PasoDatos and < PasoListo;
    public bool HaySiguiente => Paso is >= PasoDatos and < PasoListo;
    public string TextoPaso => Paso is 1 or PasoListo ? "" : $"Paso {Paso - 1} de 5";
    public string TextoSiguiente => Paso == PasoCopias && !Hojas.Comprobada ? "Seguir sin comprobarlo" : "Siguiente";
    public string TituloPaso => Paso switch { 1 => $"Te damos la bienvenida a {Programa}", PasoDatos => "Tus datos", PasoImpuestos => "Cómo tributas", PasoNumeracion => "Numeración", PasoHacienda => "Hacienda", PasoCopias => "Copias de seguridad", _ => "Todo listo" };

    // ── Paso 2 ──────────────────────────────────────────────────────────────

    [ObservableProperty]
    public partial EditorEmisor Datos { get; set; }

    [ObservableProperty]
    public partial Bitmap? Muestra { get; set; }

    // ── Paso 3 ──────────────────────────────────────────────────────────────

    [ObservableProperty]
    public partial EditorPerfil? Perfil { get; set; }

    // ── Paso 4 ──────────────────────────────────────────────────────────────

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoHaFacturado), nameof(ProximaFactura))]
    public partial bool YaHaFacturado { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProximaFactura))]
    public partial decimal? UltimoNumero { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ProximaFactura))]
    public partial string Prefijo { get; set; } = "F";

    [ObservableProperty]
    public partial bool CambiarPrefijo { get; set; }

    public bool NoHaFacturado { get => !YaHaFacturado; set => YaHaFacturado = !value; }

    public string ProximaFactura => Serie.PrefijoValido(Prefijo.Trim().ToUpperInvariant())
        ? $"Tu próxima factura será la {new Serie { Codigo = Serie.ComponerCodigo(Prefijo.Trim().ToUpperInvariant(), Hoy.Year), SiguienteNumero = (YaHaFacturado ? (int)Math.Clamp(UltimoNumero ?? 0, 0, 999_998) : 0) + 1 }.Siguiente}" : "Solo letras mayúsculas, números, guion y barra.";

    // ── Pasos 5 y 6 ─────────────────────────────────────────────────────────

    public SelectorCertificado Certificado { get; }

    public string TextoSinCertificado => EsDePruebas
        ? "En esta edición de pruebas puedes seguir sin él: las facturas de prueba quedarán por comunicar."
        : "Puedes seguir sin él y elegirlo más tarde en Configuración. Mientras tanto harás borradores y presupuestos, pero no podrás emitir facturas.";

    public HojasRecuperacion Hojas { get; }

    [ObservableProperty]
    public partial IReadOnlyList<FilaDestino> Destinos { get; set; } = [];

    // ── Órdenes ─────────────────────────────────────────────────────────────

    [RelayCommand]
    private Task EmpezarDeCero() => IntentarAsync(async () =>
    {
        await Hacer(P.Almacen.Crear);
        Preparar(PasoDatos);
    });

    [RelayCommand]
    private Task RecuperarCopia() => IntentarAsync(async () =>
    {
        if (await _ventana.PreguntarAsync(new DialogoRestaurar(P, _ventana, await Hacer(P.Copias.ListarConocidas), hayDatos: false))) await _ventana.EmpezarDeNuevoAsync();
    });

    [RelayCommand]
    private void Atras()
    {
        Error = null;
        Errores.Poner([]);
        if (SePuedeVolver) Paso--;
    }

    [RelayCommand]
    private Task Siguiente() => IntentarAsync(async () =>
    {
        switch (Paso)
        {
            case PasoDatos:
                var datos = Datos.Leer();
                var local = Datos.TieneLocal;
                await Hacer(() =>
                {
                    P.Configuracion.GuardarEmisor(datos);
                    P.Configuracion.GuardarPerfil(P.Configuracion.Perfil() with { TieneLocal = local });
                });
                break;
            case PasoImpuestos:
                if (Perfil!.Retencion is null) throw new Dominio.ReglaNegocioException("Elige si tus clientes te retienen. Si no lo sabes, marca la opción más parecida y «No lo sé».");
                var perfil = Perfil.Leer(Datos.TieneLocal);
                await Hacer(() => P.Configuracion.GuardarPerfil(perfil));
                break;
            case PasoNumeracion:
                if (YaHaFacturado && UltimoNumero is null or 0) throw new Dominio.ReglaNegocioException("Escribe el número de tu última factura de este año.");
                var (prefijo, ultimo) = (Prefijo, YaHaFacturado ? (int)UltimoNumero!.Value : 0);
                await Hacer(() => P.Configuracion.PrepararNumeracion(prefijo, ultimo));
                break;
            case PasoCopias when !Hojas.Comprobada:
                const string Aviso = "Tus datos van cifrados. Si se rompe este ordenador, sin la hoja de recuperación no los podrá abrir nadie: ni tú, ni quien hizo el programa.\n\nSe tarda un minuto, y puedes hacerlo luego en Configuración, Copias de seguridad.";
                if (await _ventana.PreguntarAsync(new DialogoConfirmar(P, _ventana, "¿Seguir sin la hoja de recuperación?", Aviso, "Seguir sin ella", peligro: true)) is null) return;
                break;
        }

        await PasarAAsync(Paso + 1);
    });

    [RelayCommand]
    private Task ElegirDestino() => IntentarAsync(async () =>
    {
        if (await _ventana.Archivos.ElegirCarpetaAsync("Elige el USB o la carpeta para las copias") is not { } carpeta) return;
        await Hacer(() =>
        {
            P.Copias.GuardarDestino(carpeta);
            var r = P.Copias.Hacer(OrigenCopia.Manual);
            if (r.Problemas.Count > 0) throw new CopiaException(string.Join(" ", r.Problemas));
        });
        await LeerDestinosAsync();
    });

    [RelayCommand]
    private Task Terminar() => SalirAsync(null);

    [RelayCommand]
    private Task PrimeraFactura() => SalirAsync(() => _ventana.IrASeccionAsync(Seccion.Facturas, new ModeloEditor(P, _ventana)));

    private Task SalirAsync(Func<Task>? despues) => IntentarAsync(async () =>
    {
        await Hacer(() => P.Configuracion.Cambiar(p => p.AsistenteTerminado = true));
        await _ventana.EntrarAsync();
        if (despues is not null) await despues();
    });

    private async Task PasarAAsync(int paso)
    {
        await Hacer(() => P.Configuracion.Cambiar(p => p.AsistentePaso = paso));
        Paso = paso;
        if (paso == PasoHacienda) await Certificado.LeerAsync();
        if (paso == PasoCopias) await LeerDestinosAsync();
    }

    private async Task LeerDestinosAsync()
    {
        Hojas.Leer();
        Destinos = await Hacer(() => P.Copias.Destinos().Where(d => d.Activo).Select(d => new FilaDestino(d, P.Copias.Localizar(d))).ToList());
        OnPropertyChanged(nameof(TextoSiguiente));
    }

    /// <summary>Con los datos ya abiertos: rellena cada paso con lo que hubiera.</summary>
    private void Preparar(int paso)
    {
        var emisor = P.Configuracion.Emisor();
        var perfil = P.Configuracion.Perfil();
        Datos = new EditorEmisor(this, _ventana.Archivos, emisor, perfil.TieneLocal);
        Datos.PropertyChanged += (_, _) =>
        {
            _dibujar.Stop();
            _dibujar.Start();
        };
        Perfil = new EditorPerfil(this, perfil, [.. P.Configuracion.Tratamientos().Where(t => t.VigenteEn(Hoy))], Hoy.Year, estrenar: paso <= PasoImpuestos);
        if (P.Configuracion.Series().FirstOrDefault(s => s is { Uso: UsoSerie.Factura, Predeterminada: true } && s.Ejercicio == Hoy.Year) is { } serie) (Prefijo, YaHaFacturado, UltimoNumero) = (serie.Prefijo, serie.PrimerNumero > 1, serie.PrimerNumero > 1 ? serie.PrimerNumero - 1 : null);
        Paso = paso;
        _ = DibujarAsync();
        if (paso == PasoHacienda) _ = Certificado.LeerAsync();
        if (paso == PasoCopias) _ = LeerDestinosAsync();
    }

    /// <summary>Cómo quedará la factura con estos datos, en vivo.</summary>
    private async Task DibujarAsync()
    {
        _dibujar.Stop();
        var d = Datos.Leer();
        try
        {
            var pagina = await Hacer(() => VisorPdf.Paginas(P.Pdf.Generar(new DocumentoImprimible
            {
                Clase = ClaseImprimible.Factura, Marca = "EJEMPLO", Fecha = Hoy, Logo = d.Logo, TextoPie = d.TextoPie,
                Emisor = new Parte
                {
                    Nombre = d.NombreFiscal.Length > 0 ? d.NombreFiscal : "Tu nombre", NombreComercial = string.IsNullOrWhiteSpace(d.NombreComercial) ? null : d.NombreComercial, Identificacion = d.Nif.Length > 0 ? $"NIF {Nif.Limpiar(d.Nif)}" : "NIF",
                    Direccion = [d.Direccion, $"{d.CodigoPostal} {d.Localidad}".Trim(), .. d.Provincia == d.Localidad ? Array.Empty<string>() : [d.Provincia]], Contacto = [.. new[] { d.Telefono, d.Email, d.Web }.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!)],
                },
                Cliente = new Parte { Nombre = "Tu cliente", Identificacion = "NIF", Direccion = ["Su dirección"] },
                Lineas = [new LineaImprimible { Descripcion = "Tu trabajo", Cantidad = "1", Precio = "100,00", Impuesto = "21 %", Importe = "100,00" }],
                Impuestos = [new ImpuestoImprimible("IVA 21 %", 100, 21, null, 0)], Base = 100, TotalFactura = 121, TotalPagar = 121, FormaPago = "Transferencia", Iban = string.IsNullOrWhiteSpace(d.Iban) ? null : Iban.Agrupar(d.Iban),
            }))[0]);
            Muestra = pagina;
        }
        catch (Exception e)
        {
            P.Registro.Anotar("Muestra de la factura", e); // Es solo una muestra: no impide seguir
        }
    }
}

/// <summary>Los datos están ahí, pero no se pueden abrir. No se toca nada: se explica y se ofrecen salidas.</summary>
public sealed partial class ModeloDatosCerrados(Programa programa, ModeloVentana ventana, bool danados) : Modelo(programa, ventana)
{
    public string Titulo => danados ? "Hay un problema con tus datos" : "Windows no puede abrir tus datos";

    public string Texto => danados
        ? "Hemos detectado un problema en el archivo donde se guardan tus facturas y no vamos a tocarlo. Lo más seguro es recuperar tu última copia de seguridad: lo que hay ahora se aparta, no se borra."
        : "Pasa al cambiar de ordenador, al reinstalar Windows o si otra persona te ha cambiado la contraseña. Tus datos siguen ahí, cifrados. Escribe la clave de tu hoja de recuperación y todo volverá a estar como antes.";

    public bool FaltaLaClave => !danados;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AyudaClave))]
    public partial string Clave { get; set; } = "";

    public string AyudaClave => Clave.Trim().Length == 0 ? "Son cinco grupos de cinco letras y números. Da igual con guiones o sin ellos." : Infraestructura.Seguridad.ClaveRecuperacion.EsValida(Clave) ? "La clave está bien escrita." : "";

    [RelayCommand]
    private Task AbrirConClave() => IntentarAsync(async () =>
    {
        if (!Infraestructura.Seguridad.ClaveRecuperacion.EsValida(Clave)) throw new Dominio.ReglaNegocioException("Esa clave no está completa o tiene alguna letra mal. Mírala otra vez en la hoja: no hay letras O ni I, ni ceros ni unos.");
        var clave = Clave;
        await Hacer(() => P.Almacen.AbrirConRecuperacion(clave));
        await ventana.EntrarAsync();
    });

    [RelayCommand]
    private Task Restaurar() => IntentarAsync(async () =>
    {
        if (await ventana.PreguntarAsync(new DialogoRestaurar(P, ventana, await Hacer(P.Copias.ListarConocidas), hayDatos: true))) await ventana.EmpezarDeNuevoAsync();
    });

    [RelayCommand]
    private Task ProbarOtraVez() => IntentarAsync(ventana.ArrancarAsync);

    [RelayCommand]
    private Task GuardarInforme() => IntentarAsync(async () =>
    {
        if (await ventana.Archivos.GuardarComoAsync("Guardar el informe de errores", "FactuDesk informe.zip", "ZIP", "zip") is not { } ruta) return;
        await Hacer(() =>
        {
            File.Delete(ruta);
            P.Registro.GuardarInforme(ruta);
        });
        ventana.Avisar("Informe guardado. No lleva nombres, NIF ni facturas.");
    });
}

/// <summary>Pide el PIN. Protege de quien pasa por delante; de quien se lleva el disco protege el cifrado.</summary>
public sealed partial class ModeloBloqueo(Programa programa, ModeloVentana ventana) : Modelo(programa, ventana)
{
    public string Negocio { get; } = programa.Configuracion.Emisor()?.NombreVisible ?? "FactuDesk";

    [ObservableProperty]
    public partial string Pin { get; set; } = "";

    [ObservableProperty]
    public partial bool Olvidado { get; set; }

    [ObservableProperty]
    public partial string Clave { get; set; } = "";

    [RelayCommand]
    private Task Entrar() => IntentarAsync(async () =>
    {
        var pin = Pin;
        Pin = "";
        var r = await Hacer(() => P.Bloqueo.Comprobar(pin));
        if (!r.Correcto) throw new Dominio.ReglaNegocioException(r.EsperaSegundos > 0 ? $"Demasiados intentos. Espera {(r.EsperaSegundos < 60 ? $"{r.EsperaSegundos} segundos" : Formato.Plural((r.EsperaSegundos + 59) / 60, "minuto", "minutos"))}." : "Ese no es el PIN.");
        ventana.Desbloquear();
    });

    [RelayCommand]
    private void HeOlvidado() => Olvidado = true;

    [RelayCommand]
    private Task EntrarConClave() => IntentarAsync(async () =>
    {
        var clave = Clave;
        if (!await Hacer(() => P.Bloqueo.RestablecerCon(clave))) throw new Dominio.ReglaNegocioException("Esa no es la clave de tu hoja de recuperación. Mírala otra vez.");
        ventana.Desbloquear();
        ventana.Refrescar();
        ventana.Avisar("Hemos quitado el PIN. Puedes poner otro en Configuración, Seguridad.");
    });
}

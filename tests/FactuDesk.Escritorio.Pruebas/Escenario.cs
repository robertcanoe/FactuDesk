using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Correo;
using FactuDesk.Dominio.Articulos;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Escritorio.Controles;
using FactuDesk.Escritorio.Modelos;
using FactuDesk.Escritorio.Vistas;
using FactuDesk.Fiscal.Verifactu;
using FactuDesk.Fiscal.Verifactu.Pruebas;
using FactuDesk.Pruebas;

namespace FactuDesk.Escritorio.Pruebas;

internal sealed class ImpresoraDePrueba : IImpresora
{
    public List<(string Trabajo, string? Impresora, int Copias, byte[] Pdf)> Impresos { get; } = [];
    public IReadOnlyList<string> Lista { get; set; } = ["Impresora de casa", "PDF"];
    public IReadOnlyList<string> Disponibles() => Lista;
    public string? Predeterminada() => Lista.Count > 0 ? Lista[0] : null;
    public Exception? Falla { get; set; }

    public void Imprimir(byte[] pdf, string trabajo, string? impresora, int ejemplares = 1)
    {
        if (Falla is not null) throw Falla;
        Impresos.Add((trabajo, impresora, ejemplares, pdf));
    }
}

internal sealed class EscritorioDePrueba : IEscritorio
{
    public List<string> Abiertos { get; } = [];
    public List<string> Ensenados { get; } = [];
    public List<(string Para, string Asunto, string Mensaje)> Correos { get; } = [];
    public void Abrir(string ruta) => Abiertos.Add(ruta);
    public void EnsenarEnCarpeta(string ruta) => Ensenados.Add(ruta);
    public void PrepararCorreo(string para, string asunto, string mensaje) => Correos.Add((para, asunto, mensaje));
}

internal sealed class CorreoDePrueba : IEnviadorCorreo
{
    public List<MensajeCorreo> Enviados { get; } = [];
    public CorreoException? Falla { get; set; }
    public Task EnviarAsync(CuentaCorreo cuenta, string contrasena, MensajeCorreo mensaje, CancellationToken cancelacion)
    {
        if (Falla is not null) throw Falla;
        Enviados.Add(mensaje);
        return Task.CompletedTask;
    }

    public Task ProbarAsync(CuentaCorreo cuenta, string contrasena, CancellationToken cancelacion) => Falla is null ? Task.CompletedTask : throw Falla;
}

/// <summary>Contesta a los diálogos de elegir archivo con lo que la prueba haya preparado.</summary>
internal sealed class ArchivosDePrueba : IArchivos
{
    public Queue<string?> Respuestas { get; } = new();
    public List<string> Pedidos { get; } = [];
    public string? UltimoNombre { get; private set; }

    public Task<string?> ElegirCarpetaAsync(string titulo) => Contestar(titulo);
    public Task<string?> ElegirArchivoAsync(string titulo, string tipo, params string[] extensiones) => Contestar(titulo);

    public Task<string?> GuardarComoAsync(string titulo, string nombre, string tipo, string extension)
    {
        UltimoNombre = nombre;
        return Contestar(titulo);
    }

    private Task<string?> Contestar(string titulo)
    {
        Pedidos.Add(titulo);
        return Task.FromResult(Respuestas.TryDequeue(out var r) ? r : null);
    }
}

/// <summary>
/// Una persona delante del programa: mira la ventana, pulsa y escribe. Todo lo de dentro es de verdad salvo Hacienda, la impresora y el correo.
/// </summary>
internal sealed class Escenario : IAsyncDisposable
{
    private static readonly string? CarpetaCapturas = Environment.GetEnvironmentVariable("CAPTURAS");
    private readonly bool _borrar;
    private (Point Donde, long Cuando) _ultima;

    public Escenario(bool dePruebas = true, string? carpeta = null, string usuario = "ana", string fecha = "2027-01-15", DatosProductor? productor = null)
    {
        Carpeta = carpeta ?? Path.Combine(Path.GetTempPath(), "factudesk-ui-" + Guid.NewGuid().ToString("N"));
        _borrar = carpeta is null;
        Directory.CreateDirectory(Carpeta);
        Reloj.Poner(fecha);
        Aeat = new ServidorAeatDePrueba(() => Reloj.Ahora) { Espera = 0 };
        P = new Programa(new Entorno
        {
            Edicion = new EdicionPrograma(dePruebas, "1.0.0"), Aeat = dePruebas ? EntornoAeat.Pruebas : EntornoAeat.Produccion,
            Productor = productor ?? new DatosProductor { NombreRazon = "Ana Ejemplo Ficticio", Nif = "89890001K", Direccion = "Calle Inventada, 1", Localidad = "14001 Córdoba", IdSistema = "01", Version = "1.0.0", FechaDeclaracion = new(2027, 1, 1), LugarDeclaracion = "Córdoba (España)" },
            CarpetaDatos = En("datos"), CarpetaPrograma = En("programa"), CarpetaFacturas = En("Facturas"), Protector = new ProtectorDePrueba(usuario), Certificados = Certificados, Transporte = Aeat, EnviadorCorreo = Correo, Impresora = Impresora, Escritorio = Escritorio, Reloj = Reloj,
        });
        Ventana = new VentanaPrincipal { WindowState = WindowState.Normal, Width = 1280, Height = 800 };
        if (double.TryParse(Environment.GetEnvironmentVariable("ESCALA"), out var escala)) Ventana.SetRenderScaling(escala); // Imágenes nítidas para el manual
        M = new ModeloVentana(P, Archivos);
        Ventana.DataContext = M;
    }

    public string Carpeta { get; }
    public RelojMovil Reloj { get; } = new();
    public ServidorAeatDePrueba Aeat { get; }
    public CertificadosDePrueba Certificados { get; } = new();
    public ImpresoraDePrueba Impresora { get; } = new();
    public EscritorioDePrueba Escritorio { get; } = new();
    public CorreoDePrueba Correo { get; } = new();
    public ArchivosDePrueba Archivos { get; } = new();
    public Programa P { get; }
    public ModeloVentana M { get; }
    public VentanaPrincipal Ventana { get; }
    public string Hoja { get; private set; } = "";
    public Pagina Pagina => M.Principal?.Pagina ?? throw new InvalidOperationException("No hay ninguna pantalla abierta");

    public string En(params string[] partes) => Path.Combine([Carpeta, .. partes]);

    // ── Preparar ────────────────────────────────────────────────────────────

    /// <summary>Como si el asistente ya se hubiera hecho.</summary>
    public Escenario Estrenado(bool conCertificado = true)
    {
        Hoja = P.Almacen.Crear();
        P.Configuracion.GuardarEmisor(new DatosEmisor { NombreFiscal = "Ana Ejemplo Ficticio", Nif = "89890001K", Direccion = "Calle Inventada, 1", CodigoPostal = "14001", Localidad = "Córdoba", Provincia = "Córdoba", Email = "ana@ejemplo.example", Iban = "ES9121000418450200051332", TextoPie = TextoAlPie.Proponer("Ana Ejemplo Ficticio", "ana@ejemplo.example", false) });
        P.Configuracion.GuardarPerfil(new PerfilFiscal { Actividad = "A05", Epigrafe = "763", AnioInicio = 2015 });
        P.Configuracion.PrepararNumeracion("F", 0);
        P.Configuracion.Cambiar(p => (p.AsistenteTerminado, p.HojaComprobada) = (true, true));
        if (conCertificado) PonerCertificado();
        return this;
    }

    public void PonerCertificado(string caduca = "2030-01-01", string nif = "89890001K")
    {
        Certificados.Lista.Add(new CertificadoInfo("ana", "ANA EJEMPLO FICTICIO", nif, DateOnly.Parse(caduca, null), "AC de prueba"));
        if (P.Bd.HayDatos) P.Configuracion.Cambiar(p => p.CertificadoHuella = "ana");
    }

    public Cliente Cliente(string nombre = "Estudio Norte SL", string nif = "B12345674", TipoCliente tipo = TipoCliente.Empresa, bool retiene = true, string? email = null) =>
        P.Clientes.Guardar(new Cliente { Tipo = tipo, Nombre = nombre, IdNumero = nif, Direccion = "C/ Ficticia, 2", CodigoPostal = "14001", Localidad = "Córdoba", Provincia = "Córdoba", LlevaRetencion = retiene && tipo != TipoCliente.Particular, Email = email }).Cliente;

    public Articulo Articulo(string nombre, decimal precio, string iva = "IVA_21", string unidad = "C62") => P.Articulos.Guardar(new Articulo { Nombre = nombre, Precio = precio, TratamientoId = Iva(iva), UnidadCodigo = unidad });

    public long Iva(string codigo) => P.Configuracion.Tratamientos().First(t => t.Codigo == codigo).Id;

    public LineaDocumento Linea(string descripcion, decimal cantidad, decimal precio, string iva = "IVA_21") => new() { Descripcion = descripcion, Cantidad = cantidad, Precio = precio, UnidadCodigo = "C62", TratamientoId = Iva(iva) };

    public long Factura(Cliente c, decimal precio, string descripcion = "Trabajo", int? vence = null)
    {
        var f = P.Facturas.NuevaPara(c.Id) with { Lineas = [Linea(descripcion, 1, precio)] };
        f = P.Facturas.Guardar(vence is { } dias ? f with { DiasVencimiento = dias } : f);
        return P.Facturas.Emitir(f.Id, f.Revision).Id;
    }

    public Factura Ver(long id) => P.Facturas.Obtener(id)!;

    public async Task<Escenario> AbrirAsync()
    {
        Ventana.Show();
        await M.ArrancarAsync();
        await CalmaAsync();
        return this;
    }

    // ── Mirar ───────────────────────────────────────────────────────────────

    /// <summary>Espera a que se cumpla algo, dejando trabajar a la ventana.</summary>
    public static async Task HastaAsync(Func<bool> condicion, [CallerArgumentExpression(nameof(condicion))] string? que = null)
    {
        for (var i = 0; i < 1000; i++)
        {
            Dispatcher.UIThread.RunJobs();
            if (condicion()) return;
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Fail($"No ha llegado a ocurrir: {que}");
    }

    /// <summary>Nada en marcha y todo dibujado.</summary>
    public async Task CalmaAsync()
    {
        await HastaAsync(() => M.Dialogo is { } d ? !d.Ocupado : M.Principal?.Pagina is not { Ocupado: true } && M.Pantalla is not Modelo { Ocupado: true }, "la ventana termina lo que está haciendo");
        await Task.Delay(30, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
        Ventana.UpdateLayout();
    }

    /// <summary>Lo emitido ya se ha comunicado y las pantallas lo saben.</summary>
    public async Task ComunicadoAsync(bool esperarPantalla = true)
    {
        await HastaAsync(() => P.Hacienda.Situacion().Pendientes == 0);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
        if (esperarPantalla) await CalmaAsync();
    }

    public IEnumerable<T> Visibles<T>(Func<T, bool>? cual = null) where T : Control
    {
        Visual raiz = M.HayDialogo ? Ventana.GetVisualDescendants().OfType<Border>().First(c => c.Name == "Caja") : Ventana;
        return raiz.GetVisualDescendants().Concat(Menus()).OfType<T>().Where(c => c.IsEffectivelyVisible && (cual is null || cual(c)));
    }

    /// <summary>Lo que se lee en la pantalla, sin importar dónde.</summary>
    public string Texto => string.Join("\n", Visibles<TextBlock>().Select(LeerTexto).Concat(Visibles<TextBox>().Select(t => t.Text ?? "")).Where(t => t.Length > 0));

    public bool SeLee(string texto) => Limpio(Texto).Contains(Limpio(texto), StringComparison.Ordinal);

    /// <summary>Ese texto está y se ve de principio a fin: no se sale por la derecha del sitio donde está.</summary>
    public bool SeLeeEntero(string texto) => Visibles<TextBlock>(t => Limpio(t.Text ?? "") == Limpio(texto))
        .Any(t => t.GetVisualAncestors().OfType<Control>().All(a => t.TranslatePoint(new Point(t.DesiredSize.Width, 0), a) is { } fin && fin.X <= a.Bounds.Width + 1));

    public void Captura(string nombre)
    {
        if (CarpetaCapturas is null) return;
        Dispatcher.UIThread.RunJobs();
        Directory.CreateDirectory(CarpetaCapturas);
        Ventana.CaptureRenderedFrame()?.Save(Path.Combine(CarpetaCapturas, nombre + ".png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
    }

    // ── Pulsar y escribir, con ratón y teclado de verdad ────────────────────

    public async Task PulsarAsync(string texto)
    {
        await HastaAsync(() => Boton(texto) is { IsEffectivelyEnabled: true } || Bajar(), $"se puede pulsar «{texto}»");
        await PulsarAsync(Boton(texto)!);
    }

    /// <summary>Baja por la pantalla buscando, como haría cualquiera. Siempre dice que aún no lo ha encontrado.</summary>
    private bool Bajar()
    {
        foreach (var s in Visibles<ScrollViewer>(s => s.Extent.Height > s.Viewport.Height + 1).ToList())
        {
            if (s.Offset.Y + s.Viewport.Height >= s.Extent.Height - 1) continue;
            s.Offset = s.Offset.WithY(s.Offset.Y + (s.Viewport.Height / 2));
            Ventana.UpdateLayout();
            break;
        }

        return false;
    }

    public async Task PulsarAsync(Control c)
    {
        c.BringIntoView();
        Dispatcher.UIThread.RunJobs();
        Ventana.UpdateLayout();
        var raiz = TopLevel.GetTopLevel(c)!;
        var punto = c.TranslatePoint(new Point(c.Bounds.Width / 2, Math.Min(c.Bounds.Height / 2, 30)), raiz)!.Value;
        // Dos pulsaciones seguidas en el mismo sitio son un doble clic, y la segunda no cuenta: una persona espera a ver qué ha pasado
        if (Math.Abs(punto.X - _ultima.Donde.X) < 8 && Math.Abs(punto.Y - _ultima.Donde.Y) < 8 && Environment.TickCount64 - _ultima.Cuando is var hace and < 600) await Task.Delay((int)(600 - hace));
        _ultima = (punto, Environment.TickCount64);
        raiz.MouseMove(punto);
        raiz.MouseDown(punto, MouseButton.Left);
        raiz.MouseUp(punto, MouseButton.Left);
        await CalmaAsync();
    }

    public Control? Boton(string texto) => Visibles<Control>(c => c is Button or RadioButton or CheckBox or ListBoxItem or MenuItem or ToggleButton or Expander).FirstOrDefault(c => Rotulo(c) == texto) ?? Visibles<Control>(c => c is Button or RadioButton or CheckBox or ListBoxItem or MenuItem or ToggleButton).FirstOrDefault(c => Rotulo(c).StartsWith(texto, StringComparison.Ordinal));

    public bool SePuedePulsar(string texto) => Boton(texto) is { IsEffectivelyEnabled: true };

    public T Campo<T>(string titulo, int cual = 0) where T : Control => Visibles<T>(c => SeLlama(c, titulo) && !c.GetVisualAncestors().OfType<T>().Any(de => SeLlama(de, titulo))).Skip(cual).FirstOrDefault() ?? throw new InvalidOperationException($"No hay ningún campo «{titulo}». Se ve:\n{Texto}");

    public async Task EscribirAsync(string titulo, string texto, int cual = 0)
    {
        var c = Campo<Control>(titulo, cual);
        c.BringIntoView();
        c.Focus();
        await CalmaAsync();
        if ((c as TextBox ?? c.GetVisualDescendants().OfType<TextBox>().FirstOrDefault()) is { } caja) caja.SelectAll();
        if (texto.Length == 0) await TeclaAsync(Key.Delete);
        else Ventana.KeyTextInput(texto);
        await CalmaAsync();
    }

    public void Teclear(string texto) => Ventana.KeyTextInput(texto);

    /// <summary>Cómo se llama algo de la pantalla, para contarlo.</summary>
    public string Nombre(Control c) => Rotulo(c) is { Length: > 0 } r ? r : AutomationProperties.GetName(c) is { Length: > 0 } n ? n : c.GetType().Name;

    public async Task TeclaAsync(Key tecla, RawInputModifiers con = RawInputModifiers.None)
    {
        Ventana.KeyPress(tecla, con, PhysicalKey.None, null);
        Ventana.KeyRelease(tecla, con, PhysicalKey.None, null);
        await CalmaAsync();
    }

    public async Task ElegirAsync(string titulo, string opcion)
    {
        var lista = Campo<ComboBox>(titulo);
        lista.SelectedItem = lista.Items.First(i => i is not null && (i.ToString() == opcion || LeerNombre(i) == opcion));
        await CalmaAsync();
    }

    /// <summary>Como lo haría una persona: abrir la lista y pulsar una opción.</summary>
    public async Task DesplegarYElegirAsync(string titulo, string opcion)
    {
        await PulsarAsync(Campo<ComboBox>(titulo));
        await HastaAsync(() => Opcion(opcion) is not null, $"aparece «{opcion}» en «{titulo}»");
        await PulsarAsync(Opcion(opcion)!);
        ComboBoxItem? Opcion(string texto) => Menus().OfType<ComboBoxItem>().FirstOrDefault(i => i.IsEffectivelyVisible && i.GetVisualDescendants().OfType<TextBlock>().Any(t => Limpio(t.Text ?? "") == texto));
    }

    public Task IrAAsync(string seccion) => PulsarAsync(seccion);

    public async ValueTask DisposeAsync()
    {
        await P.Fondo.PararAsync();
        Ventana.DataContext = null;
        Ventana.Close();
        P.Dispose();
        if (_borrar && Directory.Exists(Carpeta)) Directory.Delete(Carpeta, recursive: true);
    }

    private IEnumerable<Visual> Menus() => Ventana.GetVisualDescendants().OfType<OverlayPopupHost>().SelectMany(h => h.GetVisualDescendants());

    private static string LeerNombre(object i) => i.GetType().GetProperty("Nombre")?.GetValue(i) as string ?? i.GetType().GetProperty("Codigo")?.GetValue(i) as string ?? "";

    private static bool SeLlama(Control c, string titulo) => Limpio(AutomationProperties.GetName(c) ?? "") == titulo;

    private static string Rotulo(Control c) => Limpio(Leido(c));

    private static string Leido(Control c) => AutomationProperties.GetName(c) is { Length: > 0 } nombre ? nombre
        : c is MenuItem { Header: string h } ? h : c is Expander { Header: string e } ? e : c is ContentControl { Content: string s } ? s : string.Join(" ", c.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible).Select(LeerTexto)).Trim();

    private static string LeerTexto(TextBlock t) => t.Inlines is { Count: > 0 } trozos ? string.Concat(trozos.OfType<Avalonia.Controls.Documents.Run>().Select(r => r.Text)) : t.Text ?? "";

    private static string Limpio(string t) => t.Replace('\u00A0', ' ').Replace('\u202F', ' ');
}

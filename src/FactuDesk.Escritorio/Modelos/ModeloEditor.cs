using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Aplicacion.Facturas;
using FactuDesk.Aplicacion.Presupuestos;
using FactuDesk.Dominio.Articulos;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Impuestos;
using FactuDesk.Dominio.Presupuestos;
using FactuDesk.Dominio.Series;

namespace FactuDesk.Escritorio.Modelos;

/// <param name="NumSerie">El número que lleva la factura que tiene el cliente.</param>
public sealed record FacturaEnPapel(long SerieId, int Numero, string NumSerie);

public sealed record FilaTotal(string Texto, string Importe, bool Fuerte = false, bool Destacada = false);

public sealed record OpcionRetencion(decimal Porcentaje, string Texto)
{
    public override string ToString() => Texto;
}

/// <summary>
/// Escribir una factura o un presupuesto. Primero el cliente, después el trabajo; lo demás viene puesto. Se guarda solo mientras se escribe.
/// </summary>
public sealed partial class ModeloEditor : Pagina
{
    private static readonly TimeSpan EsperaGuardado = TimeSpan.FromSeconds(2);
    private static readonly decimal[] PorcentajesRetencion = [1, 2, 7, 15, 19];
    private readonly DispatcherTimer _guardar;
    private readonly long? _abrir;
    private Factura? _factura;
    private Presupuesto? _presupuesto;
    private readonly string _ivaDeSiempre;
    private bool _cargando = true;
    private bool _porGuardar;
    private Task<bool>? _guardando;

    /// <summary>Factura nueva.</summary>
    public ModeloEditor(Programa programa, IAnfitrion ventana) : base(programa, ventana)
    {
        _guardar = new DispatcherTimer(EsperaGuardado, DispatcherPriority.Background, async (_, _) => await GuardarAsync());
        _guardar.Stop();
        var configuracion = programa.Configuracion;
        TodosLosTratamientos = configuracion.Tratamientos();
        _ivaDeSiempre = configuracion.Perfil().TratamientoHabitual;
        Unidades = configuracion.Unidades();
        FormasPago = configuracion.FormasPago();
        Retenciones = [new(0, "Sin retención"), .. PorcentajesRetencion.Select(p => new OpcionRetencion(p, Porcentaje.Texto(p)))];
        Lineas.CollectionChanged += (_, _) => Cambiado();
    }

    /// <summary>Seguir con un borrador.</summary>
    public ModeloEditor(Programa programa, IAnfitrion ventana, long borradorId) : this(programa, ventana) => _abrir = borradorId;

    /// <summary>Partir de una factura preparada, aún sin guardar: «hacer otra igual».</summary>
    public ModeloEditor(Programa programa, IAnfitrion ventana, Factura preparada) : this(programa, ventana) => _factura = preparada;

    public ModeloEditor(Programa programa, IAnfitrion ventana, Presupuesto presupuesto) : this(programa, ventana)
    {
        _presupuesto = presupuesto;
        EsPresupuesto = true;
    }

    public bool EsPresupuesto { get; }

    /// <summary>Viene de la ficha de un cliente: ese paso ya está hecho.</summary>
    public long? ParaCliente { get; init; }

    /// <summary>Después de restaurar una copia: una factura que solo tiene el cliente, con el número que ya llevaba.</summary>
    public FacturaEnPapel? EnPapel { get; init; }

    /// <summary>Hecha con el programa de antes: se trae para poder corregirla desde aquí.</summary>
    public bool DeOtroPrograma { get; init; }

    /// <summary>Ya existe fuera del programa: se copia, no se emite.</summary>
    public bool EsEnPapel => EnPapel is not null || DeOtroPrograma;

    public bool PideVencimiento => !DeOtroPrograma;

    public bool EsRectificativa => _factura?.EsRectificativa == true;

    /// <summary>Una devolución o un descuento son siempre para el mismo cliente.</summary>
    public bool EsAbono => _factura?.Rectificacion == ModoRectificacion.Diferencias;

    public override string Titulo => EnPapel is { } papel ? $"Escribir la {papel.NumSerie}" : DeOtroPrograma ? "Traer una factura de tu programa anterior" : EsPresupuesto ? _presupuesto is { NumSerie: { } n } ? $"Presupuesto {n}" : "Nuevo presupuesto" : EsRectificativa ? "Corregir una factura" : _factura is { Id: > 0 } ? "Factura sin emitir" : "Nueva factura";

    public override string Ayuda => EsPresupuesto ? "presupuestos" : DeOtroPrograma ? "detalle" : "editor";

    public IReadOnlyList<TratamientoFiscal> TodosLosTratamientos { get; }

    public IReadOnlyList<Unidad> Unidades { get; }

    public IReadOnlyList<FormaPago> FormasPago { get; }

    public IReadOnlyList<OpcionRetencion> Retenciones { get; }

    public ObservableCollection<LineaEditor> Lineas { get; } = [];

    // ── Elegir cliente ──────────────────────────────────────────────────────

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EligiendoCliente), nameof(DatosDelCliente))]
    public partial Cliente? Cliente { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EligiendoCliente))]
    public partial bool CambiandoCliente { get; set; }

    [ObservableProperty]
    public partial string TextoCliente { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinClientes), nameof(NoSeEncuentra))]
    public partial IReadOnlyList<FilaClienteReciente> Recientes { get; set; } = [];

    [ObservableProperty]
    public partial FilaClienteReciente? RecienteElegido { get; set; }

    public bool EligiendoCliente => Cliente is null || CambiandoCliente;
    public bool SinClientes => !_cargando && Recientes.Count == 0 && TextoCliente.Length == 0;
    public bool NoSeEncuentra => !_cargando && Recientes.Count == 0 && TextoCliente.Length > 0;
    public string PreguntaCliente => EsPresupuesto ? "¿Para quién es el presupuesto?" : "¿Para quién es la factura?";
    public string DatosDelCliente => Cliente is { } c ? $"{c.IdNumero ?? "Falta el NIF"} · {DialogoCliente.NombreDe(c.Tipo)}" : "";
    public bool FaltaNif => Cliente is { IdNumero: null } && !EsPresupuesto;

    // ── Datos ───────────────────────────────────────────────────────────────

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TrabajoOtroDia))]
    public partial bool TrabajoHoy { get; set; } = true;

    [ObservableProperty]
    public partial DateOnly? FechaTrabajo { get; set; }

    [ObservableProperty]
    public partial FormaPago? FormaPago { get; set; }

    /// <summary>En una factura, cuándo vence; en un presupuesto, hasta cuándo vale.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoVence))]
    public partial DateOnly? Vence { get; set; }

    [ObservableProperty]
    public partial string TituloPresupuesto { get; set; } = "";

    [ObservableProperty]
    public partial string Observaciones { get; set; } = "";

    [ObservableProperty]
    public partial string NotaInterna { get; set; } = "";

    [ObservableProperty]
    public partial string Motivo { get; set; } = "";

    [ObservableProperty]
    public partial OpcionRetencion? Retencion { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<Serie> Series { get; set; } = [];

    [ObservableProperty]
    public partial Serie? Serie { get; set; }

    [ObservableProperty]
    public partial bool MasOpciones { get; set; }

    [ObservableProperty]
    public partial bool VerDescuento { get; set; }

    /// <summary>Inversión del sujeto pasivo, recargo… No se enseñan de entrada: la lista sería larga y casi nadie los usa.</summary>
    [ObservableProperty]
    public partial bool VerTodoElIva { get; set; }

    [ObservableProperty]
    public partial DateOnly? FechaPapel { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NombrePdf))]
    public partial string? RutaPdf { get; set; }

    public string NombrePdf => RutaPdf is { } ruta ? Path.GetFileName(ruta) : DeOtroPrograma ? "Si lo tienes" : "Si el cliente te ha pasado el PDF, adjúntalo";

    /// <summary>El que le puso el otro programa.</summary>
    [ObservableProperty]
    public partial string NumeroAjeno { get; set; } = "";

    [ObservableProperty]
    public partial bool YaCobrada { get; set; } = true;

    [ObservableProperty]
    public partial IReadOnlyList<FilaTotal> Totales { get; set; } = [];

    /// <summary>«Guardado 10:24», para que se vea que no hay que preocuparse.</summary>
    [ObservableProperty]
    public partial string Guardado { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<string> Avisos { get; set; } = [];

    public bool TrabajoOtroDia { get => !TrabajoHoy; set => TrabajoHoy = !value; }
    public bool PreguntaFecha => !EsPresupuesto && !EsRectificativa && !EsEnPapel;
    public bool SeEmite => !EsEnPapel;
    public bool HayVariasSeries => Series.Count > 1;
    public string Rotulo => EsPresupuesto ? "Vista previa y entregar" : "Vista previa y emitir";
    public string RotuloVence => EsPresupuesto ? "Válido hasta" : "Vence";
    public string TextoVence => Vence is { } v ? v == Hoy ? "Hoy" : v > Hoy ? $"En {Formato.Plural(v.DayNumber - Hoy.DayNumber, "día", "días")}" : "Ya ha pasado" : "Escribe una fecha: 31/1/2027";
    public string? Rectifica => EnPapel is not null && _factura is { EsRectificativa: true } p ? $"Corrige la {p.Relaciones[0].NumSerie}. Copia lo que pone en el papel. Si es un abono, las cantidades van en negativo."
        : _factura is { EsRectificativa: true } f ? $"{(f.Rectificacion == ModoRectificacion.Sustitucion ? "Sustituye" : "Descuenta de")} {string.Join(", ", f.Relaciones.Select(r => $"la {r.NumSerie}"))}. {(f.Rectificacion == ModoRectificacion.Diferencias ? "Deja solo lo que se devuelve o se descuenta, en negativo." : "Corrige lo que esté mal; el resto ya está puesto.")}" : null;
    public bool SePuedeDescartar => _factura is { Id: > 0 } || _presupuesto is { Id: > 0, Estado: EstadoPresupuesto.Borrador };

    public override async Task CargarAsync()
    {
        _cargando = true;
        await IntentarAsync(async () =>
        {
            if ((_factura is { Id: > 0 } guardada ? guardada.Id : _abrir) is { } id) _factura = await Hacer(() => P.Facturas.Obtener(id)) ?? throw new Dominio.ReglaNegocioException("Ese borrador ya no existe.");
            if (_presupuesto is { Id: > 0 } p) _presupuesto = await Hacer(() => P.Presupuestos.Obtener(p.Id));
            if (ParaCliente is { } para && _factura is null && _presupuesto is null or { Id: 0, ClienteId: null })
            {
                if (EsPresupuesto) _presupuesto = await Hacer(() => P.Presupuestos.NuevoPara(para));
                else _factura = await Hacer(() => P.Facturas.NuevaPara(para));
            }

            var clienteId = _factura?.ClienteId ?? _presupuesto?.ClienteId;
            Cliente = clienteId is { } c ? await Hacer(() => P.Clientes.Obtener(c)) : null;
            if (Cliente is not null) Pintar();
        });
        _cargando = false;
        if (EligiendoCliente) await BuscarClientesAsync();
        OnPropertyChanged(nameof(SinClientes));
        Recalcular();
    }

    public override async Task<bool> PuedeSalirAsync()
    {
        _guardar.Stop();
        return !_porGuardar || await GuardarAsync() || await Ventana.PreguntarAsync(new DialogoConfirmar(P, Ventana, "No se ha podido guardar", $"{Error}\n\nSi sales ahora, perderás lo último que has escrito.", "Salir sin guardar", peligro: true)) is not null;
    }

    public override Task AdelanteAsync() => EligiendoCliente || EsEnPapel ? Task.CompletedTask : VistaPrevia();

    // ── Cliente ─────────────────────────────────────────────────────────────

    partial void OnTextoClienteChanged(string value) => _ = BuscarClientesAsync();

    private async Task BuscarClientesAsync()
    {
        var texto = TextoCliente;
        var lista = await Hacer(() => P.Clientes.Recientes(texto));
        if (texto != TextoCliente) return; // Ya se ha escrito otra cosa
        Recientes = [.. lista.Select(c => new FilaClienteReciente(c))];
        RecienteElegido = texto.Length > 0 ? Recientes.FirstOrDefault() : null;
    }

    [RelayCommand]
    private Task ElegirCliente(FilaClienteReciente? fila) => (fila ?? RecienteElegido) is { } f ? PonerClienteAsync(f.C.Id) : Task.CompletedTask;

    [RelayCommand]
    private async Task ClienteNuevo()
    {
        if (await Ventana.PreguntarAsync(new DialogoCliente(P, Ventana, new Cliente { Nombre = ModeloInicio.Mayuscula(TextoCliente) })) is { } nuevo) await PonerClienteAsync(nuevo.Id);
    }

    [RelayCommand]
    private async Task EditarCliente()
    {
        if (Cliente is not { } antes || await Ventana.PreguntarAsync(new DialogoCliente(P, Ventana, antes)) is not { } cambiado) return;
        var iva = IvaHabitual;
        Cliente = cambiado;
        // De lo que se acaba de cambiar en la ficha depende lo que hay en la factura
        if (cambiado.LlevaRetencion != antes.LlevaRetencion) Retencion = Retenciones.FirstOrDefault(r => r.Porcentaje == (cambiado.LlevaRetencion ? P.Configuracion.Perfil().PorcentajeRetencion(Hoy.Year) : 0)) ?? Retencion;
        if ((cambiado.TratamientoId, cambiado.Tipo, cambiado.IdTipo, cambiado.IdNumero, cambiado.IdPais) != (antes.TratamientoId, antes.Tipo, antes.IdTipo, antes.IdNumero, antes.IdPais)) AjustarIva(iva);
        OnPropertyChanged(nameof(FaltaNif));
    }

    [RelayCommand]
    private Task OtroCliente()
    {
        CambiandoCliente = true;
        TextoCliente = "";
        return BuscarClientesAsync();
    }

    [RelayCommand]
    private async Task Cancelar()
    {
        if (CambiandoCliente) CambiandoCliente = false;
        else await Ventana.VolverAsync();
    }

    internal async Task PonerClienteAsync(long id)
    {
        await IntentarAsync(async () =>
        {
            var primera = Cliente is null;
            if (EsPresupuesto) _presupuesto = await Hacer(() => primera ? P.Presupuestos.NuevoPara(id) with { Lineas = _presupuesto?.Lineas ?? [] } : P.Presupuestos.CambiarCliente(DePantalla(_presupuesto!), id));
            else _factura = await Hacer(() => primera && _factura is null ? P.Facturas.NuevaPara(id) : P.Facturas.CambiarCliente(primera ? _factura! : DePantalla(_factura!), id));
            var iva = IvaHabitual;
            Cliente = await Hacer(() => P.Clientes.Obtener(id));
            CambiandoCliente = false;
            _cargando = true;
            Pintar();
            AjustarIva(iva);
            _cargando = false;
        });
        Cambiado();
        OnPropertyChanged(nameof(FaltaNif));
    }

    // ── Líneas ──────────────────────────────────────────────────────────────

    /// <summary>Los de siempre y, si el cliente es de otro país, los que encajan con él. Los demás casos se enseñan si se piden.</summary>
    internal IReadOnlyList<TratamientoFiscal> TratamientosPara(TratamientoFiscal? actual) => [.. TodosLosTratamientos.Where(t => t == actual || (t.VigenteEn(Hoy) && (t.Visible || VerTodoElIva || EncajaPorSuPais(t))))];

    private bool EncajaPorSuPais(TratamientoFiscal t) => Cliente is { EsEspanol: false } c && CasosIva.EsParaOtrosPaises(t) && CasosIva.PorQueNo(t, c.Tipo, c.IdTipo, c.IdPais, c.IdNumero) is null;

    /// <summary>El que hay en la ficha del cliente, si tiene uno distinto.</summary>
    internal TratamientoFiscal? IvaDelCliente => Cliente?.TratamientoId is { } id ? TodosLosTratamientos.FirstOrDefault(t => t.Id == id && t.VigenteEn(Hoy)) : null;

    internal IEnumerable<TratamientoFiscal> TratamientosEnVigor => TodosLosTratamientos.Where(t => t.VigenteEn(Hoy));

    private TratamientoFiscal? IvaHabitual => IvaDelCliente ?? TodosLosTratamientos.FirstOrDefault(t => t.Codigo == _ivaDeSiempre && t.VigenteEn(Hoy));

    /// <summary>Al cambiar de cliente cambian las líneas que llevaban el IVA que tocaba con el anterior, y las que con este no se pueden usar.</summary>
    private void AjustarIva(TratamientoFiscal? elDeAntes)
    {
        foreach (var l in Lineas.Where(l => l.EsConcepto))
        {
            var t = l.Tratamiento == elDeAntes ? null : l.Tratamiento;
            if (t?.Recargo is not null && IvaDelCliente?.Recargo is null) t = TratamientosEnVigor.FirstOrDefault(x => x is { Calificacion: "S1", Recargo: null } && x.Tipo == t.Tipo);
            if (t is not null && Cliente is { } c && CasosIva.PorQueNo(t, c.Tipo, c.IdTipo, c.IdPais, c.IdNumero) is not null) t = null;
            l.PonerIva(t is null ? IvaHabitual : CasosIva.ParaElCliente(t, IvaDelCliente, TratamientosEnVigor));
        }
    }

    partial void OnVerTodoElIvaChanged(bool value)
    {
        foreach (var l in Lineas) l.PonerIva(l.Tratamiento);
    }

    [RelayCommand]
    private void AnadirLinea() => Lineas.Add(NuevaLinea(ClaseLinea.Concepto));

    [RelayCommand]
    private void AnadirTexto() => Lineas.Add(NuevaLinea(ClaseLinea.Texto));

    [RelayCommand]
    private void AnadirSuplido() => Lineas.Add(NuevaLinea(ClaseLinea.Suplido));

    [RelayCommand]
    private Task DeMisArticulos() => ElegirArticuloAsync(null);

    internal async Task ElegirArticuloAsync(LineaEditor? linea)
    {
        if (await Ventana.PreguntarAsync(new DialogoElegirArticulo(P, Ventana)) is not { } a) return;
        if (linea is null)
        {
            // La línea vacía del final se aprovecha.
            linea = Lineas.LastOrDefault() is { EstaVacia: true, EsConcepto: true } ultima ? ultima : NuevaLinea(ClaseLinea.Concepto);
            if (!Lineas.Contains(linea)) Lineas.Add(linea);
        }

        linea.Poner(a);
    }

    /// <summary>Sugerencias mientras se escribe el concepto.</summary>
    public async Task<IEnumerable<object>> SugerirAsync(string? texto, CancellationToken cancelacion) => texto is { Length: >= 2 } ? await Task.Run(() => P.Articulos.Buscar(texto, limite: 6), cancelacion) : [];

    internal void Insertar(LineaEditor nueva, LineaEditor tras) => Lineas.Insert(Lineas.IndexOf(tras) + 1, nueva);

    internal void Mover(LineaEditor linea, int pasos)
    {
        int de = Lineas.IndexOf(linea), a = de + pasos;
        if (a >= 0 && a < Lineas.Count) Lineas.Move(de, a);
    }

    internal void Quitar(LineaEditor linea)
    {
        Lineas.Remove(linea);
        if (Lineas.Count == 0) AnadirLinea();
    }

    internal async Task PedirPrecioConIvaAsync(LineaEditor linea)
    {
        if (linea.Tratamiento is not { } t) return;
        if (await Ventana.PreguntarAsync(new DialogoPrecioConIva(P, Ventana, t)) is { } sinIva) linea.Precio = sinIva.Valor;
    }

    internal async Task GuardarComoArticuloAsync(LineaEditor linea)
    {
        var nuevo = new Articulo
        {
            Nombre = linea.Descripcion.Split('\n')[0].Trim(), Descripcion = linea.Descripcion.Contains('\n', StringComparison.Ordinal) ? linea.Descripcion : "", Precio = linea.Precio ?? 0, UnidadCodigo = linea.Unidad?.Codigo ?? Unidad.PorDefecto,
            TratamientoId = linea.Tratamiento?.Id ?? 0, LlevaRetencion = linea.LlevaRetencion,
        };
        if (await Ventana.PreguntarAsync(new DialogoArticulo(P, Ventana, nuevo)) is not null) Ventana.Avisar("Guardado. La próxima vez no tendrás que escribirlo.");
    }

    /// <summary>Intro en la última celda: otra línea. Devuelve la nueva.</summary>
    public LineaEditor SiguienteLinea(LineaEditor actual)
    {
        var i = Lineas.IndexOf(actual);
        if (i == Lineas.Count - 1) AnadirLinea();
        return Lineas[i + 1];
    }

    /// <summary>Lo que se está escribiendo en una casilla ya cuenta, sin salir de ella.</summary>
    internal void ConfirmarEscrito() => Cambiado();

    private LineaEditor NuevaLinea(ClaseLinea clase)
    {
        // El mismo IVA que la línea anterior: casi siempre se repite.
        var iva = Lineas.LastOrDefault(l => l.EsConcepto)?.Tratamiento ?? IvaHabitual;
        return new LineaEditor(this, new LineaDocumento { Clase = clase, Cantidad = clase == ClaseLinea.Concepto ? 1 : null, TratamientoId = iva?.Id, UnidadCodigo = Unidad.PorDefecto });
    }

    // ── Totales y guardado ──────────────────────────────────────────────────

    /// <summary>Se ha escrito algo: los totales cambian al momento y se guarda al parar.</summary>
    internal void Cambiado()
    {
        if (_cargando) return;
        Recalcular();
        if (EsEnPapel) return;
        _porGuardar = true;
        _guardar.Stop();
        _guardar.Start();
    }

    partial void OnTrabajoHoyChanged(bool value)
    {
        if (!value) FechaTrabajo ??= Hoy.AddDays(-1);
        Corregido(nameof(FechaTrabajo));
        Cambiado();
    }

    partial void OnFechaTrabajoChanged(DateOnly? value) => Cambiado();

    /// <summary>El vencimiento va con la forma de pago, salvo que se haya puesto otro a mano o el cliente tenga el suyo.</summary>
    partial void OnFormaPagoChanged(FormaPago? oldValue, FormaPago? newValue)
    {
        if (!_cargando && !EsPresupuesto && oldValue is not null && newValue is not null && Vence == Hoy.AddDays(Plazo(oldValue))) Vence = Hoy.AddDays(Plazo(newValue));
        Cambiado();
        int Plazo(FormaPago f) => Cliente?.DiasVencimiento ?? (Cliente?.Tipo == TipoCliente.Particular ? 0 : f.DiasVencimiento);
    }

    partial void OnVenceChanged(DateOnly? value) => Cambiado();

    partial void OnTituloPresupuestoChanged(string value) => Cambiado();

    partial void OnObservacionesChanged(string value) => Cambiado();

    partial void OnNotaInternaChanged(string value) => Cambiado();

    partial void OnMotivoChanged(string value) => Cambiado();

    partial void OnSerieChanged(Serie? value) => Cambiado();

    partial void OnRetencionChanged(OpcionRetencion? value)
    {
        foreach (var l in Lineas) l.RetencionCambiada();
        Cambiado();
    }

    private void Recalcular()
    {
        if (EligiendoCliente && Lineas.Count == 0) return;
        var r = CalculadoraDocumento.Calcular(Lineas.Select(l => l.ALinea()), id => TodosLosTratamientos.First(t => t.Id == id), Retencion?.Porcentaje ?? 0);
        foreach (var (linea, calculada) in Lineas.Zip(r.Lineas)) linea.PonerImporte(calculada.Importe);
        VerDescuento |= Lineas.Any(l => l.Descuento > 0);
        var filas = new List<FilaTotal> { new("Base", Formato.Euros(r.Base)) };
        foreach (var g in r.Grupos)
        {
            filas.Add(new($"{(g.Tratamiento.Calificacion == "S1" ? "IVA " : "")}{g.Tratamiento.Etiqueta} de {Formato.Euros(g.Base)}", Formato.Euros(g.Cuota + g.Recargo)));
        }

        var hayMas = r.Retencion != 0 || r.Suplidos != 0;
        if (hayMas) filas.Add(new(EsPresupuesto ? "Total con IVA" : "Total factura", Formato.Euros(r.TotalFactura), Fuerte: true));
        if (r.Retencion != 0) filas.Add(new($"Retención IRPF {Porcentaje.Texto(r.PorcentajeRetencion)}", Formato.Euros(-r.Retencion)));
        if (r.Suplidos != 0) filas.Add(new("Suplidos", Formato.Euros(r.Suplidos)));
        filas.Add(new(hayMas ? "Total a pagar" : EsPresupuesto ? "Total" : "Total factura", Formato.Euros(r.TotalPagar), Destacada: true));
        Totales = filas;
    }

    internal async Task<bool> GuardarAsync()
    {
        _guardar.Stop();
        if (Cliente is null || EsEnPapel) return true;
        while (_guardando is { IsCompleted: false } enCurso) await enCurso;
        if (!_porGuardar && (_factura?.Id ?? _presupuesto?.Id) > 0) return true;
        return await (_guardando = GuardarAhoraAsync());
    }

    private async Task<bool> GuardarAhoraAsync()
    {
        var bien = await PorDetras(() => IntentarAsync(async () =>
        {
            _porGuardar = false;
            try
            {
                // La pantalla se lee antes de empezar: lo que se siga escribiendo mientras se guarda irá en la siguiente.
                if (_presupuesto is { } p)
                {
                    p = DePantalla(p);
                    _presupuesto = await Hacer(() => P.Presupuestos.Guardar(p));
                }
                else
                {
                    var f = DePantalla(_factura!);
                    _factura = await Hacer(() => P.Facturas.Guardar(f));
                }
            }
            catch
            {
                _porGuardar = true;
                throw;
            }
        }));
        if (bien) Guardado = $"Guardado {P.Reloj.Ahora:HH:mm}";
        OnPropertyChanged(nameof(SePuedeDescartar));
        OnPropertyChanged(nameof(Titulo));
        return bien;
    }

    /// <summary>La factura en papel entra con su número y su fecha, y se comunica ahora a Hacienda.</summary>
    [RelayCommand]
    private Task GuardarEnPapel() => IntentarAsync(async () =>
    {
        if (!EsEnPapel || Cliente is null) return;
        if (FechaPapel is not { } fecha) throw new Dominio.ReglaNegocioException("Escribe la fecha que pone en la factura.");
        var pdf = RutaPdf is { } ruta ? await File.ReadAllBytesAsync(ruta) : null;
        var f = DePantalla(_factura!);
        if (EnPapel is not { } papel)
        {
            var (numero, cobrada) = (NumeroAjeno, YaCobrada);
            var traida = await Hacer(() => P.Facturas.TraerDeOtroPrograma(f, numero, fecha, pdf, cobrada));
            Ventana.Avisar("Guardada. Ya puedes corregirla, en los tres puntos");
            await Ventana.IrASeccionAsync(Seccion.Facturas, new ModeloDetalleFactura(P, Ventana, traida.Id));
            return;
        }

        await Hacer(() => P.Conciliacion.Escribir(f, papel.SerieId, papel.Numero, fecha, pdf));
        P.Fondo.Avisar();
        Ventana.Avisar($"{papel.NumSerie} guardada");
        await Ventana.VolverAsync();
    });

    [RelayCommand]
    private async Task ElegirPdf() => RutaPdf = await Ventana.Archivos.ElegirArchivoAsync("Elige el PDF que tiene el cliente", "PDF", "pdf") ?? RutaPdf;

    [RelayCommand]
    private async Task GuardarBorrador()
    {
        if (!await GuardarAsync()) return;
        Ventana.Avisar(EsPresupuesto ? "Presupuesto guardado" : "Borrador guardado. Está en Facturas, Borradores.");
        await Ventana.VolverAsync();
    }

    [RelayCommand]
    private async Task VistaPrevia()
    {
        foreach (var vacia in Lineas.Where(l => l.EstaVacia).ToList()) if (Lineas.Count > 1) Lineas.Remove(vacia);
        if (!await IntentarAsync(ComprobarFechas) || !await GuardarAsync()) return;
        await Ventana.IrAsync(EsPresupuesto ? new ModeloVistaPrevia(P, Ventana, _presupuesto!) : new ModeloVistaPrevia(P, Ventana, _factura!));
    }

    /// <summary>Una fecha en blanco se tomaría por la de hoy, y puede que solo esté mal escrita.</summary>
    private Task ComprobarFechas()
    {
        if (TrabajoOtroDia && FechaTrabajo is null && !EsPresupuesto && !EsRectificativa) throw new Dominio.ReglaNegocioException([new(nameof(FechaTrabajo), "Escribe qué día se hizo el trabajo, o marca «Hoy».")]);
        if (Vence is null) throw new Dominio.ReglaNegocioException([new(nameof(Vence), EsPresupuesto ? "Escribe hasta cuándo vale el presupuesto." : "Escribe cuándo vence la factura.")]);
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task Descartar()
    {
        _guardar.Stop();
        _porGuardar = false;
        var bien = await IntentarAsync(async () =>
        {
            if (_factura is { Id: > 0 } f) await Hacer(() => P.Facturas.Descartar(f.Id));
            if (_presupuesto is { Id: > 0 } p) await Hacer(() => P.Presupuestos.Descartar(p.Id));
        });
        if (!bien) return;
        Ventana.Avisar(EsPresupuesto ? "Presupuesto descartado" : "Borrador descartado. Sigue en «Descartadas», por si acaso.");
        await Ventana.VolverAsync();
    }

    private void Pintar()
    {
        Lineas.Clear();
        var lineas = _factura?.Lineas ?? _presupuesto?.Lineas ?? [];
        foreach (var l in lineas) Lineas.Add(new LineaEditor(this, l));
        var retencion = _factura?.PorcentajeRetencion ?? _presupuesto?.PorcentajeRetencion ?? 0;
        Retencion = Retenciones.FirstOrDefault(r => r.Porcentaje == retencion) ?? Retenciones[0];
        if (Lineas.Count == 0) Lineas.Add(NuevaLinea(ClaseLinea.Concepto));
        VerDescuento = Lineas.Any(l => l.Descuento > 0);
        Observaciones = _factura?.Observaciones ?? _presupuesto?.Observaciones ?? "";
        NotaInterna = _factura?.NotaInterna ?? _presupuesto?.NotaInterna ?? "";
        if (_presupuesto is { } p)
        {
            TituloPresupuesto = p.Titulo ?? "";
            Vence = p.ValidoHasta;
        }
        else if (_factura is { } f)
        {
            Motivo = f.MotivoRectificacion ?? "";
            TrabajoHoy = f.FechaOperacion is null;
            FechaTrabajo = f.FechaOperacion;
            FormaPago = FormasPago.FirstOrDefault(x => x.Id == f.FormaPagoId);
            Vence = f.FechaVencimiento ?? Hoy.AddDays(f.DiasVencimiento ?? 0);
            var uso = f.EsRectificativa ? UsoSerie.Rectificativa : UsoSerie.Factura;
            Series = [.. P.Configuracion.Series().Where(s => s.Uso == uso && s.Ejercicio == Hoy.Year && s.Activa)];
            Serie = Series.FirstOrDefault(s => s.Id == f.SerieId) ?? Series.FirstOrDefault(s => s.Predeterminada);
        }

        foreach (var nombre in (string[])[nameof(EsRectificativa), nameof(EsAbono), nameof(Rectifica), nameof(PreguntaFecha), nameof(HayVariasSeries), nameof(SePuedeDescartar), nameof(FaltaNif), nameof(Titulo)]) OnPropertyChanged(nombre);
    }

    private IReadOnlyList<LineaDocumento> LineasEscritas() => [.. Lineas.Where(l => !l.EstaVacia).Select(l => l.ALinea())];

    private Factura DePantalla(Factura f) => f with
    {
        ClienteId = Cliente?.Id ?? f.ClienteId,
        Lineas = LineasEscritas(),
        FechaOperacion = EsRectificativa ? f.FechaOperacion : TrabajoHoy ? null : FechaTrabajo,
        FormaPagoId = FormaPago?.Id,
        PorcentajeRetencion = Retencion?.Porcentaje ?? 0,
        // El vencimiento se guarda en días: si se emite mañana, vence un día después.
        FechaVencimiento = null,
        DiasVencimiento = Vence is { } v ? Math.Clamp(v.DayNumber - Hoy.DayNumber, 0, 365) : 0,
        Observaciones = Vacio(Observaciones),
        NotaInterna = Vacio(NotaInterna),
        MotivoRectificacion = EsRectificativa ? Motivo : null,
        SerieId = Serie is { Predeterminada: false } s ? s.Id : null,
    };

    private Presupuesto DePantalla(Presupuesto p) => p with
    {
        ClienteId = Cliente?.Id ?? p.ClienteId,
        Lineas = LineasEscritas(),
        ValidoHasta = Vence,
        Titulo = Vacio(TituloPresupuesto),
        Observaciones = Vacio(Observaciones),
        NotaInterna = Vacio(NotaInterna),
        PorcentajeRetencion = Retencion?.Porcentaje ?? 0,
    };

    private static string? Vacio(string texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}

public sealed record FilaClienteReciente(ClienteReciente C)
{
    public string Nombre => C.Nombre;
    public string Detalle => C.UltimaFecha is { } f ? $"Última factura el {Formato.Fecha(f)}" : C.IdNumero ?? "Sin NIF";
    public string Total => C.UltimoTotal is { } t ? Formato.Euros(t) : "";
}

using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio.Articulos;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Identificadores;
using FactuDesk.Dominio.Impuestos;
using FactuDesk.Dominio.Series;
using FactuDesk.Fiscal.Verifactu;

namespace FactuDesk.Escritorio.Modelos;

/// <summary>Una opción de un desplegable, con su nombre a la vista.</summary>
public sealed record Opcion<T>(T Valor, string Texto)
{
    public override string ToString() => Texto;
}

/// <summary>
/// Ficha de un cliente. Primero pregunta qué es, y de ahí deduce lo demás. Lo que casi nunca hace falta está en «Más datos».
/// </summary>
public sealed partial class DialogoCliente : Dialogo<Cliente>
{
    private readonly Cliente _original;
    private readonly DispatcherTimer _comprobar;
    private DateTimeOffset? _comprobadoEn;

    public DialogoCliente(Programa programa, IAnfitrion ventana, Cliente cliente) : base(programa, ventana)
    {
        _original = cliente;
        _comprobadoEn = cliente.NifComprobadoEn;
        Tratamientos = [new(null, "El habitual"), .. programa.Configuracion.Tratamientos(soloVisibles: true).Select(t => new Opcion<long?>(t.Id, t.Nombre))];
        FormasPago = [new(null, "La habitual"), .. programa.Configuracion.FormasPago().Select(f => new Opcion<long?>(f.Id, f.Nombre))];
        Tipo = cliente.Tipo;
        Nombre = cliente.Nombre;
        DeFuera = !cliente.EsEspanol;
        IdTipo = IdTipos.FirstOrDefault(t => t.Valor == cliente.IdTipo) ?? IdTipos[0];
        IdNumero = cliente.IdNumero ?? "";
        Pais = Paises.FirstOrDefault(p => p.Valor == (cliente.EsEspanol ? "ES" : cliente.Pais));
        Direccion = cliente.Direccion ?? "";
        CodigoPostal = cliente.CodigoPostal ?? "";
        Localidad = cliente.Localidad ?? "";
        Provincia = cliente.Provincia ?? "";
        Email = cliente.Email ?? "";
        AceptaCorreo = cliente.EmailAceptadoEn is not null;
        Telefono = cliente.Telefono ?? "";
        Observaciones = cliente.Observaciones ?? "";
        LlevaRetencion = cliente.LlevaRetencion;
        Tratamiento = Tratamientos.FirstOrDefault(t => t.Valor == cliente.TratamientoId) ?? Tratamientos[0];
        FormaPago = FormasPago.FirstOrDefault(f => f.Valor == cliente.FormaPagoId) ?? FormasPago[0];
        DiasVencimiento = cliente.DiasVencimiento;
        MasDatos = cliente.Observaciones is not null || cliente.TratamientoId is not null || cliente.FormaPagoId is not null || cliente.DiasVencimiento is not null;
        _comprobar = new DispatcherTimer(TimeSpan.FromMilliseconds(700), DispatcherPriority.Background, (_, _) => _ = ComprobarNifAsync());
        _comprobar.Stop();
        _creado = true;
    }

    private readonly bool _creado;

    public override string Titulo => _original.Id == 0 ? "Cliente nuevo" : "Editar cliente";

    public override bool EsPanel => true;

    public IReadOnlyList<Opcion<long?>> Tratamientos { get; }

    public IReadOnlyList<Opcion<long?>> FormasPago { get; }

    public static IReadOnlyList<Opcion<string>> IdTipos { get; } =
    [
        new("02", "NIF-IVA de otro país de la Unión Europea"), new("03", "Pasaporte"), new("04", "Documento oficial de su país"), new("05", "Certificado de residencia"), new("06", "Otro documento"),
    ];

    public static IReadOnlyList<Opcion<string>> Paises { get; } = [.. Aplicacion.Documentos.Paises.Todos.OrderBy(p => p.Nombre, StringComparer.Create(new("es-ES"), ignoreCase: true)).Select(p => new Opcion<string>(p.Codigo, p.Nombre))];

    public static IReadOnlyList<string> Provincias => Territorio.Provincias;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsEmpresa), nameof(EsParticular), nameof(EsEntidad), nameof(EsAdministracion), nameof(PuedeRetener), nameof(AyudaNif), nameof(TextoAcepta))]
    public partial TipoCliente Tipo { get; set; }

    [ObservableProperty]
    public partial string Nombre { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RotuloNif), nameof(AyudaNif))]
    public partial bool DeFuera { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AyudaNif))]
    public partial Opcion<string>? IdTipo { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AyudaNif), nameof(NifMal))]
    public partial string IdNumero { get; set; }

    [ObservableProperty]
    public partial Opcion<string>? Pais { get; set; }

    [ObservableProperty]
    public partial string Direccion { get; set; }

    [ObservableProperty]
    public partial string CodigoPostal { get; set; }

    [ObservableProperty]
    public partial string Localidad { get; set; }

    [ObservableProperty]
    public partial string Provincia { get; set; }

    [ObservableProperty]
    public partial string Email { get; set; }

    [ObservableProperty]
    public partial bool AceptaCorreo { get; set; }

    [ObservableProperty]
    public partial string Telefono { get; set; }

    [ObservableProperty]
    public partial string Observaciones { get; set; }

    [ObservableProperty]
    public partial bool LlevaRetencion { get; set; }

    [ObservableProperty]
    public partial Opcion<long?>? Tratamiento { get; set; }

    [ObservableProperty]
    public partial Opcion<long?>? FormaPago { get; set; }

    [ObservableProperty]
    public partial decimal? DiasVencimiento { get; set; }

    [ObservableProperty]
    public partial bool MasDatos { get; set; }

    /// <summary>Lo que dice Hacienda del NIF, cuando se puede preguntar.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AyudaNif))]
    public partial string? CensoTexto { get; set; }

    [ObservableProperty]
    public partial string? NombreEnElCenso { get; set; }

    public bool EsEmpresa { get => Tipo == TipoCliente.Empresa; set => Poner(TipoCliente.Empresa, value); }
    public bool EsParticular { get => Tipo == TipoCliente.Particular; set => Poner(TipoCliente.Particular, value); }
    public bool EsEntidad { get => Tipo == TipoCliente.Entidad; set => Poner(TipoCliente.Entidad, value); }
    public bool EsAdministracion { get => Tipo == TipoCliente.Administracion; set => Poner(TipoCliente.Administracion, value); }
    public bool PuedeRetener => Tipo != TipoCliente.Particular;
    public string RotuloNif => DeFuera ? "Número" : "NIF";
    public bool NifMal => IdNumero.Trim().Length >= 9 && !NifCorrecto;
    public string TextoAcepta => Tipo == TipoCliente.Particular ? "Ha aceptado expresamente recibir las facturas por correo" : "Le parece bien recibir las facturas por correo";
    public string AyudaNif => NifMal ? DeFuera ? "Este número no es correcto. Empieza por las dos letras del país." : "Este NIF no es correcto. Revisa los números y la letra."
        : IdNumero.Trim().Length == 0 ? "Puedes dejarlo para después, pero sin él no podrás emitir la factura."
        : CensoTexto ?? (NifCorrecto && !DeFuera ? "El NIF está bien escrito." : "");

    private bool NifCorrecto => DeFuera ? IdTipo?.Valor != Cliente.TipoIdNifIva || NifIva.EsValido(IdNumero) : Nif.EsValido(IdNumero);

    internal static string NombreDe(TipoCliente tipo) => tipo switch
    {
        TipoCliente.Empresa => "Empresa o autónomo",
        TipoCliente.Particular => "Particular",
        TipoCliente.Entidad => "Comunidad o asociación",
        _ => "Administración",
    };

    partial void OnCodigoPostalChanged(string value)
    {
        // Con el código postal ya se sabe la provincia: un dato menos que escribir.
        if (_creado && !DeFuera && Territorio.DeCodigoPostal(value) is { } provincia) Provincia = provincia;
    }

    partial void OnIdNumeroChanged(string value) => CambiaIdentidad();

    partial void OnNombreChanged(string value) => CambiaIdentidad();

    partial void OnDeFueraChanged(bool value)
    {
        if (!_creado) return;
        CensoTexto = null;
        if (!value) Pais = Paises.First(p => p.Valor == "ES");
        else if (Pais?.Valor == "ES") Pais = null;
    }

    [RelayCommand]
    private void UsarNombreDelCenso()
    {
        if (NombreEnElCenso is not { } nombre) return;
        Nombre = nombre;
        NombreEnElCenso = null;
    }

    [RelayCommand]
    private Task Guardar() => IntentarAsync(async () =>
    {
        _comprobar.Stop();
        if (DeFuera && Pais is null) throw new Dominio.ReglaNegocioException([new(nameof(Cliente.Pais), "Elige el país.")]);
        var c = _original with
        {
            Tipo = Tipo,
            Nombre = Nombre,
            IdTipo = DeFuera ? IdTipo?.Valor ?? "04" : Cliente.TipoIdNif,
            IdNumero = Vacio(IdNumero),
            Pais = Pais?.Valor ?? "ES",
            IdPais = !DeFuera ? "ES" : IdTipo?.Valor == Cliente.TipoIdNifIva && NifIva.EsValido(IdNumero) ? NifIva.Pais(IdNumero) : Pais!.Valor,
            Direccion = Vacio(Direccion),
            CodigoPostal = Vacio(CodigoPostal),
            Localidad = Vacio(Localidad),
            Provincia = Vacio(Provincia),
            Email = Vacio(Email),
            Telefono = Vacio(Telefono),
            Observaciones = Vacio(Observaciones),
            EmailAceptadoEn = !AceptaCorreo || Vacio(Email) is null ? null : _original.Email == Vacio(Email) && _original.EmailAceptadoEn is { } antes ? antes : Hoy,
            LlevaRetencion = LlevaRetencion && PuedeRetener,
            TratamientoId = Tratamiento?.Valor,
            FormaPagoId = FormaPago?.Valor,
            DiasVencimiento = (int?)DiasVencimiento,
            NifComprobadoEn = _comprobadoEn,
        };
        var guardado = await Hacer(() => P.Clientes.Guardar(c));
        if (guardado.Repetido is { } otro) Ventana.Avisar($"Guardado. Ya tenías a {otro.Nombre} con el mismo NIF: comprueba que no sea el mismo.", problema: true);
        Responder(guardado.Cliente);
    });

    private async Task ComprobarNifAsync()
    {
        _comprobar.Stop();
        if (DeFuera || !Nif.EsValido(IdNumero) || Nombre.Trim().Length < 3) return;
        var (nif, nombre) = (IdNumero, Nombre);
        RespuestaNif? r;
        try
        {
            r = await P.Hacienda.ComprobarNifAsync(nif, nombre);
        }
        catch (Exception e)
        {
            P.Registro.Anotar("Comprobar NIF", e);
            return;
        }

        if (r is null || nif != IdNumero || nombre != Nombre) return;
        _comprobadoEn = r.Resultado == ResultadoNif.Identificado ? P.Reloj.Ahora : null;
        NombreEnElCenso = r.Resultado == ResultadoNif.Parecido && r.NombreCorrecto is { Length: > 0 } n ? n : null;
        CensoTexto = r.Resultado switch
        {
            ResultadoNif.Identificado => "Hacienda conoce este NIF con ese nombre.",
            ResultadoNif.Parecido => $"Hacienda tiene este NIF con otro nombre: {r.NombreCorrecto}.",
            ResultadoNif.Baja => "Este NIF consta de baja en Hacienda. Pregunta a tu cliente.",
            ResultadoNif.Revocado => "Hacienda ha revocado este NIF. Consulta con tu asesor antes de facturarle.",
            _ => "Hacienda no encuentra este NIF con ese nombre. Comprueba que los dos están bien escritos.",
        };
    }

    private void CambiaIdentidad()
    {
        if (!_creado) return;
        _comprobadoEn = null;
        CensoTexto = null;
        NombreEnElCenso = null;
        _comprobar.Stop();
        _comprobar.Start();
    }

    private void Poner(TipoCliente tipo, bool elegido)
    {
        if (!elegido) return;
        Tipo = tipo;
        if (!PuedeRetener) LlevaRetencion = false;
    }

    private static string? Vacio(string texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}

/// <summary>Un producto o servicio de los que se facturan a menudo.</summary>
public sealed partial class DialogoArticulo : Dialogo<Articulo>
{
    private readonly Articulo _original;

    public DialogoArticulo(Programa programa, IAnfitrion ventana, Articulo articulo) : base(programa, ventana)
    {
        _original = articulo;
        Unidades = programa.Configuracion.Unidades();
        var habitual = programa.Configuracion.Perfil().TratamientoHabitual;
        Tratamientos = [.. programa.Configuracion.Tratamientos().Where(t => (t.Visible && t.VigenteEn(Hoy)) || t.Id == articulo.TratamientoId)];
        Nombre = articulo.Nombre;
        Descripcion = articulo.Descripcion;
        Precio = articulo.Id == 0 && articulo.Precio == 0 ? null : articulo.Precio;
        Unidad = Unidades.FirstOrDefault(u => u.Codigo == articulo.UnidadCodigo) ?? Unidades[0];
        Tratamiento = Tratamientos.FirstOrDefault(t => t.Id == articulo.TratamientoId) ?? Tratamientos.FirstOrDefault(t => t.Codigo == habitual) ?? Tratamientos[0];
        LlevaRetencion = articulo.LlevaRetencion;
    }

    public override string Titulo => _original.Id == 0 ? "Producto o servicio nuevo" : "Editar";

    public override bool EsPanel => true;

    public bool YaExiste => _original.Id != 0;

    public IReadOnlyList<Unidad> Unidades { get; }

    public IReadOnlyList<TratamientoFiscal> Tratamientos { get; }

    [ObservableProperty]
    public partial string Nombre { get; set; }

    [ObservableProperty]
    public partial string Descripcion { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConImpuestos))]
    public partial decimal? Precio { get; set; }

    [ObservableProperty]
    public partial Unidad? Unidad { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ConImpuestos))]
    public partial TratamientoFiscal? Tratamiento { get; set; }

    [ObservableProperty]
    public partial bool LlevaRetencion { get; set; }

    public string ConImpuestos => Precio is { } p && Tratamiento?.Tipo is { } tipo && tipo > 0 ? $"{Formato.Euros(decimal.Round(p * (1 + ((tipo + (Tratamiento.Recargo ?? 0)) / 100)), 2, MidpointRounding.AwayFromZero))} con IVA" : "";

    [RelayCommand]
    private async Task ConIva()
    {
        if (Tratamiento is { } t && await Ventana.PreguntarAsync(new DialogoPrecioConIva(P, Ventana, t)) is { } sin) Precio = sin.Valor;
    }

    [RelayCommand]
    private Task Guardar() => IntentarAsync(async () =>
    {
        if (Precio is null) throw new Dominio.ReglaNegocioException([new(nameof(Articulo.Precio), "Escribe el precio.")]);
        var a = _original with { Nombre = Nombre, Descripcion = Descripcion, Precio = Precio.Value, UnidadCodigo = Unidad?.Codigo ?? Unidad.PorDefecto, TratamientoId = Tratamiento!.Id, LlevaRetencion = LlevaRetencion };
        Responder(await Hacer(() => P.Articulos.Guardar(a)));
    });
}

public sealed record FilaArticulo(Articulo A, string Unidad, string Iva)
{
    public string Nombre => A.Nombre;
    public string Precio => Formato.Precio(A.Precio) + Formato.EspacioDuro + "€";
}

/// <summary>«Elegir de mis productos y servicios», con búsqueda.</summary>
public sealed partial class DialogoElegirArticulo : Dialogo<Articulo>
{
    private readonly IReadOnlyList<Unidad> _unidades;
    private readonly IReadOnlyList<TratamientoFiscal> _tratamientos;

    public DialogoElegirArticulo(Programa programa, IAnfitrion ventana) : base(programa, ventana)
    {
        _unidades = programa.Configuracion.Unidades();
        _tratamientos = programa.Configuracion.Tratamientos();
        Buscar();
    }

    public override string Titulo => "Mis productos y servicios";

    public override double Ancho => 640;

    [ObservableProperty]
    public partial string Texto { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Vacio), nameof(TextoVacio))]
    public partial IReadOnlyList<FilaArticulo> Filas { get; set; } = [];

    [ObservableProperty]
    public partial FilaArticulo? Elegida { get; set; }

    public bool Vacio => Filas.Count == 0;

    public string TextoVacio => Texto.Length > 0 ? $"No hay nada con «{Texto}»." : "Guarda aquí lo que facturas a menudo y no tendrás que volver a escribirlo.";

    partial void OnTextoChanged(string value) => Buscar();

    [RelayCommand]
    private void Elegir(FilaArticulo? fila)
    {
        if ((fila ?? Elegida) is { } f) Responder(f.A);
    }

    [RelayCommand]
    private async Task Nuevo()
    {
        if (await Ventana.PreguntarAsync(new DialogoArticulo(P, Ventana, new Articulo { Nombre = ModeloInicio.Mayuscula(Texto) })) is { } a) Responder(a);
    }

    private void Buscar()
    {
        Filas = [.. P.Articulos.Buscar(Texto, limite: 50).Select(a => Fila(a, _unidades, _tratamientos))];
        Elegida = Texto.Length > 0 ? Filas.FirstOrDefault() : null;
    }

    internal static FilaArticulo Fila(Articulo a, IReadOnlyList<Unidad> unidades, IReadOnlyList<TratamientoFiscal> tratamientos) =>
        new(a, unidades.FirstOrDefault(u => u.Codigo == a.UnidadCodigo)?.Nombre ?? "", tratamientos.FirstOrDefault(t => t.Id == a.TratamientoId)?.Etiqueta ?? "");
}

public sealed record PrecioSinIva(decimal Valor);

/// <summary>El cliente suele hablar de precios con IVA: se escribe ese y el programa calcula el otro.</summary>
public sealed partial class DialogoPrecioConIva(Programa programa, IAnfitrion ventana, TratamientoFiscal tratamiento) : Dialogo<PrecioSinIva>(programa, ventana)
{
    public override string Titulo => "Precio con IVA incluido";

    public override double Ancho => 420;

    public string Rotulo => $"Precio final, con IVA del {tratamiento.Etiqueta}";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Resultado))]
    [NotifyCanExecuteChangedFor(nameof(UsarCommand))]
    public partial decimal? ConIva { get; set; }

    public string Resultado => ConIva is { } c ? $"Sin IVA: {Formato.Precio(Calcular(c))} €" : "";

    private bool HayPrecio => ConIva is not null;

    [RelayCommand(CanExecute = nameof(HayPrecio))]
    private void Usar() => Responder(new PrecioSinIva(Calcular(ConIva!.Value)));

    private decimal Calcular(decimal conIva) => CalculadoraDocumento.PrecioSinImpuestos(conIva, tratamiento);
}

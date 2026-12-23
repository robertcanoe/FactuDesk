using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Identificadores;
using FactuDesk.Dominio.Presupuestos;

namespace FactuDesk.Escritorio.Modelos;

public sealed record FilaCliente(ClienteResumen C, DateOnly Hoy)
{
    public string Nombre => C.Nombre;
    public string Nif => C.IdNumero ?? "Sin NIF";
    public string Facturado => C.FacturadoTotal == 0 ? "—" : Formato.Euros(C.FacturadoTotal);
    public string Pendiente => C.Pendiente == 0 ? "—" : Formato.Euros(C.Pendiente);
    public string Desde => C is { Pendiente: > 0, DebeDesde: { } d } ? $"Desde el {Formato.Fecha(d)}{(C.FacturasVencidas > 0 ? $" · {Formato.Plural(C.FacturasVencidas, "vencida", "vencidas")}" : "")}" : "";
    public Etiqueta? Vencida => C.FacturasVencidas > 0 ? new Etiqueta("", "Aviso", Tono.Mal) : null;
    public string Leida => $"{Nombre}, {Nif}, pendiente {Pendiente}";
}

public sealed partial class ModeloClientes(Programa programa, IAnfitrion ventana) : Pagina(programa, ventana)
{
    public override string Titulo => "Clientes";

    public override string Ayuda => "clientes";

    [ObservableProperty]
    public partial string Texto { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Todos))]
    public partial bool SoloDeudores { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Todos))]
    public partial bool Archivados { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Vacia), nameof(NoHayNinguno), nameof(TextoVacia), nameof(Pie))]
    public partial IReadOnlyList<FilaCliente> Filas { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Vacia), nameof(NoHayNinguno))]
    public partial bool Cargada { get; set; }

    public bool Todos { get => !SoloDeudores && !Archivados; set { if (value) (SoloDeudores, Archivados) = (false, false); } }
    public bool Vacia => Cargada && Filas.Count == 0;
    public bool NoHayNinguno => Vacia && Todos && Texto.Length == 0;
    public string TextoVacia => NoHayNinguno ? "Aún no tienes clientes. Se guardan solos la primera vez que les haces una factura." : SoloDeudores && Texto.Length == 0 ? "Nadie te debe dinero ahora mismo." : Texto.Length > 0 ? $"No hay ningún cliente con «{Texto}»." : "No hay clientes archivados.";
    public string Pie => Formato.Plural(Filas.Count, "cliente", "clientes") + (SoloDeudores ? $" · te deben {Formato.Euros(Filas.Sum(f => f.C.Pendiente))}" : "");

    public override Task CargarAsync() => IntentarAsync(LeerAsync);

    partial void OnTextoChanged(string value) => _ = LeerAsync();

    partial void OnSoloDeudoresChanged(bool value)
    {
        if (value) Archivados = false;
        _ = LeerAsync();
    }

    partial void OnArchivadosChanged(bool value)
    {
        if (value) SoloDeudores = false;
        _ = LeerAsync();
    }

    [RelayCommand]
    private Task Abrir(FilaCliente? fila) => fila is null ? Task.CompletedTask : Ventana.IrAsync(new ModeloFichaCliente(P, Ventana, fila.C.Id));

    [RelayCommand]
    private Task Factura(FilaCliente fila) => Ventana.IrASeccionAsync(Seccion.Facturas, new ModeloEditor(P, Ventana) { ParaCliente = fila.C.Id });

    [RelayCommand]
    private async Task Nuevo()
    {
        if (await Ventana.PreguntarAsync(new DialogoCliente(P, Ventana, new Cliente { Nombre = ModeloInicio.Mayuscula(Texto) })) is { } c) await Ventana.IrAsync(new ModeloFichaCliente(P, Ventana, c.Id));
    }

    [RelayCommand]
    private Task Importar() => IntentarAsync(async () =>
    {
        if (await Ventana.PreguntarAsync(new DialogoImportarClientes(P, Ventana)) is var n and > 0) Ventana.Avisar($"{Formato.Plural(n, "cliente añadido", "clientes añadidos")}");
        await LeerAsync();
    });

    private async Task LeerAsync()
    {
        var filtro = new FiltroClientes(Texto, SoloDeudores, Archivados, int.MaxValue);
        var lista = await Hacer(() => P.Clientes.Listar(filtro));
        if (filtro.Texto != Texto || filtro.SoloDeudores != SoloDeudores || filtro.Archivados != Archivados) return;
        Cargada = true;
        Filas = [.. lista.Select(c => new FilaCliente(c, Hoy))];
    }
}

public sealed record Dato(string Nombre, string Valor);

public sealed partial class ModeloFichaCliente(Programa programa, IAnfitrion ventana, long id) : Pagina(programa, ventana)
{
    public override string Titulo => Cliente?.Nombre ?? "Cliente";

    public override string Ayuda => "clientes";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Titulo), nameof(Linea), nameof(Datos), nameof(EstaActivo), nameof(EstaArchivado), nameof(EstaBloqueado))]
    public partial Cliente? Cliente { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FacturadoAnio), nameof(FacturadoTotal), nameof(Pendiente))]
    public partial ClienteResumen? Resumen { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinFacturas))]
    public partial IReadOnlyList<FilaFactura> Facturas { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SinPresupuestos))]
    public partial IReadOnlyList<FilaPresupuesto> Presupuestos { get; set; } = [];

    /// <summary>0: facturas. 1: presupuestos. 2: datos.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VerFacturas), nameof(VerPresupuestos), nameof(VerDatos))]
    public partial int Pestana { get; set; }

    public bool VerFacturas { get => Pestana == 0; set { if (value) Pestana = 0; } }
    public bool VerPresupuestos { get => Pestana == 1; set { if (value) Pestana = 1; } }
    public bool VerDatos { get => Pestana == 2; set { if (value) Pestana = 2; } }
    public bool SinFacturas => Facturas.Count == 0;
    public bool SinPresupuestos => Presupuestos.Count == 0;
    public bool EstaActivo => Cliente?.Estado == EstadoCliente.Activo;
    public bool EstaArchivado => Cliente?.Estado == EstadoCliente.Archivado;
    public bool EstaBloqueado => Cliente?.Estado == EstadoCliente.Bloqueado;
    public string TituloAnio => $"Facturado en {Hoy.Year}";
    public string FacturadoAnio => Formato.Euros(Resumen?.FacturadoAnio ?? 0);
    public string FacturadoTotal => Formato.Euros(Resumen?.FacturadoTotal ?? 0);
    public string Pendiente => Formato.Euros(Resumen?.Pendiente ?? 0) + (Resumen?.FacturasVencidas > 0 ? $" · {Formato.Plural(Resumen.FacturasVencidas, "vencida", "vencidas")}" : "");
    public string Linea => Cliente is not { } c ? "" : string.Join("  ·  ", new[] { c.IdNumero ?? "Sin NIF", DialogoCliente.NombreDe(c.Tipo), c.Email, c.Telefono }.Where(x => !string.IsNullOrEmpty(x)));

    public IReadOnlyList<Dato> Datos => Cliente is not { } c ? [] :
    [
        new("NIF", c.IdNumero is null ? "Falta" : c.IdNumero + (c.NifComprobadoEn is { } t ? $" (Hacienda lo conocía el {Formato.Fecha(DateOnly.FromDateTime(t.DateTime))})" : "")),
        new("Dirección", string.Join(", ", new[] { c.Direccion, $"{c.CodigoPostal} {c.Localidad}".Trim(), c.Provincia, c.Pais == "ES" ? null : Paises.Nombre(c.Pais) }.Where(x => !string.IsNullOrWhiteSpace(x))) is { Length: > 0 } d ? d : "—"),
        new("Correo", c.Email is null ? "—" : c.Email + (c.EmailAceptadoEn is { } desde ? $" (acepta facturas por correo desde el {Formato.Fecha(desde)})" : "")), new("Teléfono", c.Telefono ?? "—"),
        new("Retención", c.LlevaRetencion ? "Este cliente me retiene IRPF" : "No retiene"), new("Notas", c.Observaciones ?? "—"),
    ];

    public override Task CargarAsync() => IntentarAsync(async () =>
    {
        var (c, r, f, p) = await Hacer(() => (P.Clientes.Obtener(id) ?? throw new Dominio.ReglaNegocioException("Ese cliente ya no existe."), P.Clientes.Resumen(id), P.Facturas.Listar(new FiltroFacturas { ClienteId = id, Limite = int.MaxValue }), P.Presupuestos.Listar(VistaPresupuestos.Todos, "", id, int.MaxValue)));
        Cliente = c;
        Resumen = r;
        Facturas = [.. f.Select(x => new FilaFactura(x, Hoy))];
        Presupuestos = [.. p.Select(x => new FilaPresupuesto(x, Hoy))];
    });

    [RelayCommand]
    private async Task Editar()
    {
        if (Cliente is not null && await Ventana.PreguntarAsync(new DialogoCliente(P, Ventana, Cliente)) is not null) await CargarAsync();
    }

    [RelayCommand]
    private Task NuevaFactura() => Ventana.IrASeccionAsync(Seccion.Facturas, new ModeloEditor(P, Ventana) { ParaCliente = id });

    [RelayCommand]
    private Task NuevoPresupuesto() => Ventana.IrASeccionAsync(Seccion.Presupuestos, new ModeloEditor(P, Ventana, new Presupuesto()) { ParaCliente = id });

    [RelayCommand]
    private Task AbrirFactura(FilaFactura fila) => Ventana.IrAsync(AccionesFactura.PantallaDe(P, Ventana, fila.F));

    [RelayCommand]
    private Task AbrirPresupuesto(FilaPresupuesto fila) => Ventana.IrAsync(ModeloPresupuestos.PantallaDe(P, Ventana, fila.R));

    [RelayCommand]
    private Task Quitar() => IntentarAsync(async () =>
    {
        var texto = Facturas.Count + Presupuestos.Count == 0 ? "No tiene facturas ni presupuestos, así que se borrará del todo." : "Tiene facturas o presupuestos, así que no se borra: se archiva y deja de aparecer en las listas. Puedes recuperarlo cuando quieras.";
        if (await Ventana.PreguntarAsync(new DialogoConfirmar(P, Ventana, $"Quitar a {Cliente!.Nombre}", texto, Facturas.Count + Presupuestos.Count == 0 ? "Borrar" : "Archivar", peligro: true)) is null) return;
        var borrado = await Hacer(() => P.Clientes.QuitarOArchivar(id));
        Ventana.Avisar(borrado ? "Cliente borrado" : "Cliente archivado");
        await Ventana.IrASeccionAsync(Seccion.Clientes);
    });

    [RelayCommand]
    private async Task Recuperar()
    {
        if (await IntentarAsync(() => Hacer(() => P.Clientes.Recuperar(id)))) await CargarAsync();
    }

    /// <summary>El cliente pide que se borren sus datos, pero hay facturas que la ley obliga a conservar.</summary>
    [RelayCommand]
    private async Task Bloquear()
    {
        var bien = await IntentarAsync(async () =>
        {
            if (await Ventana.PreguntarAsync(new DialogoConfirmar(P, Ventana, "Ha pedido que borres sus datos", "La ley obliga a conservar sus facturas, así que los datos que hay en ellas no se pueden borrar todavía. Lo que se hace es bloquearlo: se borran el correo, el teléfono y las notas, y no se le puede volver a facturar.\n\nContéstale en el plazo de un mes.", "Bloquear", peligro: true)) is null) return;
            await Hacer(() => P.Clientes.Bloquear(id));
        });
        if (bien) await CargarAsync();
    }

    /// <summary>Derecho de acceso: un archivo con todo lo que hay guardado de esta persona.</summary>
    [RelayCommand]
    private Task Exportar() => IntentarAsync(async () =>
    {
        if (await Ventana.Archivos.GuardarComoAsync("Guardar los datos de este cliente", $"Datos de {Cliente!.Nombre}.zip", "ZIP", "zip") is not { } ruta) return;
        await Hacer(() => P.Exportacion.DeCliente(id, ruta));
        Ventana.Avisar("Guardado");
    });
}

/// <summary>Traer clientes de una hoja de cálculo. Enseña lo que ha entendido antes de guardar nada.</summary>
public sealed partial class DialogoImportarClientes(Programa programa, IAnfitrion ventana) : Dialogo<int>(programa, ventana)
{
    private Aplicacion.Clientes.LecturaClientes? _leidos;

    public override string Titulo => "Importar clientes";

    public override double Ancho => 720;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Hay))]
    [NotifyCanExecuteChangedFor(nameof(ImportarCommand))]
    public partial IReadOnlyList<string> Muestra { get; set; } = [];

    [ObservableProperty]
    public partial string Resumen { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<string> Avisos { get; set; } = [];

    public bool Hay => Muestra.Count > 0;

    [RelayCommand]
    private Task Elegir() => IntentarAsync(async () =>
    {
        if (await Ventana.Archivos.ElegirArchivoAsync("Elige la hoja con tus clientes", "Excel o CSV", "xlsx", "csv") is not { } ruta) return;
        _leidos = await Hacer(() => P.Importacion.Leer(ruta));
        Resumen = $"{Formato.Plural(_leidos.Clientes.Count, "cliente nuevo", "clientes nuevos")}" + (_leidos.YaEstaban > 0 ? $" · {_leidos.YaEstaban} ya los tenías y no se tocan" : "");
        Avisos = _leidos.Avisos;
        Muestra = [.. _leidos.Clientes.Take(8).Select(c => $"{c.Nombre} · {c.IdNumero ?? "sin NIF"} · {c.Localidad ?? "sin localidad"}")];
    });

    [RelayCommand(CanExecute = nameof(Hay))]
    private Task Importar() => IntentarAsync(async () => Responder(await Hacer(() => P.Importacion.Guardar(_leidos!))));
}

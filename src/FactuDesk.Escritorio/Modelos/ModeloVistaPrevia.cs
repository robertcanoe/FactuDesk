using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Aplicacion.Facturas;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Presupuestos;
using FactuDesk.Dominio.Series;

namespace FactuDesk.Escritorio.Modelos;

public sealed record FilaAviso(AvisoEmision A)
{
    public string Texto => A.Texto;

    /// <summary>Lo que impide emitir, o merece atención, lleva al sitio donde se arregla.</summary>
    public string? Arreglo => A.Nivel == NivelAviso.Correcto ? null : A.Campo switch
    {
        "Cliente" or "ClienteNif" or "ClienteDireccion" or "ClienteNombre" => "Abrir su ficha",
        "Programa" or "Certificado" => "Ir a solucionarlo",
        "Reloj" => null,
        _ => A.Nivel == NivelAviso.Impide ? "Volver y corregirlo" : null,
    };
    public Etiqueta Marca => A.Nivel switch { NivelAviso.Correcto => new("", "Hecho", Tono.Bien), NivelAviso.Atencion => new("", "Aviso", Tono.Ojo), _ => new("", "Error", Tono.Mal) };
}

/// <summary>Última mirada antes de emitir. Es la única confirmación importante del programa: dice qué va a pasar y si falta algo.</summary>
public sealed partial class ModeloVistaPrevia : Pagina
{
    private readonly Factura? _factura;
    private readonly Presupuesto? _presupuesto;

    public ModeloVistaPrevia(Programa programa, IAnfitrion ventana, Factura factura) : base(programa, ventana) => _factura = factura;

    public ModeloVistaPrevia(Programa programa, IAnfitrion ventana, Presupuesto presupuesto) : base(programa, ventana) => _presupuesto = presupuesto;

    public bool EsPresupuesto => _presupuesto is not null;

    public override string Titulo => "Vista previa";

    public override string Ayuda => EsPresupuesto ? "presupuestos" : "emitir";

    [ObservableProperty]
    public partial IReadOnlyList<Bitmap> Paginas { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<FilaAviso> Avisos { get; set; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(EmitirCommand))]
    [NotifyPropertyChangedFor(nameof(NoSePuede))]
    public partial bool SePuede { get; set; }

    [ObservableProperty]
    public partial bool Revisado { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<string> Consecuencias { get; set; } = [];

    public bool NoSePuede => Revisado && !SePuede;
    public string Boton => EsPresupuesto ? "Entregar presupuesto" : _factura!.EsRectificativa ? "Emitir factura rectificativa" : "Emitir factura";
    public string TituloConsecuencias => EsPresupuesto ? "Al entregarlo:" : "Al emitirla:";
    public string Final => EsPresupuesto ? "Si el cliente te pide un cambio, lo editas y lo vuelves a entregar: será otra revisión." : "Si luego hay un error, el programa te ayudará a corregirlo.";

    public override Task CargarAsync() => IntentarAsync(async () =>
    {
        var (pdf, avisos, consecuencias) = await Hacer(() =>
        {
            if (_presupuesto is { } p)
            {
                var numero = p.NumSerie ?? P.Configuracion.ProximoNumero(UsoSerie.Presupuesto);
                return (P.Presupuestos.VistaPrevia(p), P.Presupuestos.Revisar(p), (IReadOnlyList<string>)[p.NumSerie is null ? $"Tendrá el número {numero}" : $"Seguirá siendo el {numero}, en su revisión {p.RevisionDocumento + 1}", "Se guardará el PDF que recibe el cliente"]);
            }

            var f = _factura!;
            var numeroFactura = f.SerieId is { } id && P.Configuracion.Series().FirstOrDefault(s => s.Id == id) is { } serie && serie.Ejercicio == Hoy.Year ? serie.Siguiente : P.Configuracion.ProximoNumero(f.EsRectificativa ? UsoSerie.Rectificativa : UsoSerie.Factura);
            var certificado = P.Hacienda.Situacion().CertificadoElegido;
            return (P.Facturas.VistaPrevia(f), P.Facturas.Revisar(f), [$"Tendrá el número {numeroFactura} y la fecha de hoy, {Formato.Fecha(Hoy)}", certificado ? "Se comunicará a Hacienda" : "Quedará por comunicar a Hacienda hasta que elijas tu certificado", "Ya no se podrá modificar"]);
        });
        Paginas = await Hacer(() => VisorPdf.Paginas(pdf));
        Avisos = [.. avisos.OrderByDescending(a => a.Nivel).Select(a => new FilaAviso(a))];
        Consecuencias = consecuencias;
        Revisado = true;
        SePuede = avisos.All(a => a.Nivel != NivelAviso.Impide);
        OnPropertyChanged(nameof(NoSePuede));
    });

    [RelayCommand]
    private async Task Arreglar(FilaAviso aviso)
    {
        if (aviso.A.Campo.StartsWith("Cliente", StringComparison.Ordinal) && (_factura?.ClienteId ?? _presupuesto?.ClienteId) is { } id && P.Clientes.Obtener(id) is { } cliente)
        {
            if (await Ventana.PreguntarAsync(new DialogoCliente(P, Ventana, cliente)) is not null) await CargarAsync();
        }
        else if (aviso.A.Campo is "Programa" or "Certificado")
        {
            await Ventana.IrAsync(P.Configuracion.Emisor() is null ? new ModeloMisDatos(P, Ventana) : P.Conciliacion.Pendiente is not null ? new ModeloConciliacion(P, Ventana) : new ModeloHacienda(P, Ventana));
        }
        else
        {
            await Ventana.VolverAsync();
        }
    }

    public override Task AdelanteAsync() => SePuede ? EmitirAsync() : Task.CompletedTask;

    [RelayCommand]
    private Task Editar() => Ventana.VolverAsync();

    [RelayCommand(CanExecute = nameof(SePuede))]
    private Task Emitir() => EmitirAsync();

    private async Task EmitirAsync()
    {
        if (_presupuesto is { } p)
        {
            var bien = await IntentarAsync(async () =>
            {
                var d = await Hacer(() => P.Presupuestos.Entregar(p));
                await Ventana.IrASeccionAsync(Seccion.Presupuestos, new ModeloDetallePresupuesto(P, Ventana, d.PresupuestoId!.Value));
                Ventana.Avisar("Presupuesto listo para enviar o imprimir");
            });
            if (!bien) SePuede = false;
            return;
        }

        FacturaEmitida? emitida = null;
        string? carpeta = null;
        var hecho = await IntentarAsync(async () =>
        {
            emitida = await Hacer(() => P.Facturas.Emitir(_factura!.Id, _factura.Revision));
            P.Fondo.Avisar();
            try
            {
                carpeta = await Hacer(() => new AccionesFactura(P, Ventana).Publicar(emitida.Id));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                P.Registro.Anotar("Copia del PDF en la carpeta", e); // La factura ya está guardada: esto es solo una comodidad
            }
        });
        if (!hecho || emitida is null)
        {
            SePuede = false; // Lo que lo ha impedido está en el mensaje: hay que volver a revisar
            return;
        }

        Ventana.Refrescar();
        await Ventana.IrASeccionAsync(Seccion.Facturas, new ModeloDetalleFactura(P, Ventana, emitida.Id));
        await Ventana.PreguntarAsync(new DialogoEmitida(P, Ventana, emitida, carpeta));
    }
}

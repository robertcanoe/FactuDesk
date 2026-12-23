using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Fiscal.Verifactu;

namespace FactuDesk.Escritorio.Modelos;

public sealed record FilaCertificado(CertificadoInfo C, DateOnly Hoy, string? NifEmisor)
{
    public string Titular => C.Titular;
    public string Detalle => $"{(C.Nif is null ? "" : C.Nif + " · ")}{(C.Caducado(Hoy) ? "Caducado el" : "Caduca el")} {Formato.Fecha(C.CaducaEl)} · {C.Emisor}";
    public bool Vale => !C.Caducado(Hoy);
    public bool OtroNif => C.Nif is not null && NifEmisor is not null && C.Nif != NifEmisor;
    public string Aviso => C.Caducado(Hoy) ? "Ya no sirve" : OtroNif ? "Es de otro NIF" : "";
    public string Leida => $"{Titular}, {Detalle}. {Aviso}";
}

/// <summary>Elegir el certificado digital y probarlo. La usan Configuración y el asistente inicial.</summary>
public sealed partial class SelectorCertificado(Modelo dueno, Programa programa, IAnfitrion ventana) : Apartado(dueno)
{
    /// <summary>Lo que la pantalla quiera hacer después de elegir uno, haya funcionado o no.</summary>
    public Func<Task>? Despues { get; init; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoHay))]
    public partial IReadOnlyList<FilaCertificado> Certificados { get; set; } = [];

    [ObservableProperty]
    public partial FilaCertificado? Elegido { get; set; }

    [ObservableProperty]
    public partial string Resultado { get; set; } = "";

    [ObservableProperty]
    public partial bool Correcto { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NoHay))]
    public partial bool Leido { get; set; }

    public bool NoHay => Leido && Certificados.Count == 0;

    public async Task LeerAsync()
    {
        var hoy = programa.Reloj.Hoy;
        var (nif, huella) = (programa.Configuracion.Emisor()?.Nif, programa.Configuracion.Preferencia(p => p.CertificadoHuella));
        var lista = await Task.Run(() => programa.Entorno.Certificados.Disponibles());
        Certificados = [.. lista.Select(c => new FilaCertificado(c, hoy, nif)).OrderBy(c => !c.Vale).ThenBy(c => c.OtroNif)];
        Elegido = Certificados.FirstOrDefault(c => c.C.Huella == huella) ?? (Certificados.Where(c => c is { Vale: true, OtroNif: false }).ToList() is [var unico] ? unico : null);
        Leido = true;
    }

    [RelayCommand]
    private async Task Usar()
    {
        await IntentarAsync(UsarAsync);
        if (Despues is not null) await Despues();
    }

    [RelayCommand]
    private Task VolverALeer() => IntentarAsync(LeerAsync);

    [RelayCommand]
    private Task ComoConseguirlo() => ventana.PreguntarAsync(new DialogoAyuda(programa, ventana, "certificado"));

    /// <summary>Guarda el elegido y hace una consulta a Hacienda que no cambia nada.</summary>
    private async Task UsarAsync()
    {
        if (Elegido is not { } e) throw new Dominio.ReglaNegocioException("Elige un certificado de la lista.");
        if (!e.Vale) throw new Dominio.ReglaNegocioException("Ese certificado ya ha caducado. Elige otro o renuévalo.");
        if (e.OtroNif) throw new Dominio.ReglaNegocioException("Ese certificado es de otro NIF. Tiene que ser el tuyo, el mismo que sale en tus facturas.");
        await Task.Run(() => programa.Configuracion.Cambiar(p => p.CertificadoHuella = e.C.Huella));
        Resultado = "Probándolo con Hacienda…";
        var problema = await programa.Hacienda.ProbarCertificadoAsync(e.C.Huella);
        Correcto = problema is null;
        Resultado = problema is null ? "Funciona: Hacienda te ha reconocido." : $"{problema.Titulo}. {problema.Explicacion}";
        programa.Fondo.Avisar();
    }
}

public sealed record FilaPorResolver(FacturaPorResolver F)
{
    public string Texto => $"{F.NumSerie} · {F.Cliente}";
    public string Problema => F.Problema.Titulo;
    public Etiqueta Marca => new(F.Rechazada ? "Rechazada" : "Revisar", F.Rechazada ? "Error" : "Aviso", F.Rechazada ? Tono.Mal : Tono.Ojo);
}

public sealed partial class ModeloHacienda : Pagina
{
    public ModeloHacienda(Programa programa, IAnfitrion ventana) : base(programa, ventana) => Certificado = new SelectorCertificado(this, programa, ventana)
    {
        Despues = async () =>
        {
            await LeerAsync();
            ventana.Refrescar();
        },
    };

    public override string Titulo => "Hacienda";

    public override string Ayuda => "hacienda";

    public SelectorCertificado Certificado { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(TextoPendientes), nameof(TextoUltima), nameof(HayPendientes), nameof(ProblemaTitulo), nameof(ProblemaTexto), nameof(HayProblema))]
    public partial SituacionHaciendaGeneral? Situacion { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<FilaPorResolver> PorResolver { get; set; } = [];

    public bool EsDePruebas => P.Edicion.EsDePruebas;
    public string TextoPendientes => Situacion is not { } s ? "" : s.Pendientes == 0 ? s.PorResolver.Count == 0 ? "Todo comunicado." : "No queda nada por enviar." : $"{Formato.Plural(s.Pendientes, "factura espera", "facturas esperan")} a comunicarse{(s.MasAntiguo is { } t ? $", la primera desde el {Formato.FechaHora(t)}" : "")}. Se envían solas en cuanto se puede.";
    public string TextoUltima => Situacion?.UltimaRespuesta is { } t ? $"Última respuesta de Hacienda: {Formato.FechaHora(t)}" : "Aún no se ha comunicado nada.";
    public bool HayPendientes => Situacion is { Pendientes: > 0, CertificadoElegido: true };
    public bool HayProblema => Situacion?.UltimoProblema is not null;
    public string ProblemaTitulo => Situacion?.UltimoProblema?.Titulo ?? "";
    public string ProblemaTexto => Situacion?.UltimoProblema?.Explicacion ?? "";

    public override Task CargarAsync() => IntentarAsync(async () =>
    {
        await LeerAsync();
        if (!Certificado.Leido) await Certificado.LeerAsync();
    });

    [RelayCommand]
    private Task Comunicar() => IntentarAsync(async () =>
    {
        var c = await P.Hacienda.ComunicarAsync(yaMismo: true);
        await LeerAsync();
        Ventana.Refrescar();
        Ventana.Avisar(c.Fin switch
        {
            FinComunicacion.Comunicado => $"{Formato.Plural(c.Comunicadas, "factura comunicada", "facturas comunicadas")}",
            FinComunicacion.NadaPendiente => "No hay nada por enviar",
            FinComunicacion.Esperando => $"Hacienda pide esperar un poco{(c.ProximoIntento is { } t ? $", hasta las {t:HH:mm}" : "")}. Se enviará solo.",
            _ => c.Problema?.Titulo ?? "No se ha podido comunicar. Se volverá a intentar solo.",
        }, problema: c.Fin is not (FinComunicacion.Comunicado or FinComunicacion.NadaPendiente or FinComunicacion.Esperando));
    });

    [RelayCommand]
    private Task Abrir(FilaPorResolver fila) => Ventana.IrAsync(new ModeloDetalleFactura(P, Ventana, fila.F.FacturaId));

    private async Task LeerAsync()
    {
        Situacion = await Hacer(P.Hacienda.Situacion);
        PorResolver = [.. Situacion.PorResolver.Select(f => new FilaPorResolver(f))];
    }
}

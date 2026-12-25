using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Tiempo;

namespace FactuDesk.Aplicacion.Inicio;

/// <summary>A dónde lleva el botón de un aviso.</summary>
public enum AccionAviso
{
    Ninguna,
    ComprobarFacturasTrasRestaurar,
    VerHacienda,
    ElegirCertificado,
    HacerCopia,
    ConfigurarCopias,
    ImprimirHoja,
    ContinuarBorrador,
    Devolver,
    RevisarRetencion,
    VerIntegridad,
}

/// <param name="Grave">En rojo. Lo demás, en ámbar.</param>
public sealed record AvisoInicio(bool Grave, string Texto, AccionAviso Accion, string Boton, long? Id = null);

public sealed record ResumenInicio
{
    public int Anio { get; init; }
    public int Mes { get; init; }
    public decimal FacturadoAnio { get; init; }
    public int FacturasAnio { get; init; }
    public decimal FacturadoMes { get; init; }
    public int FacturasMes { get; init; }
    public decimal Pendiente { get; init; }
    public int FacturasPendientes { get; init; }
    public int FacturasVencidas { get; init; }
    public decimal CobradoAnio { get; init; }
    public int CobrosAnio { get; init; }

    /// <summary>Doce importes, de enero a diciembre.</summary>
    public IReadOnlyList<decimal> PorMeses { get; init; } = [];
    public IReadOnlyList<FacturaResumen> Ultimas { get; init; } = [];

    /// <summary>Lo que necesita atención, de más a menos importante.</summary>
    public IReadOnlyList<AvisoInicio> Avisos { get; init; } = [];
}

/// <summary>Lo que se ve al abrir el programa: cuatro cifras, un gráfico, las últimas facturas y lo que hay que hacer.</summary>
public sealed class ServicioInicio(IBaseDatos bd, IReloj reloj, ICertificados certificados, EdicionPrograma edicion)
{
    private const int DiasSinCopia = 7;
    private const int DiasAvisoCertificado = 30;
    private const int HorasSinComunicar = 24;

    public ResumenInicio Resumen() => bd.Leer(s =>
    {
        var hoy = reloj.Hoy;
        DateOnly desde = new(hoy.Year, 1, 1), hasta = new(hoy.Year, 12, 31);
        var meses = s.Informes.VentasPorMes(desde, hasta);
        var pendientes = s.Facturas.Listar(new FiltroFacturas { Vista = VistaFacturas.Pendientes, Limite = 100_000 }, hoy);
        var cobros = s.Informes.Cobros(desde, hasta);
        return new ResumenInicio
        {
            Anio = hoy.Year, Mes = hoy.Month, FacturadoAnio = meses.Sum(m => m.Base), FacturasAnio = meses.Sum(m => m.Facturas), FacturadoMes = meses.Where(m => m.Mes == hoy.Month).Sum(m => m.Base),
            FacturasMes = meses.Where(m => m.Mes == hoy.Month).Sum(m => m.Facturas), Pendiente = pendientes.Sum(f => f.Pendiente), FacturasPendientes = pendientes.Count,
            FacturasVencidas = pendientes.Count(f => f.Vencimiento < hoy), CobradoAnio = cobros.Sum(c => c.Importe), CobrosAnio = cobros.Count,
            PorMeses = [.. Enumerable.Range(1, 12).Select(m => meses.Where(x => x.Mes == m).Sum(x => x.Base))],
            Ultimas = s.Facturas.Listar(new FiltroFacturas { Vista = VistaFacturas.Todas, Limite = 8 }, hoy), Avisos = Avisos(s, hoy),
        };
    });

    private List<AvisoInicio> Avisos(ISesion s, DateOnly hoy)
    {
        var avisos = new List<AvisoInicio>();
        var p = s.Preferencias();
        var hayFacturas = s.Facturas.Ejercicios().Count > 0;

        if (p.ConciliacionDesde is { } desde)
            avisos.Add(new(true, $"Has restaurado una copia del {Formato.Fecha(desde)}. Antes de facturar hay que comprobar qué hiciste después.", AccionAviso.ComprobarFacturasTrasRestaurar, "Comprobar ahora"));

        if (s.Registros.PorResolver(100) is { Count: > 0 } porResolver)
            avisos.Add(new(porResolver.Any(r => r.Resultado == ResultadoRegistro.Incorrecto), porResolver.Count == 1 ? "Hacienda pide revisar una factura." : $"Hacienda pide revisar {porResolver.Count} facturas.", AccionAviso.VerHacienda, "Ver qué pasa"));

        Certificado(s, p, hoy, avisos);

        if (s.Registros.PendienteMasAntiguo() is { } antiguo && (reloj.Ahora - antiguo).TotalHours > HorasSinComunicar && avisos.All(a => a.Accion != AccionAviso.ElegirCertificado))
            avisos.Add(new(false, $"{Formato.Plural(s.Registros.ContarPendientes(), "factura espera", "facturas esperan")} a comunicarse a Hacienda desde el {Formato.FechaHora(antiguo)}.", AccionAviso.VerHacienda, "Ver detalle"));

        Copias(s, p, hayFacturas, avisos);

        // Desde el primer día: también se perderían los clientes y los presupuestos
        if (!p.HojaComprobada && (hayFacturas || p.AsistenteTerminado))
            avisos.Add(new(true, "Aún no has guardado tu hoja de recuperación. Sin ella, si se rompe el ordenador no podrás abrir las copias.", AccionAviso.ImprimirHoja, "Imprimirla"));

        if (p.PerfilFiscal is var perfil && perfil.AcabaElPeriodoDeInicio(hoy.Year) && p.AvisoRetencionVisto < hoy.Year)
            avisos.Add(new(false, $"Desde este año tu retención pasa del 7 % al {PerfilFiscal.RetencionGeneral:0} %. El programa ya la aplica en las facturas nuevas.", AccionAviso.RevisarRetencion, "Entendido"));

        if (s.Facturas.Listar(new FiltroFacturas { Vista = VistaFacturas.ADevolver }, hoy) is { Count: > 0 } sobra)
            avisos.Add(sobra is [var una] ? new(false, $"Tienes que devolver {Formato.Euros(-una.Pendiente)} a {una.ClienteNombre}.", AccionAviso.Devolver, "Ver la factura", una.Id)
                : new(false, $"Tienes que devolver {Formato.Euros(-sobra.Sum(f => f.Pendiente))} de {sobra.Count} facturas.", AccionAviso.Devolver, "Verlas"));

        if (s.Facturas.Listar(new FiltroFacturas { Vista = VistaFacturas.Borradores, Limite = 20 }, hoy) is { Count: > 0 } borradores)
            avisos.Add(new(false, borradores.Count == 1 ? $"Tienes una factura sin terminar{Para(borradores[0])}." : $"Tienes {borradores.Count} facturas sin terminar.", AccionAviso.ContinuarBorrador, "Continuar", borradores.Count == 1 ? borradores[0].Id : null));

        return [.. avisos.OrderByDescending(a => a.Grave)];
    }

    /// <summary>Lo que supone no tener un certificado que valga. La edición real no emite sin él.</summary>
    private string SinEl => edicion.EsDePruebas ? "Tus facturas se guardan, pero no se comunican." : "Sin él no puedes facturar.";

    private void Certificado(ISesion s, Preferencias p, DateOnly hoy, List<AvisoInicio> avisos)
    {
        var porComunicar = s.Registros.ContarPendientes();
        if (p.CertificadoHuella is not { } huella)
        {
            if (porComunicar > 0 || (!edicion.EsDePruebas && p.AsistenteTerminado))
                avisos.Add(new(false, porComunicar > 0 ? $"{Formato.Plural(porComunicar, "factura", "facturas")} por comunicar: falta elegir tu certificado digital." : "Para emitir facturas falta elegir tu certificado digital.", AccionAviso.ElegirCertificado, "Elegirlo"));
        }
        else if (certificados.Buscar(huella) is not { } c)
        {
            avisos.Add(new(true, $"No encontramos tu certificado digital en este ordenador. {SinEl}", AccionAviso.ElegirCertificado, "Elegir otro"));
        }
        else if (c.Caducado(hoy))
        {
            avisos.Add(new(true, $"Tu certificado caducó el {Formato.Fecha(c.CaducaEl)}. {SinEl}", AccionAviso.ElegirCertificado, "Elegir otro"));
        }
        else if (c.DiasQueLeQuedan(hoy) <= DiasAvisoCertificado)
        {
            avisos.Add(new(false, $"Tu certificado caduca {(c.DiasQueLeQuedan(hoy) == 0 ? "hoy" : $"en {Formato.Plural(c.DiasQueLeQuedan(hoy), "día", "días")}")}. {(edicion.EsDePruebas ? "Sin él no podremos comunicar tus facturas." : "Sin él no podrás facturar.")}", AccionAviso.ElegirCertificado, "Cómo renovarlo"));
        }
    }

    private void Copias(ISesion s, Preferencias p, bool hayFacturas, List<AvisoInicio> avisos)
    {
        if (!hayFacturas) return;
        var destinos = s.Copias.Destinos().Where(d => d.Activo).ToList();
        if (p.FrecuenciaCopia == FrecuenciaCopia.Nunca || destinos.Count == 0)
        {
            avisos.Add(new(true, "No se están haciendo copias de seguridad. Si se rompe este ordenador, lo pierdes todo.", AccionAviso.ConfigurarCopias, "Configurarlas"));
            return;
        }

        // Las que se quedan aquí porque el USB no está no cuentan: se romperían con el ordenador
        var ultima = s.Copias.UltimaEnDestino();
        var dias = ultima?.TerminadaEn is { } t ? (int)(reloj.Ahora - t).TotalDays : int.MaxValue;
        var donde = string.Join(" ni en ", destinos.Select(d => $"«{d.Nombre}»"));
        if (ultima is null) avisos.Add(new(true, s.Copias.UltimaVerificada() is null ? "Aún no tienes ninguna copia de seguridad." : $"Aún no tienes ninguna copia fuera de este ordenador. Conecta {string.Join(" o ", destinos.Select(d => $"«{d.Nombre}»"))}.", AccionAviso.HacerCopia, "Hacer copia ahora"));
        else if (dias >= DiasSinCopia) avisos.Add(new(true, $"Hace {dias} días que no se guarda una copia en {donde}. Si se rompe este ordenador, pierdes lo de después.", AccionAviso.HacerCopia, "Hacer copia ahora"));
        else if (s.Copias.Ultimas(1) is [{ Correcta: false } fallida]) avisos.Add(new(false, $"La última copia no se pudo guardar: {fallida.Error} Tus datos siguen bien en este ordenador.", AccionAviso.HacerCopia, "Reintentar"));
    }

    private static string Para(FacturaResumen f) => f.ClienteNombre.Length == 0 ? "" : $" para {f.ClienteNombre}";
}

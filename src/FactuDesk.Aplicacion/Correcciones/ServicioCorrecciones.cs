using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Facturas;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Cobros;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Series;
using FactuDesk.Dominio.Tiempo;

namespace FactuDesk.Aplicacion.Correcciones;

/// <param name="PorQueNo">Si no es nulo, ese camino no se puede tomar y aquí se explica por qué.</param>
/// <param name="NumeroNuevo">El que llevaría la rectificativa.</param>
public sealed record PropuestaCorreccion(DecisionCorreccion Decision, string? PorQueNo, string? NumeroNuevo);

/// <summary>Una factura emitida no se cambia ni se borra: se rectifica o se anula, según lo que haya pasado.</summary>
public sealed class ServicioCorrecciones(IBaseDatos bd, IReloj reloj, IModuloFiscal fiscal)
{
    public PropuestaCorreccion Proponer(long facturaId, QueHaPasado motivo) => bd.Leer(s =>
    {
        var f = s.Facturas.Obtener(facturaId) ?? throw new ReglaNegocioException("Esa factura ya no existe.");
        var decision = DecisorCorreccion.Decidir(motivo, f.EsSimplificada);
        var numero = decision.Via == ViaCorreccion.Rectificativa ? s.Series.Predeterminada(UsoSerie.Rectificativa, reloj.Hoy.Year)?.Siguiente : null;
        return new PropuestaCorreccion(decision, PorQueNo(s, f, decision), numero);
    });

    /// <summary>Prepara el borrador de la rectificativa, con los datos de la original ya puestos. Si ya había uno a medias, lo devuelve.</summary>
    public Factura PrepararRectificativa(long facturaId, QueHaPasado motivo, string explicacion) => bd.Escribir(s =>
    {
        var original = s.Facturas.Obtener(facturaId) ?? throw new ReglaNegocioException("Esa factura ya no existe.");
        var decision = DecisorCorreccion.Decidir(motivo, original.EsSimplificada);
        if (decision.Via != ViaCorreccion.Rectificativa) throw new ReglaNegocioException(decision.Explicacion);
        if (PorQueNo(s, original, decision) is { } porQueNo) throw new ReglaNegocioException(porQueNo);

        if (s.Facturas.BorradorQueCorrige(facturaId) is { } previo && s.Facturas.Obtener(previo) is { } yaEmpezado)
        {
            if (yaEmpezado.Tipo == decision.Tipo && yaEmpezado.Rectificacion == decision.Modo) return Seguir(s, ServicioFacturas.Cargar(s, previo)!, motivo, explicacion);
            s.Facturas.CambiarEstadoBorrador(previo, EstadoFactura.Descartada, reloj.Ahora); // Ha elegido otro motivo: el anterior ya no sirve
        }

        var esAbono = decision.Modo == ModoRectificacion.Diferencias;
        var borrador = new Factura
        {
            Uid = Guid.NewGuid(), Tipo = decision.Tipo!.Value, Rectificacion = decision.Modo, MotivoRectificacion = string.IsNullOrWhiteSpace(explicacion) ? MotivoHabitual(motivo) : explicacion.Trim(),
            ClienteId = original.ClienteId, FechaOperacion = original.FechaDevengo, Observaciones = esAbono ? null : original.Observaciones, FormaPagoId = original.FormaPagoId,
            PorcentajeRetencion = original.PorcentajeRetencion, PresupuestoId = original.PresupuestoId, DiasVencimiento = 0,
            Lineas = esAbono ? [.. original.Lineas.Select(EnNegativo)] : original.Lineas,
            BaseRectificada = esAbono ? null : original.Base, CuotaRectificada = esAbono ? null : original.Cuota, RecargoRectificado = esAbono ? null : original.Recargo,
            Relaciones = [new RelacionFactura(ClaseRelacion.Rectifica, original.Id, original.NumSerie!, original.FechaExpedicion!.Value)],
        };
        var guardado = ServicioFacturas.GuardarEn(s, borrador, reloj);
        s.Auditoria.Anotar("CORRECCION_PREPARADA", "factura", original.Id, new { Motivo = motivo.ToString() });
        return guardado;
    });

    /// <summary>
    /// Anula una factura que no debió existir: lo comunica a la AEAT y conserva el número, que no se vuelve a usar.
    /// </summary>
    public void Anular(long facturaId, string motivo) => bd.Escribir(s =>
    {
        if (string.IsNullOrWhiteSpace(motivo)) throw new ReglaNegocioException([new(nameof(motivo), "Explica en pocas palabras por qué no debió existir.")]);
        var f = s.Facturas.Obtener(facturaId) ?? throw new ReglaNegocioException("Esa factura ya no existe.");
        if (PorQueNo(s, f, DecisorCorreccion.Decidir(QueHaPasado.NoDebioExistir, f.EsSimplificada)) is { } porQueNo) throw new ReglaNegocioException(porQueNo);
        if (fiscal.PorQueNoSePuedeEmitir(s) is { } impedimento) throw new ReglaNegocioException(impedimento);

        // Si era una rectificativa, deshace los ajustes de saldo que ella misma creó.
        foreach (var otra in f.Relaciones.Select(r => r.RelacionadaId).Append(f.Id))
            foreach (var c in s.Cobros.DeFactura(otra).Where(c => c is { Clase: ClaseCobro.Compensacion, Anulado: false } && (c.FacturaId == f.Id || c.FacturaOrigenId == f.Id)))
                s.Cobros.Anular(c.Id, $"Se anula la factura {f.NumSerie}", reloj.Ahora);

        var emisor = s.Emisores.Version(f.EmisorVersionId!.Value)!;
        s.Registros.Insertar(fiscal.GenerarAnulacion(s, f, emisor));
        s.Facturas.Anular(facturaId, motivo.Trim(), reloj.Ahora);
        s.Auditoria.Anotar("FACTURA_ANULADA", "factura", facturaId, new { f.NumSerie });
    });

    private string? PorQueNo(ISesion s, Factura f, DecisionCorreccion decision)
    {
        var correcciones = s.Facturas.QueCorrigen(f.Id).Select(r => s.Facturas.Obtener(r.Id)!).ToList();
        if (decision.Via == ViaCorreccion.Anulacion)
        {
            var cobros = s.Cobros.DeFactura(f.Id).Any(c => c is { Anulado: false } && c.Clase != ClaseCobro.Compensacion);
            var enviada = s.Correos.DeFactura(f.Id).Any(c => c.Estado is EstadoCorreo.Enviado or EstadoCorreo.Dudoso or EstadoCorreo.Abierto);
            return DecisorCorreccion.PorQueNoSePuedeAnular(f, cobros, enviada, correcciones.Count > 0);
        }

        if (decision.Via != ViaCorreccion.Rectificativa) return null;
        if (DecisorCorreccion.PorQueNoSePuedeRectificar(f, correcciones.Any(c => c.Rectificacion == ModoRectificacion.Sustitucion), reloj.Hoy) is { } motivo) return motivo;
        if (f.Procedencia == Procedencia.Recuperada && f.Lineas.Count == 0) return "Esta factura se recuperó de Hacienda sin su detalle. Completa antes sus conceptos.";
        if (decision.Modo == ModoRectificacion.Sustitucion && correcciones.FirstOrDefault() is { } abono)
            return $"Esta factura ya tiene el abono {abono.NumSerie}. Sustituirla ahora descuadraría las cuentas: corrige la diferencia con otro abono, eligiendo la primera opción, o consulta con tu asesor.";
        return null;
    }

    /// <summary>
    /// Sigue con la rectificativa que ya estaba a medias. Dos respuestas distintas pueden llevar al mismo documento: lo que se haya escrito en él se
    /// respeta, pero el motivo que se imprime es el que se acaba de elegir.
    /// </summary>
    private Factura Seguir(ISesion s, Factura borrador, QueHaPasado motivo, string explicacion)
    {
        var deFabrica = Enum.GetValues<QueHaPasado>().Any(m => MotivoHabitual(m) == borrador.MotivoRectificacion);
        var nuevo = !string.IsNullOrWhiteSpace(explicacion) ? explicacion.Trim() : deFabrica ? MotivoHabitual(motivo) : borrador.MotivoRectificacion;
        return nuevo == borrador.MotivoRectificacion ? borrador : ServicioFacturas.GuardarEn(s, borrador with { MotivoRectificacion = nuevo }, reloj);
    }

    private static LineaDocumento EnNegativo(LineaDocumento l) => l.Clase == ClaseLinea.Suplido ? l with { Importe = -l.Importe } : l with { Cantidad = -l.Cantidad };

    private static string MotivoHabitual(QueHaPasado motivo) => motivo switch
    {
        QueHaPasado.DevolucionODescuento => "Devolución o descuento posterior",
        QueHaPasado.ImporteEquivocado => "Error en los datos de la factura",
        QueHaPasado.IvaEquivocado => "Error en el IVA",
        QueHaPasado.DatosDelCliente => "Error en los datos del cliente",
        _ => "",
    };
}

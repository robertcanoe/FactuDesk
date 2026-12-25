using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Cobros;
using FactuDesk.Dominio.Facturas;

namespace FactuDesk.Aplicacion.Correcciones;

/// <summary>Lo que se debe de cada factura cambia al corregirla, y vuelve a como estaba si la corrección se anula (docs/DATABASE_DESIGN.md §8.2).</summary>
public static class AjustesSaldo
{
    /// <param name="f">La rectificativa, ya emitida. Con cualquier otra factura no hay nada que ajustar.</param>
    public static void Hacer(ISesion s, Factura f, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(f);
        if (!f.EsRectificativa) return;
        foreach (var r in f.Relaciones.Where(r => r.Clase == ClaseRelacion.Rectifica))
        {
            var original = s.Facturas.Obtener(r.RelacionadaId)!;
            if (original.Estado != EstadoFactura.Emitida) continue;
            var cobrado = s.Cobros.CobradoDe(original.Id);
            var pendiente = original.TotalPagar - cobrado;
            var c = f.Rectificacion == ModoRectificacion.Sustitucion ? Compensaciones.PorSustitucion(pendiente, cobrado) : Compensaciones.PorDiferencias(f.TotalPagar, pendiente);
            Anotar(original.Id, f.Id, c.EnLaOriginal);
            Anotar(f.Id, original.Id, c.EnLaNueva);
        }

        void Anotar(long factura, long origen, decimal importe)
        {
            if (importe != 0)
                s.Cobros.Insertar(new Cobro { Uid = Guid.NewGuid(), FacturaId = factura, Clase = ClaseCobro.Compensacion, Fecha = f.FechaExpedicion!.Value, Importe = importe, FacturaOrigenId = origen, CreadoEn = ahora });
        }
    }

    /// <summary>Se anula la rectificativa: deja de contar lo que ella ajustó.</summary>
    public static void Deshacer(ISesion s, Factura f, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(f);
        foreach (var otra in f.Relaciones.Select(r => r.RelacionadaId).Append(f.Id))
            foreach (var c in s.Cobros.DeFactura(otra).Where(c => c is { Clase: ClaseCobro.Compensacion, Anulado: false } && (c.FacturaId == f.Id || c.FacturaOrigenId == f.Id)))
                s.Cobros.Anular(c.Id, $"Se anula la factura {f.NumSerie}", ahora);
    }
}

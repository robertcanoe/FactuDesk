using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Cobros;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Tiempo;

namespace FactuDesk.Aplicacion.Cobros;

/// <param name="Uid">Se crea al abrir la ventana. Pulsar dos veces, o repetir tras un corte, no cobra dos veces.</param>
/// <param name="Importe">Positivo si entra dinero; negativo si se devuelve.</param>
public sealed record PeticionCobro(Guid Uid, long FacturaId, decimal Importe, DateOnly Fecha, long? FormaPagoId, string? Nota = null, string? Referencia = null);

/// <param name="Resultado">«Quedará cobrada del todo» o «Quedarán pendientes 184,00 €».</param>
/// <param name="Preguntas">Lo que hay que confirmar antes de registrar.</param>
public sealed record EfectoCobro(string Resultado, IReadOnlyList<string> Preguntas, decimal Pendiente);

public sealed class ServicioCobros(IBaseDatos bd, IReloj reloj)
{
    /// <summary>Lo que queda por cobrar. Negativo si hay que devolver.</summary>
    public decimal Pendiente(long facturaId) => bd.Leer(s => PendienteDe(s, facturaId));

    public IReadOnlyList<Cobro> De(long facturaId) => bd.Leer(s => s.Cobros.DeFactura(facturaId));

    /// <summary>Qué pasará si se registra. Se enseña mientras se escribe.</summary>
    public EfectoCobro Prever(PeticionCobro p) => bd.Leer(s => Efecto(s, p));

    /// <summary>Registra el cobro. Si hay preguntas sin confirmar, no lo hace y las devuelve.</summary>
    public EfectoCobro Registrar(PeticionCobro p, bool confirmado) => bd.Escribir(s =>
    {
        if (s.Cobros.Existe(p.Uid)) return Efecto(s, p) with { Preguntas = [] }; // Segunda pulsación: ya está hecho
        Validar(s, p);
        var efecto = Efecto(s, p);
        if (efecto.Preguntas.Count > 0 && !confirmado) return efecto;
        s.Cobros.Insertar(new Cobro
        {
            Uid = p.Uid, FacturaId = p.FacturaId, Clase = p.Importe > 0 ? ClaseCobro.Cobro : ClaseCobro.Devolucion, Fecha = p.Fecha, Importe = p.Importe, FormaPagoId = p.FormaPagoId,
            Referencia = string.IsNullOrWhiteSpace(p.Referencia) ? null : p.Referencia.Trim(), Nota = string.IsNullOrWhiteSpace(p.Nota) ? null : p.Nota.Trim(), CreadoEn = reloj.Ahora,
        });
        s.Auditoria.Anotar(p.Importe > 0 ? "COBRO_REGISTRADO" : "DEVOLUCION_REGISTRADA", "factura", p.FacturaId, new { p.Importe, p.Fecha });
        return efecto with { Preguntas = [] };
    });

    /// <summary>Un cobro equivocado se anula, con su motivo. No se borra.</summary>
    public void Anular(long cobroId, string motivo) => bd.Escribir(s =>
    {
        if (string.IsNullOrWhiteSpace(motivo)) throw new ReglaNegocioException([new(nameof(motivo), "Explica por qué se anula.")]);
        var c = s.Cobros.Obtener(cobroId) ?? throw new ReglaNegocioException("Ese cobro ya no existe.");
        if (c.Anulado) throw new ReglaNegocioException("Ese cobro ya estaba anulado.");
        if (c.Clase == ClaseCobro.Compensacion) throw new ReglaNegocioException("Este ajuste lo hizo el programa al corregir la factura y no se puede anular por separado.");
        s.Cobros.Anular(cobroId, motivo.Trim(), reloj.Ahora);
        s.Auditoria.Anotar("COBRO_ANULADO", "factura", c.FacturaId, new { c.Importe, c.Fecha });
    });

    private void Validar(ISesion s, PeticionCobro p)
    {
        var errores = new List<ErrorDato>();
        var f = s.Facturas.Obtener(p.FacturaId) ?? throw new ReglaNegocioException("Esa factura ya no existe.");
        if (f.Estado != EstadoFactura.Emitida) throw new ReglaNegocioException("Solo se cobran facturas emitidas que no estén anuladas.");
        if (p.Importe == 0) errores.Add(new(nameof(p.Importe), "Escribe el importe."));
        if (decimal.Round(p.Importe, 2) != p.Importe) errores.Add(new(nameof(p.Importe), "El importe lleva como mucho dos decimales."));
        if (p.Fecha > reloj.Hoy) errores.Add(new(nameof(p.Fecha), "La fecha no puede ser posterior a hoy."));
        if (p.Fecha < reloj.Hoy.AddYears(-10)) errores.Add(new(nameof(p.Fecha), "Revisa la fecha."));
        ReglaNegocioException.SiHay(errores);
    }

    private static EfectoCobro Efecto(ISesion s, PeticionCobro p)
    {
        var f = s.Facturas.Obtener(p.FacturaId) ?? throw new ReglaNegocioException("Esa factura ya no existe.");
        var pendiente = f.TotalPagar - s.Cobros.CobradoDe(p.FacturaId);
        var queda = s.Cobros.Existe(p.Uid) ? pendiente : pendiente - p.Importe;
        var preguntas = new List<string>();
        if (p.Importe > 0 && p.Importe > Math.Max(pendiente, 0)) preguntas.Add($"Es más de lo que se debe: sobran {Formato.Euros(p.Importe - Math.Max(pendiente, 0))}. ¿Es correcto?");
        if (p.Importe < 0 && p.Importe < Math.Min(pendiente, 0)) preguntas.Add($"Devuelves más de lo que corresponde: {Formato.Euros(Math.Min(pendiente, 0) - p.Importe)} de más. ¿Es correcto?");
        if (ReglasCobro.SuperaLimiteEfectivo(s.Catalogos.FormasPago().Any(x => x.Id == p.FormaPagoId && x.EsEfectivo), f.TotalFactura))
            preguntas.Add("La ley no permite pagos en efectivo de 1.000 € o más cuando interviene un profesional, aunque se haga en varias veces. ¿Lo registras de todas formas?");
        var resultado = queda switch
        {
            0 => pendiente < 0 ? "No quedará nada por devolver." : "Quedará cobrada del todo.",
            < 0 => $"Quedarán {Formato.Euros(-queda)} por devolver.",
            _ => $"Quedarán pendientes {Formato.Euros(queda)}.",
        };
        return new EfectoCobro(resultado, preguntas, pendiente);
    }

    private static decimal PendienteDe(ISesion s, long facturaId) =>
        (s.Facturas.Obtener(facturaId) ?? throw new ReglaNegocioException("Esa factura ya no existe.")).TotalPagar - s.Cobros.CobradoDe(facturaId);
}

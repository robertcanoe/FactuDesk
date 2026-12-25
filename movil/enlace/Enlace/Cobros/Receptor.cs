using FactuDesk.Aplicacion.Cobros;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Cobros;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Tiempo;
using FactuDesk.Enlace.Contrato;

namespace FactuDesk.Enlace.Cobros;

/// <summary>
/// Apunta en FactuDesk los cobros del móvil, con el mismo caso de uso que la ventana de cobro. Ante la duda no cambia ningún importe: lo
/// deja por revisar y se pregunta en el móvil. Las reglas y sus catorce casos están en movil/docs/ARQUITECTURA.md §4.
/// </summary>
internal sealed class Receptor(IBaseDatos bd, IReloj reloj, Estado estado, EdicionDatos edicion)
{
    private const int DiasRepetido = 3;
    private const long MaximoCentimos = 100_000_000_000; // Mil millones de euros. FactuDesk suma céntimos de 64 bits: un cobro mayor los desbordaría

    /// <summary>Se guarda como referencia del cobro en FactuDesk: así se sabe de dónde vino aunque se cambie de ordenador.</summary>
    public const string Procedencia = "Apuntado en el móvil";
    private const string Deshecho = "Deshecho desde el móvil";

    /// <summary>Las dudas de esta pasada. Hasta que se publiquen no las ha visto nadie.</summary>
    private readonly HashSet<Guid> _reciente = [];

    /// <summary>Hace lo que pide. Recibirlo otra vez no hace nada.</summary>
    public void Atender(Operacion o, string dispositivo)
    {
        if (estado.Buscar(o.Uid) is not null) return;
        var nueva = new Apuntada { Operacion = o, Dispositivo = dispositivo, Estado = EstadoOperacion.Aplicada, En = reloj.Ahora };
        switch (o.Tipo)
        {
            case var _ when o.Edicion is { } suya && suya != edicion:
                estado.Operaciones.Add(nueva with { Estado = EstadoOperacion.Descartada, Motivo = MotivoOperacion.NoValida });
                break;
            case TipoOperacion.Cobro:
                // Si la orden de deshacerlo llegó antes que él, no se llega a apuntar
                estado.Operaciones.Add(Deshecha(o.Uid) ? nueva with { Estado = EstadoOperacion.Descartada, Motivo = MotivoOperacion.Retirada } : Cobrar(nueva));
                break;
            case TipoOperacion.AnularCobro:
                estado.Operaciones.Add(nueva);
                Deshacer(o);
                if (estado.Buscar(o.Sobre) is { Operacion.Tipo: TipoOperacion.Cobro } cobro) Retirar(cobro);
                break;
            case TipoOperacion.Resolver when estado.Buscar(o.Sobre) is { Operacion.Tipo: TipoOperacion.Cobro } duda && o.Decision is not null:
                estado.Operaciones.Add(nueva);
                if (duda.Estado != EstadoOperacion.PorRevisar) break; // Ya se contestó desde otro móvil
                if (o.Pregunta is { } cual && cual != duda.En) break; // Contesta a otra pregunta: el móvil enseñará la de ahora
                if (o.Decision == DecisionMovil.Descartar) Retirar(duda);
                else estado.Cambiar(Cobrar(duda, aceptada: duda.Motivo));
                break;
            default:
                estado.Operaciones.Add(nueva with { Estado = EstadoOperacion.Descartada, Motivo = MotivoOperacion.NoValida });
                break;
        }
    }

    /// <summary>
    /// Si se ha restaurado una copia antigua de FactuDesk, faltarán cobros que ya se habían apuntado. Se vuelven a apuntar, con las mismas reglas. Lo
    /// que se contestó entonces era sobre otros datos: si hay duda, se pregunta otra vez.
    /// </summary>
    /// <returns>Cuántos faltaban.</returns>
    public int Reponer()
    {
        var cobros = estado.Operaciones.Where(a => a.Operacion.Tipo == TipoOperacion.Cobro).ToList();
        var (anulados, vuelven, faltan, yaSePueden) = bd.Leer(s => (
            // Alguien lo ha anulado en FactuDesk. Hay que recordarlo: si después se restaura una copia, no puede volver
            cobros.Where(a => a.Estado == EstadoOperacion.Aplicada && EnFactuDesk(s, a.Operacion) is { Anulado: true }).ToList(),
            // Y al revés: se había anulado allí, y se ha restaurado una copia en la que cuenta. Lo que se deshizo desde el móvil se vuelve a deshacer
            cobros.Where(a => a is { Estado: EstadoOperacion.Descartada, Motivo: MotivoOperacion.Retirada } && !Deshecha(a.Operacion.Uid) && EnFactuDesk(s, a.Operacion) is { Anulado: false }).ToList(),
            cobros.Where(a => a.Estado == EstadoOperacion.Aplicada && !s.Cobros.Existe(a.Operacion.Uid)).ToList(),
            // Su factura no estaba, y ahora sí: se restauró una copia que no era, y después la buena
            cobros.Where(a => a is { Estado: EstadoOperacion.PorRevisar, Motivo: MotivoOperacion.FacturaNoCobrable } && Cobrable(s, a.Operacion) is not null).ToList()));
        foreach (var a in anulados) Retirar(a);
        foreach (var a in vuelven) estado.Cambiar(a with { Estado = EstadoOperacion.Aplicada, Motivo = null, En = reloj.Ahora });
        foreach (var a in faltan.Concat(yaSePueden)) estado.Cambiar(Cobrar(a with { Aceptadas = [] }));
        foreach (var a in estado.Operaciones.Where(EsDeshacer)) Deshacer(a.Operacion);
        return faltan.Count;
    }

    /// <summary>Una orden de deshacer que se cumple. Las descartadas no: eran de otra edición, o no se entendían.</summary>
    private static bool EsDeshacer(Apuntada a) => a is { Operacion.Tipo: TipoOperacion.AnularCobro, Estado: not EstadoOperacion.Descartada };

    private bool Deshecha(Guid cobro) => estado.Operaciones.Any(a => EsDeshacer(a) && a.Operacion.Sobre == cobro);

    /// <summary>
    /// Al acabar de atender. Una duda se publica con todo lo que se haya apuntado en la misma pasada, y eso es lo que verá quien conteste: si con ella ha
    /// llegado otro cobro de la misma factura, no hay que volver a preguntar.
    /// </summary>
    public void Terminar()
    {
        foreach (var a in estado.Operaciones.Where(a => a.Estado == EstadoOperacion.PorRevisar && _reciente.Contains(a.Operacion.Uid)).ToList())
            estado.Cambiar(a with { Vistos = bd.Leer(s => Vigentes(s, a.Operacion)) });
    }

    /// <summary>Los cobros que cuentan en la factura.</summary>
    private static List<Guid> Vigentes(ISesion s, Operacion o) => Cobrable(s, o) is { } f ? [.. s.Cobros.DeFactura(f.Id).Where(c => !c.Anulado).Select(c => c.Uid)] : [];

    private static FacturaResumen? Cobrable(ISesion s, Operacion o) =>
        o is { Factura: { } uid, Numero: { } numero, FechaFactura: { } emitida } && s.Facturas.PorNumero(numero, emitida.Year) is { Estado: EstadoFactura.Emitida } f && s.Facturas.Obtener(f.Id)!.Uid == uid ? f : null;

    private static Cobro? EnFactuDesk(ISesion s, Operacion o) => o is { Numero: { } numero, FechaFactura: { } emitida } && s.Facturas.PorNumero(numero, emitida.Year) is { } f ? s.Cobros.DeFactura(f.Id).FirstOrDefault(c => c.Uid == o.Uid) : null;

    /// <summary>Todo en la misma transacción: entre mirar lo que se debe y apuntarlo no se puede colar otro cobro.</summary>
    /// <param name="aceptada">
    /// La duda a la que se acaba de contestar que sí. Solo vale si la factura tiene los mismos cobros que al preguntar: si entretanto se ha apuntado a
    /// mano en FactuDesk, ese «sí» lo apuntaría dos veces, y se pregunta otra vez desde el principio.
    /// </param>
    private Apuntada Cobrar(Apuntada a, MotivoOperacion? aceptada = null) => bd.Escribir(s =>
    {
        var hay = Vigentes(s, a.Operacion);
        if (aceptada is { } m) a = a with { Aceptadas = hay.ToHashSet().SetEquals(a.Vistos) ? [.. a.Aceptadas, m] : [] };
        var (resultado, motivo) = Decidir(s, a);
        if (resultado == EstadoOperacion.PorRevisar) _reciente.Add(a.Operacion.Uid);
        return a with { Estado = resultado, Motivo = motivo, Vistos = resultado == EstadoOperacion.PorRevisar ? hay : [], En = reloj.Ahora };
    });

    private (EstadoOperacion, MotivoOperacion?) Decidir(ISesion s, Apuntada a)
    {
        var o = a.Operacion;
        if (s.Cobros.Existe(o.Uid)) return (EstadoOperacion.Aplicada, null);
        if (o is not { Factura: not null, Numero: not null, FechaFactura: not null, Importe: > 0 and <= MaximoCentimos and var centimos, Fecha: { } fecha }) return (EstadoOperacion.Descartada, MotivoOperacion.NoValida);

        if (Cobrable(s, o) is not { } f) return Duda(MotivoOperacion.FacturaNoCobrable);
        if (fecha > reloj.Hoy) return Duda(MotivoOperacion.FechaFutura);
        var importe = Serializacion.Euros(centimos);
        if (importe > Math.Max(f.Pendiente, 0) && !a.Aceptadas.Contains(MotivoOperacion.SuperaLoPendiente)) return Duda(MotivoOperacion.SuperaLoPendiente);
        // Si ya constaba cobrada del todo, lo que se preguntó fue precisamente si era el mismo cobro
        var yaSeSabe = a.Aceptadas.Contains(MotivoOperacion.PosibleRepetido) || (f.Pendiente <= 0 && a.Aceptadas.Contains(MotivoOperacion.SuperaLoPendiente));
        // Nadie tarda un año en enviar un cobro. Podría ser uno que se deshizo y del que ya no queda recuerdo
        if (!yaSeSabe && reloj.Ahora - o.CreadaEn > Sincronizador.SeRecuerda) return Duda(MotivoOperacion.PosibleRepetido);
        if (!yaSeSabe && s.Cobros.DeFactura(f.Id).Any(c => EsElMismo(c, importe, fecha, a.Dispositivo))) return Duda(MotivoOperacion.PosibleRepetido);

        try
        {
            var forma = s.Catalogos.FormasPago().Any(x => x.Id == o.FormaPago) ? o.FormaPago : null;
            new ServicioCobros(new EnEstaSesion(s), reloj).Registrar(new PeticionCobro(o.Uid, f.Id, importe, fecha, forma, o.Nota, Procedencia), confirmado: true);
            return (EstadoOperacion.Aplicada, null);
        }
        catch (ReglaNegocioException)
        {
            return (EstadoOperacion.Descartada, MotivoOperacion.NoValida);
        }

        static (EstadoOperacion, MotivoOperacion?) Duda(MotivoOperacion m) => (EstadoOperacion.PorRevisar, m);
    }

    /// <summary>¿Parece el mismo cobro, apuntado en dos sitios? Dos iguales desde el mismo móvil no lo parecen: ese móvil ya veía el primero.</summary>
    private bool EsElMismo(Cobro c, decimal importe, DateOnly fecha, string dispositivo) => !c.Anulado && c.Clase == ClaseCobro.Cobro && c.Importe == importe
        && Math.Abs(c.Fecha.DayNumber - fecha.DayNumber) <= DiasRepetido && estado.Buscar(c.Uid)?.Dispositivo != dispositivo;

    private void Retirar(Apuntada cobro) => estado.Cambiar(cobro with { Estado = EstadoOperacion.Descartada, Motivo = MotivoOperacion.Retirada, En = reloj.Ahora });

    /// <summary>
    /// Anula el cobro si llegó a apuntarse. Queda en FactuDesk con su motivo; no se borra. Desde el móvil solo se deshace lo que se hizo en él:
    /// lo apuntado en el ordenador se corrige en el ordenador.
    /// </summary>
    private void Deshacer(Operacion orden) => bd.Escribir(s =>
    {
        var cobro = estado.Buscar(orden.Sobre)?.Operacion ?? orden; // Si no lo recuerda, es de antes de cambiar de ordenador
        if (cobro is not { Numero: { } numero, FechaFactura: { } emitida } || s.Facturas.PorNumero(numero, emitida.Year) is not { } f) return;
        if (s.Cobros.DeFactura(f.Id).FirstOrDefault(c => c.Uid == orden.Sobre) is { Anulado: false, Referencia: Procedencia } c) new ServicioCobros(new EnEstaSesion(s), reloj).Anular(c.Id, Deshecho);
    });

    /// <summary>Hace que un caso de uso trabaje dentro de una transacción que ya está abierta.</summary>
    private sealed class EnEstaSesion(ISesion s) : IBaseDatos
    {
        public T Leer<T>(Func<ISesion, T> consulta) => consulta(s);

        public T Escribir<T>(Func<ISesion, T> trabajo) => trabajo(s);
    }
}

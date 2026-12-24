using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Cobros;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Presupuestos;
using FactuDesk.Enlace.Cobros;
using FactuDesk.Enlace.Contrato;
using static FactuDesk.Enlace.Contrato.Serializacion;

namespace FactuDesk.Enlace.Datos;

/// <summary>Un PDF que el móvil debería poder ver.</summary>
/// <param name="Clave">Lo identifica en este ordenador: el <c>uid</c> de la factura, o el del presupuesto con su revisión.</param>
/// <param name="Hecho">Cuándo se hizo. Tras restaurar una copia, el mismo borrador se puede volver a emitir, y sale otro PDF.</param>
internal sealed record PdfPublicable(string Clave, DateOnly Fecha, long? FacturaId, long? PresupuestoId, DateTimeOffset? Hecho)
{
    /// <summary>Con qué nombre se recuerda que ya se ha leído.</summary>
    public string Recuerdo => $"{Clave}@{Hecho?.UtcTicks}";

    public static string De(FacturaPublicada f) => f.Uid.ToString("D");

    public static string De(PresupuestoPublicado p) => $"{p.Uid:D}-r{p.Revision}";
}

/// <summary>Todo lo que se publica, leído de una vez: las cifras y las listas son del mismo instante.</summary>
internal sealed record Foto(Resumen Resumen, PaqueteClientes Clientes, IReadOnlyList<PaqueteFacturas> Facturas, IReadOnlyList<PaquetePresupuestos> Presupuestos, IReadOnlyList<PdfPublicable> Pdf)
{
    /// <summary>Añade a cada documento su PDF, si ya está subido. No se puede nombrar uno que el móvil no encontraría.</summary>
    public Foto ConPdf(IReadOnlyDictionary<string, DocumentoPublicado> subidos) => this with
    {
        Facturas = [.. Facturas.Select(p => p with { Facturas = [.. p.Facturas.Select(f => f with { Pdf = subidos.GetValueOrDefault(PdfPublicable.De(f)) })] })],
        Presupuestos = [.. Presupuestos.Select(a => a with { Presupuestos = [.. a.Presupuestos.Select(p => p with { Pdf = subidos.GetValueOrDefault(PdfPublicable.De(p)) })] })],
    };
}

/// <summary>
/// De los datos de FactuDesk a lo que ve el móvil. No calcula nada: las cifras salen de las mismas consultas que Inicio e Informes.
/// Quedan fuera los borradores, las notas internas, las cuentas bancarias, los registros de Hacienda y los clientes bloqueados.
/// </summary>
internal sealed class Lector
{
    private const int SinLimite = int.MaxValue;
    private const string NombreBloqueado = "Cliente bloqueado";
    private readonly ISesion _s;
    private readonly DateTimeOffset _ahora;
    private readonly DateOnly _hoy;
    private readonly EdicionDatos _edicion;
    private readonly Dictionary<long, (Cliente Ficha, decimal Facturado)> _clientes;
    private readonly Dictionary<long, string> _tratamientos;
    private readonly Dictionary<string, string> _unidades;
    private readonly Dictionary<long, string> _formas;
    private readonly List<PdfPublicable> _pdf = [];

    public Lector(ISesion s, DateTimeOffset ahora, EdicionDatos edicion)
    {
        (_s, _ahora, _hoy, _edicion) = (s, ahora, DateOnly.FromDateTime(ahora.DateTime), edicion);
        _clientes = Clientes(archivados: false).Concat(Clientes(archivados: true)).ToDictionary(r => r.Id, r => (s.Clientes.Obtener(r.Id)!, r.FacturadoTotal));
        _tratamientos = s.Catalogos.Tratamientos().ToDictionary(t => t.Id, t => t.Nombre);
        _unidades = s.Catalogos.Unidades().ToDictionary(u => u.Codigo, u => u.Abreviatura);
        _formas = s.Catalogos.FormasPago().ToDictionary(f => f.Id, f => f.Nombre);

        IReadOnlyList<ClienteResumen> Clientes(bool archivados) => s.Clientes.Listar(new FiltroClientes(Archivados: archivados, Limite: SinLimite), _hoy);
    }

    public Foto Leer()
    {
        var s = _s;
        var emisor = s.Emisores.Vigente() ?? throw new EnlaceException("Falta rellenar tus datos en FactuDesk, en Configuración.");
        var facturas = s.Facturas.Listar(new FiltroFacturas { Ascendente = true, Limite = SinLimite }, _hoy).Select(r => (Resumen: r, Completa: s.Facturas.Obtener(r.Id)!)).ToList();
        var presupuestos = s.Presupuestos.Listar(VistaPresupuestos.Todos, "", null, SinLimite).Select(r => (Resumen: r, Completo: s.Presupuestos.Obtener(r.Id)!)).ToList();
        var pendientes = s.Facturas.Listar(new FiltroFacturas { Vista = VistaFacturas.Pendientes, Limite = SinLimite }, _hoy);

        // Quién corrige a quién, visto desde la corregida
        var uids = facturas.ToDictionary(f => f.Completa.Id, f => f.Completa.Uid);
        var corregidas = facturas.Where(f => f.Completa.Estado == EstadoFactura.Emitida).SelectMany(f => f.Completa.Relaciones.Select(r => (r.RelacionadaId, Por: new ReferenciaFactura(f.Completa.Uid, f.Completa.NumSerie!)))).ToLookup(x => x.RelacionadaId, x => x.Por);

        var publicadas = facturas.ConvertAll(f => Factura(f.Resumen, f.Completa, uids, corregidas));
        return new Foto(
            new Resumen
            {
                GeneradoEn = _ahora, Edicion = _edicion, Negocio = emisor.NombreVisible, Pendiente = new PendienteTotal(Centimos(pendientes.Sum(f => f.Pendiente)), pendientes.Count),
                FormasPago = [.. s.Catalogos.FormasPago().Where(f => f.Activa).OrderBy(f => f.Orden).Select(f => new FormaDePago(f.Id, f.Nombre, f.EsEfectivo))],
                Anios = [.. Anios(publicadas).Select(Anio)],
            },
            new PaqueteClientes(Formato, Clientes()),
            [.. publicadas.GroupBy(f => f.Fecha.Year).OrderBy(g => g.Key).Select(g => new PaqueteFacturas(Formato, g.Key, [.. g]))],
            [.. presupuestos.Select(p => Presupuesto(p.Resumen, p.Completo)).GroupBy(p => p.Fecha.Year).OrderBy(g => g.Key).Select(g => new PaquetePresupuestos(Formato, g.Key, [.. g]))],
            _pdf);
    }

    /// <summary>Pidió que se borraran sus datos. La ley obliga a conservar sus facturas, pero no a llevarlas en el móvil.</summary>
    private bool Bloqueado(long? cliente) => cliente is { } id && _clientes.TryGetValue(id, out var c) && c.Ficha.Estado == EstadoCliente.Bloqueado;

    private List<ClientePublicado> Clientes() => [.. _clientes.Values.Where(c => c.Ficha.Estado != EstadoCliente.Bloqueado).OrderBy(c => c.Ficha.Id).Select(x => (C: x.Ficha, x.Facturado)).Select(x => new ClientePublicado
    {
        Uid = x.C.Uid, Nombre = x.C.Nombre, Nif = Texto(x.C.IdNumero), Direccion = Texto(x.C.Direccion), CodigoPostal = Texto(x.C.CodigoPostal), Localidad = Texto(x.C.Localidad),
        Provincia = Texto(x.C.Provincia), Pais = x.C.Pais == "ES" ? null : x.C.Pais, Email = Texto(x.C.Email), Telefono = Texto(x.C.Telefono), AceptaElectronica = x.C.EmailAceptadoEn,
        Archivado = x.C.Estado == EstadoCliente.Archivado, FacturadoTotal = Centimos(x.Facturado),
        Tipo = x.C.Tipo switch
        {
            TipoCliente.Particular => TipoDeCliente.Particular,
            TipoCliente.Entidad => TipoDeCliente.Entidad,
            TipoCliente.Administracion => TipoDeCliente.Administracion,
            _ => TipoDeCliente.Empresa,
        },
    })];

    private FacturaPublicada Factura(FacturaResumen r, Factura f, Dictionary<long, Guid> uids, ILookup<long, ReferenciaFactura> corregidas)
    {
        var bloqueado = Bloqueado(f.ClienteId);
        var fecha = f.FechaExpedicion ?? throw new InvalidDataException($"La factura {f.NumSerie} no tiene fecha.");
        // Las de los dos últimos años, y cualquiera que esté sin cobrar por antigua que sea
        if (!bloqueado && (fecha.Year >= _hoy.Year - 1 || (r.Estado == EstadoFactura.Emitida && r.Pendiente > 0))) _pdf.Add(new($"{f.Uid:D}", fecha, f.Id, null, f.EmitidaEn));
        return new FacturaPublicada
        {
            Uid = f.Uid, Numero = f.NumSerie!, Estado = f.Estado == EstadoFactura.Anulada ? EstadoPublicado.Anulada : EstadoPublicado.Emitida, Rectificativa = f.EsRectificativa, Fecha = fecha,
            FechaTrabajo = f.FechaOperacion is { } trabajo && trabajo != fecha ? trabajo : null, Vence = f.FechaVencimiento, Cliente = bloqueado ? null : Uid(f.ClienteId),
            ClienteNombre = bloqueado ? NombreBloqueado : r.ClienteNombre is { Length: > 0 } nombre ? nombre : "Sin identificar", ClienteNif = bloqueado ? null : Texto(f.Cliente?.IdNumero),
            Base = Centimos(f.Base), Iva = Centimos(f.Cuota), Recargo = Centimos(f.Recargo), Total = Centimos(f.TotalFactura), PorcentajeRetencion = f.PorcentajeRetencion == 0 ? null : Numero(f.PorcentajeRetencion),
            Retencion = Centimos(f.Retencion), Suplidos = Centimos(f.Suplidos), APagar = Centimos(f.TotalPagar), Cobrado = Centimos(r.Cobrado), FormaPago = Texto(f.FormaPagoTexto),
            Observaciones = bloqueado ? null : Texto(f.Observaciones), Lineas = bloqueado ? [] : Lineas(f.Lineas), Cobros = [.. _s.Cobros.DeFactura(f.Id).Select(c => Cobro(c, bloqueado))],
            Corrige = f.Relaciones is { Count: > 0 } corrige ? [.. corrige.Select(x => new ReferenciaFactura(uids.GetValueOrDefault(x.RelacionadaId), x.NumSerie))] : null,
            CorregidaPor = corregidas[f.Id].ToList() is { Count: > 0 } por ? por : null,
        };
    }

    private CobroPublicado Cobro(Cobro c, bool bloqueado) => new()
    {
        Uid = c.Uid, Fecha = c.Fecha, Importe = Centimos(c.Importe), Forma = c.FormaPagoId is { } f ? _formas.GetValueOrDefault(f) : null, Nota = bloqueado ? null : Texto(c.Nota),
        Anulado = c.Anulado, MotivoAnulacion = bloqueado ? null : Texto(c.MotivoAnulacion), DelMovil = c.Referencia == Receptor.Procedencia,
        Clase = c.Clase switch
        {
            ClaseCobro.Compensacion => ClaseDeCobro.Ajuste,
            ClaseCobro.Devolucion => ClaseDeCobro.Devolucion,
            _ => ClaseDeCobro.Cobro,
        },
    };

    private PresupuestoPublicado Presupuesto(PresupuestoResumen r, Presupuesto p)
    {
        var bloqueado = Bloqueado(p.ClienteId);
        if (!bloqueado && p.Fecha.Year >= _hoy.Year - 1 && p.RevisionDocumento > 0) _pdf.Add(new($"{p.Uid:D}-r{p.RevisionDocumento}", p.Fecha, null, p.Id, p.ActualizadoEn));
        return new PresupuestoPublicado
        {
            Uid = p.Uid, Numero = p.NumSerie!, Revision = p.RevisionDocumento, Fecha = p.Fecha, ValidoHasta = p.ValidoHasta, Cliente = bloqueado ? null : Uid(p.ClienteId),
            ClienteNombre = bloqueado ? NombreBloqueado : r.ClienteNombre is { Length: > 0 } nombre ? nombre : "Sin identificar", Titulo = bloqueado ? null : Texto(p.Titulo),
            Base = Centimos(p.Base), Iva = Centimos(p.Cuota), Recargo = Centimos(p.Recargo), Total = Centimos(p.Total), Retencion = Centimos(p.Retencion), APagar = Centimos(p.TotalPagar),
            Observaciones = bloqueado ? null : Texto(p.Observaciones), Lineas = bloqueado ? [] : Lineas(p.Lineas), Factura = Texto(r.FacturaNumero),
            Estado = p.Estado switch
            {
                EstadoPresupuesto.Aceptado => EstadoDePresupuesto.Aceptado,
                EstadoPresupuesto.Rechazado => EstadoDePresupuesto.Rechazado,
                EstadoPresupuesto.Facturado => EstadoDePresupuesto.Facturado,
                _ => EstadoDePresupuesto.Entregado,
            },
        };
    }

    private List<LineaPublicada> Lineas(IReadOnlyList<LineaDocumento> lineas) => [.. lineas.Select(l => l.Clase switch
    {
        ClaseLinea.Texto => new LineaPublicada(l.Descripcion),
        ClaseLinea.Suplido => new LineaPublicada(l.Descripcion, Importe: Centimos(l.Importe), Iva: "Suplido, sin IVA"),
        _ => new LineaPublicada(l.Descripcion, Numero(l.Cantidad), l.UnidadCodigo is { } u ? _unidades.GetValueOrDefault(u) : null, Numero(l.Precio), l.Descuento == 0 ? null : Numero(l.Descuento), Centimos(l.Importe),
            l.TratamientoId is { } t ? _tratamientos.GetValueOrDefault(t) : null),
    })];

    /// <summary>Los años en los que pasó algo: el IVA de una factura puede ser del año anterior, y su cobro, del siguiente.</summary>
    private IEnumerable<int> Anios(List<FacturaPublicada> facturas) => facturas
        .SelectMany(f => f.Cobros.Select(c => c.Fecha.Year).Append(f.Fecha.Year).Append((f.FechaTrabajo ?? f.Fecha).Year)).Append(_hoy.Year).Distinct().Order();

    private ResumenAnio Anio(int anio)
    {
        DateOnly desde = new(anio, 1, 1), hasta = new(anio, 12, 31);
        var ventas = _s.Informes.VentasPorMes(desde, hasta).ToDictionary(v => v.Mes);
        var cobros = _s.Informes.Cobros(desde, hasta).ToLookup(c => c.Fecha.Month, c => c.Importe);
        var meses = Enumerable.Range(1, 12).ToList();
        return new ResumenAnio
        {
            Anio = anio, Facturado = [.. meses.Select(m => Centimos(ventas.GetValueOrDefault(m)?.Base ?? 0))], Facturas = [.. meses.Select(m => ventas.GetValueOrDefault(m)?.Facturas ?? 0)],
            Cobrado = [.. meses.Select(m => Centimos(cobros[m].Sum()))],
            Clientes = [.. _s.Informes.VentasPorCliente(desde, hasta).Select(v => Bloqueado(v.ClienteId)
                ? new VentasDeCliente(NombreBloqueado, Centimos(v.Base)) : new VentasDeCliente(v.Nombre, Centimos(v.Base), Uid(v.ClienteId)))],
            Trimestres = [.. Enumerable.Range(0, 4).Select(t =>
            {
                DateOnly de = new(anio, t * 3 + 1, 1), a = de.AddMonths(3).AddDays(-1);
                var iva = _s.Informes.Iva(de, a);
                return new Trimestre(Centimos(iva.Sum(i => i.Base)), Centimos(iva.Sum(i => i.Cuota)), Centimos(iva.Sum(i => i.Recargo)), Centimos(_s.Informes.Retenciones(de, a).Sum(x => x.Retencion)));
            })],
        };
    }

    private Guid? Uid(long? cliente) => cliente is { } id && _clientes.TryGetValue(id, out var c) ? c.Ficha.Uid : null;

    private static string? Texto(string? t) => string.IsNullOrWhiteSpace(t) ? null : t.Trim();
}

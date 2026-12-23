using System.Globalization;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Cobros;
using FactuDesk.Dominio.Dinero;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Presupuestos;
using FactuDesk.Dominio.Texto;

namespace FactuDesk.Infraestructura.BaseDatos;

internal sealed class RepositorioFacturas(Sql sql) : IFacturas
{
    private const string Borrador = "tipo, serie_id, fecha_operacion, fecha_vencimiento, dias_vencimiento, cliente_id, observaciones, forma_pago_id, tipo_rectificativa, "
        + "motivo_rectificacion, base_rectificada_c, cuota_rectificada_c, recargo_rectificado_c, retencion_bp, base_total_c, cuota_total_c, recargo_total_c, total_factura_c, "
        + "base_retencion_c, retencion_c, suplidos_c, total_pagar_c, presupuesto_id, copiada_de_id, texto_busqueda, nota_interna, actualizada_en, procedencia, "
        + "cliente_tipo, cliente_nombre, cliente_id_tipo, cliente_id_numero, cliente_id_pais, cliente_direccion, cliente_codigo_postal, cliente_localidad, cliente_provincia, cliente_pais";

    private const string Definitivas = "numero, num_serie, fecha_expedicion, emisor_version_id, descripcion_operacion, forma_pago_texto, iban_texto, plantilla, huella_contenido, emitida_en";

    private const string Resumenes = """
        WITH cobrado AS (SELECT factura_id, sum(importe_c) AS c FROM cobro WHERE anulado_en IS NULL GROUP BY factura_id),
             lista AS (SELECT f.id, f.estado, f.procedencia, f.tipo, f.num_serie, coalesce(f.fecha_expedicion, substr(f.actualizada_en, 1, 10)) AS fecha, f.fecha_vencimiento,
                              f.cliente_id, coalesce(f.cliente_nombre, k.nombre, '') AS cliente_nombre, f.total_factura_c, f.total_pagar_c, coalesce(c.c, 0) AS cobrado_c,
                              f.total_pagar_c - coalesce(c.c, 0) AS pendiente_c, f.actualizada_en, f.texto_busqueda
                         FROM factura f LEFT JOIN cobrado c ON c.factura_id = f.id LEFT JOIN cliente k ON k.id = f.cliente_id)
        """;

    private const string Columnas = """
        SELECT l.*, (SELECT v.situacion FROM v_registro_situacion v WHERE v.factura_id = l.id ORDER BY v.registro_id DESC LIMIT 1) AS situacion FROM lista l
        """;

    public Factura? Obtener(long id) => sql.Uno("SELECT * FROM factura WHERE id = @id", Leer, ("id", id)) is { } f
        ? f with
        {
            Lineas = Lineas.Leer(sql, "factura_linea", "factura_id", id),
            Impuestos = sql.Lista("SELECT * FROM factura_impuesto WHERE factura_id = @id ORDER BY orden", LeerImpuesto, ("id", id)),
            Relaciones = sql.Lista("SELECT * FROM factura_relacion WHERE factura_id = @id ORDER BY id", r =>
                new RelacionFactura(r.Enum<ClaseRelacion>("clase"), r.Entero("relacionada_id"), r.Texto("num_serie"), r.Fecha("fecha_expedicion")), ("id", id)),
        }
        : null;

    public long InsertarBorrador(Factura b, string textoBusqueda)
    {
        var id = sql.Insertar($"INSERT INTO factura (uid, creada_en, {Borrador}) VALUES (@uid, @creada_en, {RepositorioClientes.Marcadores(Borrador)})",
            [("uid", b.Uid), ("creada_en", b.CreadaEn), .. ValoresBorrador(b, textoBusqueda)]);
        GuardarDetalle(id, b);
        return id;
    }

    public bool ActualizarBorrador(Factura b, string textoBusqueda)
    {
        var filas = sql.Ejecutar($"UPDATE factura SET {RepositorioClientes.Asignaciones(Borrador)}, revision = revision + 1 WHERE id = @id AND revision = @revision AND estado = 'BORRADOR'",
            [("id", b.Id), ("revision", b.Revision), .. ValoresBorrador(b, textoBusqueda)]);
        if (filas == 0) return false;
        GuardarDetalle(b.Id, b);
        return true;
    }

    public void CambiarEstadoBorrador(long id, EstadoFactura nuevo, DateTimeOffset cuando) => sql.Ejecutar(
        "UPDATE factura SET estado = @e, actualizada_en = @t, revision = revision + 1 WHERE id = @id", ("e", nuevo), ("t", cuando), ("id", id));

    public void Emitir(Factura d, string textoBusqueda)
    {
        GuardarDetalle(d.Id, d);
        sql.Ejecutar($"UPDATE factura SET {RepositorioClientes.Asignaciones(Borrador)}, {RepositorioClientes.Asignaciones(Definitivas)}, estado = 'EMITIDA', revision = revision + 1 WHERE id = @id",
            [("id", d.Id), .. ValoresBorrador(d, textoBusqueda), ("numero", d.Numero), ("num_serie", d.NumSerie), ("fecha_expedicion", d.FechaExpedicion),
                ("emisor_version_id", d.EmisorVersionId), ("descripcion_operacion", d.DescripcionOperacion), ("forma_pago_texto", d.FormaPagoTexto), ("iban_texto", d.IbanTexto),
                ("plantilla", d.Plantilla), ("huella_contenido", d.HuellaContenido), ("emitida_en", d.EmitidaEn)]);
    }

    public void Anular(long id, string motivo, DateTimeOffset cuando) => sql.Ejecutar(
        "UPDATE factura SET estado = 'ANULADA', anulada_en = @t, motivo_anulacion = @m, actualizada_en = @t, revision = revision + 1 WHERE id = @id", ("t", cuando), ("m", motivo), ("id", id));

    public void CambiarNotaInterna(long id, string? nota, DateTimeOffset cuando) =>
        sql.Ejecutar("UPDATE factura SET nota_interna = @n, actualizada_en = @t WHERE id = @id", ("n", nota), ("t", cuando), ("id", id));

    public IReadOnlyList<FacturaResumen> Listar(FiltroFacturas filtro, DateOnly hoy)
    {
        var orden = (filtro.Orden, filtro.Vista) switch
        {
            (OrdenFacturas.Cliente, _) => "l.cliente_nombre COLLATE NOCASE",
            (OrdenFacturas.Total, _) => "l.total_pagar_c",
            (OrdenFacturas.Numero, _) => "l.num_serie",
            (_, VistaFacturas.Borradores or VistaFacturas.Descartadas) => "l.actualizada_en",
            _ => "l.fecha",
        };
        var sentido = filtro.Ascendente ? "ASC" : "DESC";
        return sql.Lista($"{Resumenes} {Columnas} WHERE {Condiciones(filtro.Vista)} ORDER BY {orden} {sentido}, l.id {sentido} LIMIT @limite",
            LeerResumen, [.. Parametros(filtro, hoy), ("limite", filtro.Limite)]);
    }

    public RecuentoFacturas Contar(FiltroFacturas filtro, DateOnly hoy) => sql.Uno($"""
        {Resumenes} SELECT coalesce(sum({De(VistaFacturas.Todas)}), 0) AS todas, coalesce(sum({De(VistaFacturas.Pendientes)}), 0) AS pendientes,
               coalesce(sum({De(VistaFacturas.Vencidas)}), 0) AS vencidas, coalesce(sum({De(VistaFacturas.ADevolver)}), 0) AS a_devolver, coalesce(sum({De(VistaFacturas.Cobradas)}), 0) AS cobradas,
               coalesce(sum({De(VistaFacturas.Borradores)}), 0) AS borradores,
               coalesce(sum({Estado(filtro.Vista)} AND NOT ({De(filtro.Vista)})), 0) AS otros FROM lista l WHERE {Comunes}
        """, f => new RecuentoFacturas(f.Corto("todas"), f.Corto("pendientes"), f.Corto("vencidas"), f.Corto("a_devolver"), f.Corto("cobradas"), f.Corto("borradores"), f.Corto("otros")), Parametros(filtro, hoy))!;

    public FacturaResumen? Resumen(long id) => sql.Uno($"{Resumenes} {Columnas} WHERE l.id = @id", LeerResumen, ("id", id));

    public IReadOnlyList<int> Ejercicios() =>
        sql.Lista("SELECT DISTINCT CAST(substr(fecha_expedicion, 1, 4) AS INTEGER) AS a FROM factura WHERE fecha_expedicion IS NOT NULL ORDER BY a DESC", f => f.Corto("a"));

    public IReadOnlyList<FacturaResumen> QueCorrigen(long id) => sql.Lista(
        $"{Resumenes} {Columnas} JOIN factura_relacion r ON r.factura_id = l.id WHERE r.relacionada_id = @id AND l.estado = 'EMITIDA' ORDER BY l.id", LeerResumen, ("id", id));

    public long? BorradorQueCorrige(long id) => sql.Valor<long?>(
        "SELECT f.id FROM factura f JOIN factura_relacion r ON r.factura_id = f.id WHERE r.relacionada_id = @id AND f.estado = 'BORRADOR' ORDER BY f.id DESC LIMIT 1", ("id", id));

    public IReadOnlyList<long> Emitidas() =>
        sql.Lista("SELECT id FROM factura WHERE procedencia = 'PROPIA' AND estado IN ('EMITIDA','ANULADA') ORDER BY id", f => f.Entero("id"));

    public FacturaResumen? PorNumero(string numSerie, int anio) => sql.Uno(
        $"{Resumenes} {Columnas} WHERE l.num_serie = @n AND substr(l.fecha, 1, 4) = @a AND l.estado IN ('EMITIDA','ANULADA')", LeerResumen, ("n", numSerie), ("a", anio.ToString("0000", CultureInfo.InvariantCulture)));

    public long? DePresupuesto(long presupuestoId) => sql.Valor<long?>(
        "SELECT id FROM factura WHERE presupuesto_id = @p AND tipo = 'F1' AND estado IN ('BORRADOR','EMITIDA') LIMIT 1", ("p", presupuestoId));

    public DateOnly? UltimaFecha(long serieId) =>
        sql.Valor<string>("SELECT max(fecha_expedicion) FROM factura WHERE serie_id = @s AND estado IN ('EMITIDA','ANULADA')", ("s", serieId)) is { } t ? Textos.AFecha(t) : null;

    private const string Comunes = """
        (@cliente IS NULL OR l.cliente_id = @cliente)
        AND (@desde IS NULL OR l.fecha >= @desde) AND (@hasta IS NULL OR l.fecha <= @hasta)
        AND (@min IS NULL OR l.total_pagar_c >= @min) AND (@max IS NULL OR l.total_pagar_c <= @max)
        AND (@t = '%%' OR l.texto_busqueda LIKE @t ESCAPE '\' OR (@importe IS NOT NULL AND (l.total_pagar_c = @importe OR l.total_factura_c = @importe)))
        """;

    private static string Condiciones(VistaFacturas vista) => $"{Comunes} AND {De(vista)}";

    private static string De(VistaFacturas vista) => Estado(vista) + (vista is VistaFacturas.Todas or VistaFacturas.Cobradas ? " AND (@anio IS NULL OR substr(l.fecha, 1, 4) = @anio)" : "");

    private static string Estado(VistaFacturas vista) => vista switch
    {
        VistaFacturas.Pendientes => "l.estado = 'EMITIDA' AND l.pendiente_c > 0",
        VistaFacturas.Vencidas => "l.estado = 'EMITIDA' AND l.pendiente_c > 0 AND l.fecha_vencimiento < @hoy",
        VistaFacturas.ADevolver => "l.estado = 'EMITIDA' AND l.pendiente_c < 0",
        VistaFacturas.Cobradas => "l.estado = 'EMITIDA' AND l.pendiente_c = 0",
        VistaFacturas.Borradores => "l.estado = 'BORRADOR'",
        VistaFacturas.Descartadas => "l.estado = 'DESCARTADA'",
        _ => "l.estado IN ('EMITIDA','ANULADA')",
    };

    private static (string, object?)[] Parametros(FiltroFacturas f, DateOnly hoy) =>
    [
        ("hoy", hoy), ("anio", f.Anio?.ToString("0000", CultureInfo.InvariantCulture)), ("cliente", f.ClienteId), ("desde", f.Desde), ("hasta", f.Hasta),
        ("min", f.ImporteMinimo is { } a ? Escala.ACentimos(Redondeo.DosDecimales(a)) : null), ("max", f.ImporteMaximo is { } b ? Escala.ACentimos(Redondeo.DosDecimales(b)) : null),
        ("t", Sql.Contiene(Normalizador.ParaBuscar(f.Texto))),
        ("importe", decimal.TryParse(f.Texto.Replace("€", "", StringComparison.Ordinal).Trim(), NumberStyles.Number, CultureInfo.GetCultureInfo("es-ES"), out var i) && Math.Abs(i) < 1_000_000_000m
            ? Escala.ACentimos(Redondeo.DosDecimales(i)) : null),
    ];

    private void GuardarDetalle(long id, Factura f)
    {
        Lineas.Guardar(sql, "factura_linea", "factura_id", id, f.Lineas);
        sql.Ejecutar("DELETE FROM factura_impuesto WHERE factura_id = @id", ("id", id));
        foreach (var (i, orden) in f.Impuestos.Select((x, n) => (x, n + 1)))
            sql.Ejecutar("""
                INSERT INTO factura_impuesto (factura_id, orden, impuesto, clave_regimen, calificacion, exencion, tipo_bp, recargo_bp, base_c, cuota_c, recargo_c, mencion, categoria_en16931, motivo_vatex)
                VALUES (@f, @o, @imp, @clave, @cal, @ex, @tipo, @pr, @base, @cuota, @rec, @mencion, @cat, @vatex)
                """, ("f", id), ("o", orden), ("imp", i.Impuesto), ("clave", i.ClaveRegimen), ("cal", i.Calificacion), ("ex", i.Exencion),
                ("tipo", i.Tipo is { } t ? Escala.APuntosBasicos(t) : null), ("pr", i.PorcentajeRecargo is { } p ? Escala.APuntosBasicos(p) : null), ("base", Escala.ACentimos(i.Base)),
                ("cuota", Escala.ACentimos(i.Cuota)), ("rec", Escala.ACentimos(i.Recargo)), ("mencion", i.Mencion), ("cat", i.CategoriaEn16931), ("vatex", i.MotivoVatex));
        sql.Ejecutar("DELETE FROM factura_relacion WHERE factura_id = @id", ("id", id));
        foreach (var r in f.Relaciones)
            sql.Ejecutar("INSERT INTO factura_relacion (factura_id, clase, relacionada_id, num_serie, fecha_expedicion) VALUES (@f, @c, @r, @n, @d)",
                ("f", id), ("c", r.Clase), ("r", r.RelacionadaId), ("n", r.NumSerie), ("d", r.FechaExpedicion));
    }

    private static (string, object?)[] ValoresBorrador(Factura f, string textoBusqueda) =>
    [
        ("tipo", f.Tipo), ("serie_id", f.SerieId), ("fecha_operacion", f.FechaOperacion), ("fecha_vencimiento", f.FechaVencimiento), ("dias_vencimiento", f.DiasVencimiento),
        ("cliente_id", f.ClienteId), ("observaciones", f.Observaciones), ("forma_pago_id", f.FormaPagoId),
        ("tipo_rectificativa", f.Rectificacion switch { ModoRectificacion.Sustitucion => "S", ModoRectificacion.Diferencias => "I", _ => null }), ("motivo_rectificacion", f.MotivoRectificacion),
        ("base_rectificada_c", Centimos(f.BaseRectificada)), ("cuota_rectificada_c", Centimos(f.CuotaRectificada)), ("recargo_rectificado_c", Centimos(f.RecargoRectificado)),
        ("retencion_bp", Escala.APuntosBasicos(f.PorcentajeRetencion)), ("base_total_c", Escala.ACentimos(f.Base)), ("cuota_total_c", Escala.ACentimos(f.Cuota)),
        ("recargo_total_c", Escala.ACentimos(f.Recargo)), ("total_factura_c", Escala.ACentimos(f.TotalFactura)), ("base_retencion_c", Escala.ACentimos(f.BaseRetencion)),
        ("retencion_c", Escala.ACentimos(f.Retencion)), ("suplidos_c", Escala.ACentimos(f.Suplidos)), ("total_pagar_c", Escala.ACentimos(f.TotalPagar)),
        ("presupuesto_id", f.PresupuestoId), ("copiada_de_id", f.CopiadaDeId), ("texto_busqueda", textoBusqueda), ("nota_interna", f.NotaInterna), ("actualizada_en", f.ActualizadaEn),
        ("procedencia", f.Procedencia), ("cliente_tipo", f.Cliente?.Tipo), ("cliente_nombre", f.Cliente?.Nombre), ("cliente_id_tipo", f.Cliente?.IdTipo), ("cliente_id_numero", f.Cliente?.IdNumero),
        ("cliente_id_pais", f.Cliente?.IdPais), ("cliente_direccion", f.Cliente?.Direccion), ("cliente_codigo_postal", f.Cliente?.CodigoPostal), ("cliente_localidad", f.Cliente?.Localidad),
        ("cliente_provincia", f.Cliente?.Provincia), ("cliente_pais", f.Cliente?.Pais),
    ];

    private static long? Centimos(decimal? v) => v is { } x ? Escala.ACentimos(x) : null;

    private static Factura Leer(Fila f) => new()
    {
        Id = f.Entero("id"), Uid = f.Uid("uid"), Estado = f.Enum<EstadoFactura>("estado"), Procedencia = f.Enum<Procedencia>("procedencia"), Tipo = f.Enum<TipoFactura>("tipo"),
        SerieId = f.EnteroN("serie_id"), Numero = f.CortoN("numero"), NumSerie = f.TextoN("num_serie"), FechaExpedicion = f.FechaN("fecha_expedicion"), FechaOperacion = f.FechaN("fecha_operacion"),
        FechaVencimiento = f.FechaN("fecha_vencimiento"), DiasVencimiento = f.CortoN("dias_vencimiento"), EmisorVersionId = f.EnteroN("emisor_version_id"), ClienteId = f.EnteroN("cliente_id"),
        Cliente = f.TextoN("cliente_nombre") is { } nombre
            ? new DatosCliente
            {
                Tipo = f.EnumN<TipoCliente>("cliente_tipo") ?? TipoCliente.Empresa, Nombre = nombre, IdTipo = f.TextoN("cliente_id_tipo") ?? Cliente.TipoIdNif, IdNumero = f.TextoN("cliente_id_numero"),
                IdPais = f.TextoN("cliente_id_pais") ?? "ES", Direccion = f.TextoN("cliente_direccion"), CodigoPostal = f.TextoN("cliente_codigo_postal"), Localidad = f.TextoN("cliente_localidad"),
                Provincia = f.TextoN("cliente_provincia"), Pais = f.TextoN("cliente_pais") ?? "ES",
            }
            : null,
        DescripcionOperacion = f.TextoN("descripcion_operacion"), Observaciones = f.TextoN("observaciones"), FormaPagoId = f.EnteroN("forma_pago_id"), FormaPagoTexto = f.TextoN("forma_pago_texto"),
        IbanTexto = f.TextoN("iban_texto"), Rectificacion = f.TextoN("tipo_rectificativa") switch { "S" => ModoRectificacion.Sustitucion, "I" => ModoRectificacion.Diferencias, _ => null },
        MotivoRectificacion = f.TextoN("motivo_rectificacion"), BaseRectificada = f.CentimosN("base_rectificada_c"), CuotaRectificada = f.CentimosN("cuota_rectificada_c"),
        RecargoRectificado = f.CentimosN("recargo_rectificado_c"), PorcentajeRetencion = f.Porcentaje("retencion_bp"), Base = f.Centimos("base_total_c"), Cuota = f.Centimos("cuota_total_c"),
        Recargo = f.Centimos("recargo_total_c"), TotalFactura = f.Centimos("total_factura_c"), BaseRetencion = f.Centimos("base_retencion_c"), Retencion = f.Centimos("retencion_c"),
        Suplidos = f.Centimos("suplidos_c"), TotalPagar = f.Centimos("total_pagar_c"), PresupuestoId = f.EnteroN("presupuesto_id"), CopiadaDeId = f.EnteroN("copiada_de_id"),
        Plantilla = f.TextoN("plantilla"), HuellaContenido = f.TextoN("huella_contenido"), EmitidaEn = f.MomentoN("emitida_en"), NotaInterna = f.TextoN("nota_interna"),
        AnuladaEn = f.MomentoN("anulada_en"), MotivoAnulacion = f.TextoN("motivo_anulacion"), CreadaEn = f.Momento("creada_en"), ActualizadaEn = f.Momento("actualizada_en"), Revision = f.Corto("revision"),
    };

    private static DesgloseImpuesto LeerImpuesto(Fila f) => new()
    {
        Impuesto = f.Texto("impuesto"), ClaveRegimen = f.Texto("clave_regimen"), Calificacion = f.TextoN("calificacion"), Exencion = f.TextoN("exencion"), Tipo = f.PorcentajeN("tipo_bp"),
        PorcentajeRecargo = f.PorcentajeN("recargo_bp"), Base = f.Centimos("base_c"), Cuota = f.Centimos("cuota_c"), Recargo = f.Centimos("recargo_c"), Mencion = f.TextoN("mencion"),
        CategoriaEn16931 = f.TextoN("categoria_en16931"), MotivoVatex = f.TextoN("motivo_vatex"),
    };

    private static FacturaResumen LeerResumen(Fila f) => new()
    {
        Id = f.Entero("id"), Estado = f.Enum<EstadoFactura>("estado"), Procedencia = f.Enum<Procedencia>("procedencia"), Tipo = f.Enum<TipoFactura>("tipo"), NumSerie = f.TextoN("num_serie"),
        Fecha = f.FechaN("fecha"), Vencimiento = f.FechaN("fecha_vencimiento"), ClienteId = f.EnteroN("cliente_id"), ClienteNombre = f.Texto("cliente_nombre"),
        TotalFactura = f.Centimos("total_factura_c"), TotalPagar = f.Centimos("total_pagar_c"), Cobrado = f.Centimos("cobrado_c"), ActualizadaEn = f.Momento("actualizada_en"),
        Hacienda = f.TextoN("situacion") switch
        {
            null => SituacionHacienda.NoProcede,
            "Correcto" => SituacionHacienda.Comunicada,
            "AceptadoConErrores" => SituacionHacienda.Revisar,
            "Incorrecto" => SituacionHacienda.Rechazada,
            _ => SituacionHacienda.EnEspera,
        },
    };
}

/// <summary>Las líneas de facturas y presupuestos tienen la misma forma.</summary>
internal static class Lineas
{
    public static List<LineaDocumento> Leer(Sql sql, string tabla, string padre, long id) => sql.Lista($"SELECT * FROM {tabla} WHERE {padre} = @id ORDER BY orden", f => new LineaDocumento
    {
        Clase = f.Enum<ClaseLinea>("clase"), ArticuloId = f.EnteroN("articulo_id"), Descripcion = f.Texto("descripcion"), Cantidad = f.DiezmilN("cantidad_e4"), UnidadCodigo = f.TextoN("unidad_codigo"),
        Precio = f.DiezmilN("precio_e4"), Descuento = f.Porcentaje("descuento_bp"), Importe = f.Centimos("importe_c"), TratamientoId = f.EnteroN("tratamiento_id"), LlevaRetencion = f.Si("lleva_retencion"),
    }, ("id", id));

    public static void Guardar(Sql sql, string tabla, string padre, long id, IReadOnlyList<LineaDocumento> lineas)
    {
        sql.Ejecutar($"DELETE FROM {tabla} WHERE {padre} = @id", ("id", id));
        foreach (var (l, orden) in lineas.Select((x, n) => (x, n + 1)))
            sql.Ejecutar($"""
                INSERT INTO {tabla} ({padre}, orden, clase, articulo_id, descripcion, cantidad_e4, unidad_codigo, precio_e4, descuento_bp, importe_c, tratamiento_id, lleva_retencion)
                VALUES (@id, @orden, @clase, @articulo, @descripcion, @cantidad, @unidad, @precio, @descuento, @importe, @tratamiento, @retencion)
                """, ("id", id), ("orden", orden), ("clase", l.Clase), ("articulo", l.ArticuloId), ("descripcion", l.Descripcion), ("cantidad", l.Cantidad is { } q ? Escala.ADiezmilesimas(q) : null),
                ("unidad", l.UnidadCodigo), ("precio", l.Precio is { } p ? Escala.ADiezmilesimas(p) : null), ("descuento", Escala.APuntosBasicos(l.Descuento)), ("importe", Escala.ACentimos(l.Importe)),
                ("tratamiento", l.TratamientoId), ("retencion", l.LlevaRetencion));
    }
}

internal sealed class RepositorioCobros(Sql sql) : ICobros
{
    public Cobro? Obtener(long id) => sql.Uno("SELECT * FROM cobro WHERE id = @id", Leer, ("id", id));

    public IReadOnlyList<Cobro> DeFactura(long facturaId) => sql.Lista("SELECT * FROM cobro WHERE factura_id = @f ORDER BY fecha, id", Leer, ("f", facturaId));

    public bool Existe(Guid uid) => sql.Valor<bool>("SELECT count(*) FROM cobro WHERE uid = @u", ("u", uid));

    public long Insertar(Cobro c) => sql.Insertar("""
        INSERT INTO cobro (uid, factura_id, clase, fecha, importe_c, forma_pago_id, referencia, nota, factura_origen_id, creado_en)
        VALUES (@uid, @factura, @clase, @fecha, @importe, @forma, @referencia, @nota, @origen, @creado)
        """, ("uid", c.Uid), ("factura", c.FacturaId), ("clase", c.Clase), ("fecha", c.Fecha), ("importe", Escala.ACentimos(c.Importe)), ("forma", c.FormaPagoId),
        ("referencia", c.Referencia), ("nota", c.Nota), ("origen", c.FacturaOrigenId), ("creado", c.CreadoEn));

    public void Anular(long id, string motivo, DateTimeOffset cuando) =>
        sql.Ejecutar("UPDATE cobro SET anulado_en = @t, motivo_anulacion = @m WHERE id = @id", ("t", cuando), ("m", motivo), ("id", id));

    public decimal CobradoDe(long facturaId) =>
        Escala.DeCentimos(sql.Valor<long>("SELECT coalesce(sum(importe_c), 0) FROM cobro WHERE factura_id = @f AND anulado_en IS NULL", ("f", facturaId)));

    private static Cobro Leer(Fila f) => new()
    {
        Id = f.Entero("id"), Uid = f.Uid("uid"), FacturaId = f.Entero("factura_id"), Clase = f.Enum<ClaseCobro>("clase"), Fecha = f.Fecha("fecha"), Importe = f.Centimos("importe_c"),
        FormaPagoId = f.EnteroN("forma_pago_id"), Referencia = f.TextoN("referencia"), Nota = f.TextoN("nota"), FacturaOrigenId = f.EnteroN("factura_origen_id"), AnuladoEn = f.MomentoN("anulado_en"),
        MotivoAnulacion = f.TextoN("motivo_anulacion"), CreadoEn = f.Momento("creado_en"),
    };
}

internal sealed class RepositorioPresupuestos(Sql sql) : IPresupuestos
{
    private const string Columnas = "estado, serie_id, numero, num_serie, revision_doc, fecha, valido_hasta, emisor_version_id, cliente_id, titulo, observaciones, nota_interna, retencion_bp, "
        + "base_total_c, cuota_total_c, recargo_total_c, total_c, retencion_c, suplidos_c, total_pagar_c, decidido_en, actualizado_en";

    public Presupuesto? Obtener(long id) =>
        sql.Uno("SELECT * FROM presupuesto WHERE id = @id", Leer, ("id", id)) is { } p ? p with { Lineas = Lineas.Leer(sql, "presupuesto_linea", "presupuesto_id", id) } : null;

    public long Insertar(Presupuesto p)
    {
        var id = sql.Insertar($"INSERT INTO presupuesto (uid, creado_en, {Columnas}) VALUES (@uid, @creado_en, {RepositorioClientes.Marcadores(Columnas)})", [("uid", p.Uid), ("creado_en", p.CreadoEn), .. Valores(p)]);
        Lineas.Guardar(sql, "presupuesto_linea", "presupuesto_id", id, p.Lineas);
        return id;
    }

    public bool Actualizar(Presupuesto p)
    {
        Lineas.Guardar(sql, "presupuesto_linea", "presupuesto_id", p.Id, p.Lineas);
        return Cambiar(p) > 0;
    }

    public void CambiarEstado(Presupuesto p) => Cambiar(p);

    public IReadOnlyList<PresupuestoResumen> Listar(VistaPresupuestos vista, string texto, long? clienteId, int limite) => sql.Lista($"""
        SELECT p.*, coalesce(c.nombre, '') AS cliente_nombre, f.id AS factura_id, f.num_serie AS factura_num
          FROM presupuesto p LEFT JOIN cliente c ON c.id = p.cliente_id
          LEFT JOIN factura f ON f.presupuesto_id = p.id AND f.tipo = 'F1' AND f.estado IN ('BORRADOR','EMITIDA')
         WHERE {vista switch
    {
        VistaPresupuestos.Esperando => "p.estado = 'ENTREGADO'",
        VistaPresupuestos.Aceptados => "p.estado = 'ACEPTADO'",
        VistaPresupuestos.Facturados => "p.estado = 'FACTURADO'",
        VistaPresupuestos.Rechazados => "p.estado = 'RECHAZADO'",
        VistaPresupuestos.Borradores => "p.estado = 'BORRADOR'",
        _ => "p.estado NOT IN ('BORRADOR','DESCARTADO')",
    }} AND (@cliente IS NULL OR p.cliente_id = @cliente)
           AND (@t = '%%' OR c.nombre_busqueda LIKE @t ESCAPE '\' OR lower(coalesce(p.num_serie, '')) LIKE @t ESCAPE '\' OR lower(coalesce(p.titulo, '')) LIKE @t ESCAPE '\')
         ORDER BY p.fecha DESC, p.id DESC LIMIT @limite
        """, f => new PresupuestoResumen
    {
        Id = f.Entero("id"), Estado = f.Enum<EstadoPresupuesto>("estado"), NumSerie = f.TextoN("num_serie"), Fecha = f.Fecha("fecha"), ValidoHasta = f.FechaN("valido_hasta"), ClienteId = f.EnteroN("cliente_id"),
        ClienteNombre = f.Texto("cliente_nombre"), Titulo = f.TextoN("titulo"), Total = f.Centimos("total_c"), TotalPagar = f.Centimos("total_pagar_c"), FacturaId = f.EnteroN("factura_id"), FacturaNumero = f.TextoN("factura_num"),
    }, ("cliente", clienteId), ("t", Sql.Contiene(Normalizador.ParaBuscar(texto))), ("limite", limite));

    public IReadOnlyDictionary<VistaPresupuestos, int> Contar()
    {
        var porEstado = sql.Lista("SELECT estado, count(*) AS n FROM presupuesto GROUP BY estado", f => (Estado: f.Enum<EstadoPresupuesto>("estado"), N: f.Corto("n"))).ToDictionary(x => x.Estado, x => x.N);
        int De(EstadoPresupuesto e) => porEstado.GetValueOrDefault(e);
        return new Dictionary<VistaPresupuestos, int>
        {
            [VistaPresupuestos.Todos] = porEstado.Where(x => x.Key is not (EstadoPresupuesto.Borrador or EstadoPresupuesto.Descartado)).Sum(x => x.Value),
            [VistaPresupuestos.Esperando] = De(EstadoPresupuesto.Entregado), [VistaPresupuestos.Aceptados] = De(EstadoPresupuesto.Aceptado),
            [VistaPresupuestos.Facturados] = De(EstadoPresupuesto.Facturado), [VistaPresupuestos.Rechazados] = De(EstadoPresupuesto.Rechazado), [VistaPresupuestos.Borradores] = De(EstadoPresupuesto.Borrador),
        };
    }

    private int Cambiar(Presupuesto p) => sql.Ejecutar(
        $"UPDATE presupuesto SET {RepositorioClientes.Asignaciones(Columnas)}, revision = revision + 1 WHERE id = @id AND revision = @revision", [("id", p.Id), ("revision", p.Revision), .. Valores(p)]);

    private static (string, object?)[] Valores(Presupuesto p) =>
    [
        ("estado", p.Estado), ("serie_id", p.SerieId), ("numero", p.Numero), ("num_serie", p.NumSerie), ("revision_doc", p.RevisionDocumento), ("fecha", p.Fecha), ("valido_hasta", p.ValidoHasta),
        ("emisor_version_id", p.EmisorVersionId), ("cliente_id", p.ClienteId), ("titulo", p.Titulo), ("observaciones", p.Observaciones), ("nota_interna", p.NotaInterna),
        ("retencion_bp", Escala.APuntosBasicos(p.PorcentajeRetencion)), ("base_total_c", Escala.ACentimos(p.Base)), ("cuota_total_c", Escala.ACentimos(p.Cuota)), ("recargo_total_c", Escala.ACentimos(p.Recargo)),
        ("total_c", Escala.ACentimos(p.Total)), ("retencion_c", Escala.ACentimos(p.Retencion)), ("suplidos_c", Escala.ACentimos(p.Suplidos)), ("total_pagar_c", Escala.ACentimos(p.TotalPagar)),
        ("decidido_en", p.DecididoEn), ("actualizado_en", p.ActualizadoEn),
    ];

    private static Presupuesto Leer(Fila f) => new()
    {
        Id = f.Entero("id"), Uid = f.Uid("uid"), Estado = f.Enum<EstadoPresupuesto>("estado"), SerieId = f.EnteroN("serie_id"), Numero = f.CortoN("numero"), NumSerie = f.TextoN("num_serie"),
        RevisionDocumento = f.Corto("revision_doc"), Fecha = f.Fecha("fecha"), ValidoHasta = f.FechaN("valido_hasta"), EmisorVersionId = f.EnteroN("emisor_version_id"), ClienteId = f.EnteroN("cliente_id"),
        Titulo = f.TextoN("titulo"), Observaciones = f.TextoN("observaciones"), NotaInterna = f.TextoN("nota_interna"), PorcentajeRetencion = f.Porcentaje("retencion_bp"), Base = f.Centimos("base_total_c"),
        Cuota = f.Centimos("cuota_total_c"), Recargo = f.Centimos("recargo_total_c"), Total = f.Centimos("total_c"), Retencion = f.Centimos("retencion_c"), Suplidos = f.Centimos("suplidos_c"),
        TotalPagar = f.Centimos("total_pagar_c"), DecididoEn = f.MomentoN("decidido_en"), CreadoEn = f.Momento("creado_en"), ActualizadoEn = f.Momento("actualizado_en"), Revision = f.Corto("revision"),
    };
}

internal sealed class RepositorioDocumentos(Sql sql) : IDocumentos
{
    public long Insertar(DocumentoGuardado d) => sql.Insertar("""
        INSERT INTO documento (clase, factura_id, presupuesto_id, revision_doc, nombre_archivo, mime, contenido, sha256, creado_en)
        VALUES (@clase, @factura, @presupuesto, @revision, @nombre, @mime, @contenido, @sha, @creado)
        """, ("clase", d.Clase), ("factura", d.FacturaId), ("presupuesto", d.PresupuestoId), ("revision", d.RevisionDoc), ("nombre", d.NombreArchivo), ("mime", d.Mime), ("contenido", d.Contenido),
        ("sha", d.Sha256), ("creado", d.CreadoEn));

    public DocumentoGuardado? Obtener(long id) => sql.Uno("SELECT * FROM documento WHERE id = @id", Leer, ("id", id));

    public DocumentoGuardado? OriginalDeFactura(long facturaId) => sql.Uno("SELECT * FROM documento WHERE factura_id = @f AND clase = 'FACTURA'", Leer, ("f", facturaId));

    public DocumentoGuardado? UltimoDePresupuesto(long presupuestoId) =>
        sql.Uno("SELECT * FROM documento WHERE presupuesto_id = @p AND clase = 'PRESUPUESTO' ORDER BY revision_doc DESC LIMIT 1", Leer, ("p", presupuestoId));

    private static DocumentoGuardado Leer(Fila f) => new()
    {
        Id = f.Entero("id"), Clase = f.Enum<ClaseDocumento>("clase"), FacturaId = f.EnteroN("factura_id"), PresupuestoId = f.EnteroN("presupuesto_id"), RevisionDoc = f.Corto("revision_doc"),
        NombreArchivo = f.Texto("nombre_archivo"), Mime = f.Texto("mime"), Contenido = f.Bytes("contenido"), Sha256 = f.Texto("sha256"), CreadoEn = f.Momento("creado_en"),
    };
}

using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Dinero;
using FactuDesk.Dominio.Tiempo;

namespace FactuDesk.Infraestructura.BaseDatos;

internal sealed class RepositorioRegistros(Sql sql) : IRegistrosFiscales
{
    private const string SinResultado = "NOT EXISTS (SELECT 1 FROM envio_aeat_registro er WHERE er.registro_id = r.id AND er.resultado IS NOT NULL)";

    private const string Situaciones = """
        SELECT r.id, r.factura_id, r.clase, r.fecha_hora_huso, er.resultado, er.codigo_error, er.descripcion_error, e.terminado_en, e.csv
          FROM registro_facturacion r
          LEFT JOIN envio_aeat_registro er ON er.registro_id = r.id
               AND er.envio_id = (SELECT max(x.envio_id) FROM envio_aeat_registro x WHERE x.registro_id = r.id AND x.resultado IS NOT NULL)
          LEFT JOIN envio_aeat e ON e.id = er.envio_id
        """;

    public InstalacionSif? InstalacionActiva() => sql.Uno("SELECT * FROM instalacion_sif WHERE activa = 1", LeerInstalacion);

    public IReadOnlyList<InstalacionSif> Instalaciones() => sql.Lista("SELECT * FROM instalacion_sif ORDER BY id", LeerInstalacion);

    public int FallosSeguidos() => sql.Valor<int>("SELECT count(*) FROM envio_aeat WHERE id > coalesce((SELECT max(id) FROM envio_aeat WHERE estado = 'RESPONDIDO'), 0) AND estado <> 'EN_CURSO'");

    public bool TuvoIntentoSinRespuesta(long registroId) => sql.Valor<bool>(
        "SELECT EXISTS (SELECT 1 FROM envio_aeat_registro r JOIN envio_aeat e ON e.id = r.envio_id WHERE r.registro_id = @r AND r.resultado IS NULL AND e.estado IN ('SIN_RESPUESTA', 'EN_CURSO'))", ("r", registroId));

    public void AbrirInstalacion(InstalacionSif n) => sql.Ejecutar(
        "INSERT INTO instalacion_sif (numero_instalacion, motivo, marca, activa, creada_en) VALUES (@n, @m, @marca, 1, @t)",
        ("n", n.NumeroInstalacion), ("m", n.Motivo), ("marca", n.Marca), ("t", n.CreadaEn));

    public void CerrarInstalacion(long id, DateTimeOffset cuando) =>
        sql.Ejecutar("UPDATE instalacion_sif SET activa = 0, cerrada_en = @t WHERE id = @id", ("t", cuando), ("id", id));

    public RegistroFacturacion? Ultimo(long instalacionId) => sql.Uno(
        "SELECT * FROM registro_facturacion WHERE instalacion_id = @i ORDER BY secuencia DESC LIMIT 1", Leer, ("i", instalacionId));

    public RegistroFacturacion? Obtener(long id) => sql.Uno("SELECT * FROM registro_facturacion WHERE id = @id", Leer, ("id", id));

    public long Insertar(RegistroFacturacion r) => sql.Insertar("""
        INSERT INTO registro_facturacion (instalacion_id, secuencia, factura_id, clase, subsanacion, rechazo_previo, sin_registro_previo, fecha_hora_huso, huella_anterior, huella, xml, url_qr, version_programa)
        VALUES (@inst, @sec, @factura, @clase, @sub, @rechazo, @sinprevio, @momento, @anterior, @huella, @xml, @qr, @version)
        """, ("inst", r.InstalacionId), ("sec", r.Secuencia), ("factura", r.FacturaId), ("clase", r.Clase), ("sub", r.Subsanacion), ("rechazo", r.RechazoPrevio), ("sinprevio", r.SinRegistroPrevio),
        ("momento", r.FechaHoraHuso), ("anterior", r.HuellaAnterior), ("huella", r.Huella), ("xml", r.Xml), ("qr", r.UrlQr), ("version", r.VersionPrograma));

    public IReadOnlyList<RegistroFacturacion> Pendientes(int maximo) => sql.Lista($"""
        SELECT r.* FROM registro_facturacion r
         WHERE {SinResultado} AND r.instalacion_id = (SELECT min(r.instalacion_id) FROM registro_facturacion r WHERE {SinResultado})
         ORDER BY r.secuencia LIMIT @n
        """, Leer, ("n", maximo));

    public IReadOnlyList<RegistroFacturacion> TodosLosPendientes() => sql.Lista($"SELECT r.* FROM registro_facturacion r WHERE {SinResultado} ORDER BY r.id", Leer);

    public int ContarPendientes() => sql.Valor<int>($"SELECT count(*) FROM registro_facturacion r WHERE {SinResultado}");

    public DateOnly? PrimerDia() => sql.Valor<string>("SELECT min(substr(fecha_hora_huso, 1, 10)) FROM registro_facturacion") is { } t ? DateOnly.ParseExact(t, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) : null;

    public DateTimeOffset? PendienteMasAntiguo() =>
        sql.Valor<string>($"SELECT r.fecha_hora_huso FROM registro_facturacion r WHERE {SinResultado} ORDER BY r.id LIMIT 1") is { } t ? Textos.AMomento(t) : null;

    public IReadOnlyList<SituacionRegistro> DeFactura(long facturaId) => sql.Lista($"{Situaciones} WHERE r.factura_id = @f ORDER BY r.id", LeerSituacion, ("f", facturaId));

    public IReadOnlyList<SituacionRegistro> PorResolver(int maximo) => sql.Lista($"""
        {Situaciones} WHERE er.resultado IN ('Incorrecto', 'AceptadoConErrores') AND r.id = (SELECT max(u.id) FROM registro_facturacion u WHERE u.factura_id = r.factura_id)
           AND er.codigo_error IS NOT 2004 -- La hora no cuadraba. Está aceptada y no necesita nada más
           AND NOT EXISTS (SELECT 1 FROM factura_relacion x JOIN factura n ON n.id = x.factura_id
                            WHERE x.relacionada_id = r.factura_id AND x.clase = 'RECTIFICA' AND n.estado = 'EMITIDA' AND n.tipo_rectificativa = 'S')
         ORDER BY r.id LIMIT @n
        """, LeerSituacion, ("n", maximo));

    public EnvioAeat? UltimoEnvio() => sql.Uno("SELECT * FROM envio_aeat ORDER BY id DESC LIMIT 1", f => new EnvioAeat
    {
        Id = f.Entero("id"), Entorno = f.Texto("entorno"), Estado = f.Enum<EstadoEnvio>("estado"), ConIncidencia = f.Si("con_incidencia"), IniciadoEn = f.Momento("iniciado_en"),
        TerminadoEn = f.MomentoN("terminado_en"), Csv = f.TextoN("csv"), EsperaSegundos = f.CortoN("espera_segundos"), RespuestaXml = f.BytesN("respuesta_xml"), Error = f.TextoN("error"),
    });

    public long IniciarEnvio(EnvioAeat e, IReadOnlyList<long> registros)
    {
        var id = sql.Insertar("INSERT INTO envio_aeat (entorno, estado, con_incidencia, iniciado_en) VALUES (@entorno, 'EN_CURSO', @incidencia, @t)",
            ("entorno", e.Entorno), ("incidencia", e.ConIncidencia), ("t", e.IniciadoEn));
        foreach (var r in registros) sql.Ejecutar("INSERT INTO envio_aeat_registro (envio_id, registro_id) VALUES (@e, @r)", ("e", id), ("r", r));
        return id;
    }

    public void CerrarEnviosInterrumpidos(DateTimeOffset cuando) =>
        sql.Ejecutar("UPDATE envio_aeat SET estado = 'SIN_RESPUESTA', terminado_en = @t, error = 'El programa se cerró durante el envío' WHERE estado = 'EN_CURSO'", ("t", cuando));

    public void TerminarEnvio(EnvioAeat e, IReadOnlyList<ResultadoLinea> resultados)
    {
        sql.Ejecutar("UPDATE envio_aeat SET estado = @estado, terminado_en = @t, csv = @csv, espera_segundos = @espera, respuesta_xml = @xml, error = @error WHERE id = @id",
            ("estado", e.Estado), ("t", e.TerminadoEn), ("csv", e.Csv), ("espera", e.EsperaSegundos), ("xml", e.RespuestaXml), ("error", e.Error), ("id", e.Id));
        foreach (var r in resultados.Where(r => r.Resultado != ResultadoRegistro.Pendiente))
            sql.Ejecutar("UPDATE envio_aeat_registro SET resultado = @r, codigo_error = @c, descripcion_error = @d WHERE envio_id = @e AND registro_id = @id",
                ("r", r.Resultado.ToString()), ("c", r.CodigoError), ("d", r.DescripcionError), ("e", e.Id), ("id", r.RegistroId));
    }

    public IReadOnlyList<RegistroFacturacion> Cadena(long instalacionId, int desdeSecuencia, int maximo) => sql.Lista(
        "SELECT * FROM registro_facturacion WHERE instalacion_id = @i AND secuencia >= @s ORDER BY secuencia LIMIT @n", Leer, ("i", instalacionId), ("s", desdeSecuencia), ("n", maximo));

    private static InstalacionSif LeerInstalacion(Fila f) => new()
    {
        Id = f.Entero("id"), NumeroInstalacion = f.Texto("numero_instalacion"), Motivo = f.Enum<MotivoInstalacion>("motivo"), Marca = f.Texto("marca"), Activa = f.Si("activa"),
        CreadaEn = f.Momento("creada_en"), CerradaEn = f.MomentoN("cerrada_en"),
    };

    private static RegistroFacturacion Leer(Fila f) => new()
    {
        Id = f.Entero("id"), InstalacionId = f.Entero("instalacion_id"), Secuencia = f.Corto("secuencia"), FacturaId = f.Entero("factura_id"), Clase = f.Enum<ClaseRegistro>("clase"),
        Subsanacion = f.Si("subsanacion"), RechazoPrevio = f.Enum<RechazoPrevio>("rechazo_previo"), SinRegistroPrevio = f.Si("sin_registro_previo"), FechaHoraHuso = f.Texto("fecha_hora_huso"),
        HuellaAnterior = f.TextoN("huella_anterior"), Huella = f.Texto("huella"), Xml = f.Bytes("xml"), UrlQr = f.TextoN("url_qr"), VersionPrograma = f.Texto("version_programa"),
    };

    private static SituacionRegistro LeerSituacion(Fila f) => new()
    {
        RegistroId = f.Entero("id"), FacturaId = f.Entero("factura_id"), Clase = f.Enum<ClaseRegistro>("clase"), FechaHoraHuso = f.Texto("fecha_hora_huso"),
        Resultado = f.EnumN<ResultadoRegistro>("resultado") ?? ResultadoRegistro.Pendiente, CodigoError = f.CortoN("codigo_error"), DescripcionError = f.TextoN("descripcion_error"),
        RespondidoEn = f.MomentoN("terminado_en"), Csv = f.TextoN("csv"),
    };
}

internal sealed class RepositorioCorreos(Sql sql) : ICorreos
{
    public CuentaCorreo? Cuenta() => sql.Uno("SELECT * FROM correo_cuenta WHERE id = 1", f => new CuentaCorreo
    {
        Servidor = f.Texto("servidor"), Puerto = f.Corto("puerto"), Seguridad = f.Enum<SeguridadCorreo>("seguridad"), Usuario = f.Texto("usuario"),
        RemitenteNombre = f.Texto("remitente_nombre"), RemitenteEmail = f.Texto("remitente_email"), SecretoRef = f.Texto("secreto_ref"),
    });

    public void GuardarCuenta(CuentaCorreo c) => sql.Ejecutar("""
        INSERT INTO correo_cuenta (id, servidor, puerto, seguridad, autenticacion, usuario, remitente_nombre, remitente_email, secreto_ref) VALUES (1, @servidor, @puerto, @seguridad, 'CONTRASENA', @usuario, @nombre, @email, @ref)
        ON CONFLICT (id) DO UPDATE SET servidor = excluded.servidor, puerto = excluded.puerto, seguridad = excluded.seguridad, usuario = excluded.usuario,
               remitente_nombre = excluded.remitente_nombre, remitente_email = excluded.remitente_email, secreto_ref = excluded.secreto_ref
        """, ("servidor", c.Servidor), ("puerto", c.Puerto), ("seguridad", c.Seguridad), ("usuario", c.Usuario), ("nombre", c.RemitenteNombre), ("email", c.RemitenteEmail), ("ref", c.SecretoRef));

    public void QuitarCuenta() => sql.Ejecutar("DELETE FROM correo_cuenta");

    public long Insertar(CorreoEnvio e) => sql.Insertar("""
        INSERT INTO correo_envio (documento_id, destinatario, copia, asunto, mensaje, via, estado, intentos, error, creado_en, enviado_en)
        VALUES (@doc, @para, @copia, @asunto, @mensaje, @via, @estado, @intentos, @error, @creado, @enviado)
        """, ("doc", e.DocumentoId), ("para", e.Destinatario), ("copia", e.Copia), ("asunto", e.Asunto), ("mensaje", e.Mensaje), ("via", e.Via), ("estado", e.Estado), ("intentos", e.Intentos),
        ("error", e.Error), ("creado", e.CreadoEn), ("enviado", e.EnviadoEn));

    public void Actualizar(CorreoEnvio e) => sql.Ejecutar(
        "UPDATE correo_envio SET estado = @estado, intentos = @intentos, error = @error, enviado_en = @enviado WHERE id = @id",
        ("estado", e.Estado), ("intentos", e.Intentos), ("error", e.Error), ("enviado", e.EnviadoEn), ("id", e.Id));

    public IReadOnlyList<CorreoEnvio> DeFactura(long facturaId) =>
        sql.Lista("SELECT c.* FROM correo_envio c JOIN documento d ON d.id = c.documento_id WHERE d.factura_id = @f ORDER BY c.id", Leer, ("f", facturaId));

    public IReadOnlyList<CorreoEnvio> DePresupuesto(long presupuestoId) =>
        sql.Lista("SELECT c.* FROM correo_envio c JOIN documento d ON d.id = c.documento_id WHERE d.presupuesto_id = @p ORDER BY c.id", Leer, ("p", presupuestoId));

    public IReadOnlyList<CorreoEnvio> Pendientes() => sql.Lista("SELECT * FROM correo_envio WHERE estado = 'PENDIENTE' ORDER BY id", Leer);

    private static CorreoEnvio Leer(Fila f) => new()
    {
        Id = f.Entero("id"), DocumentoId = f.Entero("documento_id"), Destinatario = f.Texto("destinatario"), Copia = f.TextoN("copia"), Asunto = f.Texto("asunto"), Mensaje = f.Texto("mensaje"),
        Via = f.Enum<ViaCorreo>("via"), Estado = f.Enum<EstadoCorreo>("estado"), Intentos = f.Corto("intentos"), Error = f.TextoN("error"), CreadoEn = f.Momento("creado_en"), EnviadoEn = f.MomentoN("enviado_en"),
    };
}

/// <summary>Cada evento lleva la huella del anterior: quitar o cambiar uno rompe la cadena.</summary>
internal sealed class RepositorioAuditoria(Sql sql, IReloj reloj) : IAuditoria
{
    private const string Origen = "0000000000000000000000000000000000000000000000000000000000000000";

    private static readonly JsonSerializerOptions Json = new()
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All), PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public void Anotar(string tipo, string? entidad = null, long? entidadId = null, object? detalle = null)
    {
        var anterior = sql.Valor<string>("SELECT huella FROM auditoria ORDER BY id DESC LIMIT 1") ?? Origen;
        var momento = Textos.De(reloj.Ahora);
        var texto = detalle is null ? "{}" : JsonSerializer.Serialize(detalle, Json);
        sql.Ejecutar("INSERT INTO auditoria (ocurrido_en, usuario, tipo, entidad, entidad_id, detalle, huella_anterior, huella) VALUES (@t, 'local', @tipo, @e, @id, @d, @a, @h)",
            ("t", momento), ("tipo", tipo), ("e", entidad), ("id", entidadId), ("d", texto), ("a", anterior), ("h", Huella(anterior, momento, "local", tipo, entidad, entidadId, texto)));
    }

    public IReadOnlyList<EventoAuditoria> Listar(string? entidad, long? entidadId, int limite) => sql.Lista(
        "SELECT * FROM auditoria WHERE (@e IS NULL OR entidad = @e) AND (@id IS NULL OR entidad_id = @id) ORDER BY id DESC LIMIT @n", f => new EventoAuditoria
        {
            Id = f.Entero("id"), OcurridoEn = f.Momento("ocurrido_en"), Usuario = f.Texto("usuario"), Tipo = f.Texto("tipo"), Entidad = f.TextoN("entidad"), EntidadId = f.EnteroN("entidad_id"), Detalle = f.Texto("detalle"),
        }, ("e", entidad), ("id", entidadId), ("n", limite));

    public long? PrimerEventoAlterado()
    {
        var anterior = Origen;
        foreach (var e in sql.Lista("SELECT * FROM auditoria ORDER BY id", f => (Id: f.Entero("id"), Anterior: f.Texto("huella_anterior"), Huella: f.Texto("huella"),
                     Calculada: Huella(f.Texto("huella_anterior"), f.Texto("ocurrido_en"), f.Texto("usuario"), f.Texto("tipo"), f.TextoN("entidad"), f.EnteroN("entidad_id"), f.Texto("detalle")))))
        {
            if (e.Anterior != anterior || e.Huella != e.Calculada) return e.Id;
            anterior = e.Huella;
        }

        return null;
    }

    private static string Huella(params ReadOnlySpan<object?> partes)
    {
        // Cada parte lleva delante su longitud: mover texto de un campo a otro también se nota.
        var texto = new StringBuilder();
        foreach (var p in partes)
        {
            var t = p?.ToString() ?? "";
            texto.Append(t.Length).Append(':').Append(t);
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(texto.ToString())));
    }
}

internal sealed class RepositorioCopias(Sql sql) : IRegistroCopias
{
    public IReadOnlyList<DestinoCopia> Destinos() => sql.Lista("SELECT * FROM destino_copia ORDER BY id",
        f => new DestinoCopia(f.Entero("id"), f.Texto("nombre"), f.Texto("ruta"), f.Enum<TipoDestino>("tipo"), f.Si("activo")));

    public long GuardarDestino(DestinoCopia d)
    {
        if (d.Id == 0)
            return sql.Insertar("INSERT INTO destino_copia (nombre, ruta, tipo, activo) VALUES (@n, @r, @t, @a)", ("n", d.Nombre), ("r", d.Ruta), ("t", d.Tipo), ("a", d.Activo));
        sql.Ejecutar("UPDATE destino_copia SET nombre = @n, ruta = @r, tipo = @t, activo = @a WHERE id = @id", ("n", d.Nombre), ("r", d.Ruta), ("t", d.Tipo), ("a", d.Activo), ("id", d.Id));
        return d.Id;
    }

    public void QuitarDestino(long id)
    {
        // El historial de copias se conserva aunque el destino ya no exista.
        sql.Ejecutar("UPDATE copia_seguridad SET destino_id = NULL WHERE destino_id = @id", ("id", id));
        sql.Ejecutar("DELETE FROM destino_copia WHERE id = @id", ("id", id));
    }

    public void Anotar(CopiaRealizada c) => sql.Ejecutar("""
        INSERT INTO copia_seguridad (origen, destino_id, ruta, tamano, sha256, verificada, resultado, error, iniciada_en, terminada_en)
        VALUES (@origen, @destino, @ruta, @tamano, @sha, @verificada, @resultado, @error, @inicio, @fin)
        """, ("origen", c.Origen), ("destino", c.DestinoId), ("ruta", c.Ruta), ("tamano", c.Tamano), ("sha", c.Sha256), ("verificada", c.Verificada), ("resultado", c.Correcta ? "CORRECTA" : "FALLIDA"),
        ("error", c.Error), ("inicio", c.IniciadaEn), ("fin", c.TerminadaEn));

    public CopiaRealizada? UltimaVerificada() => sql.Uno("SELECT * FROM copia_seguridad WHERE verificada = 1 AND resultado = 'CORRECTA' ORDER BY id DESC LIMIT 1", Leer);

    public CopiaRealizada? UltimaEnDestino() => sql.Uno("SELECT * FROM copia_seguridad WHERE verificada = 1 AND resultado = 'CORRECTA' AND destino_id IS NOT NULL ORDER BY id DESC LIMIT 1", Leer);

    public IReadOnlyList<CopiaRealizada> Ultimas(int limite) => sql.Lista("SELECT * FROM copia_seguridad ORDER BY id DESC LIMIT @n", Leer, ("n", limite));

    public string MarcaDeCambios() => sql.Valor<string>("""
        SELECT (SELECT coalesce(max(id), 0) FROM auditoria) || '/' || (SELECT count(*) || '-' || coalesce(sum(revision), 0) || '-' || coalesce(max(actualizada_en), '') FROM factura)
            || '/' || (SELECT count(*) || '-' || coalesce(sum(revision), 0) FROM presupuesto) || '/' || (SELECT count(*) || '-' || coalesce(max(actualizado_en), '') FROM cliente)
            || '/' || (SELECT count(*) || '-' || coalesce(max(actualizado_en), '') FROM articulo) || '/' || (SELECT count(*) || '-' || count(anulado_en) FROM cobro)
            || '/' || (SELECT count(*) FROM documento) || '/' || (SELECT count(*) || '-' || count(terminado_en) FROM envio_aeat) || '/' || (SELECT count(*) FROM correo_envio)
        """)!;

    public IReadOnlyList<string> Incoherencias() => sql.Lista("SELECT num_serie, problema FROM v_incoherencia", f => $"{f.TextoN("num_serie")}: {f.Texto("problema")}");

    private static CopiaRealizada Leer(Fila f) => new()
    {
        Id = f.Entero("id"), Origen = f.Enum<OrigenCopia>("origen"), DestinoId = f.EnteroN("destino_id"), Ruta = f.Texto("ruta"), Tamano = f.EnteroN("tamano"), Sha256 = f.TextoN("sha256"),
        Verificada = f.Si("verificada"), Correcta = f.Texto("resultado") == "CORRECTA", Error = f.TextoN("error"), IniciadaEn = f.Momento("iniciada_en"), TerminadaEn = f.MomentoN("terminada_en"),
    };
}

internal sealed class RepositorioInformes(Sql sql) : IInformes
{
    public IReadOnlyList<VentasMes> VentasPorMes(DateOnly desde, DateOnly hasta) => sql.Lista("""
        SELECT CAST(substr(fecha_expedicion, 1, 4) AS INTEGER) AS anio, CAST(substr(fecha_expedicion, 6, 2) AS INTEGER) AS mes, sum(base_c) AS base_c, count(*) AS n
          FROM v_venta WHERE fecha_expedicion BETWEEN @d AND @h GROUP BY 1, 2 ORDER BY 1, 2
        """, f => new VentasMes(f.Corto("anio"), f.Corto("mes"), f.Centimos("base_c"), f.Corto("n")), ("d", desde), ("h", hasta));

    public IReadOnlyList<VentaCliente> VentasPorCliente(DateOnly desde, DateOnly hasta) => sql.Lista("""
        SELECT v.cliente_id, coalesce(max(c.nombre), max(v.cliente_nombre), 'Sin identificar') AS nombre, coalesce(max(c.id_numero), max(v.cliente_id_numero)) AS numero,
               sum(v.base_c) AS base_c, sum(v.cuota_c + v.recargo_c) AS cuota_c, count(*) AS n
          FROM v_venta v LEFT JOIN cliente c ON c.id = v.cliente_id WHERE v.fecha_expedicion BETWEEN @d AND @h
         GROUP BY coalesce(v.cliente_id, -1), CASE WHEN v.cliente_id IS NULL THEN v.cliente_nombre END ORDER BY sum(v.base_c) DESC, nombre
        """, f => new VentaCliente(f.EnteroN("cliente_id"), f.Texto("nombre"), f.TextoN("numero"), f.Centimos("base_c"), f.Centimos("cuota_c"), f.Corto("n")), ("d", desde), ("h", hasta));

    public IReadOnlyList<IvaTipo> Iva(DateOnly desde, DateOnly hasta) => sql.Lista("""
        SELECT calificacion, exencion, tipo_bp, recargo_bp, sum(base_c) AS base_c, sum(cuota_c) AS cuota_c, sum(recargo_c) AS recargo_c
          FROM v_venta_impuesto WHERE fecha_iva BETWEEN @d AND @h GROUP BY calificacion, exencion, tipo_bp, recargo_bp
         ORDER BY tipo_bp IS NULL, tipo_bp DESC, recargo_bp, exencion, calificacion
        """, f => new IvaTipo(f.TextoN("calificacion"), f.TextoN("exencion"), f.PorcentajeN("tipo_bp"), f.PorcentajeN("recargo_bp"), f.Centimos("base_c"), f.Centimos("cuota_c"), f.Centimos("recargo_c")),
        ("d", desde), ("h", hasta));

    public IReadOnlyList<RetencionCliente> Retenciones(DateOnly desde, DateOnly hasta) => sql.Lista("""
        SELECT v.cliente_id, coalesce(max(c.nombre), max(v.cliente_nombre), 'Sin identificar') AS nombre, coalesce(max(c.id_numero), max(v.cliente_id_numero)) AS numero,
               sum(CASE WHEN v.retencion_c <> 0 THEN v.base_retencion_c ELSE 0 END) AS base_c, sum(v.retencion_c) AS retencion_c
          FROM v_venta v LEFT JOIN cliente c ON c.id = v.cliente_id WHERE v.fecha_expedicion BETWEEN @d AND @h
         GROUP BY coalesce(v.cliente_id, -1), CASE WHEN v.cliente_id IS NULL THEN v.cliente_nombre END HAVING sum(v.retencion_c) <> 0 ORDER BY sum(v.retencion_c) DESC, nombre
        """, f => new RetencionCliente(f.EnteroN("cliente_id"), f.Texto("nombre"), f.TextoN("numero"), f.Centimos("base_c"), f.Centimos("retencion_c")), ("d", desde), ("h", hasta));

    public IReadOnlyList<CobroInforme> Cobros(DateOnly desde, DateOnly hasta) => sql.Lista("""
        SELECT k.fecha, f.num_serie, coalesce(f.cliente_nombre, '') AS cliente, p.nombre AS forma, k.importe_c
          FROM cobro k JOIN factura f ON f.id = k.factura_id LEFT JOIN forma_pago p ON p.id = k.forma_pago_id
         WHERE k.anulado_en IS NULL AND k.clase <> 'COMPENSACION' AND k.fecha BETWEEN @d AND @h ORDER BY k.fecha, k.id
        """, f => new CobroInforme(f.Fecha("fecha"), f.Texto("num_serie"), f.Texto("cliente"), f.TextoN("forma"), f.Centimos("importe_c")), ("d", desde), ("h", hasta));

    public decimal Cobrado(DateOnly desde, DateOnly hasta) => Escala.DeCentimos(sql.Valor<long>(
        "SELECT coalesce(sum(importe_c), 0) FROM cobro WHERE anulado_en IS NULL AND clase <> 'COMPENSACION' AND fecha BETWEEN @d AND @h", ("d", desde), ("h", hasta)));

    public IReadOnlyList<FilaLibro> Libro(DateOnly desde, DateOnly hasta) => sql.Lista("""
        SELECT f.*, i.clave_regimen, i.calificacion, i.exencion, i.tipo_bp, i.recargo_bp, i.base_c, i.cuota_c, i.recargo_c, i.orden, 1 AS signo,
               CASE WHEN f.tipo_rectificativa IS NULL THEN coalesce(f.fecha_operacion, f.fecha_expedicion) ELSE f.fecha_expedicion END AS declaracion, f.fecha_expedicion AS por_fecha, f.id AS por_id
          FROM factura f JOIN factura_impuesto i ON i.factura_id = f.id
         WHERE f.estado = 'EMITIDA' AND CASE WHEN f.tipo_rectificativa IS NULL THEN coalesce(f.fecha_operacion, f.fecha_expedicion) ELSE f.fecha_expedicion END BETWEEN @d AND @h
        UNION ALL
        SELECT o.*, i.clave_regimen, i.calificacion, i.exencion, i.tipo_bp, i.recargo_bp, i.base_c, i.cuota_c, i.recargo_c, i.orden, -1, f.fecha_expedicion, f.fecha_expedicion, f.id
          FROM factura f JOIN factura_relacion r ON r.factura_id = f.id AND r.clase = 'RECTIFICA' JOIN factura o ON o.id = r.relacionada_id JOIN factura_impuesto i ON i.factura_id = o.id
         WHERE f.estado = 'EMITIDA' AND f.tipo_rectificativa = 'S' AND f.fecha_expedicion BETWEEN @d AND @h
         ORDER BY por_fecha, por_id, signo, orden
        """, f =>
        {
            var signo = f.Corto("signo");
            return new FilaLibro
            {
                FechaExpedicion = f.Fecha("fecha_expedicion"), FechaOperacion = f.FechaN("fecha_operacion"), NumSerie = f.Texto("num_serie"), TipoFactura = f.Texto("tipo"), ClienteNombre = f.TextoN("cliente_nombre") ?? "",
                ClienteIdTipo = f.TextoN("cliente_id_tipo"), ClienteIdNumero = f.TextoN("cliente_id_numero"), ClienteIdPais = f.TextoN("cliente_id_pais"), ClaveRegimen = f.Texto("clave_regimen"),
                Calificacion = f.TextoN("calificacion"), Exencion = f.TextoN("exencion"), Tipo = f.PorcentajeN("tipo_bp"), PorcentajeRecargo = f.PorcentajeN("recargo_bp"), Base = signo * f.Centimos("base_c"),
                Cuota = signo * f.Centimos("cuota_c"), Recargo = signo * f.Centimos("recargo_c"), TotalFactura = signo * f.Centimos("total_factura_c"), Retencion = signo * f.Centimos("retencion_c"),
                PorcentajeRetencion = f.Porcentaje("retencion_bp"), PrimeraFila = f.Corto("orden") == 1, EsContrapartida = signo < 0, FechaDeclaracion = f.Fecha("declaracion"),
            };
        }, ("d", desde), ("h", hasta));
}

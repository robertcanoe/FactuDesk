using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Articulos;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Dinero;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Impuestos;
using FactuDesk.Dominio.Series;
using FactuDesk.Dominio.Texto;
using FactuDesk.Dominio.Tiempo;

namespace FactuDesk.Infraestructura.BaseDatos;

internal sealed class RepositorioClientes(Sql sql) : IClientes
{
    private const string Columnas = "tipo, nombre, nombre_busqueda, id_tipo, id_numero, id_pais, direccion, codigo_postal, localidad, provincia, pais, email, "
        + "email_aceptado_en, telefono, observaciones, lleva_retencion, tratamiento_id, forma_pago_id, dias_vencimiento, estado, nif_comprobado_en, actualizado_en";

    private const string Resumenes = """
        WITH cobrado AS (SELECT factura_id, sum(importe_c) AS c FROM cobro WHERE anulado_en IS NULL GROUP BY factura_id),
             debe AS (SELECT f.cliente_id, f.total_pagar_c - coalesce(k.c, 0) AS p, f.fecha_vencimiento, f.fecha_expedicion
                        FROM factura f LEFT JOIN cobrado k ON k.factura_id = f.id WHERE f.estado = 'EMITIDA'),
             deuda AS (SELECT cliente_id, sum(p) AS pendiente, count(*) AS n, sum(fecha_vencimiento < @hoy) AS vencidas, min(fecha_expedicion) AS desde
                         FROM debe WHERE p > 0 GROUP BY cliente_id),
             venta AS (SELECT cliente_id, sum(base_c) AS total, sum(CASE WHEN substr(fecha_expedicion, 1, 4) = @anio THEN base_c ELSE 0 END) AS anio
                         FROM v_venta GROUP BY cliente_id)
        SELECT c.id, c.nombre, c.id_numero, c.tipo, c.estado, coalesce(v.anio, 0) AS anio_c, coalesce(v.total, 0) AS total_c,
               coalesce(d.pendiente, 0) AS pendiente_c, coalesce(d.n, 0) AS pendientes, coalesce(d.vencidas, 0) AS vencidas, d.desde
          FROM cliente c LEFT JOIN venta v ON v.cliente_id = c.id LEFT JOIN deuda d ON d.cliente_id = c.id
        """;

    public Cliente? Obtener(long id) => sql.Uno("SELECT * FROM cliente WHERE id = @id", Leer, ("id", id));

    public long Insertar(Cliente c) => sql.Insertar(
        $"INSERT INTO cliente (uid, creado_en, {Columnas}) VALUES (@uid, @creado_en, {Marcadores(Columnas)})",
        [("uid", c.Uid), ("creado_en", c.CreadoEn), .. Valores(c)]);

    public void Actualizar(Cliente c) => sql.Ejecutar($"UPDATE cliente SET {Asignaciones(Columnas)} WHERE id = @id", [("id", c.Id), .. Valores(c)]);

    public void Eliminar(long id) => sql.Ejecutar("DELETE FROM cliente WHERE id = @id", ("id", id));

    public bool TieneDocumentos(long id) => sql.Valor<bool>(
        "SELECT EXISTS (SELECT 1 FROM factura WHERE cliente_id = @id) OR EXISTS (SELECT 1 FROM presupuesto WHERE cliente_id = @id)", ("id", id));

    public Cliente? OtroConNumero(string idNumero, long exceptoId) => sql.Uno(
        "SELECT * FROM cliente WHERE id_numero = @n AND id <> @id ORDER BY estado, id LIMIT 1", Leer, ("n", idNumero), ("id", exceptoId));

    public IReadOnlyList<ClienteResumen> Listar(FiltroClientes filtro, DateOnly hoy) => sql.Lista(
        Resumenes + """
         WHERE (@deben = 1 OR @archivados = (c.estado <> 'ACTIVO'))
           AND (@t = '%%' OR c.nombre_busqueda LIKE @t ESCAPE '\' OR c.id_numero LIKE @n ESCAPE '\')
           AND (@deben = 0 OR coalesce(d.pendiente, 0) > 0)
         ORDER BY CASE WHEN @deben = 1 THEN -coalesce(d.pendiente, 0) ELSE 0 END, c.nombre_busqueda, c.id LIMIT @limite
        """, LeerResumen,
        ("hoy", hoy), ("anio", hoy.Year.ToString("0000", null)), ("archivados", filtro.Archivados), ("t", Sql.Contiene(Normalizador.ParaBuscar(filtro.Texto))),
        ("n", Sql.Contiene(Dominio.Identificadores.Nif.Limpiar(filtro.Texto) is { Length: > 0 } n ? n : "\u0001")), ("deben", filtro.SoloDeudores), ("limite", filtro.Limite));

    public ClienteResumen? Resumen(long id, DateOnly hoy) =>
        sql.Uno(Resumenes + " WHERE c.id = @id", LeerResumen, ("hoy", hoy), ("anio", hoy.Year.ToString("0000", null)), ("id", id));

    public IReadOnlyList<ClienteReciente> Recientes(string texto, int limite) => sql.Lista("""
        SELECT c.id, c.nombre, c.id_numero, u.fecha_expedicion, u.total_pagar_c
          FROM cliente c
          LEFT JOIN factura u ON u.id = (SELECT f.id FROM factura f WHERE f.cliente_id = c.id AND f.estado = 'EMITIDA' AND f.tipo_rectificativa IS NULL
                                          ORDER BY f.fecha_expedicion DESC, f.id DESC LIMIT 1)
         WHERE c.estado = 'ACTIVO' AND (@t = '%%' OR c.nombre_busqueda LIKE @t ESCAPE '\' OR c.id_numero LIKE @n ESCAPE '\')
         ORDER BY u.fecha_expedicion IS NULL, u.fecha_expedicion DESC, c.actualizado_en DESC, c.id DESC LIMIT @limite
        """, f => new ClienteReciente(f.Entero("id"), f.Texto("nombre"), f.TextoN("id_numero"), f.FechaN("fecha_expedicion"), f.CentimosN("total_pagar_c")),
        ("t", Sql.Contiene(Normalizador.ParaBuscar(texto))), ("n", Sql.Contiene(Dominio.Identificadores.Nif.Limpiar(texto) is { Length: > 0 } n ? n : "\u0001")), ("limite", limite));

    internal static string Marcadores(string columnas) => "@" + columnas.Replace(", ", ", @", StringComparison.Ordinal);

    internal static string Asignaciones(string columnas) => string.Join(", ", columnas.Split(", ").Select(c => $"{c} = @{c}"));

    private static (string, object?)[] Valores(Cliente c) =>
    [
        ("tipo", c.Tipo), ("nombre", c.Nombre), ("nombre_busqueda", Normalizador.ParaBuscar(c.Nombre)), ("id_tipo", c.IdTipo), ("id_numero", c.IdNumero),
        ("id_pais", c.IdPais), ("direccion", c.Direccion), ("codigo_postal", c.CodigoPostal), ("localidad", c.Localidad), ("provincia", c.Provincia), ("pais", c.Pais),
        ("email", c.Email), ("email_aceptado_en", c.EmailAceptadoEn), ("telefono", c.Telefono), ("observaciones", c.Observaciones), ("lleva_retencion", c.LlevaRetencion),
        ("tratamiento_id", c.TratamientoId), ("forma_pago_id", c.FormaPagoId), ("dias_vencimiento", c.DiasVencimiento), ("estado", c.Estado),
        ("nif_comprobado_en", c.NifComprobadoEn), ("actualizado_en", c.ActualizadoEn),
    ];

    private static Cliente Leer(Fila f) => new()
    {
        Id = f.Entero("id"), Uid = f.Uid("uid"), Tipo = f.Enum<TipoCliente>("tipo"), Nombre = f.Texto("nombre"), IdTipo = f.Texto("id_tipo"), IdNumero = f.TextoN("id_numero"),
        IdPais = f.Texto("id_pais"), Direccion = f.TextoN("direccion"), CodigoPostal = f.TextoN("codigo_postal"), Localidad = f.TextoN("localidad"),
        Provincia = f.TextoN("provincia"), Pais = f.Texto("pais"), Email = f.TextoN("email"), EmailAceptadoEn = f.FechaN("email_aceptado_en"), Telefono = f.TextoN("telefono"),
        Observaciones = f.TextoN("observaciones"), LlevaRetencion = f.Si("lleva_retencion"), TratamientoId = f.EnteroN("tratamiento_id"), FormaPagoId = f.EnteroN("forma_pago_id"),
        DiasVencimiento = f.CortoN("dias_vencimiento"), Estado = f.Enum<EstadoCliente>("estado"), NifComprobadoEn = f.MomentoN("nif_comprobado_en"),
        CreadoEn = f.Momento("creado_en"), ActualizadoEn = f.Momento("actualizado_en"),
    };

    private static ClienteResumen LeerResumen(Fila f) => new()
    {
        Id = f.Entero("id"), Nombre = f.Texto("nombre"), IdNumero = f.TextoN("id_numero"), Tipo = f.Enum<TipoCliente>("tipo"), Estado = f.Enum<EstadoCliente>("estado"),
        FacturadoAnio = f.Centimos("anio_c"), FacturadoTotal = f.Centimos("total_c"), Pendiente = f.Centimos("pendiente_c"), FacturasPendientes = f.Corto("pendientes"),
        FacturasVencidas = f.Corto("vencidas"), DebeDesde = f.FechaN("desde"),
    };
}

internal sealed class RepositorioArticulos(Sql sql) : IArticulos
{
    private const string Columnas = "nombre, nombre_busqueda, descripcion, precio_e4, unidad_codigo, tratamiento_id, lleva_retencion, archivado, actualizado_en";

    public Articulo? Obtener(long id) => sql.Uno("SELECT * FROM articulo WHERE id = @id", Leer, ("id", id));

    public long Insertar(Articulo a) => sql.Insertar(
        $"INSERT INTO articulo (uid, creado_en, {Columnas}) VALUES (@uid, @creado_en, {RepositorioClientes.Marcadores(Columnas)})", [("uid", a.Uid), ("creado_en", a.CreadoEn), .. Valores(a)]);

    public void Actualizar(Articulo a) => sql.Ejecutar($"UPDATE articulo SET {RepositorioClientes.Asignaciones(Columnas)} WHERE id = @id", [("id", a.Id), .. Valores(a)]);

    public void Eliminar(long id) => sql.Ejecutar("DELETE FROM articulo WHERE id = @id", ("id", id));

    public bool TieneUsos(long id) => sql.Valor<bool>(
        "SELECT EXISTS (SELECT 1 FROM factura_linea WHERE articulo_id = @id) OR EXISTS (SELECT 1 FROM presupuesto_linea WHERE articulo_id = @id)", ("id", id));

    public void SumarUso(long id) => sql.Ejecutar("UPDATE articulo SET usos = usos + 1 WHERE id = @id", ("id", id));

    public IReadOnlyList<Articulo> Buscar(string texto, bool archivados, int limite) => sql.Lista("""
        SELECT * FROM articulo WHERE archivado = @archivados AND (@t = '%%' OR nombre_busqueda LIKE @t ESCAPE '\' OR lower(descripcion) LIKE @t ESCAPE '\')
         ORDER BY nombre_busqueda NOT LIKE @empieza ESCAPE '\', usos DESC, nombre_busqueda LIMIT @limite
        """, Leer, ("archivados", archivados), ("t", Sql.Contiene(Normalizador.ParaBuscar(texto))), ("empieza", Sql.Contiene(Normalizador.ParaBuscar(texto))[1..]), ("limite", limite));

    private static (string, object?)[] Valores(Articulo a) =>
    [
        ("nombre", a.Nombre), ("nombre_busqueda", Normalizador.ParaBuscar(a.Nombre)), ("descripcion", a.Descripcion), ("precio_e4", Escala.ADiezmilesimas(a.Precio)),
        ("unidad_codigo", a.UnidadCodigo), ("tratamiento_id", a.TratamientoId), ("lleva_retencion", a.LlevaRetencion), ("archivado", a.Archivado), ("actualizado_en", a.ActualizadoEn),
    ];

    private static Articulo Leer(Fila f) => new()
    {
        Id = f.Entero("id"), Uid = f.Uid("uid"), Nombre = f.Texto("nombre"), Descripcion = f.Texto("descripcion"), Precio = f.Diezmil("precio_e4"),
        UnidadCodigo = f.Texto("unidad_codigo"), TratamientoId = f.Entero("tratamiento_id"), LlevaRetencion = f.Si("lleva_retencion"), Usos = f.Corto("usos"),
        Archivado = f.Si("archivado"), CreadoEn = f.Momento("creado_en"), ActualizadoEn = f.Momento("actualizado_en"),
    };
}

internal sealed class RepositorioCatalogos(Sql sql) : ICatalogos
{
    public IReadOnlyList<TratamientoFiscal> Tratamientos() => sql.Lista("SELECT * FROM tratamiento_fiscal ORDER BY orden, vigente_desde", f => new TratamientoFiscal
    {
        Id = f.Entero("id"), Codigo = f.Texto("codigo"), Nombre = f.Texto("nombre"), Impuesto = f.Texto("impuesto"), ClaveRegimen = f.Texto("clave_regimen"),
        Calificacion = f.TextoN("calificacion"), Exencion = f.TextoN("exencion"), Tipo = f.PorcentajeN("tipo_bp"), Recargo = f.PorcentajeN("recargo_bp"), Mencion = f.TextoN("mencion"),
        CategoriaEn16931 = f.TextoN("categoria_en16931"), MotivoVatex = f.TextoN("motivo_vatex"), VigenteDesde = f.Fecha("vigente_desde"), VigenteHasta = f.FechaN("vigente_hasta"),
        Visible = f.Si("visible"), Orden = f.Corto("orden"),
    });

    public void CambiarVisibilidad(long tratamientoId, bool visible) =>
        sql.Ejecutar("UPDATE tratamiento_fiscal SET visible = @v WHERE id = @id", ("v", visible), ("id", tratamientoId));

    public IReadOnlyList<Unidad> Unidades() =>
        sql.Lista("SELECT * FROM unidad ORDER BY orden", f => new Unidad(f.Texto("codigo"), f.Texto("nombre"), f.Texto("abreviatura"), f.Corto("orden")));

    public IReadOnlyList<FormaPago> FormasPago() => sql.Lista("SELECT * FROM forma_pago ORDER BY orden, id", f => new FormaPago
    {
        Id = f.Entero("id"), Nombre = f.Texto("nombre"), CodigoEn16931 = f.TextoN("codigo_en16931"), TextoFactura = f.Texto("texto_factura"), MuestraIban = f.Si("muestra_iban"),
        EsEfectivo = f.Si("es_efectivo"), DiasVencimiento = f.Corto("dias_vencimiento"), Activa = f.Si("activa"), Orden = f.Corto("orden"),
    });

    public void GuardarFormaPago(FormaPago p)
    {
        (string, object?)[] v = [("id", p.Id), ("nombre", p.Nombre), ("cod", p.CodigoEn16931), ("texto", p.TextoFactura), ("iban", p.MuestraIban), ("efectivo", p.EsEfectivo), ("dias", p.DiasVencimiento), ("activa", p.Activa), ("orden", p.Orden)];
        if (p.Id == 0)
            sql.Ejecutar("INSERT INTO forma_pago (nombre, codigo_en16931, texto_factura, muestra_iban, es_efectivo, dias_vencimiento, activa, orden) VALUES (@nombre, @cod, @texto, @iban, @efectivo, @dias, @activa, @orden)", v.AsSpan(1));
        else
            sql.Ejecutar("UPDATE forma_pago SET nombre = @nombre, codigo_en16931 = @cod, texto_factura = @texto, muestra_iban = @iban, es_efectivo = @efectivo, dias_vencimiento = @dias, activa = @activa, orden = @orden WHERE id = @id", v);
    }
}

internal sealed class RepositorioEmisores(Sql sql) : IEmisores
{
    public DatosEmisor? Vigente() => sql.Uno("SELECT * FROM emisor_version ORDER BY id DESC LIMIT 1", Leer);

    public DatosEmisor? Version(long id) => sql.Uno("SELECT * FROM emisor_version WHERE id = @id", Leer, ("id", id));

    public long Insertar(DatosEmisor d) => sql.Insertar("""
        INSERT INTO emisor_version (nombre_fiscal, nombre_comercial, nif, direccion, codigo_postal, localidad, provincia, pais, telefono, email, web, iban, texto_pie, logo, logo_mime, creado_en)
        VALUES (@nombre, @comercial, @nif, @direccion, @cp, @localidad, @provincia, @pais, @telefono, @email, @web, @iban, @pie, @logo, @mime, @creado)
        """, ("nombre", d.NombreFiscal), ("comercial", d.NombreComercial), ("nif", d.Nif), ("direccion", d.Direccion), ("cp", d.CodigoPostal), ("localidad", d.Localidad),
        ("provincia", d.Provincia), ("pais", d.Pais), ("telefono", d.Telefono), ("email", d.Email), ("web", d.Web), ("iban", d.Iban), ("pie", d.TextoPie), ("logo", d.Logo), ("mime", d.LogoMime), ("creado", d.CreadoEn));

    private static DatosEmisor Leer(Fila f) => new()
    {
        Id = f.Entero("id"), NombreFiscal = f.Texto("nombre_fiscal"), NombreComercial = f.TextoN("nombre_comercial"), Nif = f.Texto("nif"), Direccion = f.Texto("direccion"),
        CodigoPostal = f.Texto("codigo_postal"), Localidad = f.Texto("localidad"), Provincia = f.Texto("provincia"), Pais = f.Texto("pais"), Telefono = f.TextoN("telefono"),
        Email = f.TextoN("email"), Web = f.TextoN("web"), Iban = f.TextoN("iban"), TextoPie = f.TextoN("texto_pie"), Logo = f.BytesN("logo"), LogoMime = f.TextoN("logo_mime"), CreadoEn = f.Momento("creado_en"),
    };
}

internal sealed class RepositorioSeries(Sql sql) : ISeries
{
    public Serie? Obtener(long id) => sql.Uno("SELECT * FROM serie WHERE id = @id", Leer, ("id", id));

    public IReadOnlyList<Serie> Listar() => sql.Lista("SELECT * FROM serie ORDER BY ejercicio DESC, uso, id", Leer);

    public Serie? Predeterminada(UsoSerie uso, int ejercicio) => sql.Uno(
        "SELECT * FROM serie WHERE uso = @u AND ejercicio = @e AND activa = 1 ORDER BY predeterminada DESC, id LIMIT 1", Leer, ("u", uso), ("e", ejercicio));

    public long Insertar(Serie s)
    {
        if (s.Predeterminada) QuitarPredeterminada(s);
        return sql.Insertar("""
            INSERT INTO serie (uso, prefijo, ejercicio, codigo, digitos, primer_numero, siguiente_numero, predeterminada, activa, creada_en)
            VALUES (@uso, @prefijo, @ejercicio, @codigo, @digitos, @primero, @siguiente, @pred, @activa, strftime('%Y-%m-%dT%H:%M:%S+00:00', 'now'))
            """, ("uso", s.Uso), ("prefijo", s.Prefijo), ("ejercicio", s.Ejercicio), ("codigo", s.Codigo), ("digitos", s.Digitos), ("primero", s.PrimerNumero), ("siguiente", s.SiguienteNumero), ("pred", s.Predeterminada), ("activa", s.Activa));
    }

    public void Actualizar(Serie s)
    {
        if (s.Predeterminada) QuitarPredeterminada(s);
        if (Usada(s.Id))
            sql.Ejecutar("UPDATE serie SET predeterminada = @pred, activa = @activa WHERE id = @id", ("id", s.Id), ("pred", s.Predeterminada), ("activa", s.Activa));
        else
            sql.Ejecutar("UPDATE serie SET prefijo = @prefijo, codigo = @codigo, digitos = @digitos, primer_numero = @primero, siguiente_numero = @siguiente, predeterminada = @pred, activa = @activa WHERE id = @id",
                ("id", s.Id), ("prefijo", s.Prefijo), ("codigo", s.Codigo), ("digitos", s.Digitos), ("primero", s.PrimerNumero), ("siguiente", s.SiguienteNumero), ("pred", s.Predeterminada), ("activa", s.Activa));
    }

    public void CambiarSiguiente(long id, int siguiente) => sql.Ejecutar("UPDATE serie SET siguiente_numero = @n WHERE id = @id", ("n", siguiente), ("id", id));

    public bool Usada(long id) => sql.Valor<bool>(
        "SELECT EXISTS (SELECT 1 FROM factura WHERE serie_id = @id AND numero IS NOT NULL) OR EXISTS (SELECT 1 FROM presupuesto WHERE serie_id = @id AND numero IS NOT NULL)", ("id", id));

    private void QuitarPredeterminada(Serie s) => sql.Ejecutar(
        "UPDATE serie SET predeterminada = 0 WHERE uso = @u AND ejercicio = @e AND id <> @id AND predeterminada = 1", ("u", s.Uso), ("e", s.Ejercicio), ("id", s.Id));

    private static Serie Leer(Fila f) => new()
    {
        Id = f.Entero("id"), Uso = f.Enum<UsoSerie>("uso"), Prefijo = f.Texto("prefijo"), Ejercicio = f.Corto("ejercicio"), Codigo = f.Texto("codigo"), Digitos = f.Corto("digitos"),
        PrimerNumero = f.Corto("primer_numero"), SiguienteNumero = f.Corto("siguiente_numero"), Predeterminada = f.Si("predeterminada"), Activa = f.Si("activa"),
    };
}

internal sealed class RepositorioAjustes(Sql sql, IReloj reloj) : IAjustes
{
    public string? Leer(string clave) => sql.Valor<string>("SELECT valor FROM ajuste WHERE clave = @c", ("c", clave));

    public void Guardar(string clave, string valor) => sql.Ejecutar(
        "INSERT INTO ajuste (clave, valor, actualizado_en) VALUES (@c, @v, @t) ON CONFLICT (clave) DO UPDATE SET valor = excluded.valor, actualizado_en = excluded.actualizado_en",
        ("c", clave), ("v", valor), ("t", reloj.Ahora));

    public void Quitar(string clave) => sql.Ejecutar("DELETE FROM ajuste WHERE clave = @c", ("c", clave));
}

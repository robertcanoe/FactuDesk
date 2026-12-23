using System.Security.Cryptography;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Infraestructura.BaseDatos;
using Microsoft.Data.Sqlite;

namespace FactuDesk.Infraestructura.Pruebas;

/// <summary>
/// Reglas que la propia base de datos impone, aunque el programa tuviera un error (docs/DATABASE_DESIGN.md §9).
/// </summary>
public class EsquemaPruebas
{
    private const string T = "2027-01-15T10:20:30+01:00";

    private static void Prueba(Action<Banco> trabajo)
    {
        using var b = new BaseTemporal();
        b.ConSql(sql => trabajo(new Banco(sql)));
    }

    [Fact]
    public void El_esquema_es_integro_y_estricto() => Prueba(b =>
    {
        Assert.Equal("ok", b.Sql.Valor<string>("PRAGMA integrity_check"));
        Assert.Equal(0, b.Sql.Valor<int>("SELECT count(*) FROM pragma_table_list WHERE schema = 'main' AND type = 'table' AND strict = 0 AND name NOT LIKE 'sqlite_%'"));
        Assert.Equal((26, 37, 5), (b.Objetos("table"), b.Objetos("trigger"), b.Objetos("view")));
    });

    [Fact]
    public void La_numeracion_es_correlativa_y_por_fecha() => Prueba(b =>
    {
        b.Emitir(b.Borrador(), 1, 1, "2027-01-15");
        Assert.Equal(2, b.Sql.Valor<int>("SELECT siguiente_numero FROM serie WHERE id = 1"));
        var f = b.Borrador();
        b.NoDeja("NUMERO_NO_CORRELATIVO", () => b.Emitir(f, 1, 3, "2027-01-15"));
        b.NoDeja("NUMERO_NO_CORRELATIVO", () => b.Emitir(f, 1, 1, "2027-01-15"));
        b.NoDeja("FECHA_ANTERIOR", () => b.Emitir(f, 1, 2, "2027-01-14"));
        b.NoDeja("SERIE_DE_OTRO_USO", () => b.Emitir(f, 2, 1, "2027-01-15"));
        b.NoDeja("SERIE_DE_OTRO_EJERCICIO", () => b.Emitir(f, 1, 2, "2028-01-02"));
        b.Emitir(f, 1, 2, "2027-01-16");
    });

    [Fact]
    public void Una_serie_usada_queda_fija() => Prueba(b =>
    {
        b.Emitir(b.Borrador(), 1, 1, "2027-01-15");
        b.NoDeja("SERIE_USADA", "UPDATE serie SET codigo = 'X-2027' WHERE id = 1");
        b.NoDeja("CONTADOR", "UPDATE serie SET siguiente_numero = 9 WHERE id = 1");
        b.Sql.Ejecutar("UPDATE serie SET siguiente_numero = 50 WHERE id = 2");
        b.Sql.Ejecutar("UPDATE serie SET siguiente_numero = 1 WHERE id = 2");
        b.NoDeja("CHECK", $"INSERT INTO serie (uso, prefijo, ejercicio, codigo, creada_en) VALUES ('FACTURA', 'F', 2028, 'F=2028', '{T}')");
        b.Sql.Ejecutar($"INSERT INTO serie (id, uso, prefijo, ejercicio, codigo, creada_en) VALUES (9, 'FACTURA', 'OBRA', 2027, 'OBRA-2027', '{T}')");
        b.NoDeja("UNIQUE", "UPDATE serie SET predeterminada = 1 WHERE id = 9");
    });

    [Fact]
    public void Una_factura_emitida_no_se_toca() => Prueba(b =>
    {
        var f = b.Borrador();
        b.Emitir(f, 1, 1, "2027-01-15");
        b.NoDeja("FACTURA_NO_SE_BORRA", $"DELETE FROM factura WHERE id = {f}");
        b.NoDeja("INMUTABLE", $"UPDATE factura SET total_factura_c = 1, base_total_c = 1, cuota_total_c = 0, total_pagar_c = 1 WHERE id = {f}");
        b.NoDeja("INMUTABLE", $"UPDATE factura SET cliente_nombre = 'Otro' WHERE id = {f}");
        b.NoDeja("INMUTABLE", $"UPDATE factura SET dias_vencimiento = 5 WHERE id = {f}");
        b.NoDeja("INMUTABLE", $"UPDATE factura_linea SET importe_c = 1 WHERE factura_id = {f}");
        b.NoDeja("INMUTABLE", $"DELETE FROM factura_linea WHERE factura_id = {f}");
        b.NoDeja("INMUTABLE", $"UPDATE factura_impuesto SET base_c = 1 WHERE factura_id = {f}");
        b.NoDeja("INMUTABLE", $"INSERT INTO factura_linea (factura_id, orden, clase, descripcion) VALUES ({f}, 9, 'TEXTO', 'x')");
        b.NoDeja("TRANSICION", $"UPDATE factura SET estado = 'BORRADOR' WHERE id = {f}");
        b.Sql.Ejecutar($"UPDATE factura SET nota_interna = 'llamar', revision = revision + 1 WHERE id = {f}");
    });

    [Fact]
    public void Solo_se_emite_lo_que_esta_completo_y_cuadra() => Prueba(b =>
    {
        var d = b.Borrador();
        b.Sql.Ejecutar($"UPDATE factura SET estado = 'DESCARTADA' WHERE id = {d}");
        b.Sql.Ejecutar($"UPDATE factura SET estado = 'BORRADOR' WHERE id = {d}");
        b.NoDeja("CHECK", $"UPDATE factura SET numero = 5 WHERE id = {d}");
        b.NoDeja("CHECK", () => b.Emitir(d, 1, 1, "2027-01-16", nif: null));
        b.NoDeja("CHECK", () => b.Emitir(d, 1, 1, "2027-01-16", direccion: null));
        b.NoDeja("FACTURA_EN_NEGATIVO", () => b.Emitir(b.Borrador(-2000, -420), 1, 1, "2027-01-20"));
        b.Sql.Ejecutar($"UPDATE factura_linea SET precio_e4 = NULL WHERE factura_id = {d}"); // Un borrador a medias se guarda
        b.NoDeja("LINEA_INCOMPLETA", () => b.Emitir(d, 1, 1, "2027-01-16"));
        b.Sql.Ejecutar($"UPDATE factura_linea SET precio_e4 = 1000000 WHERE factura_id = {d}");
        b.Sql.Ejecutar($"UPDATE factura_impuesto SET cuota_c = 2000 WHERE factura_id = {d}");
        b.NoDeja("DESGLOSE_NO_CUADRA", () => b.Emitir(d, 1, 1, "2027-01-16"));
    });

    [Fact]
    public void Mudarse_no_altera_las_facturas_antiguas() => Prueba(b =>
    {
        var f = b.Borrador();
        b.Emitir(f, 1, 1, "2027-01-15");
        b.Sql.Ejecutar($"INSERT INTO emisor_version (nombre_fiscal, nif, direccion, codigo_postal, localidad, provincia, creado_en) VALUES ('Ana Ejemplo', '89890001K', 'C/ Nueva 9', '14002', 'Córdoba', 'Córdoba', '{T}')");
        Assert.Equal("C/ Mayor 1", b.Sql.Valor<string>($"SELECT e.direccion FROM factura f JOIN emisor_version e ON e.id = f.emisor_version_id WHERE f.id = {f}"));
        b.NoDeja("EMISOR_INALTERABLE", "UPDATE emisor_version SET direccion = 'x' WHERE id = 1");
        b.NoDeja("EMISOR_INALTERABLE", "DELETE FROM emisor_version WHERE id = 1");
    });

    [Fact]
    public void La_cadena_de_registros_no_se_puede_romper() => Prueba(b =>
    {
        var f1 = b.Borrador();
        b.Emitir(f1, 1, 1, "2027-01-15");
        var f2 = b.Borrador();
        b.Emitir(f2, 1, 2, "2027-01-15");
        var h1 = b.Registro(f1);
        var h2 = b.Registro(f2);
        b.NoDeja("CADENA_ROTA", () => b.RegistroSuelto(1, 3, f2, h1));
        b.NoDeja("SECUENCIA", () => b.RegistroSuelto(1, 5, f2, h2));
        b.NoDeja("INALTERABLE", "UPDATE registro_facturacion SET xml = x'01'");
        b.NoDeja("INALTERABLE", "DELETE FROM registro_facturacion");
        b.NoDeja("INALTERABLE", "DELETE FROM instalacion_sif");
        Assert.Equal(2, b.Sql.Valor<int>("SELECT count(*) FROM v_registro_situacion WHERE situacion = 'Pendiente'"));
        b.Sql.Ejecutar($"INSERT INTO envio_aeat (id, entorno, estado, iniciado_en) VALUES (1, 'PRUEBAS', 'RESPONDIDO', '{T}'), (2, 'PRUEBAS', 'RESPONDIDO', '{T}')");
        b.Sql.Ejecutar("INSERT INTO envio_aeat_registro VALUES (1, 1, 'Incorrecto', 1109, 'NIF no identificado'), (2, 1, 'Correcto', NULL, NULL)");
        Assert.Equal("Correcto", b.Sql.Valor<string>("SELECT situacion FROM v_registro_situacion WHERE registro_id = 1"));
    });

    [Fact]
    public void Los_cobros_se_anulan_pero_no_se_borran_ni_se_reescriben() => Prueba(b =>
    {
        var f = b.Borrador();
        b.Emitir(f, 1, 1, "2027-01-15");
        Assert.Equal((12100, "PENDIENTE"), b.Pendiente(f));
        var k = b.Cobro(f, 5000);
        Assert.Equal((7100, "PARCIAL"), b.Pendiente(f));
        b.NoDeja("COBRO_NO_SE_BORRA", "DELETE FROM cobro");
        b.NoDeja("INALTERABLE", $"UPDATE cobro SET importe_c = 1 WHERE id = {k}");
        b.NoDeja("UNIQUE", $"INSERT INTO cobro (uid, factura_id, fecha, importe_c, creado_en) VALUES ('k1', {f}, '2027-01-20', 5000, '{T}')");
        b.Sql.Ejecutar($"UPDATE cobro SET anulado_en = '{T}', motivo_anulacion = 'error' WHERE id = {k}");
        Assert.Equal((12100, "PENDIENTE"), b.Pendiente(f));
        b.NoDeja("COBRO", $"UPDATE cobro SET anulado_en = NULL WHERE id = {k}");
        b.NoDeja("COBRO_SOBRE", $"INSERT INTO cobro (uid, factura_id, fecha, importe_c, creado_en) VALUES ('kd', {b.Borrador()}, '2027-01-20', 1, '{T}')");
        Assert.False(b.Vencida(f, "2027-02-14"));
        Assert.True(b.Vencida(f, "2027-02-15"));
    });

    [Fact]
    public void Las_rectificativas_cuadran_con_cobros_y_ventas() => Prueba(b =>
    {
        var f1 = b.Borrador();
        b.Emitir(f1, 1, 1, "2027-01-15");
        var f2 = b.Borrador();
        b.Emitir(f2, 1, 2, "2027-01-16");
        b.Cobro(f1, 5000);

        var s = b.Borrador(tipo: "R4", extra: "tipo_rectificativa = 'S', base_rectificada_c = 10000, cuota_rectificada_c = 2100");
        b.NoDeja("RECTIFICATIVA_SIN_ORIGINAL", () => b.Emitir(s, 2, 1, "2027-01-20"));
        b.Relacionar(s, f1);
        b.Emitir(s, 2, 1, "2027-01-20");
        b.Cobro(f1, 7100, "COMPENSACION", s);
        b.Cobro(s, 5000, "COMPENSACION", f1);
        Assert.Equal((0, 7100), (b.Pendiente(f1).Centimos, b.Pendiente(s).Centimos));

        var a = b.Borrador(-2000, -420, "R1", extra: "tipo_rectificativa = 'I'");
        b.Relacionar(a, f2);
        b.Emitir(a, 2, 2, "2027-01-21");
        Assert.Equal((-2420, "A_DEVOLVER"), b.Pendiente(a));
        b.Cobro(a, -2420, "COMPENSACION", f2);
        b.Cobro(f2, 2420, "COMPENSACION", a);
        Assert.Equal((0, 9680), (b.Pendiente(a).Centimos, b.Pendiente(f2).Centimos));
        Assert.Equal((18000, 3780), (b.Suma("v_venta", "base_c"), b.Suma("v_venta", "cuota_c")));
    });

    [Fact]
    public void Una_anulacion_necesita_su_registro_y_no_libera_el_numero() => Prueba(b =>
    {
        var cobrada = b.Borrador();
        b.Emitir(cobrada, 1, 1, "2027-01-15");
        b.Cobro(cobrada, 5000);
        b.NoDeja("CON_COBROS", $"UPDATE factura SET estado = 'ANULADA', anulada_en = '{T}', motivo_anulacion = 'x' WHERE id = {cobrada}");

        var e = b.Borrador();
        b.Emitir(e, 1, 2, "2027-01-22");
        Assert.Equal("SIN_PDF_ORIGINAL SIN_REGISTRO_DE_ALTA", b.Incoherencias(e));
        b.Registro(e);
        b.Documento(e, "a");
        Assert.Equal("", b.Incoherencias(e));
        b.NoDeja("UNIQUE", () => b.Documento(e, "b"));
        b.NoDeja("INALTERABLE", "UPDATE documento SET contenido = x'26'");
        b.NoDeja("INALTERABLE", "DELETE FROM documento");
        b.Sql.Ejecutar($"UPDATE factura SET estado = 'ANULADA', anulada_en = '{T}', motivo_anulacion = 'no debió existir' WHERE id = {e}");
        Assert.Equal("ANULADA_SIN_REGISTRO", b.Incoherencias(e));
        b.Registro(e, "ANULACION");
        Assert.Equal("", b.Incoherencias(e));
        Assert.Equal(10000, b.Suma("v_venta", "base_c"));
        b.NoDeja("UNIQUE", () => b.Emitir(b.Borrador(), 1, 3, "2027-01-22", numSerie: "F-2027-0002"));
    });

    [Fact]
    public void Tras_restaurar_se_sigue_en_otra_instalacion_con_la_numeracion_correcta() => Prueba(b =>
    {
        b.Emitir(b.Borrador(), 1, 1, "2027-01-15");
        var r = b.Borrador(procedencia: "RECUPERADA");
        void Recuperar(long id, int n) => b.Sql.Ejecutar($"UPDATE factura SET estado = 'EMITIDA', serie_id = 1, numero = {n}, num_serie = 'F-2027-000{n}', fecha_expedicion = '2027-01-25', emitida_en = '{T}' WHERE id = {id}");
        b.NoDeja("RECUPERADA_SIN_RESTAURACION", () => Recuperar(r, 2));
        const string Nueva = $"INSERT INTO instalacion_sif (id, numero_instalacion, motivo, marca, creada_en) VALUES (2, '20270201-B', 'RESTAURACION', 'm2', '{T}')";
        b.NoDeja("UNIQUE", Nueva);
        b.Sql.Ejecutar($"UPDATE instalacion_sif SET activa = 0, cerrada_en = '{T}' WHERE id = 1");
        b.Sql.Ejecutar(Nueva);
        b.NoDeja("INSTALACION_NO_ACTIVA", () => b.RegistroSuelto(1, 1, r, null));
        Recuperar(r, 2);
        b.Sql.Ejecutar("UPDATE serie SET siguiente_numero = 3 WHERE id = 1");
        var f = b.Borrador();
        b.Emitir(f, 1, 3, "2027-02-01");
        b.Registro(f, instalacion: 2);
        Assert.Equal(1, b.Sql.Valor<int>("SELECT secuencia FROM registro_facturacion WHERE instalacion_id = 2 AND huella_anterior IS NULL"));
        b.Registro(r, instalacion: 2); // Una que nunca llegó a la AEAT se registra en la cadena nueva
    });

    [Fact]
    public void Las_facturas_del_programa_anterior_entran_sin_registro() => Prueba(b =>
    {
        void Importar(string fecha) => b.Sql.Ejecutar($"UPDATE factura SET estado = 'EMITIDA', num_serie = '17', fecha_expedicion = '{fecha}', emitida_en = '{T}' WHERE id = {b.Borrador(procedencia: "IMPORTADA")}");
        foreach (var fecha in (string[])["2025-03-01", "2026-03-01", "2027-01-15"]) Importar(fecha); // Su numeración se repetía cada año
        var f = b.Borrador();
        b.Emitir(f, 1, 1, "2027-01-15");
        b.Registro(f);
        b.NoDeja("IMPORTADA_POSTERIOR", () => Importar("2027-02-01"));
        Assert.Equal(4, b.Sql.Valor<int>("SELECT count(*) FROM factura WHERE estado = 'EMITIDA'"));
    });

    [Fact]
    public void Fichas_presupuestos_y_correo_tienen_limites() => Prueba(b =>
    {
        void Cliente(string uid, string tipo) => b.Sql.Ejecutar($"INSERT INTO cliente (uid, tipo, nombre, nombre_busqueda, lleva_retencion, creado_en, actualizado_en) VALUES ('{uid}', '{tipo}', 'Comunidad', 'comunidad', 1, '{T}', '{T}')");
        Cliente("c2", "ENTIDAD");
        b.NoDeja("CHECK", () => Cliente("c3", "OTRA"));
        b.Sql.Ejecutar($"INSERT INTO presupuesto (id, uid, estado, serie_id, numero, num_serie, fecha, cliente_id, creado_en, actualizado_en) VALUES (1, 'p1', 'ACEPTADO', 3, 1, 'P-2027-0001', '2027-01-10', 1, '{T}', '{T}')");
        b.Borrador(extra: "presupuesto_id = 1");
        b.NoDeja("UNIQUE", () => b.Borrador(extra: "presupuesto_id = 1"));
        b.NoDeja("PRESUPUESTO_NO_SE_BORRA", "DELETE FROM presupuesto");
        b.NoDeja("CHECK", "INSERT INTO tratamiento_fiscal (codigo, nombre, clave_regimen, exencion, tipo_bp, vigente_desde) VALUES ('MAL', 'x', '01', 'E1', 2100, '2027-01-01')");
        var f = b.Borrador();
        b.Emitir(f, 1, 1, "2027-01-15");
        b.Documento(f, "a");
        void Correo(string via, string estado) => b.Sql.Ejecutar($"INSERT INTO correo_envio (documento_id, destinatario, asunto, mensaje, via, estado, creado_en) VALUES (1, 'a@b.example', 'x', 'x', '{via}', '{estado}', '{T}')");
        Correo("PROGRAMA_EXTERNO", "ABIERTO");
        Correo("SMTP", "DUDOSO");
        b.NoDeja("CHECK", () => Correo("PROGRAMA_EXTERNO", "ENVIADO")); // Lo que se abre en otro programa nunca consta como enviado
        Assert.Equal(0, b.Sql.Valor<int>("SELECT count(*) FROM pragma_foreign_key_check"));
    });

    [Fact]
    public void Los_informes_no_cuentan_dos_veces_una_sustitucion() => Prueba(b =>
    {
        var o = b.Borrador(10000, 1000, retencion: 1500, tipoBp: 1000, extra: "fecha_operacion = '2027-02-10'");
        b.Emitir(o, 1, 1, "2027-03-31");
        var s = b.Borrador(10000, 2100, "R1", retencion: 1500, extra: "tipo_rectificativa = 'S', base_rectificada_c = 9000, cuota_rectificada_c = 1000, fecha_operacion = '2027-02-10'");
        b.Relacionar(s, o);
        b.NoDeja("RECTIFICADO_NO_CUADRA", () => b.Emitir(s, 2, 1, "2027-04-05"));
        b.Sql.Ejecutar($"UPDATE factura SET base_rectificada_c = 10000 WHERE id = {s}");
        b.Emitir(s, 2, 1, "2027-04-05");
        Assert.Equal((10000, 2100, 1500, 10000), (b.Suma("v_venta", "base_c"), b.Suma("v_venta", "cuota_c"), b.Suma("v_venta", "retencion_c"), b.Suma("v_venta", "base_retencion_c")));
        Assert.Equal((0, 0), (b.Suma("v_venta_impuesto", "base_c", "tipo_bp = 1000"), b.Suma("v_venta_impuesto", "cuota_c", "tipo_bp = 1000")));
        Assert.Equal((10000, 2100), (b.Suma("v_venta_impuesto", "base_c", "tipo_bp = 2100"), b.Suma("v_venta_impuesto", "cuota_c", "tipo_bp = 2100")));
        Assert.Equal((1000, 1100), (b.Suma("v_venta_impuesto", "cuota_c", "fecha_iva < '2027-04-01'"), b.Suma("v_venta_impuesto", "cuota_c", "fecha_iva >= '2027-04-01'")));

        var s2 = b.Borrador(8000, 1680, "R1", retencion: 1200, extra: "tipo_rectificativa = 'S', base_rectificada_c = 10000, cuota_rectificada_c = 2100");
        b.Relacionar(s2, s);
        b.Emitir(s2, 2, 2, "2027-04-06");
        Assert.Equal((8000, 1680, 8000, 1680), (b.Suma("v_venta", "base_c"), b.Suma("v_venta", "cuota_c"), b.Suma("v_venta_impuesto", "base_c"), b.Suma("v_venta_impuesto", "cuota_c")));
    });

    /// <summary>Inserta filas directamente, sin pasar por el programa.</summary>
    private sealed class Banco
    {
        private int _n;
        private int _cobros;

        public Banco(Sql sql)
        {
            Sql = sql;
            sql.Ejecutar($"""
                INSERT INTO emisor_version (nombre_fiscal, nif, direccion, codigo_postal, localidad, provincia, creado_en) VALUES ('Ana Ejemplo', '89890001K', 'C/ Mayor 1', '14001', 'Córdoba', 'Córdoba', '{T}');
                INSERT INTO cliente (uid, tipo, nombre, nombre_busqueda, id_numero, creado_en, actualizado_en) VALUES ('c1', 'EMPRESA', 'Cliente SL', 'cliente sl', 'B12345674', '{T}', '{T}');
                INSERT INTO serie (id, uso, prefijo, ejercicio, codigo, predeterminada, creada_en) VALUES
                 (1, 'FACTURA', 'F', 2027, 'F-2027', 1, '{T}'), (2, 'RECTIFICATIVA', 'R', 2027, 'R-2027', 1, '{T}'), (3, 'PRESUPUESTO', 'P', 2027, 'P-2027', 1, '{T}');
                INSERT INTO instalacion_sif (id, numero_instalacion, motivo, marca, creada_en) VALUES (1, '20270101-A', 'INSTALACION', 'm1', '{T}');
                """);
        }

        public Sql Sql { get; }

        public int Objetos(string clase) => Sql.Valor<int>("SELECT count(*) FROM sqlite_master WHERE type = @t", ("t", clase));

        public long Borrador(long b = 10000, long cuota = 2100, string tipo = "F1", long retencion = 0, int tipoBp = 2100, string procedencia = "PROPIA", string? extra = null)
        {
            var id = Sql.Insertar($"""
                INSERT INTO factura (uid, tipo, procedencia, cliente_id, base_total_c, cuota_total_c, total_factura_c, base_retencion_c, retencion_c, total_pagar_c, creada_en, actualizada_en)
                VALUES ('u{++_n}', 'F1', '{procedencia}', 1, {b}, {cuota}, {b + cuota}, {(retencion == 0 ? 0 : b)}, {retencion}, {b + cuota - retencion}, '{T}', '{T}')
                """);
            if (extra is not null) Sql.Ejecutar($"UPDATE factura SET tipo = '{tipo}', {extra} WHERE id = {id}");
            Sql.Ejecutar($"INSERT INTO factura_linea (factura_id, orden, descripcion, cantidad_e4, unidad_codigo, precio_e4, importe_c, tratamiento_id) VALUES ({id}, 1, 'Trabajo', 10000, 'C62', {b * 100}, {b}, 1)");
            Sql.Ejecutar($"INSERT INTO factura_impuesto (factura_id, orden, impuesto, clave_regimen, calificacion, tipo_bp, base_c, cuota_c) VALUES ({id}, 1, '01', '01', 'S1', {tipoBp}, {b}, {cuota})");
            return id;
        }

        public void Emitir(long id, int serie, int numero, string fecha, string? nif = "B12345674", string? direccion = "C/ Sol 2", string? numSerie = null) => Sql.Ejecutar("""
            UPDATE factura SET estado = 'EMITIDA', serie_id = @s, numero = @n, num_serie = @ns, fecha_expedicion = @f, emisor_version_id = 1, cliente_nombre = 'Cliente SL', cliente_tipo = 'EMPRESA',
                   cliente_id_numero = @nif, cliente_direccion = @dir, descripcion_operacion = 'Trabajo', huella_contenido = 'x', emitida_en = @t, fecha_vencimiento = '2027-02-14' WHERE id = @id
            """, ("s", serie), ("n", numero), ("ns", numSerie ?? $"{(serie == 1 ? "F" : "R")}-2027-{numero:0000}"), ("f", fecha), ("nif", nif), ("dir", direccion), ("t", T), ("id", id));

        public void Relacionar(long nueva, long original) => Sql.Ejecutar(
            $"INSERT INTO factura_relacion (factura_id, clase, relacionada_id, num_serie, fecha_expedicion) SELECT {nueva}, 'RECTIFICA', id, num_serie, fecha_expedicion FROM factura WHERE id = {original}");

        public string Registro(long factura, string clase = "ALTA", int instalacion = 1)
        {
            var secuencia = Sql.Valor<int>($"SELECT coalesce(max(secuencia), 0) FROM registro_facturacion WHERE instalacion_id = {instalacion}");
            var anterior = Sql.Valor<string>($"SELECT huella FROM registro_facturacion WHERE instalacion_id = {instalacion} AND secuencia = {secuencia}");
            return RegistroSuelto(instalacion, secuencia + 1, factura, anterior, clase);
        }

        public string RegistroSuelto(int instalacion, int secuencia, long factura, string? anterior, string clase = "ALTA")
        {
            var huella = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            Sql.Ejecutar("INSERT INTO registro_facturacion (instalacion_id, secuencia, factura_id, clase, fecha_hora_huso, huella_anterior, huella, xml, version_programa) VALUES (@i, @s, @f, @c, @t, @a, @h, x'00', '1')",
                ("i", instalacion), ("s", secuencia), ("f", factura), ("c", clase), ("t", T), ("a", anterior), ("h", huella));
            return huella;
        }

        public long Cobro(long factura, long centimos, string clase = "COBRO", long? origen = null) => Sql.Insertar(
            "INSERT INTO cobro (uid, factura_id, clase, fecha, importe_c, factura_origen_id, creado_en) VALUES (@u, @f, @c, '2027-01-20', @i, @o, @t)",
            ("u", $"k{++_cobros}"), ("f", factura), ("c", clase), ("i", centimos), ("o", origen), ("t", T));

        public void Documento(long factura, string letra) => Sql.Ejecutar(
            $"INSERT INTO documento (clase, factura_id, nombre_archivo, mime, contenido, sha256, creado_en) VALUES ('FACTURA', {factura}, 'f.pdf', 'application/pdf', x'25', '{new string(letra[0], 64)}', '{T}')");

        public (int Centimos, string Situacion) Pendiente(long factura) => (Sql.Valor<int>($"SELECT pendiente_c FROM v_factura_cobro WHERE factura_id = {factura}"),
            Sql.Valor<string>($"SELECT situacion FROM v_factura_cobro WHERE factura_id = {factura}")!);

        public bool Vencida(long factura, string hoy) => Sql.Valor<bool>($"SELECT pendiente_c > 0 AND fecha_vencimiento < '{hoy}' FROM v_factura_cobro WHERE factura_id = {factura}");

        public int Suma(string vista, string columna, string donde = "1") => Sql.Valor<int>($"SELECT coalesce(sum({columna}), 0) FROM {vista} WHERE {donde}");

        public string Incoherencias(long factura) => Sql.Valor<string>($"SELECT coalesce(group_concat(problema, ' '), '') FROM (SELECT problema FROM v_incoherencia WHERE factura_id = {factura} ORDER BY problema)")!;

        public void NoDeja(string codigo, string sql) => NoDeja(codigo, () => Sql.Ejecutar(sql));

        public void NoDeja(string codigo, Action accion) => Assert.Contains(codigo, Assert.Throws<SqliteException>(accion).Message, StringComparison.Ordinal);
    }
}

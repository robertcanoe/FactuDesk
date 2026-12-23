using System.Text;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Tiempo;
using FactuDesk.Infraestructura.BaseDatos;
using Microsoft.Data.Sqlite;

namespace FactuDesk.Infraestructura.Pruebas;

public class BaseDatosPruebas
{
    [Fact]
    public void El_archivo_esta_cifrado_y_no_se_abre_sin_la_clave()
    {
        using var b = new BaseTemporal();
        b.Bd.Escribir(s => s.Ajustes.Guardar("prueba", "texto-que-no-debe-verse"));
        b.Bd.Cerrar();

        foreach (var archivo in Directory.GetFiles(b.Carpeta))
        {
            using var flujo = new FileStream(archivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var memoria = new MemoryStream();
            flujo.CopyTo(memoria);
            var texto = Encoding.Latin1.GetString(memoria.ToArray());
            Assert.DoesNotContain("SQLite format 3", texto, StringComparison.Ordinal);
            Assert.DoesNotContain("texto-que-no-debe-verse", texto, StringComparison.Ordinal);
        }

        using var otra = new BaseDatosSqlite(b.Bd.Ruta, BaseDatosSqlite.NuevaClave(), b.Reloj);
        Assert.Throws<SqliteException>(() => otra.Preparar());

        using var bien = new BaseDatosSqlite(b.Bd.Ruta, b.Clave, b.Reloj);
        Assert.Equal("texto-que-no-debe-verse", bien.Leer(s => s.Ajustes.Leer("prueba")));
    }

    [Fact]
    public void Las_migraciones_se_aplican_una_sola_vez()
    {
        using var b = new BaseTemporal();
        var copias = 0;
        b.Bd.Preparar(() => copias++);
        Assert.Equal(0, copias);
        b.ConSql(sql => Assert.Equal(1, sql.Valor<int>("SELECT count(*) FROM migracion")));
    }

    [Fact]
    public void Antes_de_migrar_unos_datos_existentes_se_hace_una_copia()
    {
        using var carpeta = new CarpetaTemporal();
        var reloj = new RelojFijo(DateTimeOffset.UnixEpoch);
        using var conexion = new SqliteConnection(BaseDatosSqlite.Cadena(carpeta.En("a.db"), BaseDatosSqlite.NuevaClave(), SqliteOpenMode.ReadWriteCreate, compartida: false));
        conexion.Open();
        var copias = 0;
        Migracion segunda = new(2, "002_prueba.sql", "CREATE TABLE nueva (id INTEGER PRIMARY KEY) STRICT;");

        Migrador.Aplicar(conexion, reloj, () => copias++, Migrador.Incrustadas);
        Assert.Equal(0, copias); // Recién creada: no hay nada que copiar
        Migrador.Aplicar(conexion, reloj, () => copias++, [.. Migrador.Incrustadas, segunda]);
        Assert.Equal(1, copias);
        Assert.Equal(2, new Sql(conexion, null).Valor<int>("SELECT max(version) FROM migracion"));
    }

    [Fact]
    public void Una_migracion_que_falla_no_deja_nada_a_medias()
    {
        using var carpeta = new CarpetaTemporal();
        var reloj = new RelojFijo(DateTimeOffset.UnixEpoch);
        using var conexion = new SqliteConnection(BaseDatosSqlite.Cadena(carpeta.En("a.db"), BaseDatosSqlite.NuevaClave(), SqliteOpenMode.ReadWriteCreate, compartida: false));
        conexion.Open();
        Migrador.Aplicar(conexion, reloj, null);
        Migracion rota = new(2, "002_rota.sql", "CREATE TABLE a_medias (id INTEGER PRIMARY KEY) STRICT; INSERT INTO no_existe VALUES (1);");
        Assert.Throws<SqliteException>(() => Migrador.Aplicar(conexion, reloj, null, [.. Migrador.Incrustadas, rota]));
        var sql = new Sql(conexion, null);
        Assert.Equal(1, sql.Valor<int>("SELECT max(version) FROM migracion"));
        Assert.Equal(0, sql.Valor<int>("SELECT count(*) FROM sqlite_master WHERE name = 'a_medias'"));
    }

    [Fact]
    public void No_abre_datos_de_una_version_mas_nueva_ni_con_una_migracion_cambiada()
    {
        using var b = new BaseTemporal();
        b.ConSql(sql => sql.Ejecutar("INSERT INTO migracion (version, nombre, sha256, aplicada_en) VALUES (999, '999_futura.sql', 'x', 'x')"));
        Assert.Contains("más nueva", Assert.Throws<MigracionException>(() => b.Bd.Preparar()).Message, StringComparison.Ordinal);

        using var c = new BaseTemporal();
        c.ConSql(sql => sql.Ejecutar("UPDATE migracion SET sha256 = 'otra'"));
        Assert.Contains("no es la misma", Assert.Throws<MigracionException>(() => c.Bd.Preparar()).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Si_algo_falla_dentro_de_una_escritura_no_queda_nada()
    {
        using var b = new BaseTemporal();
        Assert.Throws<InvalidOperationException>(() => b.Bd.Escribir(s =>
        {
            s.Ajustes.Guardar("a", "1");
            throw new InvalidOperationException();
        }));
        Assert.Null(b.Bd.Leer(s => s.Ajustes.Leer("a")));
    }

    [Fact]
    public void Un_corte_de_luz_a_mitad_de_una_escritura_no_deja_nada_a_medias()
    {
        using var b = new BaseTemporal();
        using var otra = new CarpetaTemporal();
        b.Bd.Escribir(s => s.Ajustes.Guardar("antes", "bien"));

        // Lo que haya en el disco en mitad de la transacción es lo que quedaría tras el corte.
        b.Bd.Escribir(s =>
        {
            s.Ajustes.Guardar("antes", "a medias");
            for (var i = 0; i < 300; i++) s.Ajustes.Guardar("relleno" + i, new string('x', 4000));
            foreach (var archivo in Directory.GetFiles(b.Carpeta).Where(a => !a.EndsWith("-shm", StringComparison.Ordinal)))
            {
                using var origen = new FileStream(archivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var destino = File.Create(otra.En(Path.GetFileName(archivo)));
                origen.CopyTo(destino);
            }
        });

        using var tras = new BaseDatosSqlite(otra.En("facturacion.db"), b.Clave, b.Reloj);
        Assert.Equal("bien", tras.Leer(s => s.Ajustes.Leer("antes")));
        Assert.Null(tras.Leer(s => s.Ajustes.Leer("relleno0")));
        tras.Escribir(s => Assert.Equal("ok", ((Sesion)s).Sql.Valor<string>("PRAGMA integrity_check")));
        Assert.Equal("a medias", b.Bd.Leer(s => s.Ajustes.Leer("antes")));
    }

    [Fact]
    public async Task Varios_hilos_escriben_por_turnos_y_leen_a_la_vez()
    {
        using var b = new BaseTemporal();
        await Task.WhenAll(Enumerable.Range(0, 8).Select(h => Task.Run(() =>
        {
            for (var i = 0; i < 25; i++)
            {
                b.Bd.Escribir(s =>
                {
                    var n = int.Parse(s.Ajustes.Leer("contador") ?? "0", System.Globalization.CultureInfo.InvariantCulture);
                    s.Ajustes.Guardar("contador", (n + 1).ToString(System.Globalization.CultureInfo.InvariantCulture));
                });
                b.Bd.Leer(s => s.Ajustes.Leer("contador"));
            }
        })));
        Assert.Equal("200", b.Bd.Leer(s => s.Ajustes.Leer("contador")));
    }

    [Fact]
    public void La_copia_en_caliente_se_abre_con_su_clave()
    {
        using var b = new BaseTemporal();
        b.Bd.Escribir(s => s.Ajustes.Guardar("dato", "123"));
        var destino = Path.Combine(b.Carpeta, "copia.db");
        b.Bd.CopiarEn(destino, b.Clave);
        using var copia = new BaseDatosSqlite(destino, b.Clave, b.Reloj);
        Assert.Equal("123", copia.Leer(s => s.Ajustes.Leer("dato")));
    }

    [Fact]
    public void El_SQL_de_la_migracion_es_el_del_documento()
    {
        var raiz = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(raiz, "FactuDesk.slnx"))) raiz = Path.GetDirectoryName(raiz)!;
        var doc = File.ReadAllText(Path.Combine(raiz, "docs", "DATABASE_DESIGN.md")).ReplaceLineEndings("\n");
        var bloques = doc.Split("```sql\n").Skip(1).Select(b => b[..b.IndexOf("```", StringComparison.Ordinal)]).Where(b => !b.StartsWith("-- NNN_movil.sql", StringComparison.Ordinal));
        Assert.EndsWith("\n\n" + string.Join("\n", bloques), Migrador.Incrustadas[0].Texto, StringComparison.Ordinal);
    }

    [Fact]
    public void Un_importe_no_se_puede_guardar_como_numero_de_coma_flotante() =>
        Assert.Throws<ArgumentException>(() => Sql.Convertir(1.5m));

    [Fact]
    public void Los_estados_se_escriben_y_se_leen_igual()
    {
        Assert.Equal("ANTES_DE_ACTUALIZAR", Textos.De(OrigenCopia.AntesDeActualizar));
        Assert.Equal(OrigenCopia.AntesDeActualizar, Textos.A<OrigenCopia>("ANTES_DE_ACTUALIZAR"));
        Assert.Throws<InvalidDataException>(() => Textos.A<OrigenCopia>("7"));
        var momento = new DateTimeOffset(2027, 7, 1, 23, 59, 58, TimeSpan.FromHours(2));
        Assert.Equal("2027-07-01T23:59:58+02:00", Textos.De(momento));
        Assert.Equal(momento, Textos.AMomento("2027-07-01T23:59:58+02:00"));
    }

    [Fact]
    public void La_auditoria_descubre_un_evento_cambiado_o_quitado()
    {
        using var b = new BaseTemporal();
        b.Bd.Escribir(s =>
        {
            s.Auditoria.Anotar("PROGRAMA_ABIERTO");
            s.Auditoria.Anotar("FACTURA_EMITIDA", "factura", 1, new { Numero = "F-2027-0001" });
            s.Auditoria.Anotar("COBRO_REGISTRADO", "factura", 1);
        });
        Assert.Null(b.Bd.Leer(s => s.Auditoria.PrimerEventoAlterado()));
        Assert.Equal("{\"numero\":\"F-2027-0001\"}", b.Bd.Leer(s => s.Auditoria.Listar("factura", 1, 10))[1].Detalle);

        b.ConSql(sql => sql.Ejecutar("DROP TRIGGER auditoria_no_cambia; UPDATE auditoria SET detalle = '{}' WHERE id = 2"));
        Assert.Equal(2, b.Bd.Leer(s => s.Auditoria.PrimerEventoAlterado()));
        b.ConSql(sql => sql.Ejecutar("DROP TRIGGER auditoria_no_se_borra; DELETE FROM auditoria WHERE id = 2"));
        Assert.Equal(3, b.Bd.Leer(s => s.Auditoria.PrimerEventoAlterado()));
    }

    [Fact]
    public void El_reloj_del_sistema_da_la_hora_peninsular()
    {
        var ahora = new RelojDelSistema().Ahora;
        Assert.InRange(Math.Abs((ahora - DateTimeOffset.UtcNow).TotalMinutes), 0, 1);
        Assert.Contains(ahora.Offset.TotalHours, new[] { 1d, 2d });
    }
}

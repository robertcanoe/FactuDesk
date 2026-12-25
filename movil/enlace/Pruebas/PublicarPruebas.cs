using System.Security.Cryptography;
using System.Text;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Informes;
using FactuDesk.Enlace.Contrato;
using FactuDesk.Infraestructura.Pdf;
using Microsoft.Data.Sqlite;
using static FactuDesk.Pruebas.Entorno;

namespace FactuDesk.Enlace.Pruebas;

/// <summary>Lo que ve el móvil es lo que dice FactuDesk, al céntimo.</summary>
public class PublicarPruebas(ServidorDePrueba servidor) : IClassFixture<ServidorDePrueba>
{
    private static long C(string euros) => Serializacion.Centimos(D(euros));

    [Fact]
    public async Task El_juego_de_datos_completo_llega_al_movil_con_las_cifras_calculadas_a_mano()
    {
        using var pc = await Ordenador.ActivarAsync(servidor, Escenarios.JuegoDeDatos());
        await pc.PasarAsync();
        using var m = await pc.EmparejarAsync();
        await m.DescargarAsync();

        void Factura(string numero, string total, string pagar, string vence, string cobrado, EstadoPublicado estado = EstadoPublicado.Emitida)
        {
            var f = m.Facturas[numero];
            Assert.True((C(total), C(pagar), F(vence), C(cobrado), estado) == (f.Total, f.APagar, f.Vence!.Value, f.Cobrado, f.Estado), $"{numero}: {f}");
            Assert.Equal(f.Total, f.Base + f.Iva + f.Recargo);
            Assert.Equal(f.APagar, f.Total - f.Retencion + f.Suplidos);
            Assert.Equal(f.Cobrado, f.Cobros.Where(c => !c.Anulado).Sum(c => c.Importe));
        }

        Factura("F-2027-0001", "726", "636", "2027-02-11", "636");
        Factura("F-2027-0002", "302.50", "302.50", "2027-01-20", "302.50");
        Factura("F-2027-0003", "528", "456", "2027-03-05", "200");
        Factura("F-2027-0004", "1210", "1060", "2027-03-17", "1060");
        Factura("F-2027-0005", "120", "120", "2027-02-28", "120");
        Factura("F-2027-0006", "108.90", "95.40", "2027-04-04", "0", EstadoPublicado.Anulada);
        Factura("F-2027-0007", "467", "407", "2027-04-09", "0");
        Factura("F-2027-0008", "605", "530", "2027-05-15", "0");
        Factura("R-2027-0001", "-242", "-212", "2027-03-12", "-212");
        Factura("R-2027-0002", "275", "275", "2027-04-06", "302.50");
        Assert.Equal(10, m.Facturas.Count);
        Assert.Equal((C("1193"), 3), (m.Resumen.Pendiente.Importe, m.Resumen.Pendiente.Facturas));
        Assert.Equal(m.Resumen.Pendiente.Importe, m.Pendiente);

        // El IVA de una factura de enero es de 2026, que es cuando se hizo el trabajo
        Assert.Equal([2026, 2027], m.Resumen.Anios.Select(a => a.Anio));
        var anio = m.Resumen.Anios[1];
        Assert.Equal([C("850"), C("1600"), C("200"), C("500"), 0, 0, 0, 0, 0, 0, 0, 0], anio.Facturado);
        Assert.Equal([2, 3, 2, 2, 0, 0, 0, 0, 0, 0, 0, 0], anio.Facturas);
        Assert.Equal(C("2106.50"), anio.Cobrado.Sum());
        Assert.Equal([C("302.50"), C("756"), C("1048"), 0], anio.Cobrado.Take(4));
        Assert.Equal(new Trimestre(C("600"), C("126"), 0, 0), m.Resumen.Anios[0].Trimestres[3]);
        Assert.Equal([new Trimestre(C("2550"), C("440.50"), 0, C("342")), new Trimestre(0, C("-27.50"), 0, C("75"))], anio.Trimestres.Take(2));
        Assert.Equal([("Hotel Mar SA", C("1300")), ("Estudio Norte SL", C("1000")), ("Comunidad Sol 5", C("480")), ("Marta Gil Pérez", C("370"))], anio.Clientes.Select(c => (c.Nombre, c.Facturado)));

        // Quién corrige a quién, en los dos sentidos
        Assert.Equal(["F-2027-0002"], m.Facturas["R-2027-0002"].Corrige!.Select(r => r.Numero));
        Assert.Equal([m.Facturas["R-2027-0002"].Uid], m.Facturas["F-2027-0002"].CorregidaPor!.Select(r => r.Uid));
        Assert.Equal((F("2027-04-15"), F("2027-03-30")), (m.Facturas["F-2027-0008"].Fecha, m.Facturas["F-2027-0008"].FechaTrabajo!.Value));
        Assert.Equal([("Trabajo", "1", "ud.", "300", C("300"), "IVA 21 %"), ("Trabajo", "1", "ud.", "100", C("100"), "IVA 4 %")],
            m.Facturas["F-2027-0007"].Lineas.Select(l => (l.Descripcion, l.Cantidad!, l.Unidad!, l.Precio!, l.Importe!.Value, l.Iva!)));
    }

    [Fact]
    public async Task Las_cifras_son_las_de_Inicio_e_Informes_del_escritorio()
    {
        using var pc = await Ordenador.ActivarAsync(servidor, Escenarios.JuegoDeDatos());
        await pc.PasarAsync();
        using var m = await pc.EmparejarAsync();
        await m.DescargarAsync();
        var inicio = pc.F.Inicio.Resumen();
        var anio = m.Resumen.Anios.Single(a => a.Anio == 2027);
        Assert.Equal(inicio.PorMeses.Select(Serializacion.Centimos), anio.Facturado);
        Assert.Equal(Serializacion.Centimos(inicio.FacturadoAnio), anio.Facturado.Sum());
        Assert.Equal((Serializacion.Centimos(inicio.Pendiente), inicio.FacturasPendientes), (m.Resumen.Pendiente.Importe, m.Resumen.Pendiente.Facturas));
        Assert.Equal(Serializacion.Centimos(inicio.CobradoAnio), anio.Cobrado.Sum());
        Assert.Equal(inicio.FacturasVencidas, m.Facturas.Values.Count(f => f.Estado == EstadoPublicado.Emitida && f.APagar > f.Cobrado && f.Vence < pc.F.Reloj.Hoy));
        for (var t = 1; t <= 4; t++)
        {
            var (iva, retenciones) = (pc.F.Informes.Iva(Periodo.Trimestre(2027, t)).Totales!, pc.F.Informes.Retenciones(Periodo.Trimestre(2027, t)).Totales!);
            Assert.Equal(new Trimestre(Serializacion.Centimos((decimal)iva[1]!), Serializacion.Centimos((decimal)iva[2]!), 0, Serializacion.Centimos((decimal)retenciones[3]!)), anio.Trimestres[t - 1]);
        }

        foreach (var c in pc.F.Clientes.Listar(new FiltroClientes()))
        {
            Assert.Equal(Serializacion.Centimos(c.FacturadoTotal), m.Clientes[c.Nombre].FacturadoTotal);
            Assert.Equal(Serializacion.Centimos(c.Pendiente), m.Facturas.Values.Where(f => f.Cliente == m.Clientes[c.Nombre].Uid && f.Estado == EstadoPublicado.Emitida).Sum(f => Math.Max(f.APagar - f.Cobrado, 0)));
        }
    }

    [Fact]
    public async Task El_PDF_que_llega_es_el_original_byte_a_byte()
    {
        using var pc = await Ordenador.ActivarAsync(servidor, new Entorno(pdf: new GeneradorPdf()));
        var emitida = pc.F.Emitir("2027-02-03", pc.F.Norte, [pc.F.Linea("3", "48.25", descripcion: "Diseño de «cartel» · ñ € á")]);
        var presupuesto = pc.F.Presupuestos.Guardar(pc.F.Presupuestos.NuevoPara(pc.F.Mar.Id) with { Titulo = "Folleto", Lineas = [pc.F.Linea("1", "780")] });
        pc.F.Presupuestos.Entregar(presupuesto);
        Assert.Equal(2, (await pc.PasarAsync()).PdfSubidos);
        using var m = await pc.EmparejarAsync();
        await m.DescargarAsync();

        var original = pc.F.Facturas.PdfOriginal(emitida.Id)!;
        var publicado = m.Facturas["F-2027-0001"].Pdf!;
        var recibido = await m.PdfAsync(publicado);
        Assert.Equal(original, recibido);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(recibido, 0, 5), StringComparison.Ordinal);
        Assert.Equal((original.Length, Convert.ToHexStringLower(SHA256.HashData(original)), "F-2027-0001 Estudio Norte SL.pdf"), (publicado.Tamano, publicado.Suma, publicado.Nombre));
        Assert.Equal(pc.F.Presupuestos.UltimoPdf(presupuesto.Id)!.Contenido, await m.PdfAsync(m.Presupuestos["P-2027-0001"].Pdf!));

        // Una revisión nueva del presupuesto es otro documento; el anterior se retira
        var antes = m.Presupuestos["P-2027-0001"].Pdf!;
        pc.F.Presupuestos.Entregar(pc.F.Presupuestos.Obtener(presupuesto.Id)! with { Titulo = "Folleto a color" });
        Assert.Equal(1, (await pc.PasarAsync()).PdfSubidos);
        await m.DescargarAsync();
        Assert.Equal(("Folleto a color", 2), (m.Presupuestos["P-2027-0001"].Titulo, m.Presupuestos["P-2027-0001"].Revision));
        Assert.NotEqual(antes.Id, m.Presupuestos["P-2027-0001"].Pdf!.Id);
        await Assert.ThrowsAsync<HttpRequestException>(() => m.PdfAsync(antes));
    }

    [Fact]
    public async Task Solo_se_vuelve_a_publicar_lo_que_cambia()
    {
        using var pc = await Ordenador.ActivarAsync(servidor, Escenarios.JuegoDeDatos());
        Assert.Equal((3, 10), (await pc.PasarAsync() is var r ? (r.Publicados, r.PdfSubidos) : default));
        var antes = await pc.Servidor.PaquetesAsync(TestContext.Current.CancellationToken);
        Assert.Equal(["clientes", "cobros-movil", "facturas-2027", "resumen"], antes.Select(p => p.Nombre));
        Assert.All(antes, p => Assert.Equal(1, p.Version));

        Assert.Equal(new ResultadoPasada(0, 0, 0, 0, 0), await pc.PasarAsync());
        Assert.Equal(antes, await pc.Servidor.PaquetesAsync(TestContext.Current.CancellationToken));

        // Sin novedades, al cabo de un rato solo se repite el resumen: así el móvil sabe que el ordenador sigue ahí
        pc.F.Reloj.Ahora = pc.F.Reloj.Ahora.AddMinutes(11);
        Assert.Equal(0, (await pc.PasarAsync()).Publicados);
        Assert.Equal([1, 1, 1, 2], (await pc.Servidor.PaquetesAsync(TestContext.Current.CancellationToken)).Select(p => p.Version));

        pc.F.Cobrar(pc.F.Factura("F-2027-0007").Id, "2027-04-30", "7");
        pc.Reiniciar(); // También después de apagar el ordenador
        Assert.Equal(1, (await pc.PasarAsync()).Publicados);
        Assert.Equal([1, 1, 2, 3], (await pc.Servidor.PaquetesAsync(TestContext.Current.CancellationToken)).Select(p => p.Version));
    }

    [Fact]
    public async Task No_sale_lo_que_no_hace_falta()
    {
        using var e = new Entorno();
        var telefono = e.Clientes.Guardar(e.Norte with { Telefono = "600000001", Email = "admin@norte.example", Observaciones = "SECRETO-NOTA-CLIENTE" }).Cliente;
        var f = e.Emitir("2027-02-03", telefono, [e.Linea("1", "100", descripcion: "Trabajo a la vista")]);
        e.Facturas.CambiarNota(f.Id, "SECRETO-NOTA-FACTURA");
        e.Borrador(e.Marta, e.Linea("1", "55", descripcion: "SECRETO-BORRADOR"));
        var p = e.Presupuestos.Guardar(e.Presupuestos.NuevoPara(e.Mar.Id) with { Titulo = "Folleto", NotaInterna = "SECRETO-NOTA-PRESUPUESTO", Lineas = [e.Linea("1", "10")] });
        e.Presupuestos.Entregar(p);
        e.Presupuestos.Guardar(e.Presupuestos.NuevoPara(e.Mar.Id) with { Titulo = "SECRETO-PRESUPUESTO-BORRADOR", Lineas = [e.Linea("1", "10")] });
        // Pidió que se borraran sus datos
        var borrado = e.Emitir("2027-02-04", e.Sol, [e.Linea("1", "80", descripcion: "SECRETO-TRABAJO-BLOQUEADO")]);
        e.Cobros.Registrar(new(Guid.NewGuid(), borrado.Id, 10, F("2027-02-04"), 1, "SECRETO-NOTA-COBRO"), true);
        e.Clientes.Bloquear(e.Sol.Id);

        using var pc = await Ordenador.ActivarAsync(servidor, e);
        await pc.PasarAsync();
        using var m = await pc.EmparejarAsync();
        await m.DescargarAsync();
        var todo = Encoding.UTF8.GetString(Serializacion.AJson(new { m.Resumen, m.Facturas, m.Presupuestos, m.Clientes }));
        Assert.Contains("Trabajo a la vista", todo, StringComparison.Ordinal);
        Assert.Contains("600000001", todo, StringComparison.Ordinal);
        foreach (var no in new[] { "SECRETO", "ES9121000418450200051332", "Comunidad Sol 5", "H12345674", "ejemplo.example/qr", "<x/>" }) Assert.DoesNotContain(no, todo, StringComparison.Ordinal);

        // La factura del cliente bloqueado cuenta en los totales, sin decir de quién es
        var bloqueada = m.Facturas["F-2027-0002"];
        Assert.Equal(("Cliente bloqueado", null, null, C("84.80"), C("10")), (bloqueada.ClienteNombre, bloqueada.Cliente, bloqueada.Pdf, bloqueada.APagar, bloqueada.Cobrado));
        Assert.Equal(["Cliente bloqueado", "Estudio Norte SL"], m.Resumen.Anios[^1].Clientes.Select(c => c.Nombre).Order());
        Assert.Equal(3, m.Clientes.Count);
    }

    [Fact]
    public async Task Dos_facturas_de_otro_programa_con_el_mismo_PDF_lo_comparten()
    {
        using var pc = await Ordenador.ActivarAsync(servidor, new Entorno());
        foreach (var n in new[] { "A-1", "A-2" })
            pc.F.Facturas.TraerDeOtroPrograma(pc.F.Facturas.NuevaPara(pc.F.Mar.Id) with { Lineas = [pc.F.Linea("1", "100")] }, n, Entorno.F("2026-12-01"), "%PDF-1.4 dos facturas en un archivo"u8.ToArray(), cobrada: false);
        Assert.Equal((1, 0), await pc.PasarAsync() is var r ? (r.PdfSubidos, r.PdfSinSubir) : default);
        using var m = await pc.EmparejarAsync();
        await m.DescargarAsync();
        Assert.Equal(2, m.Facturas.Count);
        Assert.Single(m.Facturas.Values.Select(f => f.Pdf!.Id).Distinct());
    }

    [Fact]
    public async Task Publicar_no_cambia_ni_una_fila_de_FactuDesk()
    {
        using var pc = await Ordenador.ActivarAsync(servidor, Escenarios.JuegoDeDatos());
        var antes = Volcar(pc.F);
        await pc.PasarAsync();
        await pc.PasarAsync();
        Assert.Equal(antes, Volcar(pc.F));
        Assert.True(pc.F.Integridad.Comprobar().Correcto);
    }

    [Fact]
    public async Task Unos_datos_de_otra_version_no_se_tocan()
    {
        using var pc = await Ordenador.ActivarAsync(servidor, Escenarios.JuegoDeDatos());
        await pc.PasarAsync();
        Ejecutar(pc.F, "INSERT INTO migracion (version, nombre, sha256, aplicada_en) VALUES (2, '002_futura.sql', 'x', '2028-01-01T00:00:00+01:00')");
        var antes = Volcar(pc.F);
        var e = await Assert.ThrowsAsync<EnlaceException>(pc.PasarAsync);
        Assert.Contains("versión de FactuDesk distinta", e.Message, StringComparison.Ordinal);
        Assert.Equal(antes, Volcar(pc.F));
    }

    [Fact]
    public async Task Con_otro_usuario_de_Windows_no_se_abre_nada()
    {
        using var pc = await Ordenador.ActivarAsync(servidor, Escenarios.JuegoDeDatos());
        File.WriteAllBytes(pc.Carpeta.Clave, new ProtectorDePrueba("Otra persona").Proteger(pc.F.Clave));
        Assert.Contains("No se puede", (await Assert.ThrowsAsync<EnlaceException>(pc.PasarAsync)).Message, StringComparison.Ordinal);
        Assert.Throws<EnlaceException>(() => new AlmacenEstado(Path.Combine(pc.F.Carpeta, "enlace"), new ProtectorDePrueba("Otra persona")).Leer());
        Assert.DoesNotContain(pc.Estado.Credencial.Secreto, Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(pc.F.Carpeta, "enlace", "estado.dat"))), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Si_el_servidor_se_vacia_o_va_por_delante_se_vuelve_a_publicar_con_una_version_mayor()
    {
        using var pc = await Ordenador.ActivarAsync(servidor, Escenarios.JuegoDeDatos());
        await pc.PasarAsync();
        foreach (var p in await pc.Servidor.PaquetesAsync(TestContext.Current.CancellationToken)) await pc.Servidor.RetirarPaqueteAsync(p.Nombre, TestContext.Current.CancellationToken);
        await pc.Servidor.PublicarAsync("clientes", 40, new Enlace.Cifrado.ClavesMovil(pc.Estado.Clave).Cerrar(Enlace.Cifrado.Uso.Paquetes, "x", new byte[50]), TestContext.Current.CancellationToken);
        Assert.Equal(3, (await pc.PasarAsync()).Publicados);
        Assert.Equal([41, 2, 2, 2], (await pc.Servidor.PaquetesAsync(TestContext.Current.CancellationToken)).Select(p => p.Version));
        using var m = await pc.EmparejarAsync();
        await m.DescargarAsync();
        Assert.Equal(10, m.Facturas.Count);
    }

    /// <summary>La base de datos entera, tabla por tabla.</summary>
    internal static string Volcar(Entorno e, params string[] menos)
    {
        using var c = new SqliteConnection(e.CadenaConexion);
        c.Open();
        var tablas = new List<string>();
        using (var orden = c.CreateCommand())
        {
            orden.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' ORDER BY name";
            using var filas = orden.ExecuteReader();
            while (filas.Read()) tablas.Add(filas.GetString(0));
        }

        Assert.True(tablas.Count > 15);
        var t = new StringBuilder();
        foreach (var tabla in tablas.Except(menos))
        {
            using var orden = c.CreateCommand();
            orden.CommandText = $"SELECT * FROM {tabla}";
            using var filas = orden.ExecuteReader();
            while (filas.Read())
            {
                t.Append(tabla);
                for (var i = 0; i < filas.FieldCount; i++) t.Append('|').Append(filas.GetValue(i) is byte[] b ? Convert.ToHexString(SHA256.HashData(b)) : filas.GetValue(i));
                t.AppendLine();
            }
        }

        return t.ToString();
    }

    private static void Ejecutar(Entorno e, string sql)
    {
        using var c = new SqliteConnection(e.CadenaConexion);
        c.Open();
        using var orden = c.CreateCommand();
        orden.CommandText = sql;
        orden.ExecuteNonQuery();
    }
}

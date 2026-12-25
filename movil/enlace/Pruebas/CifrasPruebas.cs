using System.Globalization;
using System.Text;
using FactuDesk.Aplicacion.Cobros;
using FactuDesk.Aplicacion.Informes;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Enlace.Contrato;
using Microsoft.Data.Sqlite;
using static FactuDesk.Pruebas.Entorno;

namespace FactuDesk.Enlace.Pruebas;

/// <summary>Lo publicado, contra la base de datos leída aparte con SQL y contra los servicios que usan Inicio e Informes. La escribió un revisor que no había visto el Enlace.</summary>
public class CifrasPruebas(ServidorDePrueba servidor) : IClassFixture<ServidorDePrueba>
{
    private static List<Dictionary<string, object?>> Sql(Entorno e, string sql)
    {
        using var c = new SqliteConnection(e.CadenaConexion);
        c.Open();
        using var orden = c.CreateCommand();
        orden.CommandText = sql;
        using var filas = orden.ExecuteReader();
        var lista = new List<Dictionary<string, object?>>();
        while (filas.Read()) lista.Add(Enumerable.Range(0, filas.FieldCount).ToDictionary(filas.GetName, i => filas.IsDBNull(i) ? null : filas.GetValue(i)));
        return lista;
    }

    /// <summary>De todo: recargo, suplidos, retención, rectificativas de las dos clases, anulada, importada de otro programa, devolución, cobro anulado, tres años y un bloqueado.</summary>
    private static Entorno DeTodo()
    {
        var e = new Entorno();
        LineaDocumento Suplido(string concepto, decimal importe) => new() { Clase = ClaseLinea.Suplido, Descripcion = concepto, Importe = importe };
        e.Reloj.Poner("2025-11-10");
        e.Facturas.TraerDeOtroPrograma(e.Facturas.NuevaPara(e.Mar.Id) with { Lineas = [e.Linea("1", "333.33")] }, "A-77", F("2024-05-06"), null, cobrada: false);
        e.Facturas.TraerDeOtroPrograma(e.Facturas.NuevaPara(e.Norte.Id) with { Lineas = [e.Linea("1", "50")] }, "A-78", F("2024-06-07"), Encoding.UTF8.GetBytes("%PDF-1.4 viejo"), cobrada: true);
        var tienda = e.Clientes.Guardar(new Cliente { Nombre = "Papelería Ficticia", IdNumero = "X1234567L", Direccion = "C/ Ficticia 9", CodigoPostal = "14001", Localidad = "Córdoba", Provincia = "Córdoba", LlevaRetencion = true }).Cliente; // Con recargo
        var a = e.Emitir("2025-11-10", tienda, [e.Linea("3", "33.33", "IVA_21_RE", descuento: "7.5"), e.Linea("1", "12.35", "IVA_10_RE"), Suplido("Tasa del registro", 41.17m)], "2025-09-30");
        e.Cobrar(a.Id, "2026-01-05", "20.01");
        var b = e.Emitir("2026-02-10", e.Mar, [e.Linea("1.333", "77.77"), e.Linea("2", "0.05", "IVA_4"), Suplido("Correos", 3.21m)]);
        e.Cobrar(b.Id, "2026-02-11", e.Cobros.Pendiente(b.Id).ToString(CultureInfo.InvariantCulture));
        e.Reloj.Poner("2026-03-01");
        var abono = e.Correcciones.PrepararRectificativa(b.Id, QueHaPasado.DevolucionODescuento, "Devuelve una parte");
        var emitido = e.Emitir(e.Facturas.Guardar(abono with { Lineas = [e.Linea("-1", "10.01")] }));
        e.Cobros.Registrar(new PeticionCobro(Guid.NewGuid(), emitido.Id, e.Cobros.Pendiente(emitido.Id), F("2026-03-01"), 1, "Devuelto"), confirmado: true);
        var c = e.Emitir("2026-04-02", e.Marta, [e.Linea("1", "99.99")]);
        e.Reloj.Poner("2026-04-03");
        var buena = e.Correcciones.PrepararRectificativa(c.Id, QueHaPasado.ImporteEquivocado, "Era otro precio");
        e.Emitir(e.Facturas.Guardar(buena with { Lineas = [e.Linea("1", "89.99")] }));
        var d = e.Emitir("2026-05-05", e.Marta, [e.Linea("1", "20", "EXENTO")]);
        e.Correcciones.Anular(d.Id, "Se hizo dos veces");
        var f = e.Emitir("2026-06-06", e.Mar, [e.Linea("1", "500")]);
        e.Cobrar(f.Id, "2026-06-07", "100");
        e.Cobros.Anular(e.Cobros.De(f.Id)[0].Id, "SECRETO-NO-ERA-SUYO del otro cliente");
        e.Cobrar(f.Id, "2026-06-08", "250.55");
        // El que pidió que se borraran sus datos: factura, cobro anulado con motivo, y presupuesto con PDF
        var g = e.Emitir("2026-07-07", e.Sol, [e.Linea("1", "70", descripcion: "SECRETO-CONCEPTO")]);
        e.Cobrar(g.Id, "2026-07-07", "5");
        e.Cobros.Anular(e.Cobros.De(g.Id)[0].Id, "SECRETO-MOTIVO");
        e.Presupuestos.Entregar(e.Presupuestos.Guardar(e.Presupuestos.NuevoPara(e.Sol.Id) with { Titulo = "SECRETO-TITULO", Observaciones = "SECRETO-OBS", Lineas = [e.Linea("1", "30", descripcion: "SECRETO-LINEA")] }));
        e.Presupuestos.Entregar(e.Presupuestos.Guardar(e.Presupuestos.NuevoPara(tienda.Id) with { Titulo = "Con suplido", Lineas = [e.Linea("1", "30.33", "IVA_21_RE"), Suplido("Tasa", 9.99m)] }));
        e.Clientes.Bloquear(e.Sol.Id);
        e.Reloj.Poner("2026-07-20");
        return e;
    }

    [Fact]
    public async Task Todo_lo_publicado_es_lo_que_hay_en_la_base_de_datos()
    {
        using var pc = await Ordenador.ActivarAsync(servidor, DeTodo());
        await pc.PasarAsync();
        using var m = await pc.EmparejarAsync();
        await m.DescargarAsync();
        var mal = new List<string>();
        void Igual(string que, object? esperado, object? visto)
        {
            if (!Equals(esperado, visto)) mal.Add($"{que}: FactuDesk {esperado ?? "nada"}, móvil {visto ?? "nada"}");
        }

        var filas = Sql(pc.F, """
            SELECT f.*, (SELECT coalesce(sum(importe_c), 0) FROM cobro c WHERE c.factura_id = f.id AND c.anulado_en IS NULL) AS cobrado, (SELECT count(*) FROM cobro c WHERE c.factura_id = f.id) AS n_cobros,
                   (SELECT count(*) FROM factura_linea l WHERE l.factura_id = f.id) AS n_lineas, (SELECT estado FROM cliente k WHERE k.id = f.cliente_id) AS del_cliente
              FROM factura f WHERE f.estado IN ('EMITIDA', 'ANULADA')
            """);
        Igual("número de facturas", filas.Count, m.Facturas.Count);
        foreach (var f in filas)
        {
            var n = (string)f["num_serie"]!;
            var v = m.Facturas[n];
            var bloqueado = (string?)f["del_cliente"] == "BLOQUEADO";
            foreach (var (columna, visto) in new (string, object?)[]
            {
                ("base_total_c", v.Base), ("cuota_total_c", v.Iva), ("recargo_total_c", v.Recargo), ("total_factura_c", v.Total), ("retencion_c", v.Retencion), ("suplidos_c", v.Suplidos), ("total_pagar_c", v.APagar),
                ("cobrado", v.Cobrado), ("estado", v.Estado.ToString().ToUpperInvariant()), ("fecha_expedicion", v.Fecha.ToString("yyyy-MM-dd", null)), ("fecha_vencimiento", v.Vence?.ToString("yyyy-MM-dd", null)),
                ("n_cobros", (long)v.Cobros.Count),
            }) Igual($"{n} {columna}", f[columna], visto);
            Igual($"{n} retención %", Convert.ToInt64(f["retencion_bp"], null) is 0 ? null : (Convert.ToInt64(f["retencion_bp"], null) / 100m).ToString("0.##", CultureInfo.InvariantCulture), v.PorcentajeRetencion);
            Igual($"{n} líneas", bloqueado ? 0L : f["n_lineas"], (long)v.Lineas.Count);
            Igual($"{n} cliente", bloqueado ? "Cliente bloqueado" : f["cliente_nombre"], v.ClienteNombre);
            Igual($"{n} rectificativa", f["tipo_rectificativa"] is not null, v.Rectificativa);
        }

        // Los años que ve el móvil, contra Informes
        foreach (var a in m.Resumen.Anios)
        {
            for (var t = 1; t <= 4; t++)
            {
                var p = Periodo.Trimestre(a.Anio, t);
                var iva = pc.F.Bd.Leer(s => s.Informes.Iva(p.Desde, p.Hasta));
                Igual($"{a.Anio} T{t} base", Serializacion.Centimos(iva.Sum(i => i.Base)), a.Trimestres[t - 1].Base);
                Igual($"{a.Anio} T{t} recargo", Serializacion.Centimos(iva.Sum(i => i.Recargo)), a.Trimestres[t - 1].Recargo);
            }

            Igual($"{a.Anio} cobrado", Serializacion.Centimos(pc.F.Bd.Leer(s => s.Informes.Cobrado(new(a.Anio, 1, 1), new(a.Anio, 12, 31)))), a.Cobrado.Sum());
            Igual($"{a.Anio} por clientes = por meses", a.Facturado.Sum(), a.Clientes.Sum(c => c.Facturado));
        }

        Igual("años", string.Join(",", Sql(pc.F, """
            SELECT DISTINCT a FROM (SELECT substr(fecha_expedicion, 1, 4) AS a FROM factura WHERE estado IN ('EMITIDA','ANULADA') UNION SELECT substr(fecha_operacion, 1, 4) FROM factura WHERE estado = 'EMITIDA' AND fecha_operacion IS NOT NULL
                UNION SELECT substr(fecha, 1, 4) FROM cobro) ORDER BY 1
            """).Select(x => x["a"])), string.Join(",", m.Resumen.Anios.Select(a => a.Anio)));
        var inicio = pc.F.Inicio.Resumen();
        Igual("pendiente", Serializacion.Centimos(inicio.Pendiente), m.Resumen.Pendiente.Importe);
        Igual("pendiente, sumado en el móvil", Serializacion.Centimos(inicio.Pendiente), m.Pendiente);

        // Lo del bloqueado, en ningún sitio: ni en los paquetes ni en los PDF
        var todo = Encoding.UTF8.GetString(Serializacion.AJson(new { m.Resumen, m.Facturas, m.Presupuestos, m.Clientes }));
        foreach (var no in new[] { "SECRETO-CONCEPTO", "SECRETO-MOTIVO", "SECRETO-TITULO", "SECRETO-OBS", "SECRETO-LINEA", "Comunidad Sol", "H12345674" }) Igual($"no sale «{no}»", false, todo.Contains(no, StringComparison.Ordinal));
        Igual("PDF en el servidor", (long)m.Facturas.Values.Count(f => f.Pdf is not null) + m.Presupuestos.Values.Count(p => p.Pdf is not null), (long)(await pc.Servidor.DocumentosAsync(TestContext.Current.CancellationToken)).Count);
        Igual("PDF del presupuesto del bloqueado", null, m.Presupuestos["P-2026-0001"].Pdf);

        // Y al revés: se bloquea después de haberse publicado
        pc.F.Clientes.Bloquear(pc.F.Mar.Id);
        await pc.PasarAsync();
        await m.DescargarAsync();
        Igual("Mar, tras bloquearlo", false, Encoding.UTF8.GetString(Serializacion.AJson(new { m.Resumen, m.Facturas, m.Presupuestos, m.Clientes })).Contains("Hotel Mar", StringComparison.Ordinal));
        Assert.Empty(mal);
    }
}

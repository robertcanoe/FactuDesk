using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Informes;
using FactuDesk.Dominio.Cobros;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Dominio.Facturas;
using static FactuDesk.Pruebas.Entorno;

namespace FactuDesk.Aplicacion.Pruebas;

/// <summary>El trimestre completo de docs/TEST_CASES.md §2: diez facturas, dos correcciones, una anulada y cinco cobros.</summary>
public class JuegoDeDatosPruebas
{
    private static Entorno Montar()
    {
        var e = new Entorno();
        var f1 = e.Emitir("2027-01-12", e.Norte, [e.Linea("1", "600")], "2026-12-20");
        var f2 = e.Emitir("2027-01-20", e.Marta, [e.Linea("1", "250")]);
        e.Cobrar(f2.Id, "2027-01-20", "302.50");
        var f3 = e.Emitir("2027-02-03", e.Sol, [e.Linea("1", "480", "IVA_10")]);
        e.Cobrar(f1.Id, "2027-02-01", "636");
        var f4 = e.Emitir("2027-02-15", e.Mar, [e.Linea("1", "1000")]);
        var f5 = e.Emitir("2027-02-28", e.Marta, [e.Linea("1", "120", "EXENTO")]);
        e.Cobrar(f5.Id, "2027-02-28", "120");
        var f6 = e.Emitir("2027-03-05", e.Norte, [e.Linea("1", "90")]);
        e.Cobrar(f3.Id, "2027-03-01", "200");
        e.Correcciones.Anular(f6.Id, "Se emitió por error");
        e.Emitir("2027-03-10", e.Norte, [e.Linea("1", "300"), e.Linea("1", "100", "IVA_4")]);

        e.Reloj.Poner("2027-03-12");
        var abono = e.Correcciones.PrepararRectificativa(f4.Id, QueHaPasado.DevolucionODescuento, "Descuento acordado");
        e.Emitir(e.Facturas.Guardar(abono with { Lineas = [e.Linea("-1", "200")] }));
        e.Cobrar(f4.Id, "2027-03-20", "848");

        e.Reloj.Poner("2027-04-06");
        var sustituta = e.Correcciones.PrepararRectificativa(f2.Id, QueHaPasado.IvaEquivocado, "El IVA correcto era el 10 %");
        e.Emitir(e.Facturas.Guardar(sustituta with { Lineas = [e.Linea("1", "250", "IVA_10")] }));
        e.Emitir("2027-04-15", e.Mar, [e.Linea("1", "500")], "2027-03-30");
        e.Reloj.Poner("2027-04-30");
        return e;
    }

    [Fact]
    public void Todas_las_cifras_coinciden_con_las_calculadas_a_mano()
    {
        using var e = Montar();
        var todas = e.Facturas.Listar(new FiltroFacturas { Anio = 2027 }).ToDictionary(f => f.NumSerie!);
        void Factura(string numero, string total, string pagar, string vence, string pendiente, EstadoFactura estado = EstadoFactura.Emitida)
        {
            var f = todas[numero];
            Assert.True((D(total), D(pagar), F(vence), estado) == (f.TotalFactura, f.TotalPagar, f.Vencimiento!.Value, f.Estado), $"{numero}: {f}");
            if (estado == EstadoFactura.Emitida) Assert.True(D(pendiente) == f.Pendiente, $"{numero} pendiente: {f.Pendiente}");
        }

        Factura("F-2027-0001", "726", "636", "2027-02-11", "0");
        Factura("F-2027-0002", "302.50", "302.50", "2027-01-20", "0");
        Factura("F-2027-0003", "528", "456", "2027-03-05", "256");
        Factura("F-2027-0004", "1210", "1060", "2027-03-17", "0");
        Factura("F-2027-0005", "120", "120", "2027-02-28", "0");
        Factura("F-2027-0006", "108.90", "95.40", "2027-04-04", "0", EstadoFactura.Anulada);
        Factura("F-2027-0007", "467", "407", "2027-04-09", "407");
        Factura("F-2027-0008", "605", "530", "2027-05-15", "530");
        Factura("R-2027-0001", "-242", "-212", "2027-03-12", "0");
        Factura("R-2027-0002", "275", "275", "2027-04-06", "-27.50");
        Assert.Equal(10, todas.Count);

        var hoy = e.Reloj.Hoy;
        Assert.Equal(SituacionCobro.Vencida, todas["F-2027-0003"].Cobro(hoy));
        Assert.Equal(SituacionCobro.Vencida, todas["F-2027-0007"].Cobro(hoy));
        Assert.Equal(SituacionCobro.Pendiente, todas["F-2027-0008"].Cobro(hoy));
        Assert.Equal(SituacionCobro.ADevolver, todas["R-2027-0002"].Cobro(hoy));
        Assert.Equal(new RecuentoFacturas(10, 3, 2, 1, 5, 0, 0), e.Facturas.Contar(new FiltroFacturas { Anio = 2027 }));
        Assert.Equal(("F-2027-0009", "R-2027-0003"), (e.Configuracion.ProximoNumero(Dominio.Series.UsoSerie.Factura), e.Configuracion.ProximoNumero(Dominio.Series.UsoSerie.Rectificativa)));
    }

    [Fact]
    public void Los_informes_y_el_Inicio_dan_las_cifras_previstas()
    {
        using var e = Montar();
        var anio = Periodo.Anio(2027);
        Assert.Equal([850m, 1600m, 200m, 500m], e.Informes.Ventas(anio).Filas.Select(f => (decimal)f[2]!));
        Assert.Equal(3150m, e.Informes.Ventas(anio).Totales![2]);

        string Iva(Periodo p) => string.Join(" · ", e.Informes.Iva(p).Filas.Select(f => $"{f[0]}={f[1]:0.00}/{f[2]:0.00}")).Replace('\u00A0', ' ').Replace(',', '.');
        Assert.Equal("21 %=600.00/126.00", Iva(Periodo.Trimestre(2026, 4)));
        Assert.Equal("21 %=1850.00/388.50 · 10 %=480.00/48.00 · 4 %=100.00/4.00 · Exento=120.00/", Iva(Periodo.Trimestre(2027, 1)));
        Assert.Equal("21 %=-250.00/-52.50 · 10 %=250.00/25.00", Iva(Periodo.Trimestre(2027, 2)));

        Assert.Equal((342m, 75m), ((decimal)e.Informes.Retenciones(Periodo.Trimestre(2027, 1)).Totales![3]!, (decimal)e.Informes.Retenciones(Periodo.Trimestre(2027, 2)).Totales![3]!));
        Assert.Equal(1193m, e.Informes.Pendiente().Totales![6]);
        Assert.Equal(2106.50m, e.Informes.Cobros(anio).Totales![4]);

        var clientes = e.Clientes.Listar(new FiltroClientes()).ToDictionary(c => c.Nombre, c => (c.FacturadoAnio, c.Pendiente));
        Assert.Equal((1000m, 407m), clientes["Estudio Norte SL"]);
        Assert.Equal((370m, 0m), clientes["Marta Gil Pérez"]);
        Assert.Equal((480m, 256m), clientes["Comunidad Sol 5"]);
        Assert.Equal((1300m, 530m), clientes["Hotel Mar SA"]);
        Assert.Equal(["Hotel Mar SA", "Estudio Norte SL", "Comunidad Sol 5"], e.Clientes.Listar(new FiltroClientes(SoloDeudores: true)).Select(c => c.Nombre));

        var r = e.Inicio.Resumen();
        Assert.Equal((3150m, 500m, 1193m, 3, 2, 2106.50m), (r.FacturadoAnio, r.FacturadoMes, r.Pendiente, r.FacturasPendientes, r.FacturasVencidas, r.CobradoAnio));
        Assert.Equal([850m, 1600m, 200m, 500m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m], r.PorMeses);
        Assert.Equal("F-2027-0008", r.Ultimas[0].NumSerie);
    }

    [Fact]
    public void Nada_de_lo_emitido_ha_cambiado_y_un_cambio_por_fuera_se_descubre()
    {
        using var e = Montar();
        var r = e.Integridad.Comprobar();
        Assert.Equal((10, true), (r.Facturas, r.Correcto));

        // Alguien abre la base de datos con la clave, quita la protección y cambia un importe.
        using (var c = new Microsoft.Data.Sqlite.SqliteConnection(e.CadenaConexion))
        {
            c.Open();
            using var orden = c.CreateCommand();
            orden.CommandText = "DROP TRIGGER factura_emitida_inmutable; UPDATE factura SET observaciones = 'cambiado' WHERE num_serie = 'F-2027-0003'";
            orden.ExecuteNonQuery();
        }

        Assert.Equal(["El contenido de la factura F-2027-0003 no es el que se emitió."], e.Integridad.Comprobar().Problemas);
    }

    [Fact]
    public void El_libro_de_facturas_lleva_una_fila_por_tipo_de_IVA()
    {
        using var e = Montar();
        var libro = e.Informes.Libro(Periodo.Trimestre(2027, 1));
        Assert.Equal(("89890001K", 2027), (libro.Nif, libro.Ejercicio));
        Assert.Equal(["F-2027-0002", "F-2027-0003", "F-2027-0004", "F-2027-0005", "F-2027-0007", "F-2027-0007", "R-2027-0001", "F-2027-0008"], libro.Filas.Select(f => f.NumSerie));
        Assert.Equal([true, false], libro.Filas.Where(f => f.NumSerie == "F-2027-0007").Select(f => f.PrimeraFila));
        Assert.DoesNotContain(libro.Filas, f => f.NumSerie == "F-2027-0006"); // La anulada no figura
        Assert.Equal("202789890001KTAna Ejemplo Ficticio.xlsx", libro.NombreArchivo);

        // La AEAT pide el libro desde enero, y de una sustitución las dos caras: la sustituida en negativo y la nueva.
        libro = e.Informes.Libro(Periodo.Trimestre(2027, 2));
        Assert.Equal(10, libro.Filas.Count);
        Assert.Equal([("F-2027-0002", -250m, -52.50m, true), ("R-2027-0002", 250m, 25m, false)], libro.Filas.Skip(7).Take(2).Select(f => (f.NumSerie, f.Base, f.Cuota, f.EsContrapartida)));
        Assert.All(libro.Filas.Skip(7).Take(2), f => Assert.Equal(F("2027-04-06"), f.FechaDeclaracion));
    }

    /// <summary>El libro y el modelo 303 tienen que decir lo mismo: cada factura va al trimestre en que se hizo el trabajo, aunque se emita en el siguiente.</summary>
    [Fact]
    public void El_libro_pone_cada_factura_en_el_trimestre_en_que_se_declara()
    {
        using var e = Montar();
        Assert.Equal([("F-2027-0001", F("2027-01-12"), F("2026-12-20"))], e.Informes.Libro(Periodo.Trimestre(2026, 4)).Filas.Select(f => (f.NumSerie, f.FechaExpedicion, f.FechaDeclaracion))); // En el libro de 2026, no en el de 2027
        Assert.DoesNotContain(e.Informes.Libro(Periodo.Anio(2027)).Filas, f => f.NumSerie == "F-2027-0001");
        Assert.Contains(e.Informes.Libro(Periodo.Trimestre(2027, 1)).Filas, f => f.NumSerie == "F-2027-0008"); // Hecho en marzo y facturado en abril
        foreach (var (p, importe) in new[] { (Periodo.Trimestre(2026, 4), 600m), (Periodo.Trimestre(2027, 1), 2550m), (Periodo.Trimestre(2027, 2), 0m) })
        {
            var filas = e.Informes.Libro(p).Filas.Where(f => f.FechaDeclaracion >= p.Desde).ToList();
            var iva = e.Informes.Iva(p).Totales!;
            Assert.Equal((importe, iva[1], iva[2]), (filas.Sum(f => f.Base), filas.Sum(f => f.Base), filas.Sum(f => f.Cuota)));
        }
    }
}

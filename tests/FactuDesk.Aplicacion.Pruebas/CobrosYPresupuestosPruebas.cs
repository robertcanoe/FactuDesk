using FactuDesk.Aplicacion.Cobros;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Presupuestos;
using static FactuDesk.Aplicacion.Pruebas.Entorno;

namespace FactuDesk.Aplicacion.Pruebas;

public class CobrosYPresupuestosPruebas
{
    private static PeticionCobro Cobro(Entorno e, long factura, string importe, long forma = 1) => new(Guid.NewGuid(), factura, D(importe), e.Reloj.Hoy, forma);

    [Fact]
    public void Un_cobro_dice_como_quedara_la_factura()
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Marta, e.Linea("1", "400")));
        Assert.Equal("Quedará cobrada del todo.", e.Cobros.Prever(Cobro(e, f.Id, "484")).Resultado);
        Assert.Equal("Quedarán pendientes 184,00\u00A0€.", e.Cobros.Prever(Cobro(e, f.Id, "300")).Resultado);
        e.Cobros.Registrar(Cobro(e, f.Id, "300"), false);
        Assert.Equal(184m, e.Cobros.Pendiente(f.Id));
    }

    [Fact]
    public void Pulsar_dos_veces_no_cobra_dos_veces()
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Marta, e.Linea("1", "100")));
        var p = Cobro(e, f.Id, "50");
        e.Cobros.Registrar(p, false);
        e.Cobros.Registrar(p, false);
        Assert.Equal(71m, e.Cobros.Pendiente(f.Id));
    }

    [Fact]
    public void Pregunta_si_es_de_mas_o_si_el_efectivo_supera_el_limite()
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Marta, e.Linea("1", "1000")));
        var demas = e.Cobros.Registrar(Cobro(e, f.Id, "1300"), confirmado: false);
        Assert.Contains("sobran 90,00", Assert.Single(demas.Preguntas), StringComparison.Ordinal);
        Assert.Equal(1210m, e.Cobros.Pendiente(f.Id)); // Sin confirmar no se registra

        var efectivo = e.Cobros.Registrar(Cobro(e, f.Id, "100", forma: 2), confirmado: false);
        Assert.Contains("efectivo", Assert.Single(efectivo.Preguntas), StringComparison.Ordinal); // La ley mira la operación, no el pago
        e.Cobros.Registrar(Cobro(e, f.Id, "1300"), confirmado: true);
        Assert.Equal(-90m, e.Cobros.Pendiente(f.Id));
        Assert.Contains("90,00\u00A0€ de más", Assert.Single(e.Cobros.Prever(Cobro(e, f.Id, "-180")).Preguntas), StringComparison.Ordinal);
        Assert.Equal("No quedará nada por devolver.", e.Cobros.Prever(Cobro(e, f.Id, "-90")).Resultado);
    }

    [Fact]
    public void Un_cobro_mal_escrito_se_explica_y_uno_equivocado_se_anula()
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Marta, e.Linea("1", "100")));
        Assert.Throws<ReglaNegocioException>(() => e.Cobros.Registrar(Cobro(e, f.Id, "0"), true));
        Assert.Throws<ReglaNegocioException>(() => e.Cobros.Registrar(Cobro(e, f.Id, "1.005"), true));
        Assert.Throws<ReglaNegocioException>(() => e.Cobros.Registrar(Cobro(e, f.Id, "1") with { Fecha = e.Reloj.Hoy.AddDays(1) }, true));
        e.Cobros.Registrar(Cobro(e, f.Id, "121"), false);
        var c = e.Cobros.De(f.Id).Single();
        Assert.Throws<ReglaNegocioException>(() => e.Cobros.Anular(c.Id, ""));
        e.Cobros.Anular(c.Id, "Era de otra factura");
        Assert.Equal((121m, true), (e.Cobros.Pendiente(f.Id), e.Cobros.De(f.Id).Single().Anulado));
        Assert.Throws<ReglaNegocioException>(() => e.Cobros.Anular(c.Id, "otra vez"));
    }

    [Fact]
    public void Un_borrador_no_se_cobra()
    {
        using var e = new Entorno();
        Assert.Throws<ReglaNegocioException>(() => e.Cobros.Registrar(Cobro(e, e.Borrador(e.Marta, e.Linea("1", "100")).Id, "1"), true));
    }

    [Fact]
    public void Un_presupuesto_recorre_todo_su_camino_hasta_la_factura()
    {
        using var e = new Entorno();
        var p = e.Presupuestos.Guardar(e.Presupuestos.NuevoPara(e.Marta.Id) with { Titulo = "Reforma", Lineas = [e.Linea("1", "500")] });
        Assert.Equal((EstadoPresupuesto.Borrador, null, 605m, F("2027-02-14")), (p.Estado, p.NumSerie, p.TotalPagar, p.ValidoHasta));

        Assert.Equal("P-2027-0001 Marta Gil Pérez.pdf", e.Presupuestos.Entregar(p).NombreArchivo);
        Assert.True(e.Pdf.Ultimo.EsPresupuesto);
        Assert.Null(e.Pdf.Ultimo.UrlQr); // Un presupuesto no puede parecer una factura

        // El cliente pide un cambio: revisión nueva, mismo número, y la anterior se conserva.
        p = e.Presupuestos.Obtener(p.Id)!;
        Assert.Equal("P-2027-0001 rev 2 Marta Gil Pérez.pdf", e.Presupuestos.Entregar(p with { Lineas = [e.Linea("1", "450")] }).NombreArchivo);
        Assert.Equal("P-2027-0001 · revisión 2", e.Pdf.Ultimo.Numero);

        e.Presupuestos.Aceptar(p.Id);
        Assert.Throws<ReglaNegocioException>(() => e.Presupuestos.Guardar(e.Presupuestos.Obtener(p.Id)!));
        var hecha = e.Presupuestos.HacerFactura(p.Id);
        Assert.Equal((544.50m, "Según presupuesto P-2027-0001."), (hecha.Factura.TotalPagar, hecha.Factura.Observaciones));
        Assert.Equal(hecha.Factura.Id, e.Presupuestos.HacerFactura(p.Id).Factura.Id); // No se hacen dos
        Assert.Equal(EstadoPresupuesto.Aceptado, e.Presupuestos.Obtener(p.Id)!.Estado);
        e.Emitir(hecha.Factura);
        Assert.Equal(EstadoPresupuesto.Facturado, e.Presupuestos.Obtener(p.Id)!.Estado);
        Assert.Contains("ya está facturado en la F-2027-0001", Assert.Throws<ReglaNegocioException>(() => e.Presupuestos.HacerFactura(p.Id)).Message, StringComparison.Ordinal);
        var fila = Assert.Single(e.Presupuestos.Listar(VistaPresupuestos.Facturados));
        Assert.Equal(("P-2027-0001", "F-2027-0001"), (fila.NumSerie, fila.FacturaNumero));
        Assert.Equal(1, e.Presupuestos.Contar()[VistaPresupuestos.Todos]);
    }

    [Fact]
    public void Descartar_la_factura_a_medias_deja_volver_a_facturar_el_presupuesto()
    {
        using var e = new Entorno();
        var p = e.Presupuestos.Guardar(e.Presupuestos.NuevoPara(e.Norte.Id) with { Lineas = [e.Linea("1", "500")] });
        e.Presupuestos.Entregar(p);
        var primera = e.Presupuestos.HacerFactura(p.Id); // Desde «entregado» se da por aceptado
        Assert.Throws<ReglaNegocioException>(() => e.Presupuestos.Rechazar(p.Id));
        e.Facturas.Descartar(primera.Factura.Id);
        Assert.NotEqual(primera.Factura.Id, e.Presupuestos.HacerFactura(p.Id).Factura.Id);
    }

    [Fact]
    public void Un_presupuesto_rechazado_se_puede_reabrir()
    {
        using var e = new Entorno();
        var p = e.Presupuestos.Guardar(e.Presupuestos.NuevoPara(e.Marta.Id) with { Lineas = [e.Linea("1", "500")] });
        Assert.Throws<ReglaNegocioException>(() => e.Presupuestos.Aceptar(p.Id));
        e.Presupuestos.Entregar(p);
        e.Presupuestos.Rechazar(p.Id);
        e.Presupuestos.Reabrir(p.Id);
        Assert.Equal(EstadoPresupuesto.Entregado, e.Presupuestos.Obtener(p.Id)!.Estado);
        Assert.NotEmpty(e.Presupuestos.Revisar(new Presupuesto { ValidoHasta = e.Reloj.Hoy.AddDays(-1) }));
        Assert.Throws<ReglaNegocioException>(() => e.Presupuestos.Entregar(e.Presupuestos.NuevoPara(e.Marta.Id)));
    }

    [Fact]
    public void Si_cambia_la_retencion_o_el_IVA_se_avisa_al_facturar()
    {
        using var e = new Entorno();
        var p = e.Presupuestos.Guardar(e.Presupuestos.NuevoPara(e.Norte.Id) with { Lineas = [e.Linea("1", "500")] });
        e.Presupuestos.Entregar(p);
        e.Configuracion.GuardarPerfil(new Dominio.Emisor.PerfilFiscal { AnioInicio = 2027 });
        using (var c = new Microsoft.Data.Sqlite.SqliteConnection(e.CadenaConexion))
        {
            c.Open();
            using var orden = c.CreateCommand();
            orden.CommandText = """
                UPDATE tratamiento_fiscal SET vigente_hasta = '2027-01-14' WHERE codigo = 'IVA_21';
                INSERT INTO tratamiento_fiscal (codigo, nombre, clave_regimen, calificacion, tipo_bp, vigente_desde) VALUES ('IVA_21', 'IVA 22 %', '01', 'S1', 2200, '2027-01-15');
                """;
            orden.ExecuteNonQuery();
        }

        var f = e.Presupuestos.HacerFactura(p.Id);
        Assert.Equal(2, f.Avisos.Count);
        Assert.Equal(610m - 35m, f.Factura.TotalPagar);
    }
}

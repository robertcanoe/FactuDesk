using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Cobros;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Dominio.Facturas;
using static FactuDesk.Aplicacion.Pruebas.Entorno;

namespace FactuDesk.Aplicacion.Pruebas;

public class CorreccionesPruebas
{
    private static void NoDeja(string contiene, Action accion) => Assert.Contains(contiene, Assert.Throws<ReglaNegocioException>(accion).Message, StringComparison.Ordinal);

    [Fact]
    public void Un_abono_de_una_factura_ya_cobrada_queda_a_devolver()
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Marta, e.Linea("1", "100")));
        e.Cobrar(f.Id, "2027-01-15", "121");
        var abono = e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.DevolucionODescuento, "");
        Assert.Equal((TipoFactura.R1, ModoRectificacion.Diferencias, "Devolución o descuento posterior", -121m), (abono.Tipo, abono.Rectificacion, abono.MotivoRectificacion, abono.TotalPagar));
        var r = e.Emitir(e.Facturas.Guardar(abono with { Lineas = [e.Linea("-1", "20")] }));
        Assert.Equal("R-2027-0001", r.NumSerie);
        Assert.Equal((-24.20m, 0m), (e.Cobros.Pendiente(r.Id), e.Cobros.Pendiente(f.Id)));
        Assert.Contains("F-2027-0001 del 15/01/2027", e.Pdf.Ultimo.Rectifica, StringComparison.Ordinal);

        e.Cobrar(r.Id, "2027-01-15", "-24.20");
        Assert.Equal(0m, e.Cobros.Pendiente(r.Id));
        Assert.Equal(ClaseCobro.Devolucion, e.Cobros.De(r.Id).Single().Clase);
        Assert.Equal(96.80m, e.Informes.Cobros(Informes.Periodo.Anio(2027)).Totales![4]);
    }

    [Fact]
    public void Una_sustitucion_hereda_lo_cobrado()
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Marta, e.Linea("1", "100")));
        e.Cobrar(f.Id, "2027-01-15", "50");
        e.Clientes.Guardar(e.Marta with { Nombre = "Marta Gil Ruiz" });
        var s = e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.DatosDelCliente, "El apellido estaba mal");
        Assert.Equal((TipoFactura.R4, "Marta Gil Ruiz", 100m, 21m), (s.Tipo, s.Cliente!.Nombre, s.BaseRectificada, s.CuotaRectificada));
        var r = e.Emitir(s);
        Assert.Equal((0m, 71m), (e.Cobros.Pendiente(f.Id), e.Cobros.Pendiente(r.Id)));
        Assert.Equal(100m, e.Inicio.Resumen().FacturadoAnio); // No se cuenta dos veces
        Assert.Contains("sustituye", e.Pdf.Ultimo.Rectifica, StringComparison.Ordinal);

        NoDeja("ya se sustituyó", () => e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.ImporteEquivocado, ""));
        NoDeja("ya está corregida", () => e.Correcciones.Anular(f.Id, "x"));
        var otra = e.Emitir(e.Correcciones.PrepararRectificativa(r.Id, QueHaPasado.ImporteEquivocado, "Otra vez")); // La nueva sí se puede corregir
        Assert.Equal((0m, 71m), (e.Cobros.Pendiente(r.Id), e.Cobros.Pendiente(otra.Id)));
    }

    [Fact]
    public void No_se_descuenta_mas_de_lo_facturado_ni_se_sustituye_lo_ya_abonado()
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        e.Emitir(e.Facturas.Guardar(e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.DevolucionODescuento, "a") with { Lineas = [e.Linea("-1", "60")] }));
        var segundo = e.Facturas.Guardar(e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.DevolucionODescuento, "b") with { Lineas = [e.Linea("-1", "60")] });
        NoDeja("más de lo facturado", () => e.Emitir(segundo));
        Assert.Contains("ya tiene el abono R-2027-0001", e.Correcciones.Proponer(f.Id, QueHaPasado.ImporteEquivocado).PorQueNo, StringComparison.Ordinal);
        e.Emitir(e.Facturas.Guardar(segundo with { Lineas = [e.Linea("-1", "40")] }));
        Assert.Equal(0m, e.Inicio.Resumen().FacturadoAnio);
    }

    [Fact]
    public void A_un_particular_no_se_le_sube_el_IVA_y_a_una_empresa_si()
    {
        using var e = new Entorno();
        var particular = e.Emitir(e.Borrador(e.Marta, e.Linea("1", "100", "IVA_10")));
        var b = e.Correcciones.PrepararRectificativa(particular.Id, QueHaPasado.ImporteEquivocado, "Era el 21 %");
        NoDeja("no se le puede cobrar después más IVA", () => e.Emitir(e.Facturas.Guardar(b with { Lineas = [e.Linea("1", "100")] })));
        var empresa = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100", "IVA_10")));
        e.Emitir(e.Facturas.Guardar(e.Correcciones.PrepararRectificativa(empresa.Id, QueHaPasado.ImporteEquivocado, "Era el 21 %") with { Lineas = [e.Linea("1", "100")] }));
    }

    [Fact]
    public void Hay_que_decir_por_que_se_corrige()
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        var b = e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.ImporteEquivocado, "x");
        NoDeja("Explica en pocas palabras", () => e.Emitir(e.Facturas.Guardar(b with { MotivoRectificacion = " " })));
    }

    [Fact]
    public void Volver_a_empezar_una_correccion_no_deja_borradores_repetidos()
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        var a = e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.ImporteEquivocado, "x");
        Assert.Equal(a.Id, e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.ImporteEquivocado, "x").Id);
        var b = e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.DevolucionODescuento, "x");
        Assert.NotEqual(a.Id, b.Id);
        Assert.Equal(EstadoFactura.Descartada, e.Facturas.Obtener(a.Id)!.Estado);
    }

    [Fact]
    public void Solo_se_anula_lo_que_nadie_ha_recibido_ni_pagado()
    {
        using var e = new Entorno();
        var cobrada = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        e.Cobrar(cobrada.Id, "2027-01-15", "10");
        NoDeja("tiene cobros", () => e.Correcciones.Anular(cobrada.Id, "x"));

        var enviada = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        e.Bd.Escribir(s => s.Correos.Insertar(new CorreoEnvio { DocumentoId = enviada.DocumentoId, Destinatario = "a@b.example", Estado = EstadoCorreo.Enviado, CreadoEn = e.Reloj.Ahora }));
        NoDeja("se ha enviado al cliente", () => e.Correcciones.Anular(enviada.Id, "x"));

        var otra = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        NoDeja("Explica", () => e.Correcciones.Anular(otra.Id, " "));
        e.Correcciones.Anular(otra.Id, "Repetida");
        Assert.Equal((EstadoFactura.Anulada, "Repetida"), (e.Facturas.Obtener(otra.Id)!.Estado, e.Facturas.Obtener(otra.Id)!.MotivoAnulacion));
        Assert.Equal([ClaseRegistro.Alta, ClaseRegistro.Anulacion], e.Bd.Leer(s => s.Registros.DeFactura(otra.Id)).Select(r => r.Clase));
        Assert.Equal("F-2027-0004", e.Configuracion.ProximoNumero(Dominio.Series.UsoSerie.Factura)); // Su número no se reutiliza
        NoDeja("anulada", () => e.Correcciones.PrepararRectificativa(otra.Id, QueHaPasado.ImporteEquivocado, "x"));
        Assert.True(e.Integridad.Comprobar().Correcto);
    }

    [Fact]
    public void Anular_una_rectificativa_deshace_sus_ajustes_de_saldo()
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Marta, e.Linea("1", "100")));
        var abono = e.Emitir(e.Facturas.Guardar(e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.DevolucionODescuento, "a") with { Lineas = [e.Linea("-1", "20")] }));
        Assert.Equal(96.80m, e.Cobros.Pendiente(f.Id));
        e.Correcciones.Anular(abono.Id, "El cliente no devolvió nada");
        Assert.Equal(121m, e.Cobros.Pendiente(f.Id));
        Assert.Equal(100m, e.Inicio.Resumen().FacturadoAnio);
    }

    [Fact]
    public void Un_impagado_no_se_tramita_se_explica()
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        var p = e.Correcciones.Proponer(f.Id, QueHaPasado.NoPaga);
        Assert.Equal(ViaCorreccion.ConsultarAsesor, p.Decision.Via);
        NoDeja("asesor", () => e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.NoPaga, ""));
        Assert.Equal("R-2027-0001", e.Correcciones.Proponer(f.Id, QueHaPasado.ImporteEquivocado).NumeroNuevo);
    }
}

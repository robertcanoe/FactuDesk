using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Cobros;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Facturas;
using static FactuDesk.Pruebas.Entorno;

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

    /// <summary>Se cancela el trabajo y se devuelve todo: también lo que se pagó por cuenta del cliente.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Al_devolverlo_todo_se_devuelve_tambien_el_suplido(bool cobrada)
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Marta, e.Linea("1", "100"), Suplido(45.30m)));
        if (cobrada) e.Cobrar(f.Id, "2027-01-15", "166.30");
        var abono = e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.DevolucionODescuento, "Se cancela el trabajo");
        Assert.Equal((-121m, -45.30m, -166.30m), (abono.TotalFactura, abono.Suplidos, abono.TotalPagar));
        var r = e.Emitir(abono);
        Assert.Equal(-166.30m, r.TotalPagar);
        Assert.Equal(cobrada ? (0m, -166.30m) : (0m, 0m), (e.Cobros.Pendiente(f.Id), e.Cobros.Pendiente(r.Id)));
        Assert.Equal((0m, 0m), ((decimal)e.Informes.Iva(Informes.Periodo.Anio(2027)).Totales![1]!, e.Inicio.Resumen().FacturadoAnio)); // Los suplidos no son ventas
        Assert.True(e.Integridad.Comprobar().Correcto);
    }

    [Fact]
    public void No_se_devuelve_mas_suplido_del_que_llevaba()
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Marta, e.Linea("1", "100"), Suplido(45.30m)));
        Factura Abono(params LineaDocumento[] lineas) => e.Facturas.Guardar(e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.DevolucionODescuento, "x") with { Lineas = lineas });
        e.Emitir(Abono(e.Linea("-1", "20"), Suplido(-30m)));
        NoDeja($"Se devuelven más suplidos de los que llevaba la F-2027-0001: quedan {Documentos.Formato.Euros(15.30m)}", () => e.Emitir(Abono(e.Linea("-1", "20"), Suplido(-15.31m))));
        e.Emitir(Abono(e.Linea("-1", "20"), Suplido(-15.30m)));
        Assert.Equal((0m, 72.60m), (e.Facturas.Obtener(f.Id)!.Suplidos + e.Facturas.Listar(new FiltroFacturas()).Where(x => x.Tipo == TipoFactura.R1).Sum(x => e.Facturas.Obtener(x.Id)!.Suplidos), e.Cobros.Pendiente(f.Id)));
    }

    private static LineaDocumento Suplido(decimal importe) => new() { Clase = ClaseLinea.Suplido, Descripcion = "Tasa pagada por tu cuenta", Importe = importe };

    [Fact]
    public void A_un_particular_no_se_le_sube_el_IVA_y_a_una_empresa_si()
    {
        using var e = new Entorno();
        var particular = e.Emitir(e.Borrador(e.Marta, e.Linea("1", "100", "IVA_10")));
        var b = e.Correcciones.PrepararRectificativa(particular.Id, QueHaPasado.IvaEquivocado, "Era el 21 %");
        NoDeja("no se le puede cobrar después más IVA", () => e.Emitir(e.Facturas.Guardar(b with { Lineas = [e.Linea("1", "100")] })));
        var empresa = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100", "IVA_10")));
        e.Emitir(e.Facturas.Guardar(e.Correcciones.PrepararRectificativa(empresa.Id, QueHaPasado.IvaEquivocado, "Era el 21 %") with { Lineas = [e.Linea("1", "100")] }));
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

    /// <summary>El precio y los datos del cliente se corrigen con el mismo documento: se sigue con el que ya había, pero lo que se imprime es el motivo elegido.</summary>
    [Fact]
    public void Al_cambiar_de_respuesta_el_motivo_que_se_imprime_es_el_nuevo()
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        var b = e.Facturas.Guardar(e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.ImporteEquivocado, "") with { Lineas = [e.Linea("1", "90")] });
        Assert.Equal((TipoFactura.R4, "Error en los datos de la factura"), (b.Tipo, b.MotivoRectificacion));

        var otra = e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.DatosDelCliente, "");
        Assert.Equal((b.Id, "Error en los datos del cliente", 90m), (otra.Id, otra.MotivoRectificacion, otra.Base)); // Lo que ya se había escrito sigue ahí
        Assert.Equal("La calle era otra", e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.DatosDelCliente, " La calle era otra ").MotivoRectificacion);
        Assert.Equal("La calle era otra", e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.ImporteEquivocado, "").MotivoRectificacion); // Lo suyo no se pisa

        var iva = e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.IvaEquivocado, "");
        Assert.Equal((TipoFactura.R1, "Error en el IVA", 100m), (iva.Tipo, iva.MotivoRectificacion, iva.Base)); // Otro documento: se empieza de nuevo
        Assert.NotEqual(b.Id, iva.Id);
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

    /// <summary>En los primeros meses, lo que se devuelve suele ser de una factura hecha con el programa de antes.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Una_factura_del_programa_anterior_se_trae_y_se_corrige(bool cobrada)
    {
        using var e = new Entorno();
        var nueva = e.Facturas.NuevaPara(e.Mar.Id) with { Lineas = [e.Linea("2", "100")] };
        void NoVale(string dice, string numero, string fecha, Factura? f = null) =>
            Assert.Contains(dice, Assert.Throws<ReglaNegocioException>(() => e.Facturas.TraerDeOtroPrograma(f ?? nueva, numero, DateOnly.Parse(fecha, System.Globalization.CultureInfo.InvariantCulture), null, cobrada)).Message, StringComparison.Ordinal);
        NoVale("Escribe el número", " ", "2026-12-10");
        NoVale("sin tildes ni comillas", "2026/Ñ1", "2026-12-10");
        NoVale("posterior a hoy", "2026/115", "2027-02-10");
        NoVale("falta el precio", "2026/115", "2026-12-10", nueva with { Lineas = [new() { Descripcion = "x", Cantidad = 1, TratamientoId = e.Tratamiento["IVA_21"] }] });
        e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100"))); // Hoy, 15/01/2027, se empieza con este programa
        e.Reloj.Poner("2027-02-10");
        NoVale("facturas desde el 15/01/2027", "2027/3", "2027-01-20");

        var f = e.Facturas.TraerDeOtroPrograma(nueva, " 2026/115 ", new DateOnly(2026, 12, 10), "%PDF-1.7 el de antes"u8.ToArray(), cobrada);
        NoVale("Ya tienes una factura", "2026/115", "2026-12-10");
        Assert.Equal((Procedencia.Importada, "2026/115", new DateOnly(2026, 12, 10), (int?)null, 212m), (f.Procedencia, f.NumSerie, f.FechaExpedicion, f.Numero, f.TotalPagar));
        Assert.Empty(e.Bd.Leer(s => s.Registros.DeFactura(f.Id))); // No se comunica
        Assert.Equal(1, e.Bd.Leer(s => s.Registros.ContarPendientes())); // Solo la de Norte
        Assert.Equal(cobrada ? 0m : 212m, e.Facturas.Resumen(f.Id)!.Pendiente);
        Assert.NotNull(e.Facturas.PdfOriginal(f.Id));
        Assert.Contains("programa anterior", e.Correcciones.Proponer(f.Id, QueHaPasado.NoDebioExistir).PorQueNo, StringComparison.Ordinal);

        // Devuelve la mitad
        var r = e.Emitir(e.Facturas.Guardar(e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.DevolucionODescuento, "Devuelve una") with { Lineas = [e.Linea("-1", "100")] }));
        Assert.Equal((-106m, "R-2027-0001"), (r.TotalPagar, r.NumSerie));
        Assert.Equal(cobrada ? (-106m, 0m) : (0m, 106m), (e.Facturas.Resumen(r.Id)!.Pendiente, e.Facturas.Resumen(f.Id)!.Pendiente)); // O se le devuelve, o debe menos
        Assert.True(e.Integridad.Comprobar().Correcto, string.Join(" ", e.Integridad.Comprobar().Problemas));
        e.Emitir(e.Borrador(e.Norte, e.Linea("1", "50"))); // Y la numeración sigue por donde iba
        Assert.NotNull(e.Bd.Leer(s => s.Facturas.PorNumero("F-2027-0002", 2027)));
    }
}

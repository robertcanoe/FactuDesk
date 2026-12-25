using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Series;
using static FactuDesk.Pruebas.Entorno;

namespace FactuDesk.Aplicacion.Pruebas;

public class FacturasPruebas
{
    [Fact]
    public void Una_factura_nueva_ya_trae_puesto_lo_habitual_de_cada_cliente()
    {
        using var e = new Entorno();
        var empresa = e.Facturas.NuevaPara(e.Norte.Id);
        Assert.Equal((15m, 1L, 30), (empresa.PorcentajeRetencion, empresa.FormaPagoId, empresa.DiasVencimiento));
        var particular = e.Facturas.NuevaPara(e.Marta.Id);
        Assert.Equal((0m, 0), (particular.PorcentajeRetencion, particular.DiasVencimiento));

        e.Clientes.Guardar(e.Norte with { FormaPagoId = 4, DiasVencimiento = 45 });
        e.Configuracion.GuardarPerfil(new PerfilFiscal { AnioInicio = 2026 });
        empresa = e.Facturas.NuevaPara(e.Norte.Id);
        Assert.Equal((7m, 4L, 45), (empresa.PorcentajeRetencion, empresa.FormaPagoId, empresa.DiasVencimiento));
    }

    [Fact]
    public void Un_borrador_a_medias_se_guarda_y_se_recupera_igual()
    {
        using var e = new Entorno();
        var f = e.Facturas.Guardar(new Factura { ClienteId = e.Norte.Id, Lineas = [new() { Descripcion = "Falta el precio", Cantidad = 2 }, new() { Descripcion = "" }] });
        var leida = e.Facturas.Obtener(f.Id)!;
        Assert.Equal((2, "Falta el precio", (decimal?)2m, (decimal?)null), (leida.Lineas.Count, leida.Lineas[0].Descripcion, leida.Lineas[0].Cantidad, leida.Lineas[0].Precio));
        Assert.Contains(e.Facturas.Revisar(leida), a => a.Texto == "Línea 1: falta el precio.");
        Assert.Equal("Estudio Norte SL", e.Facturas.Listar(new FiltroFacturas { Vista = VistaFacturas.Borradores }).Single().ClienteNombre);

        e.Facturas.Descartar(f.Id);
        Assert.Empty(e.Facturas.Listar(new FiltroFacturas { Vista = VistaFacturas.Borradores }));
        e.Facturas.RecuperarDescartada(f.Id);
        Assert.Single(e.Facturas.Listar(new FiltroFacturas { Vista = VistaFacturas.Borradores }));
    }

    [Fact]
    public void Al_emitir_queda_todo_guardado_y_se_imprime_lo_que_debe()
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Norte, e.Linea("12.5", "48", descuento: "10"), e.Linea("1", "89.95"), e.Linea("3", "14.95", "IVA_4")));
        Assert.Equal(("F-2027-0001", 707.66m, "F-2027-0001 Estudio Norte SL.pdf"), (f.NumSerie, f.TotalPagar, f.NombreArchivo));

        var d = e.Pdf.Ultimo;
        Assert.Equal(("F-2027-0001", null, 808.88m, 101.22m, 707.66m), (d.Numero, d.Marca, d.TotalFactura, d.Retencion, d.TotalPagar));
        Assert.Equal(["Trabajo|12,5|48,00|10\u00A0%|21\u00A0%|540,00", "Trabajo|1|89,95||21\u00A0%|89,95", "Trabajo|3|14,95||4\u00A0%|44,85"],
            d.Lineas.Select(l => string.Join('|', l.Descripcion, l.Cantidad, l.Precio, l.Descuento, l.Impuesto, l.Importe)));
        Assert.Equal(("Transferencia bancaria", "ES91 2100 0418 4502 0005 1332", F("2027-02-14")), (d.FormaPago, d.Iban, d.Vencimiento));
        Assert.NotNull(d.UrlQr);
        Assert.Equal(["C/ Ficticia 2", "14001 Córdoba"], d.Cliente.Direccion);
        Assert.True(d.SinValidez); // La edición de pruebas lo dice en el papel

        var guardada = e.Facturas.Obtener(f.Id)!;
        Assert.Equal((EstadoFactura.Emitida, "Trabajo; Trabajo; Trabajo", 2), (guardada.Estado, guardada.DescripcionOperacion, guardada.Impuestos.Count));
        Assert.StartsWith("%PDF F-2027-0001", System.Text.Encoding.UTF8.GetString(e.Facturas.PdfOriginal(f.Id)!), StringComparison.Ordinal);
        Assert.Throws<ReglaNegocioException>(() => e.Facturas.Guardar(guardada));
        Assert.Throws<ReglaNegocioException>(() => e.Facturas.Descartar(f.Id));
    }

    [Fact]
    public void Si_falla_el_PDF_no_se_gasta_el_numero_ni_queda_registro()
    {
        using var e = new Entorno();
        var b = e.Borrador(e.Norte, e.Linea("1", "100"));
        e.Pdf.Falla = true;
        Assert.Throws<IOException>(() => e.Emitir(b));
        Assert.Equal(EstadoFactura.Borrador, e.Facturas.Obtener(b.Id)!.Estado);
        Assert.Equal((0, "F-2027-0001"), (e.Bd.Leer(s => s.Registros.ContarPendientes()), e.Configuracion.ProximoNumero(UsoSerie.Factura)));
        e.Pdf.Falla = false;
        Assert.Equal("F-2027-0001", e.Emitir(b).NumSerie);
    }

    [Fact]
    public void No_se_emite_a_ciegas_ni_dos_veces()
    {
        using var e = new Entorno();
        var vista = e.Borrador(e.Norte, e.Linea("1", "100"));
        var cambiada = e.Facturas.Guardar(vista with { Lineas = [e.Linea("1", "999")] });
        Assert.Contains("ha cambiado desde que la viste", Assert.Throws<ReglaNegocioException>(() => e.Emitir(vista)).Message, StringComparison.Ordinal);
        Assert.Contains("otra ventana", Assert.Throws<ReglaNegocioException>(() => e.Facturas.Guardar(vista)).Message, StringComparison.Ordinal);
        e.Emitir(cambiada);
        Assert.Contains("ya está emitida", Assert.Throws<ReglaNegocioException>(() => e.Emitir(cambiada)).Message, StringComparison.Ordinal);
        Assert.Equal(1, e.Bd.Leer(s => s.Registros.ContarPendientes()));
    }

    [Fact]
    public async Task Veinte_emisiones_a_la_vez_dan_veinte_numeros_seguidos()
    {
        using var e = new Entorno();
        var borradores = Enumerable.Range(1, 20).Select(i => e.Borrador(e.Norte, e.Linea("1", i.ToString(System.Globalization.CultureInfo.InvariantCulture)))).ToList();
        var numeros = await Task.WhenAll(borradores.Select(b => Task.Run(() => e.Emitir(b).NumSerie)));
        Assert.Equal(Enumerable.Range(1, 20).Select(i => $"F-2027-{i:0000}"), numeros.Order(StringComparer.Ordinal));
        Assert.True(e.Integridad.Comprobar().Correcto);
    }

    [Fact]
    public void Dice_por_que_no_se_puede_emitir()
    {
        using var e = new Entorno();
        var b = e.Borrador(e.Norte, e.Linea("1", "100"));
        e.FiscalSimple.Impedimento = "Falta el certificado.";
        Assert.Equal((NivelAviso.Impide, "Falta el certificado."), (e.Facturas.Revisar(b)[0].Nivel, e.Facturas.Revisar(b)[0].Texto));
        Assert.Throws<ReglaNegocioException>(() => e.Emitir(b));
        e.FiscalSimple.Impedimento = null;

        e.Configuracion.GuardarPerfil(new PerfilFiscal { RegimenIva = RegimenIva.NoCubierto });
        Assert.Contains("régimen especial", Assert.Throws<ReglaNegocioException>(() => e.Emitir(b)).Message, StringComparison.Ordinal);
        e.Configuracion.GuardarPerfil(new PerfilFiscal());

        e.Configuracion.Cambiar(p => p.ConciliacionDesde = F("2027-01-10"));
        Assert.Contains("restaurado una copia", Assert.Throws<ReglaNegocioException>(() => e.Emitir(b)).Message, StringComparison.Ordinal);
        e.Configuracion.Cambiar(p => p.ConciliacionDesde = null);

        Assert.Equal([NivelAviso.Correcto, NivelAviso.Correcto], e.Facturas.Revisar(b).Select(a => a.Nivel));
        e.Emitir(b);
    }

    [Fact]
    public void Si_el_reloj_va_hacia_atras_se_explica()
    {
        using var e = new Entorno();
        e.Emitir("2027-01-20", e.Norte, [e.Linea("1", "100")]);
        e.Reloj.Poner("2027-01-19");
        Assert.Contains("Comprueba la fecha de tu ordenador", Assert.Throws<ReglaNegocioException>(() => e.Emitir(e.Borrador(e.Norte, e.Linea("1", "1")))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Un_borrador_de_diciembre_emitido_en_enero_lleva_el_numero_del_anio_nuevo()
    {
        using var e = new Entorno();
        var obra = e.Configuracion.CrearSerie(UsoSerie.Factura, "OBRA", 1);
        e.Emitir("2027-12-30", e.Norte, [e.Linea("1", "100")]);
        var normal = e.Borrador(e.Norte, e.Linea("1", "100"));
        var conSerie = e.Facturas.Guardar(e.Facturas.NuevaPara(e.Norte.Id) with { SerieId = obra.Id, Lineas = [e.Linea("1", "100")] });
        e.Reloj.Poner("2028-01-03");
        Assert.Equal("F-2028-0001", e.Configuracion.ProximoNumero(UsoSerie.Factura));
        Assert.Equal("F-2028-0001", e.Emitir(normal).NumSerie);
        Assert.Equal("OBRA-2028-0001", e.Emitir(conSerie).NumSerie);
        Assert.Equal("F-2028-0002", e.Emitir(e.Borrador(e.Norte, e.Linea("1", "1"))).NumSerie);
    }

    [Fact]
    public void Continua_la_numeracion_de_otro_programa_y_despues_no_se_puede_cambiar()
    {
        using var e = new Entorno(conDatos: false);
        e.Configuracion.GuardarEmisor(Ana);
        e.Configuracion.PrepararNumeracion("f", 14);
        Assert.Equal("F-2027-0015", e.Configuracion.ProximoNumero(UsoSerie.Factura));
        e.Configuracion.PrepararNumeracion("A", 20); // Aún sin facturas: se puede corregir
        Assert.Equal("A-2027-0021", e.Configuracion.ProximoNumero(UsoSerie.Factura));
        var c = e.Clientes.Guardar(new Dominio.Clientes.Cliente { Nombre = "Uno SL", IdNumero = "B12345674", Direccion = "x", CodigoPostal = "14001", Localidad = "Córdoba" }).Cliente;
        var iva = e.Configuracion.Tratamientos()[0].Id;
        var f = e.Facturas.Guardar(e.Facturas.NuevaPara(c.Id) with { Lineas = [new() { Descripcion = "x", Cantidad = 1, Precio = 1, TratamientoId = iva }] });
        Assert.Equal("A-2027-0021", e.Emitir(f).NumSerie);
        Assert.Throws<ReglaNegocioException>(() => e.Configuracion.PrepararNumeracion("A", 30));
    }

    [Fact]
    public void Dos_numeraciones_nunca_pueden_dar_el_mismo_numero()
    {
        using var e = new Entorno(conDatos: false);
        e.Configuracion.PrepararNumeracion("R", 0); // Usa «R» para sus facturas normales
        Assert.Equal(("R-2027-0001", "RR-2027-0001"), (e.Configuracion.ProximoNumero(UsoSerie.Factura), e.Configuracion.ProximoNumero(UsoSerie.Rectificativa)));
        Assert.Throws<ReglaNegocioException>(() => e.Configuracion.CrearSerie(UsoSerie.Factura, "P", 1));
        Assert.Throws<ReglaNegocioException>(() => e.Configuracion.CrearSerie(UsoSerie.Factura, "F=", 1));
    }

    [Fact]
    public void Cambiar_la_ficha_del_cliente_o_mis_datos_no_toca_lo_emitido()
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        e.Clientes.Guardar(e.Norte with { Nombre = "Otro Nombre SL", Direccion = "C/ Nueva 1" });
        e.Configuracion.GuardarEmisor(Ana with { Direccion = "C/ Mudanza 2" });
        var guardada = e.Facturas.Obtener(f.Id)!;
        Assert.Equal(("Estudio Norte SL", "C/ Ficticia 2"), (guardada.Cliente!.Nombre, guardada.Cliente.Direccion));
        e.Facturas.Duplicado(f.Id);
        Assert.Equal(("DUPLICADO", "F-2027-0001", "C/ Inventada 1"), (e.Pdf.Ultimo.Marca, e.Pdf.Ultimo.Numero, e.Pdf.Ultimo.Emisor.Direccion[0]));
        Assert.NotNull(e.Pdf.Ultimo.UrlQr);
        Assert.True(e.Integridad.Comprobar().Correcto);
    }

    [Fact]
    public void La_vista_previa_no_lleva_ni_numero_ni_QR()
    {
        using var e = new Entorno();
        e.Facturas.VistaPrevia(e.Facturas.NuevaPara(e.Marta.Id) with { Lineas = [e.Linea("1", "10")] });
        Assert.Equal((null, null, "BORRADOR", 12.10m), (e.Pdf.Ultimo.Numero, e.Pdf.Ultimo.UrlQr, e.Pdf.Ultimo.Marca, e.Pdf.Ultimo.TotalPagar));
    }

    [Fact]
    public void Hacer_otra_igual_copia_las_lineas_con_la_retencion_de_hoy()
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Norte, e.Linea("2", "50", descripcion: "Mantenimiento")));
        e.Configuracion.GuardarPerfil(new PerfilFiscal { AnioInicio = 2027 });
        var copia = e.Facturas.Duplicar(f.Id);
        Assert.Equal((0L, f.Id, "Mantenimiento", 7m, 114m), (copia.Id, copia.CopiadaDeId, copia.Lineas[0].Descripcion, copia.PorcentajeRetencion, copia.TotalPagar));
        Assert.Equal("F-2027-0002", e.Emitir(e.Facturas.Guardar(copia)).NumSerie);
    }

    [Theory]
    [InlineData("0001", 1)]
    [InlineData("norte", 1)]
    [InlineData("b12345674", 1)]
    [InlineData("SEÑALIZACION", 1)]
    [InlineData("302,50", 1)]
    [InlineData("302,50 €", 1)]
    [InlineData("%", 0)]
    [InlineData("nada", 0)]
    [InlineData("", 2)]
    public void Se_busca_por_numero_cliente_NIF_concepto_o_importe(string texto, int esperadas)
    {
        using var e = new Entorno();
        e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100", descripcion: "Señalización de obra")));
        e.Emitir(e.Borrador(e.Marta, e.Linea("1", "250")));
        Assert.Equal(esperadas, e.Facturas.Listar(new FiltroFacturas { Texto = texto }).Count);
    }

    [Fact]
    public void Se_filtra_por_cliente_fechas_e_importe_y_se_ordena()
    {
        using var e = new Entorno();
        e.Emitir("2027-01-12", e.Norte, [e.Linea("1", "100")]);
        e.Emitir("2027-02-12", e.Marta, [e.Linea("1", "300")]);
        e.Emitir("2027-03-12", e.Norte, [e.Linea("1", "200")]);
        string Numeros(FiltroFacturas f) => string.Join(' ', e.Facturas.Listar(f).Select(x => x.NumSerie![^1]));
        Assert.Equal("3 2 1", Numeros(new()));
        Assert.Equal("1 2 3", Numeros(new() { Ascendente = true }));
        Assert.Equal("2 3 1", Numeros(new() { Orden = OrdenFacturas.Total }));
        Assert.Equal("3 1", Numeros(new() { ClienteId = e.Norte.Id }));
        Assert.Equal("2", Numeros(new() { Desde = F("2027-02-01"), Hasta = F("2027-02-28") }));
        Assert.Equal("2", Numeros(new() { ImporteMinimo = 300 }));
        Assert.Equal("", Numeros(new() { Anio = 2026 }));
    }

    /// <summary>En enero no puede parecer que nadie debe nada solo porque las facturas son de diciembre.</summary>
    [Fact]
    public void Lo_que_se_debe_sale_sea_del_anio_que_sea()
    {
        using var e = new Entorno();
        e.Reloj.Poner("2026-12-10");
        e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        e.Cobrar(e.Emitir(e.Borrador(e.Marta, e.Linea("1", "50"))).Id, "2026-12-10", "60.50");
        e.Reloj.Poner("2027-02-20");
        e.Emitir(e.Borrador(e.Marta, e.Linea("1", "10")));
        int Hay(VistaFacturas vista, int? anio) => e.Facturas.Listar(new() { Vista = vista, Anio = anio }).Count;
        Assert.Equal((2, 1), (Hay(VistaFacturas.Pendientes, 2027), Hay(VistaFacturas.Vencidas, 2027)));
        Assert.Equal((1, 0, 1), (Hay(VistaFacturas.Todas, 2027), Hay(VistaFacturas.Cobradas, 2027), Hay(VistaFacturas.Cobradas, 2026)));
        Assert.Equal(new RecuentoFacturas(1, 2, 1, 0, 0, 0, 2), e.Facturas.Contar(new() { Anio = 2027 }));
        Assert.Equal(new RecuentoFacturas(1, 2, 1, 0, 0, 0, 1), e.Facturas.Contar(new() { Anio = 2027, Vista = VistaFacturas.Cobradas }));
        Assert.Equal(new RecuentoFacturas(3, 2, 1, 0, 1, 0, 0), e.Facturas.Contar(new()));
        Assert.Equal("Pendientes de cobro", e.Informes.Facturas(new() { Anio = 2027, Vista = VistaFacturas.Pendientes }).Periodo);
    }

    [Fact]
    public void La_nota_interna_se_puede_cambiar_y_no_se_imprime()
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        e.Facturas.CambiarNota(f.Id, " Llamar el lunes ");
        Assert.Equal("Llamar el lunes", e.Facturas.Obtener(f.Id)!.NotaInterna);
        Assert.True(e.Integridad.Comprobar().Correcto);
    }

    [Fact]
    public void El_nombre_del_PDF_vale_en_Windows()
    {
        using var e = new Entorno();
        var c = e.Clientes.Guardar(new Dominio.Clientes.Cliente { Nombre = "Bar \"La/Plaza\": <menús> S.L.", IdNumero = "B12345674", Direccion = "x", CodigoPostal = "14001", Localidad = "Córdoba" }).Cliente;
        Assert.Equal("F-2027-0001 Bar La-Plaza menús S.L.pdf", e.Emitir(e.Borrador(c, e.Linea("1", "1"))).NombreArchivo);
    }
}

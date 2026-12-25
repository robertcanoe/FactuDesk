using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Infraestructura.Pdf;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

namespace FactuDesk.Infraestructura.Pruebas;

public class PdfPruebas
{
    private const string Url = "https://prewww2.aeat.es/wlpl/TIKE-CONT/ValidarQR?nif=89890001K&numserie=F-2027-0001&fecha=15-01-2027&importe=808.88";
    private static readonly GeneradorPdf Generador = new();

    internal static DocumentoImprimible Ejemplo(int lineas = 3, string? url = Url) => new()
    {
        Numero = url is null ? null : "F-2027-0001", Marca = url is null ? "BORRADOR" : null, Fecha = new DateOnly(2027, 1, 15), FechaOperacion = new DateOnly(2027, 1, 12), Vencimiento = new DateOnly(2027, 2, 14), UrlQr = url,
        Emisor = new Parte { Nombre = "Ana Ejemplo Ficticio", NombreComercial = "Estudio Ana", Identificacion = "NIF 89890001K", Direccion = ["C/ Inventada 1", "14001 Córdoba"], Contacto = ["600 000 000", "ana@ejemplo.example"] },
        Cliente = new Parte { Nombre = "Cliente Ficticio SL", Identificacion = "NIF B12345674", Direccion = ["Avenida de la Imaginación 25, 3.º B", "14002 Córdoba"] },
        Lineas = [.. Enumerable.Range(1, lineas).Select(i => i % 3 == 0 && i > 3
            ? new LineaImprimible { Descripcion = $"Incluye materiales y desplazamiento (parte {i})", SoloTexto = true }
            : new LineaImprimible { Descripcion = $"Diseño web, fase {i}: maquetación, revisión de textos y publicación en el servidor del cliente", Cantidad = "12,5\u00A0h", Precio = "48,00", Descuento = "10\u00A0%", Impuesto = "21\u00A0%", Importe = "540,00" })],
        Impuestos = [new("IVA 21\u00A0%", 629.95m, 132.29m, null, 0), new("IVA 4\u00A0%", 44.85m, 1.79m, null, 0)], Base = 674.80m, TotalFactura = 808.88m, PorcentajeRetencion = 15, BaseRetencion = 674.80m, Retencion = 101.22m,
        TotalPagar = 707.66m, FormaPago = "Transferencia bancaria", Iban = "ES91 2100 0418 4502 0005 1332", Observaciones = "Gracias por confiar en mí.",
        TextoPie = Dominio.Emisor.TextoAlPie.Proponer("Ana Ejemplo Ficticio", "ana@ejemplo.example", tieneLocal: false),
    };

    internal static string Texto(byte[] pdf, int pagina = 1)
    {
        using var d = PdfDocument.Open(pdf);
        return ContentOrderTextExtractor.GetText(d.GetPage(pagina)).Replace('\u00A0', ' ');
    }

    /// <summary>Lee el QR como lo haría un móvil y mide su lado en milímetros.</summary>
    internal static (string Texto, double Lado, double X, double Y) LeerQr(PaginaDibujada p, double ppp)
    {
        var luz = new RGBLuminanceSource(p.Bgra, p.Ancho, p.Alto, RGBLuminanceSource.BitmapFormat.BGRA32);
        var r = new QRCodeReader().decode(new BinaryBitmap(new HybridBinarizer(luz)), new Dictionary<DecodeHintType, object> { [DecodeHintType.TRY_HARDER] = true });
        Assert.NotNull(r);

        // Se mide el cuadro negro exterior: los tres centros están a 3,5 módulos del borde.
        var puntos = r.ResultPoints;
        var entreCentros = Math.Sqrt(Math.Pow(puntos[1].X - puntos[2].X, 2) + Math.Pow(puntos[1].Y - puntos[2].Y, 2));
        int izquierda = (int)puntos[1].X, arriba = (int)puntos[1].Y;
        bool Negro(int x, int y) => p.Bgra[((y * p.Ancho) + x) * 4] < 128;
        int borde = izquierda, blancos = 0;
        for (var x = izquierda; x > 0 && blancos < entreCentros / 8; x--) if (Negro(x, arriba)) (borde, blancos) = (x, 0); else blancos++;
        var lado = entreCentros + (2 * (izquierda - borde));
        return (r.Text, lado / ppp * 25.4, borde / ppp * 25.4, (arriba - (izquierda - borde)) / ppp * 25.4);
    }

    private static void Guardar(string nombre, byte[] pdf)
    {
        if (Environment.GetEnvironmentVariable("CAPTURAS") is { Length: > 0 } carpeta) File.WriteAllBytes(Path.Combine(carpeta, nombre), pdf);
    }

    [Fact]
    public void La_factura_lleva_todo_lo_obligatorio()
    {
        var pdf = Generador.Generar(Ejemplo());
        Guardar("factura.pdf", pdf);
        var texto = Texto(pdf);
        foreach (var obligatorio in (string[])["Factura", "F-2027-0001", "15/01/2027", "12/01/2027", "Ana Ejemplo Ficticio", "NIF 89890001K", "C/ Inventada 1", "14001 Córdoba", "Cliente Ficticio SL", "NIF B12345674",
                     "Avenida de la Imaginación 25", "12,5 h", "48,00", "10 %", "540,00", "IVA 21 % de 629,95 €", "132,29 €", "IVA 4 % de 44,85 €", "1,79 €", "808,88 €", "Retención IRPF 15 %", "−101,22 €", "Total a pagar", "707,66 €",
                     "QR tributario:", "VERI*FACTU", "ES91 2100 0418 4502 0005 1332", "14/02/2027", "hojas de quejas", "Página 1 de 1"])
            Assert.Contains(obligatorio, texto, StringComparison.Ordinal);
    }

    [Fact]
    public void El_QR_se_lee_mide_35_mm_y_esta_arriba_antes_del_contenido()
    {
        using var pdf = new PdfAbierto(Generador.Generar(Ejemplo()));
        Assert.InRange(pdf.Medida(0).Ancho, 594.5, 596); // A4
        Assert.InRange(pdf.Medida(0).Alto, 841.5, 843);
        var qr = LeerQr(pdf.Dibujar(0, 200), 200);
        Assert.Equal(Url, qr.Texto);
        Assert.InRange(qr.Lado, 34.5, 35.5);
        Assert.InRange(qr.X + (qr.Lado / 2), 103, 107); // Centrado en los 210 mm
        Assert.InRange(qr.Y, 10, 30);
    }

    /// <summary>Los dos textos del QR, «siempre iguales o superiores a los del resto de datos de la factura» (documento técnico del QR de la AEAT).</summary>
    [Fact]
    public void Los_textos_del_QR_son_tan_grandes_como_los_datos_mas_grandes()
    {
        using var d = PdfDocument.Open(Generador.Generar(Ejemplo()));
        var palabras = d.GetPage(1).GetWords().ToList();
        double Cuerpo(string palabra) => palabras.Where(p => p.Text == palabra).Max(p => p.Letters[0].PointSize);
        var datos = ((string[])["F-2027-0001", "15/01/2027", "Ficticio", "89890001K", "B12345674", "707,66"]).Max(Cuerpo); // Número, fecha, nombres, NIF y total
        Assert.All((string[])["QR", "tributario:", "VERI*FACTU"], t => Assert.InRange(Cuerpo(t), datos, 40));
    }

    [Fact]
    public void Una_factura_larga_repite_la_cabecera_y_lleva_un_solo_QR()
    {
        var contenido = Generador.Generar(Ejemplo(60));
        Guardar("larga.pdf", contenido);
        using var pdf = new PdfAbierto(contenido);
        Assert.InRange(pdf.Paginas, 3, 6);
        for (var i = 2; i <= pdf.Paginas; i++)
        {
            var texto = Texto(contenido, i);
            Assert.DoesNotContain("QR tributario", texto, StringComparison.Ordinal);
            Assert.Contains("Factura F-2027-0001", texto, StringComparison.Ordinal);
            Assert.Contains($"Página {i} de {pdf.Paginas}", texto, StringComparison.Ordinal);
        }

        Assert.Contains("Importe", Texto(contenido, 2), StringComparison.Ordinal);
        Assert.Contains("707,66 €", Texto(contenido, pdf.Paginas), StringComparison.Ordinal);
    }

    [Fact]
    public void El_borrador_no_parece_una_factura()
    {
        var pdf = Generador.Generar(Ejemplo(url: null));
        Guardar("borrador.pdf", pdf);
        var texto = Texto(pdf);
        Assert.Contains("BORRADOR", texto, StringComparison.Ordinal);
        Assert.Contains("VALIDEZ FISCAL", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("QR tributario", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("F-2027", texto, StringComparison.Ordinal);
    }

    [Fact]
    public void Un_presupuesto_no_lleva_QR_ni_la_palabra_factura()
    {
        var pdf = Generador.Generar(Ejemplo(url: null) with { Clase = ClaseImprimible.Presupuesto, Numero = "P-2027-0008", Marca = null, Titulo = "Reforma de la cocina", ValidoHasta = new DateOnly(2027, 2, 14), Vencimiento = null, FormaPago = null, Iban = null, FechaOperacion = null });
        Guardar("presupuesto.pdf", pdf);
        var texto = Texto(pdf);
        Assert.Contains("Válido hasta: 14/02/2027", texto, StringComparison.Ordinal);
        Assert.Contains("Reforma de la cocina", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("QR", texto, StringComparison.Ordinal);
        Assert.DoesNotContain("Factura", texto, StringComparison.Ordinal);
    }

    [Fact]
    public void Las_rectificativas_dicen_que_corrigen_y_las_de_prueba_que_no_valen()
    {
        var pdf = Generador.Generar(Ejemplo() with { Clase = ClaseImprimible.FacturaRectificativa, Numero = "R-2027-0001", Rectifica = "Rectifica la factura F-2027-0001 del 15/01/2027. Motivo: descuento.", SinValidez = true, Menciones = ["Inversión del sujeto pasivo"], Suplidos = 45.30m });
        Guardar("rectificativa.pdf", pdf);
        var texto = Texto(pdf);
        Assert.Contains("Factura rectificativa", texto, StringComparison.Ordinal);
        Assert.Contains("Rectifica la factura F-2027-0001 del 15/01/2027", texto, StringComparison.Ordinal);
        Assert.Contains("Inversión del sujeto pasivo", texto, StringComparison.Ordinal);
        Assert.Contains("DOCUMENTO DE PRUEBA", texto, StringComparison.Ordinal);
        Assert.Contains("45,30 €", texto, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(new byte[] { 1, 2, 3 })]
    [InlineData(null)]
    public void Un_logotipo_que_falta_o_esta_danado_no_impide_facturar(byte[]? logo) =>
        Assert.Contains("Estudio Ana", Texto(Generador.Generar(Ejemplo() with { Logo = logo })), StringComparison.Ordinal);

    [Fact]
    public void La_hoja_de_recuperacion_se_puede_leer()
    {
        var pdf = Generador.Generar(HojaRecuperacion.Redactar("Ana Ejemplo Ficticio", "ABCDE-FGHJK-LMNPQ-RSTUV-WXYZ2", new DateOnly(2027, 1, 15), 1));
        Guardar("hoja.pdf", pdf);
        foreach (var grupo in (string[])["ABCDE", "FGHJK", "LMNPQ", "RSTUV", "WXYZ2", "Ejemplar 1 de 2", "Recuperar mis datos de una copia"]) Assert.Contains(grupo, Texto(pdf), StringComparison.Ordinal);
    }

    [Fact]
    public void Un_archivo_que_no_es_PDF_se_explica()
    {
        Assert.Throws<PdfDanadoException>(() => new PdfAbierto([1, 2, 3, 4]));
        var cerrado = new PdfAbierto(Generador.Generar(Ejemplo()));
        cerrado.Dispose();
        cerrado.Dispose();
        Assert.Throws<ObjectDisposedException>(() => cerrado.Dibujar(0, 50));
    }

    [Fact]
    public async Task Se_puede_generar_y_ver_desde_varios_hilos()
    {
        var leidos = await Task.WhenAll(Enumerable.Range(1, 8).Select(i => Task.Run(() =>
        {
            using var pdf = new PdfAbierto(Generador.Generar(Ejemplo(url: Url + i)));
            return LeerQr(pdf.Dibujar(0, 150), 150).Texto;
        })));
        Assert.Equal(Enumerable.Range(1, 8).Select(i => Url + i), leidos);
    }
}

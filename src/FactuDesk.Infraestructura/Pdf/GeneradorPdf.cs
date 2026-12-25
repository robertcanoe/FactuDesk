using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio.Impuestos;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace FactuDesk.Infraestructura.Pdf;

/// <summary>
/// Plantilla A4-2. La factura guarda con qué plantilla se hizo y su PDF no se vuelve a generar nunca: cambiar el diseño exige otra versión.
/// Contenido obligatorio en docs/LEGAL_REQUIREMENTS.md §8 y del QR en §6.4.
/// </summary>
public sealed class GeneradorPdf : IGeneradorPdf
{
    /// <summary>La AEAT exige entre 30 y 40 mm.</summary>
    public const float LadoQr = 35;

    private const float MargenQr = 6;
    private const float Cuerpo = 9;
    private const float Pie = 8;

    /// <summary>«QR tributario:» y «VERI*FACTU». La AEAT los pide «siempre iguales o superiores» al resto de los datos: el número y el total van a 12.</summary>
    private const float TextoQr = 12;
    private static readonly Color Tinta = Color.FromHex("#1B2430");
    private static readonly Color Suave = Color.FromHex("#55606E");
    private static readonly Color Acento = Color.FromHex("#1F5FA6");
    private static readonly Color Linea = Color.FromHex("#D3DAE1");
    private static readonly Color Fondo = Color.FromHex("#F1F5F9");

    static GeneradorPdf()
    {
        // Licencia comunitaria: gratuita para particulares y empresas con menos de un millón de dólares de ingresos al año.
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.UseSystemFonts = false; // El PDF sale igual en cualquier ordenador
        QuestPDF.Settings.ThrowOnMissingTextGlyphs = false;
    }

    public byte[] Generar(DocumentoImprimible documento)
    {
        ArgumentNullException.ThrowIfNull(documento);
        return Document.Create(d => d.Page(p => Pagina(p, documento)))
            .WithMetadata(new DocumentMetadata { Title = $"{documento.NombreClase} {documento.Numero}".Trim(), Author = documento.Emisor.Nombre, Subject = documento.Cliente.Nombre, Language = "es-ES", Creator = "FactuDesk", Producer = "FactuDesk" })
            .WithSettings(Ajustes).GeneratePdf();
    }

    public byte[] Generar(HojaImprimible hoja) => Generar([hoja]);

    public byte[] Generar(IReadOnlyList<HojaImprimible> hojas)
    {
        ArgumentNullException.ThrowIfNull(hojas);
        return Document.Create(d =>
        {
            foreach (var hoja in hojas) d.Page(p =>
            {
                Formato(p, 10.5f);
                p.Content().Column(c =>
                {
                    c.Spacing(11);
                    c.Item().Text(hoja.Titulo).FontSize(17).Bold();
                    if (hoja.Subtitulo is not null) c.Item().Text(hoja.Subtitulo).FontColor(Suave);
                    foreach (var b in hoja.Bloques) Bloque(c.Item(), b);
                    if (hoja.Pie is not null) c.Item().Text(hoja.Pie).FontSize(Pie).FontColor(Suave);
                });
                NumeroDePagina(p.Footer());
            });
        }).WithMetadata(new DocumentMetadata { Title = hojas[0].Titulo, Language = "es-ES", Creator = "FactuDesk", Producer = "FactuDesk" }).WithSettings(Ajustes).GeneratePdf();
    }

    /// <summary>PDF/A: pensado para conservarse durante años y abrirse igual.</summary>
    private static DocumentSettings Ajustes => new() { PDFA_Conformance = PDFA_Conformance.PDFA_3B, ImageRasterDpi = 300, ImageCompressionQuality = ImageCompressionQuality.VeryHigh };

    private static void Formato(PageDescriptor p, float letra)
    {
        p.Size(PageSizes.A4);
        p.MarginHorizontal(18, Unit.Millimetre);
        p.MarginVertical(14, Unit.Millimetre);
        p.PageColor(Colors.White);
        p.DefaultTextStyle(t => t.FontFamily("Lato").FontSize(letra).FontColor(Tinta).LineHeight(1.25f).EnableFontFeature(FontFeatures.TabularFigures));
    }

    private static void Bloque(IContainer c, BloqueHoja b)
    {
        switch (b.Estilo)
        {
            case EstiloBloque.Clave:
                c.Border(1.5f).BorderColor(Acento).Background(Fondo).Padding(14).Column(k =>
                {
                    k.Item().AlignCenter().Text(b.Titulo ?? "").FontColor(Suave);
                    k.Item().PaddingTop(6).AlignCenter().Text(b.Texto).FontSize(19).Bold().LetterSpacing(0.08f);
                });
                break;
            case EstiloBloque.Aviso:
                c.BorderLeft(3).BorderColor(Acento).Background(Fondo).Padding(9).Column(k =>
                {
                    if (b.Titulo is not null) k.Item().Text(b.Titulo).Bold();
                    k.Item().Text(b.Texto);
                });
                break;
            default:
                c.Column(k =>
                {
                    if (b.Titulo is not null) k.Item().Text(b.Titulo).Bold();
                    k.Item().PaddingTop(b.Titulo is null ? 0 : 2).Text(b.Texto);
                });
                break;
        }
    }

    private static void Pagina(PageDescriptor p, DocumentoImprimible d)
    {
        Formato(p, Cuerpo);
        // Estas medidas, comprobadas a la vista, la dejan centrada en la página.
        if (MarcaDeAgua(d) is { } marca)
            p.Background().PaddingTop(385).Unconstrained().Rotate(-50).Width(560).Text(marca).AlignCenter().FontSize(44).Bold().FontColor(Color.FromHex("#E9EDF1"));

        p.Header().Column(c =>
        {
            c.Item().ShowOnce().Element(x => Cabecera(x, d));
            c.Item().SkipOnce().PaddingBottom(8).BorderBottom(0.75f).BorderColor(Linea).PaddingBottom(4).Row(r =>
            {
                r.RelativeItem().Text($"{d.NombreClase} {d.Numero ?? "sin número"}").Bold();
                r.RelativeItem().AlignRight().Text(d.Emisor.Nombre).FontColor(Suave);
            });
        });

        p.Content().Column(c =>
        {
            c.Item().PaddingTop(10).Element(x => Partes(x, d));
            if (d.Rectifica is not null) c.Item().PaddingTop(10).Background(Fondo).BorderLeft(3).BorderColor(Acento).Padding(7).Text(d.Rectifica);
            if (!string.IsNullOrWhiteSpace(d.Titulo)) c.Item().PaddingTop(12).Text(d.Titulo).FontSize(12).Bold();
            c.Item().PaddingTop(12).Element(x => Conceptos(x, d));
            // Los totales, las condiciones y el pie van juntos: si no caben, pasan los tres a la página siguiente.
            c.Item().PreventPageBreak().Column(k =>
            {
                k.Item().PaddingTop(10).Element(x => Totales(x, d));
                k.Item().PaddingTop(12).Element(x => Condiciones(x, d));
                if (!string.IsNullOrWhiteSpace(d.TextoPie)) k.Item().ExtendVertical().AlignBottom().PaddingTop(14).BorderTop(0.75f).BorderColor(Linea).PaddingTop(5).Text(d.TextoPie).FontSize(Pie).FontColor(Suave);
            });
        });
        NumeroDePagina(p.Footer());
    }

    private static string? MarcaDeAgua(DocumentoImprimible d) =>
        d.Marca == "BORRADOR" ? (d.EsPresupuesto ? "BORRADOR" : "BORRADOR\nSIN VALIDEZ FISCAL") : d.SinValidez ? "DOCUMENTO DE PRUEBA\nSIN VALIDEZ" : null;

    private static void NumeroDePagina(IContainer c) => c.PaddingTop(6).AlignCenter().Text(t =>
    {
        t.DefaultTextStyle(s => s.FontSize(Pie).FontColor(Suave));
        t.Span("Página ");
        t.CurrentPageNumber();
        t.Span(" de ");
        t.TotalPages();
    });

    /// <summary>Logotipo, QR centrado y datos del documento. El QR va al principio, antes del contenido y solo en la primera página.</summary>
    private static void Cabecera(IContainer c, DocumentoImprimible d) => c.Row(r =>
    {
        r.RelativeItem().AlignMiddle().Element(x =>
        {
            if (Logo(d.Logo) is { } logo) x.MaxHeight(26, Unit.Millimetre).MaxWidth(56, Unit.Millimetre).Image(logo).FitArea();
            else x.Text(d.Emisor.NombreComercial ?? d.Emisor.Nombre).FontSize(15).Bold().FontColor(Acento);
        });
        if (!d.EsPresupuesto) r.ConstantItem(LadoQr + (2 * MargenQr), Unit.Millimetre).Element(x => Qr(x, d));
        r.RelativeItem().AlignMiddle().AlignRight().Column(k =>
        {
            k.Item().AlignRight().Text(d.NombreClase).FontSize(d.Clase == ClaseImprimible.FacturaRectificativa ? 14 : 18).Bold();
            if (d.Marca == "DUPLICADO") k.Item().AlignRight().Text("Duplicado").FontSize(12).Bold().FontColor(Acento);
            if (d.Numero is not null) k.Item().AlignRight().Text(d.Numero).FontSize(12).Bold();
            k.Item().Height(4);
            Dato(k, "Fecha", Aplicacion.Documentos.Formato.Fecha(d.Fecha));
            if (d.FechaOperacion is { } operacion) Dato(k, "Fecha de la operación", Aplicacion.Documentos.Formato.Fecha(operacion));
            if (d.ValidoHasta is { } valido) Dato(k, "Válido hasta", Aplicacion.Documentos.Formato.Fecha(valido));
        });
    });

    private static void Dato(ColumnDescriptor k, string nombre, string valor) => k.Item().AlignRight().Text(t =>
    {
        t.Span(nombre + ": ").FontColor(Suave);
        t.Span(valor).SemiBold();
    });

    private static void Qr(IContainer c, DocumentoImprimible d) => c.PaddingHorizontal(MargenQr, Unit.Millimetre).Column(k =>
    {
        if (d.UrlQr is null)
        {
            k.Item().PaddingVertical(5, Unit.Millimetre).Width(LadoQr, Unit.Millimetre).Height(LadoQr, Unit.Millimetre).Border(0.75f).BorderColor(Linea).AlignCenter().AlignMiddle()
                .Text(d.Marca == "BORRADOR" ? "Aquí irá\nel código QR" : "").AlignCenter().FontColor(Suave);
            return;
        }

        k.Item().PaddingBottom(2, Unit.Millimetre).AlignCenter().Text("QR tributario:").FontSize(TextoQr);
        k.Item().Width(LadoQr, Unit.Millimetre).Height(LadoQr, Unit.Millimetre).Svg(CodigoQr.Svg(d.UrlQr));
        k.Item().PaddingTop(2, Unit.Millimetre).AlignCenter().Text("VERI*FACTU").FontSize(TextoQr).Bold();
    });

    private static Image? Logo(byte[]? contenido)
    {
        if (contenido is not { Length: > 0 }) return null;
        try
        {
            return Image.FromBinaryData(contenido);
        }
        catch (Exception e) when (e is QuestPDF.Drawing.Exceptions.DocumentComposeException or ArgumentException)
        {
            return null; // Un logotipo dañado no puede impedir facturar
        }
    }

    private static void Partes(IContainer c, DocumentoImprimible d) => c.Row(r =>
    {
        r.RelativeItem().Element(x => Parte(x, "De", d.Emisor));
        r.ConstantItem(16);
        r.RelativeItem().Background(Fondo).Padding(8).Element(x => Parte(x, "Para", d.Cliente));
    });

    private static void Parte(IContainer c, string titulo, Parte p) => c.Column(k =>
    {
        k.Item().Text(titulo).FontSize(Pie).FontColor(Suave);
        if (p.NombreComercial is not null) k.Item().Text(p.NombreComercial).SemiBold();
        k.Item().Text(p.Nombre).FontSize(10.5f).Bold();
        if (p.Identificacion is not null) k.Item().Text(p.Identificacion);
        foreach (var linea in p.Direccion) k.Item().Text(linea);
        if (p.Contacto.Count > 0) k.Item().PaddingTop(2).Text(string.Join(" · ", p.Contacto)).FontColor(Suave);
    });

    private static void Conceptos(IContainer c, DocumentoImprimible d)
    {
        var conDescuento = d.Lineas.Any(l => l.Descuento.Length > 0);
        c.Table(t =>
        {
            t.ColumnsDefinition(k =>
            {
                k.RelativeColumn();
                k.ConstantColumn(52);
                k.ConstantColumn(62);
                if (conDescuento) k.ConstantColumn(44);
                k.ConstantColumn(62);
                k.ConstantColumn(66);
            });
            t.Header(h =>
            {
                static IContainer Titulo(IContainer x) => x.BorderBottom(1).BorderColor(Acento).PaddingVertical(4).PaddingHorizontal(3).DefaultTextStyle(s => s.SemiBold().FontColor(Acento));
                h.Cell().Element(Titulo).Text("Concepto");
                h.Cell().Element(Titulo).AlignRight().Text("Cantidad");
                h.Cell().Element(Titulo).AlignRight().Text("Precio");
                if (conDescuento) h.Cell().Element(Titulo).AlignRight().Text("Dto.");
                h.Cell().Element(Titulo).AlignRight().Text("IVA");
                h.Cell().Element(Titulo).AlignRight().Text("Importe");
            });

            static IContainer Celda(IContainer x) => x.BorderBottom(0.5f).BorderColor(Linea).PaddingVertical(4.5f).PaddingHorizontal(3);
            foreach (var l in d.Lineas)
            {
                if (l.SoloTexto)
                {
                    t.Cell().ColumnSpan(conDescuento ? 6u : 5u).Element(Celda).Text(l.Descripcion).FontColor(Suave);
                    continue;
                }

                t.Cell().Element(Celda).Text(l.Descripcion);
                t.Cell().Element(Celda).AlignRight().Text(l.Cantidad);
                t.Cell().Element(Celda).AlignRight().Text(l.Precio);
                if (conDescuento) t.Cell().Element(Celda).AlignRight().Text(l.Descuento);
                t.Cell().Element(Celda).AlignRight().Text(l.Impuesto);
                t.Cell().Element(Celda).AlignRight().Text(l.Importe);
            }
        });
    }

    private static void Totales(IContainer c, DocumentoImprimible d) => c.Row(r =>
    {
        r.RelativeItem().AlignBottom().PaddingRight(20).Element(x =>
        {
            if (d.Menciones.Count > 0) x.Column(k => { foreach (var m in d.Menciones) k.Item().Text(m).SemiBold(); });
        });
        r.ConstantItem(250).Column(k =>
        {
            void Fila(string nombre, string valor, bool fuerte = false) => k.Item().PaddingVertical(1.5f).Row(f =>
            {
                var a = f.RelativeItem().Text(nombre);
                var b = f.ConstantItem(90).AlignRight().Text(valor);
                if (fuerte)
                {
                    a.SemiBold();
                    b.SemiBold();
                }
                else
                {
                    a.FontColor(Suave);
                }
            });

            Fila("Base", Euros(d.Base));
            foreach (var i in d.Impuestos)
            {
                Fila($"{i.Etiqueta} de {Euros(i.Base)}", i.Cuota is { } cuota ? Euros(cuota) : "—");
                if (i.PorcentajeRecargo is { } recargo) Fila($"Recargo {Porcentaje.Texto(recargo)} de {Euros(i.Base)}", Euros(i.Recargo));
            }

            var hayAlgoMas = d.Retencion != 0 || d.Suplidos != 0;
            if (hayAlgoMas)
            {
                Fila(d.EsPresupuesto ? "Total con IVA" : "Total factura", Euros(d.TotalFactura), fuerte: true);
                if (d.Retencion != 0) Fila($"Retención IRPF {Porcentaje.Texto(d.PorcentajeRetencion)} de {Euros(d.BaseRetencion)}", Euros(-d.Retencion));
                if (d.Suplidos != 0) Fila("Suplidos, pagados en tu nombre", Euros(d.Suplidos));
            }

            k.Item().PaddingTop(4).Background(Acento).PaddingVertical(6).PaddingHorizontal(8).DefaultTextStyle(s => s.FontSize(12).Bold().FontColor(Colors.White)).Row(f =>
            {
                f.RelativeItem().Text(hayAlgoMas ? "Total a pagar" : d.EsPresupuesto ? "Total" : "Total factura");
                f.ConstantItem(110).AlignRight().Text(Euros(d.TotalPagar));
            });
        });
    });

    private static void Condiciones(IContainer c, DocumentoImprimible d) => c.Column(k =>
    {
        k.Spacing(3);
        if (d.FormaPago is not null || d.Vencimiento is not null)
        {
            k.Item().Text(t =>
            {
                if (d.FormaPago is not null)
                {
                    t.Span("Forma de pago: ").FontColor(Suave);
                    t.Span(d.FormaPago).SemiBold();
                }

                if (d.Vencimiento is not { } v) return;
                t.Span((d.FormaPago is null ? "" : "   ·   ") + "Vencimiento: ").FontColor(Suave);
                t.Span(Aplicacion.Documentos.Formato.Fecha(v)).SemiBold();
            });
        }

        if (d.Iban is not null)
        {
            k.Item().Text(t =>
            {
                t.Span("IBAN: ").FontColor(Suave);
                t.Span(d.Iban).SemiBold();
            });
        }

        if (!string.IsNullOrWhiteSpace(d.Observaciones)) k.Item().PaddingTop(4).Text(d.Observaciones);
    });

    private static string Euros(decimal importe) => Aplicacion.Documentos.Formato.Euros(importe);
}

using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Aplicacion.Informes;

namespace FactuDesk.Infraestructura.Excel;

public sealed class ExportadorInformes : IExportador
{
    private const string FormatoImporte = "#,##0.00";

    public byte[] Excel(Informe informe)
    {
        ArgumentNullException.ThrowIfNull(informe);
        using var libro = HojaDeCalculo.Nueva();
        var h = libro.AddWorksheet(informe.Titulo.Length > 31 ? informe.Titulo[..31] : informe.Titulo);
        h.Cell(1, 1).SetValue(informe.Titulo).Style.Font.SetBold().Font.SetFontSize(14);
        h.Cell(2, 1).SetValue(informe.Periodo);
        const int cabecera = 4;
        for (var c = 0; c < informe.Columnas.Count; c++)
        {
            h.Cell(cabecera, c + 1).SetValue(informe.Columnas[c].Titulo).Style.Font.SetBold().Fill.SetBackgroundColor(XLColor.FromHtml("#E7F0FA")).Border.SetBottomBorder(XLBorderStyleValues.Thin);
            if (informe.Columnas[c].Tipo is TipoColumna.Importe or TipoColumna.Entero) h.Cell(cabecera, c + 1).Style.Alignment.SetHorizontal(XLAlignmentHorizontalValues.Right);
        }

        var fila = cabecera + 1;
        foreach (var valores in informe.Filas) Poner(h, fila++, informe.Columnas, valores);
        if (informe.Totales is not null)
        {
            Poner(h, fila, informe.Columnas, informe.Totales);
            h.Range(fila, 1, fila, informe.Columnas.Count).Style.Font.SetBold().Border.SetTopBorder(XLBorderStyleValues.Thin);
            fila++;
        }

        foreach (var nota in informe.Notas) h.Cell(++fila, 1).SetValue(nota).Style.Font.SetItalic().Font.SetFontColor(XLColor.FromHtml("#55606E"));
        h.SheetView.FreezeRows(cabecera);
        for (var c = 1; c <= informe.Columnas.Count; c++) h.Column(c).AdjustToContents(cabecera, cabecera + informe.Filas.Count + 1, 10, 60);
        return Guardar(libro);
    }

    /// <summary>CSV para Excel en español: punto y coma, coma decimal y UTF-8 con marca, para que se vean las tildes.</summary>
    public byte[] Csv(Informe informe)
    {
        ArgumentNullException.ThrowIfNull(informe);
        var t = new StringBuilder();
        void Linea(IEnumerable<string> campos) => t.AppendJoin(';', campos).Append("\r\n");
        Linea(informe.Columnas.Select(c => Campo(c.Titulo)));
        foreach (var f in informe.Filas) Linea(f.Select(v => Campo(Texto(v))));
        return [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(t.ToString())];
    }

    public byte[] LibroExpedidas(LibroExpedidas libro) => LibroAeat.Escribir(libro);

    internal static byte[] Guardar(XLWorkbook libro)
    {
        using var m = new MemoryStream();
        libro.SaveAs(m);
        return m.ToArray();
    }

    private static void Poner(IXLWorksheet h, int fila, IReadOnlyList<ColumnaInforme> columnas, IReadOnlyList<object?> valores)
    {
        for (var c = 0; c < columnas.Count; c++)
        {
            var celda = h.Cell(fila, c + 1);
            switch (valores[c])
            {
                case null: break;
                case decimal d: celda.SetValue(d).Style.NumberFormat.SetFormat(FormatoImporte); break;
                case int n: celda.SetValue(n); break;
                case DateOnly f: celda.SetValue(f.ToDateTime(TimeOnly.MinValue)).Style.DateFormat.SetFormat("dd/mm/yyyy"); break;
                case var v: celda.SetValue(v.ToString()); break; // Un texto que empieza por «=» se guarda como texto, no como fórmula
            }
        }
    }

    private static string Texto(object? v) => v switch
    {
        null => "",
        decimal d => d.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ','),
        DateOnly f => Formato.Fecha(f),
        IFormattable x => x.ToString(null, CultureInfo.InvariantCulture),
        _ => v.ToString()!,
    };

    /// <summary>Un texto que empieza como una fórmula se neutraliza: Excel la ejecutaría al abrir el CSV.</summary>
    internal static string Campo(string texto)
    {
        if (texto.Length > 0 && texto[0] is '=' or '+' or '@' or '\t' || (texto.Length > 1 && texto[0] == '-' && !char.IsAsciiDigit(texto[1]))) texto = "'" + texto;
        return texto.IndexOfAny([';', '"', '\r', '\n']) >= 0 ? $"\"{texto.Replace("\"", "\"\"", StringComparison.Ordinal)}\"" : texto;
    }
}

/// <summary>
/// Libro registro de facturas expedidas y de ventas e ingresos, con el diseño que publica la AEAT («LSI.xlsx», especificaciones 2025-2026,
/// versión del 18-02-2026). Se importa en el modelo 303, el 130 y Renta Web, y sirve para atender un requerimiento.
/// </summary>
internal static class LibroAeat
{
    private const int PrimeraFila = 4;

    // Título de las dos primeras filas y formato de la tercera. Una segunda parte vacía une las dos celdas en vertical.
    private static readonly (string Arriba, string Abajo, string Formato)[] Expedidas =
    [
        ("Autoliquidación", "Ejercicio", "Decimal (4,0)"), ("", "Periodo", "Alfanumérico (2)"), ("Actividad", "Código", "Alfanumérico (1)"), ("", "Tipo", "Alfanumérico (2)"), ("", "Grupo o Epígrafe del IAE", "Alfanumérico (4)"),
        ("Tipo de Factura", "", "Alfanumérico (2)"), ("Concepto de\nIngreso", "", "Alfanumérico (3)"), ("Ingreso Computable", "", "Decimal(12,2)"), ("Fecha\nExpedición", "", "Fecha(dd/mm/yyyy)"),
        ("Fecha\nOperación", "", "Fecha(dd/mm/yyyy)"), ("Identificación de la Factura", "Serie", "Alfanumérico (20)"), ("", "Número", "Alfanumérico (20)"), ("", "Número-Final", "Alfanumérico (20)"),
        ("NIF Destinatario", "Tipo", "Alfanumérico (2)"), ("", "Código País", "Alfanumérico (2)"), ("", "Identificación", "Alfanumérico (20)"), ("Nombre\nDestinatario", "", "Alfanumérico (40)"),
        ("Clave de Operación", "", "Alfanumérico (2)"), ("Calificación de la Operación", "", "Alfanumérico (2)"), ("Operación\nExenta", "", "Alfanumérico (2)"), ("Total\nFactura", "", "Decimal(12,2)"),
        ("Base\nImponible", "", "Decimal(12,2)"), ("Tipo\nde IVA", "", "Decimal(4,2)"), ("Cuota IVA\nRepercutida", "", "Decimal(12,2)"), ("Tipo de\nRecargo Eq.", "", "Decimal(4,2)"), ("Cuota Recargo Eq.", "", "Decimal(12,2)"),
        ("Cobro (Operación Criterio de Caja de IVA y/o artículo 7.2.1º de Reglamento del IRPF)", "Fecha", "Fecha(dd/mm/yyyy)"), ("", "Importe", "Decimal(12,2)"), ("", "Medio Utilizado", "Alfanumérico (2)"),
        ("", "Identificación Medio Utilizado", "Alfanumérico (34)"), ("Tipo Retención\ndel IRPF", "", "Decimal(4,2)"), ("Importe Retenido\ndel IRPF", "", "Decimal(12,2)"), ("Registro Acuerdo Facturación", "", "Alfanumérico (15)"),
        ("Inmueble", "Situación", "Alfanumérico (1)"), ("", "Referencia Catastral", "Alfanumérico (20)"), ("Referencia Externa", "", "Alfanumérico (40)"),
    ];

    private static readonly (string Arriba, string Abajo, string Formato)[] Recibidas =
    [
        ("Autoliquidación", "Ejercicio", "Decimal (4,0)"), ("", "Periodo", "Alfanumérico (2)"), ("Actividad", "Código", "Alfanumérico (1)"), ("", "Tipo", "Alfanumérico (2)"), ("", "Grupo o Epígrafe del IAE", "Alfanumérico (4)"),
        ("Tipo de Factura", "", "Alfanumérico (2)"), ("Concepto de\nGasto", "", "Alfanumérico (3)"), ("Gasto Deducible", "", "Decimal(12,2)"), ("Fecha\nExpedición", "", "Fecha(dd/mm/yyyy)"), ("Fecha\nOperación", "", "Fecha(dd/mm/yyyy)"),
        ("Identificación Factura del Expedidor", "(Serie-Número)", "Alfanumérico (40)"), ("", "Número-Final", "Alfanumérico (20)"), ("Fecha\nRecepción", "", "Fecha(dd/mm/yyyy)"), ("Número\nRecepción", "", "Alfanumérico (20)"),
        ("Número\nRecepción Final", "", "Alfanumérico (20)"), ("NIF Expedidor", "Tipo", "Alfanumérico (2)"), ("", "Código País", "Alfanumérico (2)"), ("", "Identificación", "Alfanumérico (20)"), ("Nombre\nExpedidor", "", "Alfanumérico (40)"),
        ("Clave de\nOperación", "", "Alfanumérico (2)"), ("Bien de Inversión", "", "Alfanumérico (1)"), ("Inversión del Sujeto Pasivo", "", "Alfanumérico (1)"), ("Deducible en Periodo Posterior", "", "Alfanumérico (1)"),
        ("Periodo Deducción", "Ejercicio", "Decimal (4,0)"), ("", "Periodo", "Alfanumérico (2)"), ("Total\nFactura", "", "Decimal(12,2)"), ("Base\nImponible", "", "Decimal(12,2)"), ("Tipo\nde IVA", "", "Decimal(4,2)"),
        ("Cuota IVA\nSoportado", "", "Decimal(12,2)"), ("Cuota Deducible", "", "Decimal(12,2)"), ("Tipo de\nRecargo Eq.", "", "Decimal(4,2)"), ("Cuota\nRecargo Eq.", "", "Decimal(12,2)"),
        ("Pago (Operación Criterio de Caja de IVA y/o artículo 7.2.1º de Reglamento del IRPF)", "Fecha", "Fecha(dd/mm/yyyy)"), ("", "Importe", "Decimal(12,2)"), ("", "Medio Utilizado", "Alfanumérico (2)"),
        ("", "Identificación Medio Utilizado", "Alfanumérico (34)"), ("Tipo Retención\ndel IRPF", "", "Decimal(4,2)"), ("Importe Retenido\ndel IRPF", "", "Decimal(12,2)"), ("Registro Acuerdo Facturación", "", "Alfanumérico (15)"),
        ("Inmueble", "Situación", "Alfanumérico (1)"), ("", "Referencia Catastral", "Alfanumérico (20)"), ("Referencia Externa", "", "Alfanumérico (40)"),
    ];

    public static byte[] Escribir(LibroExpedidas libro)
    {
        ArgumentNullException.ThrowIfNull(libro);
        using var excel = HojaDeCalculo.Nueva();
        var h = excel.AddWorksheet("EXPEDIDAS_INGRESOS");
        Cabecera(h, Expedidas);
        var fila = PrimeraFila;
        foreach (var f in libro.Filas) Poner(h, fila++, libro, f);

        // El programa no lleva gastos. La hoja va vacía porque la AEAT exige las dos en el mismo archivo.
        Cabecera(excel.AddWorksheet("RECIBIDAS_GASTOS"), Recibidas);
        return ExportadorInformes.Guardar(excel);
    }

    private static void Poner(IXLWorksheet h, int fila, LibroExpedidas libro, FilaLibro f)
    {
        void T(int columna, string? texto, int maximo)
        {
            if (!string.IsNullOrEmpty(texto)) h.Cell(fila, columna).SetValue(texto.Length > maximo ? texto[..maximo] : texto).Style.NumberFormat.SetFormat("@");
        }

        void N(int columna, decimal valor) => h.Cell(fila, columna).SetValue(valor).Style.NumberFormat.SetFormat("0.00");
        void F(int columna, DateOnly fecha) => h.Cell(fila, columna).SetValue(fecha.ToDateTime(TimeOnly.MinValue)).Style.DateFormat.SetFormat("dd/mm/yyyy");

        h.Cell(fila, 1).SetValue(f.FechaDeclaracion.Year);
        T(2, $"{((f.FechaDeclaracion.Month - 1) / 3) + 1}T", 2);
        if (libro.Actividad is { Length: 3 } actividad)
        {
            T(3, actividad[..1], 1);
            T(4, actividad[1..], 2);
            T(5, libro.Epigrafe, 4);
        }

        T(6, f.TipoFactura, 2);
        T(7, "I01", 3);
        N(8, f.Base);
        // La AEAT no admite una fecha de otro trimestre. Lo que se descuenta de una factura sustituida lleva la fecha de la que la sustituye.
        F(9, f.EsContrapartida ? f.FechaDeclaracion : f.FechaExpedicion);
        if (!f.EsContrapartida && f.FechaOperacion is { } operacion && operacion != f.FechaExpedicion) F(10, operacion);
        var corte = f.NumSerie.LastIndexOf('-');
        T(11, corte > 0 ? f.NumSerie[..corte] : null, 20);
        T(12, f.NumSerie[(corte + 1)..], 20);
        if (f.ClienteIdTipo is not (null or "NIF")) T(14, f.ClienteIdTipo, 2); // Con NIF español se deja en blanco
        if (f.ClienteIdTipo is not (null or "NIF" or "02")) T(15, f.ClienteIdPais, 2);
        T(16, f.ClienteIdNumero, 20);
        T(17, f.ClienteNombre, 40);
        T(18, f.ClaveRegimen == "20" ? "01" : f.ClaveRegimen, 2); // La clave de módulos es de los registros; en este libro no existe
        T(19, f.Calificacion, 2);
        T(20, f.Exencion, 2);
        N(21, f.Base + f.Cuota + f.Recargo);
        N(22, f.Base);
        if (f.Calificacion is "S1" or "S2")
        {
            N(23, f.Tipo ?? 0);
            N(24, f.Cuota);
        }

        if (f.PorcentajeRecargo is { } recargo)
        {
            N(25, recargo);
            N(26, f.Recargo);
        }

        if (!f.PrimeraFila || f.Retencion == 0) return; // La retención se anota una vez por factura
        N(31, f.PorcentajeRetencion);
        N(32, f.Retencion);
    }

    private static void Cabecera(IXLWorksheet h, (string Arriba, string Abajo, string Formato)[] columnas)
    {
        for (var c = 0; c < columnas.Length; c++)
        {
            var (arriba, abajo, formato) = columnas[c];
            if (arriba.Length > 0) h.Cell(1, c + 1).SetValue(arriba);
            if (abajo.Length > 0) h.Cell(2, c + 1).SetValue(abajo);
            h.Cell(3, c + 1).SetValue(formato);
            if (abajo.Length == 0)
            {
                h.Range(1, c + 1, 2, c + 1).Merge();
            }
            else if (arriba.Length > 0)
            {
                var fin = c;
                while (fin + 1 < columnas.Length && columnas[fin + 1].Arriba.Length == 0) fin++;
                h.Range(1, c + 1, 1, fin + 1).Merge();
            }
        }

        h.Range(1, 1, 3, columnas.Length).Style.Font.SetBold().Alignment.SetWrapText().Alignment.SetHorizontal(XLAlignmentHorizontalValues.Center).Alignment.SetVertical(XLAlignmentVerticalValues.Center).Fill.SetBackgroundColor(XLColor.FromHtml("#E7F0FA"));
        h.Columns(1, columnas.Length).Width = 14;
        h.SheetView.FreezeRows(3);
    }
}

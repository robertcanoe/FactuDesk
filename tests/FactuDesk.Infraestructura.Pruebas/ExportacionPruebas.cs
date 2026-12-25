using System.Text;
using ClosedXML.Excel;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Informes;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Infraestructura.Excel;

namespace FactuDesk.Infraestructura.Pruebas;

public class ExportacionPruebas
{
    private static readonly ExportadorInformes Exportador = new();

    private static readonly Informe Ejemplo = new()
    {
        Titulo = "Ventas por cliente", Periodo = "Año 2027", Columnas = [new("Cliente"), new("Fecha", TipoColumna.Fecha), new("Base", TipoColumna.Importe), new("Facturas", TipoColumna.Entero)],
        Filas = [["Núñez; \"Hijos\"", new DateOnly(2027, 1, 5), 1234.5m, 2], ["=HYPERLINK(\"http://malo.example\")", null, -10m, 1]], Totales = ["Total", null, 1224.5m, 3], Notas = ["Una nota"],
    };

    internal static FilaLibro Fila(string numero, string fecha, decimal b, decimal? tipo, string? calificacion = "S1", string? exencion = null, string tipoFactura = "F1", decimal retencion = 0, bool primera = true) => new()
    {
        FechaExpedicion = DateOnly.Parse(fecha, null), FechaDeclaracion = DateOnly.Parse(fecha, null), NumSerie = numero, TipoFactura = tipoFactura, ClienteNombre = "Cliente Ficticio SL", ClienteIdTipo = "NIF", ClienteIdNumero = "B12345674",
        ClaveRegimen = "01", Calificacion = calificacion, Exencion = exencion, Tipo = tipo, Base = b, Cuota = Dominio.Dinero.Redondeo.DosDecimales(b * (tipo ?? 0) / 100), Retencion = retencion, PorcentajeRetencion = retencion == 0 ? 0 : 15, PrimeraFila = primera,
    };

    /// <summary>
    /// El mismo tipo de archivo que se comprobó en el validador público de la AEAT (docs/EXPERIMENTS.md, E7). Los datos son ficticios.
    /// </summary>
    internal static LibroExpedidas Libro() => new("89890001K", "Ana Ejemplo Ficticio", 2026, Periodo.Anio(2026), "A05", "763",
    [
        Fila("F-2026-0001", "2026-01-12", 600, 21, retencion: 90),
        Fila("F-2026-0002", "2026-02-03", 300, 21, retencion: 60), Fila("F-2026-0002", "2026-02-03", 100, 4, primera: false),
        Fila("F-2026-0003", "2026-02-28", 120, null, null, "E1"),
        Fila("F-2026-0004", "2026-03-05", 1000, 0, "S2"),
        Fila("F-2026-0005", "2026-04-15", 500, 21) with { FechaOperacion = new DateOnly(2026, 3, 30), FechaDeclaracion = new DateOnly(2026, 3, 30) },
        Fila("F-2026-0006", "2026-04-16", 200, 21) with { PorcentajeRecargo = 5.2m, Recargo = 10.40m },
        Fila("F-2026-0007", "2026-04-17", 500, null, "N2") with { ClienteIdTipo = "02", ClienteIdNumero = "PT123456789", ClienteNombre = "Lisboa Lda" },
        Fila("F-2026-0008", "2026-05-10", 250, 21),
        Fila("R-2026-0001", "2026-05-12", -50, 21, tipoFactura: "R1"),
        Fila("F-2026-0008", "2026-05-10", -250, 21) with { FechaDeclaracion = new DateOnly(2026, 6, 6), EsContrapartida = true },
        Fila("R-2026-0002", "2026-06-06", 250, 10, tipoFactura: "R1"),
    ]);

    [Fact]
    public void El_Excel_lleva_numeros_y_fechas_de_verdad()
    {
        using var libro = HojaDeCalculo.Abrir(Exportador.Excel(Ejemplo));
        var h = libro.Worksheet(1);
        Assert.Equal(("Ventas por cliente", "Año 2027", "Cliente"), (h.Cell(1, 1).GetString(), h.Cell(2, 1).GetString(), h.Cell(4, 1).GetString()));
        Assert.Equal((1234.5, new DateTime(2027, 1, 5), 2d), (h.Cell(5, 3).GetDouble(), h.Cell(5, 2).GetDateTime(), h.Cell(5, 4).GetDouble()));
        Assert.Equal(("Total", 1224.5), (h.Cell(7, 1).GetString(), h.Cell(7, 3).GetDouble()));
        Assert.False(h.Cell(6, 1).HasFormula); // Un nombre no puede colar una fórmula
        Assert.InRange(h.Column(1).Width, 30, 40); // Cabe lo más largo que hay
        Assert.InRange(h.Column(4).Width, 10, 11);
    }

    [Fact]
    public void El_CSV_se_abre_bien_en_un_Excel_en_espanol_y_no_ejecuta_nada()
    {
        var csv = Exportador.Csv(Ejemplo);
        Assert.Equal(Encoding.UTF8.Preamble.ToArray(), csv[..3]);
        Assert.Equal("Cliente;Fecha;Base;Facturas\r\n\"Núñez; \"\"Hijos\"\"\";05/01/2027;1234,50;2\r\n\"'=HYPERLINK(\"\"http://malo.example\"\")\";;-10,00;1\r\n", Encoding.UTF8.GetString(csv[3..]));
    }

    [Fact]
    public void El_libro_sigue_el_diseno_de_la_AEAT()
    {
        var contenido = Exportador.LibroExpedidas(Libro());
        if (Environment.GetEnvironmentVariable("CAPTURAS") is { Length: > 0 } carpeta) File.WriteAllBytes(Path.Combine(carpeta, Libro().NombreArchivo), contenido);
        using var libro = HojaDeCalculo.Abrir(contenido);
        Assert.Equal(["EXPEDIDAS_INGRESOS", "RECIBIDAS_GASTOS"], libro.Worksheets.Select(w => w.Name));
        var h = libro.Worksheet(1);
        string C(string celda) => h.Cell(celda).GetFormattedString(System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(("Autoliquidación", "Ejercicio", "Decimal (4,0)", "Referencia Externa"), (C("A1"), C("A2"), C("A3"), C("AJ1")));
        Assert.Equal("2026|1T|A|05|763|F1|I01|600.00|12/01/2026||F-2026|0001|||", string.Join('|', "A B C D E F G H I J K L M N O".Split(' ').Select(c => C(c + "4"))));
        Assert.Equal("B12345674|Cliente Ficticio SL|01|S1||726.00|600.00|21.00|126.00|||", string.Join('|', "P Q R S T U V W X Y Z AA".Split(' ').Select(c => C(c + "4"))));
        Assert.Equal(("15.00", "90.00"), (C("AE4"), C("AF4")));
        Assert.Equal(("15.00", ""), (C("AE5"), C("AE6"))); // La retención, una sola vez por factura
        Assert.Equal(("", "E1", "120.00", ""), (C("S7"), C("T7"), C("U7"), C("W7")));
        Assert.Equal(("1T", "15/04/2026", "30/03/2026"), (C("B9"), C("I9"), C("J9"))); // Trabajo de marzo: primer trimestre
        Assert.Equal(("02", "", "PT123456789"), (C("N11"), C("O11"), C("P11")));
        Assert.Equal(("F1", "06/06/2026", "", "-250.00"), (C("F14"), C("I14"), C("J14"), C("H14"))); // La sustituida se descuenta con la fecha de la que la sustituye
        Assert.Equal(3, libro.Worksheet(2).LastRowUsed()!.RowNumber()); // Gastos: solo la cabecera
    }

    /// <summary>
    /// Trabajos y correcciones que cambian de trimestre y de año. El validador de la AEAT no admite el archivo si el periodo de una fila no es el de su
    /// fecha: la de la operación si la lleva o, si no, la de expedición. En las rectificativas, siempre la de expedición (docs/EXPERIMENTS.md, E7).
    /// </summary>
    [Fact]
    public void Las_fechas_del_libro_son_siempre_del_trimestre_que_dicen()
    {
        using var e = new Entorno(reloj: new RelojMovil { Ahora = new(2025, 10, 1, 10, 0, 0, TimeSpan.FromHours(1)) });
        e.Configuracion.GuardarPerfil(new Dominio.Emisor.PerfilFiscal { Actividad = "A05", Epigrafe = "763", AnioInicio = 2015 });
        var octubre = e.Emitir("2025-10-20", e.Norte, [e.Linea("1", "100")]);
        e.Emitir("2026-01-05", e.Norte, [e.Linea("1", "1000")], "2025-12-28");
        var enero = e.Emitir("2026-01-12", e.Marta, [e.Linea("1", "250")], "2025-12-30");
        e.Emitir("2026-02-03", e.Mar, [e.Linea("1", "60")]);
        e.Reloj.Poner("2026-02-05");
        e.Emitir(e.Facturas.Guardar(e.Correcciones.PrepararRectificativa(octubre.Id, QueHaPasado.ImporteEquivocado, "x") with { Lineas = [e.Linea("1", "80")] }));
        var iva = e.Emitir(e.Facturas.Guardar(e.Correcciones.PrepararRectificativa(enero.Id, QueHaPasado.IvaEquivocado, "x") with { Lineas = [e.Linea("1", "250", "IVA_10")] }));
        e.Reloj.Poner("2026-04-10");
        e.Emitir(e.Correcciones.PrepararRectificativa(iva.Id, QueHaPasado.DatosDelCliente, "x")); // Una rectificativa que sustituye a otra

        foreach (var (anio, filas) in new[] { (2025, 3), (2026, 7) })
        {
            var contenido = Exportador.LibroExpedidas(e.Informes.Libro(Periodo.Anio(anio)));
            if (Environment.GetEnvironmentVariable("CAPTURAS") is { Length: > 0 } carpeta) File.WriteAllBytes(Path.Combine(carpeta, $"libro-{anio}.xlsx"), contenido);
            using var libro = HojaDeCalculo.Abrir(contenido);
            var h = libro.Worksheet(1);
            Assert.Equal(filas, h.LastRowUsed()!.RowNumber() - 3);
            for (var n = 4; n < 4 + filas; n++)
            {
                var (expedicion, operacion) = (h.Cell(n, 9).GetDateTime(), h.Cell(n, 10).IsEmpty() ? (DateTime?)null : h.Cell(n, 10).GetDateTime());
                var cuenta = h.Cell(n, 6).GetString()[0] == 'R' ? expedicion : operacion ?? expedicion;
                Assert.Equal((anio, $"{((cuenta.Month - 1) / 3) + 1}T", true), (cuenta.Year, h.Cell(n, 2).GetString(), operacion is null || operacion <= expedicion));
                Assert.Equal(anio, h.Cell(n, 1).GetValue<int>());
            }
        }
    }
}

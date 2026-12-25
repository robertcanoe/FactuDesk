using FactuDesk.Dominio.Dinero;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Impuestos;
using static FactuDesk.Dominio.Pruebas.Datos;

namespace FactuDesk.Dominio.Pruebas;

/// <summary>Casos C-01 a C-16 de docs/TEST_CASES.md. Si uno falla, está mal el programa.</summary>
public class CalculadoraPruebas
{
    /// <summary>Caso, retención, líneas y resultado: base, cuota, recargo, total, retención, suplidos y a pagar.</summary>
    public static TheoryData<string, int, LineaDocumento[], string> Casos => new()
    {
        { "C-01", 0, [Linea("1", "100", Iva21)], "100.00 21.00 0 121.00 0 0 121.00" },
        { "C-02", 15, [Linea("12.5", "48", Iva21, "10"), Linea("1", "89.95", Iva21), Linea("3", "14.95", Iva4)], "674.80 134.08 0 808.88 101.22 0 707.66" },
        { "C-03", 0, [Linea("1", "10.50", Iva21)], "10.50 2.21 0 12.71 0 0 12.71" },
        { "C-04", 0, [Linea("1", "10.07", Iva21), Linea("1", "10.07", Iva21), Linea("1", "10.07", Iva21)], "30.21 6.34 0 36.55 0 0 36.55" },
        { "C-05", 0, [Linea("1", "82.6446", Iva21)], "82.64 17.35 0 99.99 0 0 99.99" },
        { "C-06", 0, [Linea("2.375", "37.50", Iva21)], "89.06 18.70 0 107.76 0 0 107.76" },
        { "C-07", 0, [Linea("1", "75", Iva21, "33.33")], "50.00 10.50 0 60.50 0 0 60.50" },
        { "C-08", 15, [Linea("1", "150", Exento)], "150.00 0 0 150.00 22.50 0 127.50" },
        { "C-09", 0, [Linea("1", "1000", Isp)], "1000.00 0 0 1000.00 0 0 1000.00" },
        { "C-10", 0, [Linea("10", "20", Iva21Recargo)], "200.00 42.00 10.40 252.40 0 0 252.40" },
        { "C-11", 1, [Linea("1", "350", Iva21)], "350.00 73.50 0 423.50 3.50 0 420.00" },
        { "C-12", 15, [Linea("1", "300", Iva21), Suplido("45.30")], "300.00 63.00 0 363.00 45.00 45.30 363.30" },
        { "C-17", 15, [Linea("-1", "300", Iva21), Suplido("-45.30")], "-300.00 -63.00 0 -363.00 -45.00 -45.30 -363.30" },
        { "C-13", 0, [Linea("1", "1000", Iva21), Linea("-1", "300", Iva21)], "700.00 147.00 0 847.00 0 0 847.00" },
        { "C-14", 7, [Linea("12", "40", Iva21)], "480.00 100.80 0 580.80 33.60 0 547.20" },
        { "C-15", 0, [Linea("1", "500", UeServicio)], "500.00 0 0 500.00 0 0 500.00" },
        { "C-16", 15, [Linea("1", "200", Iva21), Linea("1", "80", Iva21, retiene: false)], "280.00 58.80 0 338.80 30.00 0 308.80" },
    };

    [Theory]
    [MemberData(nameof(Casos))]
    public void Da_exactamente_los_centimos_previstos(string caso, int retencion, LineaDocumento[] lineas, string esperado)
    {
        var r = CalculadoraDocumento.Calcular(lineas, Tratamiento, retencion);
        var e = esperado.Split(' ').Select(D).ToArray();
        Assert.True((e[0], e[1], e[2], e[3], e[4], e[5], e[6]) == (r.Base, r.Cuota, r.Recargo, r.TotalFactura, r.Retencion, r.Suplidos, r.TotalPagar),
            $"{caso}: {r.Base} {r.Cuota} {r.Recargo} {r.TotalFactura} {r.Retencion} {r.Suplidos} {r.TotalPagar}");
    }

    [Fact]
    public void El_desglose_separa_por_tipo_y_junta_las_lineas_iguales()
    {
        var r = CalculadoraDocumento.Calcular([Linea("1", "100", Iva21), Linea("1", "50", Iva10), Linea("1", "200", Iva21)], Tratamiento, 0);
        Assert.Equal([(Iva21, 300m, 63m), (Iva10, 50m, 5m)], r.Grupos.Select(g => (g.Tratamiento, g.Base, g.Cuota)));
    }

    [Fact]
    public void Una_linea_de_texto_no_suma_nada()
    {
        var r = CalculadoraDocumento.Calcular([Linea("1", "100", Iva21), new() { Clase = ClaseLinea.Texto, Descripcion = "Nota", Importe = 999 }], Tratamiento, 0);
        Assert.Equal(121m, r.TotalPagar);
        Assert.Equal(0m, r.Lineas[1].Importe);
    }

    [Theory]
    [InlineData("100", "82.6446")]
    [InlineData("121", "100")]
    [InlineData("12.10", "10")]
    public void Del_precio_con_IVA_se_obtiene_el_precio_sin_IVA_con_cuatro_decimales(string conIva, string sinIva) =>
        Assert.Equal(D(sinIva), CalculadoraDocumento.PrecioSinImpuestos(D(conIva), Iva21));

    [Theory]
    [InlineData("82.6446", "100")]
    [InlineData("10.50", "12.71")] // 12,705: medio céntimo hacia arriba
    public void Se_ensena_lo_que_cuesta_con_IVA(string sinIva, string conIva) =>
        Assert.Equal(D(conIva), CalculadoraDocumento.PrecioConImpuestos(D(sinIva), Iva21));

    [Fact]
    public void Con_importes_al_azar_los_totales_siempre_cuadran()
    {
        var azar = new Random(20270115);
        for (var i = 0; i < 5000; i++)
        {
            var lineas = Enumerable.Range(0, azar.Next(1, 12)).Select(_ => new LineaDocumento
            {
                Descripcion = "x", Cantidad = azar.Next(1, 200_000) / 1000m, Precio = azar.Next(0, 5_000_000) / 10_000m, Descuento = azar.Next(0, 10_001) / 100m,
                TratamientoId = azar.Next(1, 5), LlevaRetencion = azar.Next(2) == 0,
            }).ToList();
            var r = CalculadoraDocumento.Calcular(lineas, Tratamiento, 15);

            Assert.Equal(r.Lineas.Sum(l => l.Importe), r.Base);
            Assert.Equal(r.Grupos.Sum(g => g.Base + g.Cuota + g.Recargo), r.TotalFactura);
            Assert.Equal(r.TotalFactura - r.Retencion, r.TotalPagar);
            // Todo debe poder guardarse en céntimos enteros sin perder nada.
            Assert.Equal(r.TotalPagar, Escala.DeCentimos(Escala.ACentimos(r.TotalPagar)));
            // Ninguna cuota se aleja del cálculo exacto más de medio céntimo.
            Assert.All(r.Grupos, g => Assert.True(Math.Abs(g.Cuota - g.Base * (g.Tratamiento.Tipo ?? 0) / 100) <= 0.005m));
        }
    }

    [Fact]
    public void Un_valor_con_mas_decimales_de_los_admitidos_no_se_guarda_en_silencio()
    {
        Assert.Throws<ArgumentException>(() => Escala.ACentimos(1.005m));
        Assert.Throws<ArgumentException>(() => Escala.ADiezmilesimas(1.00005m));
        Assert.Equal(2100, Escala.APuntosBasicos(21m));
        Assert.Equal(520, Escala.APuntosBasicos(5.2m));
    }

    [Fact]
    public void Las_etiquetas_de_IVA_se_entienden() =>
        Assert.Equal(["21\u00A0%", "Exento", "21\u00A0% + 5,2\u00A0%", "No sujeto", "Inv. sujeto pasivo"],
            new[] { Iva21, Exento, Iva21Recargo, UeServicio, Isp }.Select(t => t.Etiqueta));
}

using System.Globalization;
using FactuDesk.Aplicacion.Documentos;

namespace FactuDesk.Aplicacion.Informes;

/// <summary>Mes, trimestre o año natural. Los modelos de Hacienda van por trimestres.</summary>
public sealed record Periodo(DateOnly Desde, DateOnly Hasta, string Nombre)
{
    public static Periodo Mes(int anio, int mes) =>
        new(new(anio, mes, 1), new DateOnly(anio, mes, 1).AddMonths(1).AddDays(-1), $"{Formato.Mes(mes)} de {Texto(anio)}");

    public static Periodo Trimestre(int anio, int trimestre) =>
        new(new(anio, (trimestre * 3) - 2, 1), new DateOnly(anio, trimestre * 3, 1).AddMonths(1).AddDays(-1), $"{trimestre}.{(trimestre is 1 or 3 ? "er" : "º")} trimestre de {Texto(anio)}");

    public static Periodo Anio(int anio) => new(new(anio, 1, 1), new(anio, 12, 31), $"Año {Texto(anio)}");

    public static Periodo TrimestreDe(DateOnly fecha) => Trimestre(fecha.Year, ((fecha.Month - 1) / 3) + 1);

    private static string Texto(int anio) => anio.ToString(CultureInfo.InvariantCulture);
}

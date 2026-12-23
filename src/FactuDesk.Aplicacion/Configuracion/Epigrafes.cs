using System.Text;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Texto;

namespace FactuDesk.Aplicacion.Configuracion;

/// <param name="Codigo">«A05», «A03»…: clase de actividad según la AEAT.</param>
/// <param name="Epigrafe">Grupo o epígrafe del IAE, sin punto.</param>
public sealed record Epigrafe(string Codigo, string Numero, string Descripcion)
{
    public string Clase => Codigo switch
    {
        "A01" => "Alquiler",
        "A02" => "Ganadería",
        "A03" => "Empresarial",
        "A04" => "Artística o deportiva",
        "A05" => "Profesional",
        _ => "Otras",
    };

    /// <summary>La retención que suele corresponder. Las empresariales solo la tienen algunas de módulos: se pregunta.</summary>
    public ClaseRetencion RetencionHabitual => Codigo switch
    {
        "A04" or "A05" => ClaseRetencion.Profesional,
        "A02" => ClaseRetencion.Agricola,
        _ => ClaseRetencion.Ninguna,
    };
}

/// <summary>
/// Actividades del IAE, de la lista que publica la AEAT para los libros registro («Epigrafes_x_EEDD.xlsx», descargada el 23-12-2026).
/// Permite buscar «fontanero» en lugar de saberse el número.
/// </summary>
public static class Epigrafes
{
    private static readonly Lazy<IReadOnlyList<(Epigrafe Epigrafe, string Busqueda)>> Lista = new(() => Cargar());

    public static IReadOnlyList<Epigrafe> Buscar(string texto, int limite = 20)
    {
        var palabras = Normalizador.ParaBuscar(texto).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (palabras.Length == 0) return [];
        // Raíces: «fontanero» encuentra «fontanería», y «diseñador», «diseño».
        var raices = palabras.Select(p => p.Length > 6 ? p[..^2] : p.Length > 4 ? p[..^1] : p).ToList();
        return [.. Lista.Value.Where(e => raices.All(r => e.Busqueda.Contains(r, StringComparison.Ordinal))).OrderByDescending(e => palabras.All(p => e.Busqueda.Contains(p, StringComparison.Ordinal))).ThenBy(e => e.Busqueda.Length).Take(limite).Select(e => e.Epigrafe)];
    }

    public static Epigrafe? Obtener(string? codigo, string? numero) => codigo is null ? null : Lista.Value.Select(e => e.Epigrafe).FirstOrDefault(e => e.Codigo == codigo && e.Numero == (numero ?? ""));

    private static List<(Epigrafe, string)> Cargar()
    {
        using var lector = new StreamReader(typeof(Epigrafes).Assembly.GetManifestResourceStream("epigrafes.txt")!, Encoding.UTF8);
        var lista = new List<(Epigrafe, string)>();
        while (lector.ReadLine() is { } linea)
        {
            var p = linea.Split('\t');
            if (p.Length == 3) lista.Add((new Epigrafe(p[0], p[1], p[2]), Normalizador.ParaBuscar($"{p[1]} {p[2]}")));
        }

        return lista;
    }
}

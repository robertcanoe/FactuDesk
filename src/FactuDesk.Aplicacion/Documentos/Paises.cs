namespace FactuDesk.Aplicacion.Documentos;

/// <summary>Países con los que es verosímil facturar, con su código ISO 3166-1. Los nombres del sistema cambian según el idioma de Windows.</summary>
public static class Paises
{
    private static readonly Dictionary<string, string> Nombres = new(StringComparer.Ordinal)
    {
        ["DE"] = "Alemania", ["AD"] = "Andorra", ["SA"] = "Arabia Saudí", ["DZ"] = "Argelia", ["AR"] = "Argentina", ["AU"] = "Australia", ["AT"] = "Austria", ["BE"] = "Bélgica", ["BO"] = "Bolivia",
        ["BR"] = "Brasil", ["BG"] = "Bulgaria", ["CA"] = "Canadá", ["CZ"] = "Chequia", ["CL"] = "Chile", ["CN"] = "China", ["CY"] = "Chipre", ["CO"] = "Colombia", ["KR"] = "Corea del Sur",
        ["CR"] = "Costa Rica", ["HR"] = "Croacia", ["CU"] = "Cuba", ["DK"] = "Dinamarca", ["EC"] = "Ecuador", ["EG"] = "Egipto", ["SV"] = "El Salvador", ["AE"] = "Emiratos Árabes Unidos",
        ["SK"] = "Eslovaquia", ["SI"] = "Eslovenia", ["ES"] = "España", ["US"] = "Estados Unidos", ["EE"] = "Estonia", ["FI"] = "Finlandia", ["FR"] = "Francia", ["GI"] = "Gibraltar", ["GR"] = "Grecia",
        ["GT"] = "Guatemala", ["HN"] = "Honduras", ["HK"] = "Hong Kong", ["HU"] = "Hungría", ["IN"] = "India", ["IE"] = "Irlanda", ["IS"] = "Islandia", ["IL"] = "Israel", ["IT"] = "Italia", ["JP"] = "Japón",
        ["LV"] = "Letonia", ["LI"] = "Liechtenstein", ["LT"] = "Lituania", ["LU"] = "Luxemburgo", ["MT"] = "Malta", ["MA"] = "Marruecos", ["MX"] = "México", ["MC"] = "Mónaco", ["NI"] = "Nicaragua",
        ["NO"] = "Noruega", ["NZ"] = "Nueva Zelanda", ["NL"] = "Países Bajos", ["PA"] = "Panamá", ["PY"] = "Paraguay", ["PE"] = "Perú", ["PL"] = "Polonia", ["PT"] = "Portugal", ["GB"] = "Reino Unido",
        ["DO"] = "República Dominicana", ["RO"] = "Rumanía", ["SM"] = "San Marino", ["SN"] = "Senegal", ["SG"] = "Singapur", ["ZA"] = "Sudáfrica", ["SE"] = "Suecia", ["CH"] = "Suiza", ["TN"] = "Túnez",
        ["TR"] = "Turquía", ["UA"] = "Ucrania", ["UY"] = "Uruguay", ["VE"] = "Venezuela",
    };

    public static IReadOnlyList<(string Codigo, string Nombre)> Todos { get; } = [.. Nombres.Select(p => (p.Key, p.Value))];

    public static string Nombre(string codigo) => Nombres.GetValueOrDefault(codigo, codigo);
}

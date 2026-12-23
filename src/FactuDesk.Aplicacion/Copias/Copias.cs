using System.Text.Json.Serialization;
using FactuDesk.Aplicacion.Contratos;

namespace FactuDesk.Aplicacion.Copias;

/// <summary>Lo que se sabe de una copia sin abrirla. No lleva nombres ni NIF: el archivo puede perderse.</summary>
public sealed record ManifiestoCopia
{
    [JsonPropertyName("formato")] public int Formato { get; init; } = 1;
    [JsonPropertyName("programa")] public string Programa { get; init; } = "FactuDesk";
    [JsonPropertyName("version")] public string Version { get; init; } = "";

    /// <summary>Los datos de una versión de pruebas no se mezclan nunca con los reales.</summary>
    [JsonPropertyName("de_pruebas")] public bool DePruebas { get; init; }
    [JsonPropertyName("creada_en")] public DateTimeOffset CreadaEn { get; init; }
    [JsonPropertyName("datos")] public string IdDatos { get; init; } = "";
    [JsonPropertyName("esquema")] public int Esquema { get; init; }
    [JsonPropertyName("facturas")] public int Facturas { get; init; }
    [JsonPropertyName("ultimos_numeros")] public IReadOnlyList<string> UltimosNumeros { get; init; } = [];
    [JsonPropertyName("sha256")] public string Sha256 { get; init; } = "";
}

public sealed record ResumenCopia(string Ruta, long Tamano, ManifiestoCopia Manifiesto);

/// <param name="Hechas">Una por cada destino en el que se ha guardado y comprobado.</param>
/// <param name="Problemas">Qué destinos han fallado y por qué, para enseñarlo.</param>
/// <param name="SoloEnEsteDisco">Se ha guardado, pero en el mismo disco que los datos: si se rompe, se pierde todo.</param>
public sealed record ResultadoCopia(IReadOnlyList<CopiaRealizada> Hechas, IReadOnlyList<string> Problemas, bool SoloEnEsteDisco)
{
    public bool Correcta => Hechas.Count > 0;
}

/// <summary>El mensaje se puede enseñar tal cual.</summary>
public sealed class CopiaException : Exception
{
    public CopiaException()
    {
    }

    public CopiaException(string mensaje) : base(mensaje)
    {
    }

    public CopiaException(string mensaje, Exception interna) : base(mensaje, interna)
    {
    }
}

using System.Globalization;
using System.IO.Compression;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FactuDesk.Enlace.Contrato;

/// <summary>El formato en que se entienden el Enlace y la app. Está descrito en movil/contrato/datos.schema.json.</summary>
public static class Serializacion
{
    public const int Formato = 1;
    private const int MaximoDescomprimido = 32 * 1024 * 1024;

    public static JsonSerializerOptions Opciones { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Va cifrado, no dentro de una página web
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper, allowIntegerValues: false) },
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    public static byte[] AJson<T>(T dato) => JsonSerializer.SerializeToUtf8Bytes(dato, Opciones);

    public static T DeJson<T>(ReadOnlySpan<byte> json) => JsonSerializer.Deserialize<T>(json, Opciones) ?? throw new JsonException("Está vacío.");

    public static byte[] Comprimir(ReadOnlySpan<byte> json)
    {
        using var salida = new MemoryStream();
        using (var gzip = new GZipStream(salida, CompressionLevel.SmallestSize)) gzip.Write(json);
        return salida.ToArray();
    }

    /// <summary>Con un límite: unos pocos bytes comprimidos podrían llenar la memoria.</summary>
    public static byte[] Descomprimir(byte[] comprimido)
    {
        using var gzip = new GZipStream(new MemoryStream(comprimido), CompressionMode.Decompress);
        using var salida = new MemoryStream();
        var trozo = new byte[81_920];
        for (int leidos; (leidos = gzip.Read(trozo)) > 0;)
        {
            if (salida.Length + leidos > MaximoDescomprimido) throw new InvalidDataException("Ocupa demasiado al descomprimirlo.");
            salida.Write(trozo, 0, leidos);
        }

        return salida.ToArray();
    }

    /// <summary>De euros a céntimos. FactuDesk nunca guarda más de dos decimales en un importe; si los hubiera, es un error y no se redondea a escondidas.</summary>
    public static long Centimos(decimal euros) => euros * 100 is var c && decimal.Truncate(c) == c ? (long)c : throw new ArgumentOutOfRangeException(nameof(euros), euros, "Un importe con más de dos decimales.");

    public static decimal Euros(long centimos) => centimos / 100m;

    /// <summary>Cantidades, precios y porcentajes: «12.5», sin ceros de más.</summary>
    public static string? Numero(decimal? n) => n?.ToString("0.######", CultureInfo.InvariantCulture);
}

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FactuDesk.Infraestructura.Seguridad;

/// <summary>
/// Clave escrita en papel que abre los datos y las copias si se pierde el ordenador. Veinticinco caracteres en cinco grupos, sin letras que se
/// confundan (ni I, ni O, ni 0, ni 1). El último es de control: un carácter mal copiado se detecta al escribirla.
/// </summary>
public static class ClaveRecuperacion
{
    public const int Longitud = 25;
    public const int TamanoGrupo = 5;
    private const string Alfabeto = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Generar()
    {
        Span<int> valores = stackalloc int[Longitud];
        for (var i = 0; i < Longitud - 1; i++) valores[i] = RandomNumberGenerator.GetInt32(Alfabeto.Length);
        valores[^1] = Control(valores[..^1]);
        var texto = new StringBuilder(Longitud + 4);
        for (var i = 0; i < Longitud; i++)
        {
            if (i > 0 && i % TamanoGrupo == 0) texto.Append('-');
            texto.Append(Alfabeto[valores[i]]);
        }

        return texto.ToString();
    }

    /// <summary>Mayúsculas y sin espacios ni guiones, como la escriba cada uno.</summary>
    public static string Limpiar(string? texto) =>
        string.Concat((texto ?? "").ToUpperInvariant().Where(c => !char.IsWhiteSpace(c) && c is not ('-' or '–' or '—' or '.' or '_')));

    public static bool EsValida(string? texto)
    {
        var limpia = Limpiar(texto);
        if (limpia.Length != Longitud) return false;
        Span<int> valores = stackalloc int[Longitud];
        for (var i = 0; i < Longitud; i++)
        {
            valores[i] = Alfabeto.IndexOf(limpia[i], StringComparison.Ordinal);
            if (valores[i] < 0) return false;
        }

        return Control(valores[..^1]) == valores[^1];
    }

    public static IReadOnlyList<string> Grupos(string clave) => [.. Limpiar(clave).Chunk(TamanoGrupo).Select(g => new string(g))];

    // Pesos impares: cambiar un solo carácter siempre cambia el resultado.
    private static int Control(ReadOnlySpan<int> valores)
    {
        var suma = 0;
        for (var i = 0; i < valores.Length; i++) suma += valores[i] * ((2 * i) + 1);
        return suma % Alfabeto.Length;
    }
}

/// <summary>La clave de recuperación escrita no abre estos datos.</summary>
public sealed class ClaveIncorrectaException : Exception
{
    public ClaveIncorrectaException() : base("Esa clave de recuperación no abre estos datos. Comprueba que es la hoja de esta copia.")
    {
    }

    public ClaveIncorrectaException(string mensaje) : base(mensaje)
    {
    }

    public ClaveIncorrectaException(string mensaje, Exception interna) : base(mensaje, interna)
    {
    }
}

/// <summary>
/// La clave de la base de datos, cifrada con la clave de recuperación. Va dentro de cada copia y también junto a los datos.
/// El formato está descrito en docs/RECUPERACION.md para que se pueda abrir incluso sin este programa.
/// </summary>
public sealed record SobreClave
{
    private const int Iteraciones = 600_000;
    private static readonly byte[] Contexto = "FactuDesk clave v1"u8.ToArray();

    [JsonPropertyName("version")] public int Version { get; init; } = 1;
    [JsonPropertyName("cifrado")] public string Cifrado { get; init; } = "AES-256-GCM";
    [JsonPropertyName("derivacion")] public string Derivacion { get; init; } = "PBKDF2-HMAC-SHA256";
    [JsonPropertyName("iteraciones")] public int NumeroIteraciones { get; init; } = Iteraciones;
    [JsonPropertyName("sal")] public byte[] Sal { get; init; } = [];
    [JsonPropertyName("nonce")] public byte[] Nonce { get; init; } = [];
    [JsonPropertyName("etiqueta")] public byte[] Etiqueta { get; init; } = [];
    [JsonPropertyName("clave_cifrada")] public byte[] ClaveCifrada { get; init; } = [];

    public static SobreClave Cerrar(ReadOnlySpan<byte> clave, string recuperacion)
    {
        if (!ClaveRecuperacion.EsValida(recuperacion)) throw new ArgumentException("La clave de recuperación no es válida.", nameof(recuperacion));
        var sal = RandomNumberGenerator.GetBytes(16);
        var nonce = RandomNumberGenerator.GetBytes(AesGcm.NonceByteSizes.MaxSize);
        var etiqueta = new byte[AesGcm.TagByteSizes.MaxSize];
        var cifrada = new byte[clave.Length];
        var maestra = Derivar(recuperacion, sal, Iteraciones);
        try
        {
            using var aes = new AesGcm(maestra, etiqueta.Length);
            aes.Encrypt(nonce, clave, cifrada, etiqueta, Contexto);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(maestra);
        }

        return new SobreClave { Sal = sal, Nonce = nonce, Etiqueta = etiqueta, ClaveCifrada = cifrada };
    }

    public byte[] Abrir(string recuperacion)
    {
        if (Version != 1 || NumeroIteraciones is < 1 or > 10_000_000 || Nonce.Length != 12 || Etiqueta.Length != 16)
            throw new InvalidDataException("El archivo de la clave está dañado o es de una versión más nueva.");
        if (!ClaveRecuperacion.EsValida(recuperacion)) throw new ClaveIncorrectaException("Esa clave no está bien escrita. Revisa cada grupo: tiene 25 caracteres.");
        var clave = new byte[ClaveCifrada.Length];
        var maestra = Derivar(recuperacion, Sal, NumeroIteraciones);
        try
        {
            using var aes = new AesGcm(maestra, Etiqueta.Length);
            aes.Decrypt(Nonce, ClaveCifrada, Etiqueta, clave, Contexto);
            return clave;
        }
        catch (AuthenticationTagMismatchException)
        {
            throw new ClaveIncorrectaException();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(maestra);
        }
    }

    public byte[] AJson() => JsonSerializer.SerializeToUtf8Bytes(this, Opciones);

    public static SobreClave DeJson(ReadOnlySpan<byte> json)
    {
        try
        {
            return JsonSerializer.Deserialize<SobreClave>(json, Opciones) ?? throw new InvalidDataException("El archivo de la clave está vacío.");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException("El archivo de la clave está dañado.", e);
        }
    }

    private static readonly JsonSerializerOptions Opciones = new() { WriteIndented = true };

    private static byte[] Derivar(string recuperacion, byte[] sal, int iteraciones) => Rfc2898DeriveBytes.Pbkdf2(
        Encoding.ASCII.GetBytes(ClaveRecuperacion.Limpiar(recuperacion)), sal, iteraciones, HashAlgorithmName.SHA256, 32);
}

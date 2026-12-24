using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace FactuDesk.Enlace.Cifrado;

/// <summary>Para qué es cada clave derivada. Un sobre de un uso no se puede abrir con la de otro.</summary>
public enum Uso
{
    Paquetes,
    Documentos,
    Operaciones,
    Nombres,

    /// <summary>No cifra: da nombre a los PDF en el servidor.</summary>
    Identificadores,
}

/// <summary>
/// Cifrado de extremo a extremo entre este ordenador y el móvil. El servidor no tiene la clave. El formato está en movil/docs/SEGURIDAD.md §3,
/// y lo cumple igual la app: movil/contrato/vectores.json lo comprueba en los dos lados.
/// </summary>
public sealed class ClavesMovil
{
    public const int LongitudClave = 32;
    private const int LongitudNonce = 12;
    private const int LongitudEtiqueta = 16;
    private static ReadOnlySpan<byte> Marca => "FDM1"u8;
    private readonly byte[][] _derivadas;

    public ClavesMovil(ReadOnlySpan<byte> raiz)
    {
        if (raiz.Length != LongitudClave) throw new ArgumentException("La clave debe tener 256 bits.", nameof(raiz));
        var clave = raiz.ToArray();
        _derivadas = [.. Enum.GetValues<Uso>().Select(u => HKDF.DeriveKey(HashAlgorithmName.SHA256, clave, LongitudClave, info: Encoding.UTF8.GetBytes($"FactuDesk movil/1/{Nombre(u)}")))];
        CryptographicOperations.ZeroMemory(clave);
    }

    public static byte[] Nueva() => RandomNumberGenerator.GetBytes(LongitudClave);

    /// <param name="contexto">Qué es: nombre y versión. Va autenticado: si no coincide al abrir, el sobre no se abre.</param>
    public byte[] Cerrar(Uso uso, string contexto, ReadOnlySpan<byte> contenido) => Cerrar(uso, contexto, contenido, RandomNumberGenerator.GetBytes(LongitudNonce));

    public byte[] Abrir(Uso uso, string contexto, ReadOnlySpan<byte> sobre)
    {
        if (sobre.Length < Marca.Length + LongitudNonce + LongitudEtiqueta || !sobre[..Marca.Length].SequenceEqual(Marca)) throw new CryptographicException("No es un sobre cifrado.");
        var cuerpo = sobre[(Marca.Length + LongitudNonce)..];
        var contenido = new byte[cuerpo.Length - LongitudEtiqueta];
        using var aes = new AesGcm(_derivadas[(int)uso], LongitudEtiqueta);
        aes.Decrypt(sobre.Slice(Marca.Length, LongitudNonce), cuerpo[..^LongitudEtiqueta], cuerpo[^LongitudEtiqueta..], contenido, Autenticados(uso, contexto));
        return contenido;
    }

    /// <summary>
    /// Cómo se llama un PDF en el servidor. Depende de su contenido y de la clave: si cambia cualquiera de los dos es otro documento, y a
    /// quien aloja el servidor no le dice nada.
    /// </summary>
    public string IdDocumento(string sumaPdf) => Convert.ToHexStringLower(HMACSHA256.HashData(_derivadas[(int)Uso.Identificadores], Encoding.ASCII.GetBytes(sumaPdf)).AsSpan(0, 16));

    public static string DePaquete(string nombre, int version) => $"{nombre}|{version}";

    public static string DeDocumento(string id) => $"{id}|1";

    public static string DeOperacion(Guid uid, string dispositivo) => $"{uid:D}|{dispositivo}";

    public static string DeNombre(string dispositivo) => $"{dispositivo}|1";

    /// <summary>Con el nonce fijado, solo para los vectores de prueba: repetirlo con la misma clave rompería el cifrado.</summary>
    internal byte[] Cerrar(Uso uso, string contexto, ReadOnlySpan<byte> contenido, ReadOnlySpan<byte> nonce)
    {
        var sobre = new byte[Marca.Length + LongitudNonce + contenido.Length + LongitudEtiqueta];
        Marca.CopyTo(sobre);
        nonce.CopyTo(sobre.AsSpan(Marca.Length));
        var cuerpo = sobre.AsSpan(Marca.Length + LongitudNonce);
        using var aes = new AesGcm(_derivadas[(int)uso], LongitudEtiqueta);
        aes.Encrypt(nonce, contenido, cuerpo[..^LongitudEtiqueta], cuerpo[^LongitudEtiqueta..], Autenticados(uso, contexto));
        return sobre;
    }

    private static byte[] Autenticados(Uso uso, string contexto) => Encoding.UTF8.GetBytes($"FDM1|{Nombre(uso)}|{contexto}");

    private static string Nombre(Uso uso) => uso switch
    {
        Uso.Paquetes => "paquetes",
        Uso.Documentos => "documentos",
        Uso.Operaciones => "operaciones",
        Uso.Nombres => "nombres",
        _ => "identificadores",
    };
}

/// <summary>Quién es este aparato para el servidor. El secreto no se guarda allí: solo su huella.</summary>
public sealed record Credencial(string Id, string Secreto)
{
    public static Credencial Nueva() => new(AlAzar(16), AlAzar(32));

    /// <summary>SHA-256 del texto del secreto, en base 64 para URL.</summary>
    public static string Huella(string secreto) => Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(secreto)));

    public static string AlAzar(int bytes) => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(bytes));
}

/// <summary>Lo que lleva el QR: dónde está el servidor, un código de un solo uso y la clave. Da acceso a todo mientras vale.</summary>
public sealed record CodigoConexion(Uri Servidor, string Codigo, byte[] Clave)
{
    // No es una dirección web a propósito: si lo fuera, la cámara del móvil la ofrecería a otras aplicaciones
    private const string Marca = "FACTUDESK1";

    public string Texto => string.Join(';', Marca, new UriBuilder(Servidor) { Host = Servidor.IdnHost }.Uri.GetLeftPart(UriPartial.Path).TrimEnd('/'), Codigo, Base64Url.EncodeToString(Clave));

    public static CodigoConexion Leer(string texto) => texto.Trim().Split(';') is [Marca, var servidor, { Length: 22 } codigo, { Length: 43 } clave] && Uri.TryCreate(servidor, UriKind.Absolute, out var u)
        ? new(u, codigo, Base64Url.DecodeFromChars(clave)) : throw new FormatException("No es un código de conexión de FactuDesk.");
}

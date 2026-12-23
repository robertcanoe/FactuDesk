using System.Security.Cryptography;
using System.Text;
using FactuDesk.Infraestructura.Seguridad;

namespace FactuDesk.Pruebas;

/// <summary>Imita a Windows: lo que protege un «usuario» no lo abre otro.</summary>
internal sealed class ProtectorDePrueba(string usuario) : IProtectorLocal
{
    private readonly byte[] _clave = SHA256.HashData(Encoding.UTF8.GetBytes(usuario));

    public byte[] Proteger(byte[] datos)
    {
        using var aes = Aes.Create();
        aes.Key = _clave;
        return [.. aes.IV, .. aes.EncryptCbc(datos, aes.IV)];
    }

    public byte[] Desproteger(byte[] datos)
    {
        using var aes = Aes.Create();
        aes.Key = _clave;
        return aes.DecryptCbc(datos.AsSpan(16), datos.AsSpan(0, 16));
    }
}

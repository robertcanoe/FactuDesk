using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Identificadores;

namespace FactuDesk.Infraestructura.Seguridad;

/// <summary>
/// Certificados personales del usuario de Windows. Se usan desde su almacén: ni se copian ni se exportan, y el programa solo guarda cuál se
/// eligió.
/// </summary>
public sealed partial class CertificadosDelSistema : ICertificados
{
    private const string AutenticacionCliente = "1.3.6.1.5.5.7.3.2";

    public IReadOnlyList<CertificadoInfo> Disponibles() => ConAlmacen(todos =>
    {
        var lista = new List<CertificadoInfo>();
        foreach (var c in todos) if (Sirve(c)) lista.Add(Describir(c));
        return lista.OrderByDescending(c => c.Nif is not null).ThenByDescending(c => c.CaducaEl).ToList();
    });

    public CertificadoInfo? Buscar(string huella) => ConAlmacen(todos => todos.FirstOrDefault(c => c.Thumbprint == huella) is { } c ? Describir(c) : null);

    public X509Certificate2? Abrir(string huella) => ConAlmacen(todos => todos.FirstOrDefault(c => c.Thumbprint == huella && c.HasPrivateKey) is { } c ? new X509Certificate2(c) : null);

    /// <summary>Con clave privada y apto para identificarse. Los de servidores web y los de prueba de otros programas no aparecen.</summary>
    internal static bool Sirve(X509Certificate2 c)
    {
        if (!c.HasPrivateKey) return false;
        var usos = c.Extensions.OfType<X509EnhancedKeyUsageExtension>().FirstOrDefault();
        return usos is null || usos.EnhancedKeyUsages.Cast<Oid>().Any(o => o.Value == AutenticacionCliente);
    }

    internal static CertificadoInfo Describir(X509Certificate2 c)
    {
        var nombre = c.GetNameInfo(X509NameType.SimpleName, forIssuer: false);
        // La FNMT y el DNI electrónico llevan «IDCES-12345678Z» en el número de serie del titular; los antiguos, el NIF detrás del nombre.
        var nif = PosibleNif().Matches(c.Subject + " " + nombre).Select(m => m.Value).FirstOrDefault(Nif.EsValido);
        var limpio = nif is null ? nombre : nombre.Replace(nif, "", StringComparison.OrdinalIgnoreCase).Replace("NIF", "", StringComparison.Ordinal);
        limpio = limpio.Trim(' ', '-', ':', '(', ')');
        return new CertificadoInfo(c.Thumbprint, limpio.Length == 0 ? c.Subject : limpio, nif, DateOnly.FromDateTime(c.NotAfter), c.GetNameInfo(X509NameType.SimpleName, forIssuer: true));
    }

    private static T ConAlmacen<T>(Func<IReadOnlyList<X509Certificate2>, T> usar)
    {
        using var almacen = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        try
        {
            almacen.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
        }
        catch (CryptographicException)
        {
            return usar([]); // No hay ningún certificado todavía
        }

        var todos = almacen.Certificates.ToList();
        try
        {
            return usar(todos);
        }
        finally
        {
            foreach (var c in todos) c.Dispose();
        }
    }

    [GeneratedRegex(@"(?<![A-Z0-9])([XYZ]?\d{7,8}[A-Z]|[ABCDEFGHJNPQRSUVW]\d{7}[0-9A-J])(?![A-Z0-9])")]
    private static partial Regex PosibleNif();
}

/// <summary>Archivo en la carpeta del programa que desaparece al desinstalarlo. No contiene nada personal.</summary>
public sealed class ArchivoDeMarca(string carpeta)
{
    private readonly string _ruta = Path.Combine(carpeta, "instalacion.id");

    public string Leer()
    {
        if (File.Exists(_ruta) && File.ReadAllText(_ruta).Trim() is { Length: 32 } marca) return marca;
        var nueva = Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(carpeta);
        Archivos.EscribirDeUnaVez(_ruta, System.Text.Encoding.ASCII.GetBytes(nueva));
        return nueva;
    }
}

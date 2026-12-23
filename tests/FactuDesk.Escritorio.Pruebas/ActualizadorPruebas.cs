using System.Security.Cryptography;
using System.Text;
using FactuDesk.Dominio;
using FactuDesk.Escritorio.Sistema;

namespace FactuDesk.Escritorio.Pruebas;

/// <summary>Una versión manipulada, dañada o de otra persona no se instala.</summary>
public sealed class ActualizadorPruebas : IDisposable
{
    private readonly ECDsa _clave = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly string _carpeta = Directory.CreateTempSubdirectory("factudesk-prueba-").FullName;

    private string Origen => Path.Combine(_carpeta, "usb");
    private string Destino => Path.Combine(_carpeta, "privada");
    private string Paquete => Path.Combine(Origen, "FactuDesk-1.0.1-full.nupkg");

    private PaqueteDeVersiones Publicar(ECDsa? con = null)
    {
        Directory.CreateDirectory(Origen);
        File.WriteAllText(Paquete, "el programa nuevo");
        var suma = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Paquete)));
        var indice = Encoding.UTF8.GetBytes($$"""{"Assets":[{"PackageId":"FactuDesk","Version":"1.0.1","Type":"Full","FileName":"FactuDesk-1.0.1-full.nupkg","SHA256":"{{suma}}"}]}""");
        File.WriteAllBytes(Path.Combine(Origen, PaqueteDeVersiones.Indice), indice);
        File.WriteAllText(Path.Combine(Origen, PaqueteDeVersiones.Firma), Convert.ToBase64String((con ?? _clave).SignData(indice, HashAlgorithmName.SHA256)));
        return new PaqueteDeVersiones(Convert.ToBase64String(_clave.ExportSubjectPublicKeyInfo()));
    }

    private string NoSeInstala(PaqueteDeVersiones p) => Assert.Throws<ReglaNegocioException>(() => p.Traer(Origen, Destino)).Message;

    [Fact]
    public void Una_version_bien_firmada_se_copia_y_se_acepta()
    {
        Publicar().Traer(Origen, Destino);
        Assert.Equal("el programa nuevo", File.ReadAllText(Path.Combine(Destino, "FactuDesk-1.0.1-full.nupkg")));
        Assert.True(File.Exists(Path.Combine(Destino, PaqueteDeVersiones.Indice)));
    }

    [Fact]
    public void Un_paquete_cambiado_no_se_acepta()
    {
        var p = Publicar();
        File.AppendAllText(Paquete, " con algo más");
        Assert.Contains("No se instala nada", NoSeInstala(p), StringComparison.Ordinal);
    }

    [Fact]
    public void Un_indice_cambiado_sin_firmar_o_de_otra_persona_no_se_acepta()
    {
        var p = Publicar();
        var indice = Path.Combine(Origen, PaqueteDeVersiones.Indice);
        File.WriteAllText(indice, File.ReadAllText(indice).Replace("1.0.1\",\"Type", "9.9.9\",\"Type", StringComparison.Ordinal));
        Assert.Contains("No se instala nada", NoSeInstala(p), StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(Origen, PaqueteDeVersiones.Firma), "esto no es una firma");
        Assert.Contains("No se instala nada", NoSeInstala(p), StringComparison.Ordinal);
        File.Delete(Path.Combine(Origen, PaqueteDeVersiones.Firma));
        Assert.Contains("No se instala nada", NoSeInstala(p), StringComparison.Ordinal);
        using var otra = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Assert.Contains("No se instala nada", NoSeInstala(Publicar(otra)), StringComparison.Ordinal);
    }

    [Fact]
    public void Sin_clave_o_sin_versiones_lo_explica()
    {
        Directory.CreateDirectory(Origen);
        Assert.Contains("abre el instalador", Assert.Throws<ReglaNegocioException>(() => new PaqueteDeVersiones("").Traer(Origen, Destino)).Message, StringComparison.Ordinal);
        Assert.Contains("no hay ninguna versión", NoSeInstala(new PaqueteDeVersiones("clave")), StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _clave.Dispose();
        Directory.Delete(_carpeta, recursive: true);
    }
}

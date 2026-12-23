using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using FactuDesk.Infraestructura.BaseDatos;
using FactuDesk.Infraestructura.Seguridad;

namespace FactuDesk.Infraestructura.Pruebas;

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

public class ClavesPruebas
{
    private static readonly RelojFijo Reloj = new(new DateTimeOffset(2027, 1, 15, 10, 0, 0, TimeSpan.FromHours(1)));

    [Fact]
    public void La_clave_de_recuperacion_se_puede_copiar_a_mano_sin_miedo()
    {
        var clave = ClaveRecuperacion.Generar();
        Assert.Matches("^([A-HJ-NP-Z2-9]{5}-){4}[A-HJ-NP-Z2-9]{5}$", clave);
        Assert.Equal(5, ClaveRecuperacion.Grupos(clave).Count);
        Assert.True(ClaveRecuperacion.EsValida(" " + clave.ToLowerInvariant().Replace('-', ' ') + "\n"));
        Assert.NotEqual(clave, ClaveRecuperacion.Generar());

        // Cualquier carácter cambiado se detecta.
        var limpia = ClaveRecuperacion.Limpiar(clave);
        for (var i = 0; i < limpia.Length; i++)
            foreach (var otro in "ABCDEFGHJKLMNPQRSTUVWXYZ23456789".Where(c => c != limpia[i]))
                Assert.False(ClaveRecuperacion.EsValida(limpia[..i] + otro + limpia[(i + 1)..]));
        Assert.False(ClaveRecuperacion.EsValida(limpia[..^1]));
        Assert.False(ClaveRecuperacion.EsValida("O0I1-" + limpia[4..]));
        Assert.False(ClaveRecuperacion.EsValida(null));
    }

    [Fact]
    public void La_clave_de_los_datos_solo_se_abre_con_su_hoja()
    {
        var clave = BaseDatosSqlite.NuevaClave();
        var hoja = ClaveRecuperacion.Generar();
        var json = SobreClave.Cerrar(clave, hoja).AJson();
        Assert.DoesNotContain(Convert.ToBase64String(clave), Encoding.UTF8.GetString(json), StringComparison.Ordinal);
        Assert.DoesNotContain(ClaveRecuperacion.Limpiar(hoja), Encoding.UTF8.GetString(json), StringComparison.Ordinal);
        Assert.Equal(clave, SobreClave.DeJson(json).Abrir(hoja));
        Assert.Throws<ClaveIncorrectaException>(() => SobreClave.DeJson(json).Abrir(ClaveRecuperacion.Generar()));
        Assert.Throws<ClaveIncorrectaException>(() => SobreClave.DeJson(json).Abrir("ABCDE"));
    }

    [Fact]
    public void Un_archivo_de_clave_manipulado_no_se_acepta()
    {
        var hoja = ClaveRecuperacion.Generar();
        var sobre = SobreClave.Cerrar(BaseDatosSqlite.NuevaClave(), hoja);
        var otra = sobre.ClaveCifrada.ToArray();
        otra[0] ^= 1;
        Assert.Throws<ClaveIncorrectaException>(() => (sobre with { ClaveCifrada = otra }).Abrir(hoja));
        Assert.Throws<InvalidDataException>(() => (sobre with { NumeroIteraciones = int.MaxValue }).Abrir(hoja));
        Assert.Throws<InvalidDataException>(() => (sobre with { Version = 2 }).Abrir(hoja));
        Assert.Throws<InvalidDataException>(() => SobreClave.DeJson("no es json"u8));
    }

    [Fact]
    public void Si_Windows_pierde_la_clave_la_hoja_de_recuperacion_la_devuelve()
    {
        using var carpeta = new CarpetaTemporal();
        var datos = new CarpetaDatos(carpeta.En("datos"));
        var ana = new AlmacenClaves(datos, new ProtectorDePrueba("ana"));
        Assert.Equal(EstadoDatos.SinEstrenar, ana.Estado());

        var (clave, hoja) = ana.Crear();
        using (var bd = new BaseDatosSqlite(datos.BaseDatos, clave, Reloj))
        {
            bd.Preparar();
            bd.Escribir(s => { s.Ajustes.Guardar("dato", "sigue aquí"); return 0; });
        }

        Assert.Equal(EstadoDatos.Disponibles, ana.Estado());
        Assert.Throws<InvalidOperationException>(() => ana.Crear());

        // Otro usuario de Windows, o el mismo tras restablecerle la contraseña.
        var otro = new AlmacenClaves(datos, new ProtectorDePrueba("otro"));
        Assert.Equal(EstadoDatos.FaltaLaClave, otro.Estado());
        Assert.Throws<ClaveIncorrectaException>(() => otro.Abrir());
        Assert.Throws<ClaveIncorrectaException>(() => otro.AbrirConRecuperacion(ClaveRecuperacion.Generar()));
        Assert.Equal(EstadoDatos.FaltaLaClave, otro.Estado());

        Assert.Equal(clave, otro.AbrirConRecuperacion(hoja));
        Assert.Equal(EstadoDatos.Disponibles, otro.Estado());
        using var abierta = new BaseDatosSqlite(datos.BaseDatos, otro.Abrir(), Reloj);
        Assert.Equal("sigue aquí", abierta.Leer(s => s.Ajustes.Leer("dato")));
    }

    [Fact]
    public void Una_hoja_nueva_deja_de_valer_la_anterior_para_los_datos_actuales()
    {
        using var carpeta = new CarpetaTemporal();
        var almacen = new AlmacenClaves(new CarpetaDatos(carpeta.Ruta), new ProtectorDePrueba("ana"));
        var (clave, vieja) = almacen.Crear();
        var antigua = almacen.Sobre();
        var nueva = almacen.CambiarRecuperacion(clave);
        Assert.Equal(clave, almacen.Sobre().Abrir(nueva));
        Assert.Throws<ClaveIncorrectaException>(() => almacen.Sobre().Abrir(vieja));
        Assert.Equal(clave, antigua.Abrir(vieja)); // Las copias hechas antes siguen abriéndose con su hoja
    }

    [Fact]
    public void La_contrasena_del_correo_no_se_guarda_en_claro()
    {
        using var carpeta = new CarpetaTemporal();
        var datos = new CarpetaDatos(carpeta.Ruta);
        var secretos = new AlmacenSecretos(datos, new ProtectorDePrueba("ana"));
        Assert.Null(secretos.Leer("correo"));
        secretos.Guardar("correo", "contraseña-secreta");
        Assert.Equal("contraseña-secreta", new AlmacenSecretos(datos, new ProtectorDePrueba("ana")).Leer("correo"));
        Assert.DoesNotContain("secreta", Encoding.Latin1.GetString(File.ReadAllBytes(datos.Secretos)), StringComparison.Ordinal);
        Assert.Null(new AlmacenSecretos(datos, new ProtectorDePrueba("otro")).Leer("correo"));
        secretos.Quitar("correo");
        Assert.Null(secretos.Leer("correo"));
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public void Windows_protege_la_clave_de_verdad()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Solo en Windows");
        var protector = new ProtectorWindows();
        var clave = BaseDatosSqlite.NuevaClave();
        var protegida = protector.Proteger(clave);
        Assert.True(protegida.AsSpan().IndexOf(clave) < 0);
        Assert.Equal(clave, protector.Desproteger(protegida));
        protegida[^1] ^= 1;
        Assert.Throws<CryptographicException>(() => protector.Desproteger(protegida));
    }
}

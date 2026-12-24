using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Tiempo;
using FactuDesk.Infraestructura.BaseDatos;
using FactuDesk.Infraestructura.Seguridad;
using Microsoft.Data.Sqlite;

namespace FactuDesk.Enlace.Datos;

/// <summary>
/// La base de datos de FactuDesk 1.0, abierta con su propio código. No la crea ni la actualiza: si no es exactamente la que conoce, se para.
/// Se abre y se cierra en cada pasada para no estorbar si, entretanto, el usuario restaura una copia.
/// </summary>
public sealed class DatosFactuDesk(CarpetaDatos carpeta, IProtectorLocal protector, IReloj reloj)
{
    private static readonly IReadOnlyList<(int Version, string Suma)> Conocidas = [.. LeerConocidas()];

    public T Con<T>(Func<IBaseDatos, T> trabajo)
    {
        ArgumentNullException.ThrowIfNull(trabajo);
        if (!File.Exists(carpeta.BaseDatos)) throw new EnlaceException("No hay datos de FactuDesk en este ordenador. Ábrelo una vez y vuelve a intentarlo.");
        byte[] clave;
        try
        {
            clave = new AlmacenClaves(carpeta, protector).Abrir();
        }
        catch (Exception e) when (e is ClaveIncorrectaException or CryptographicException or IOException)
        {
            throw new EnlaceException("No se puede abrir la clave de tus datos. Abre FactuDesk: él te dirá qué hacer.", e);
        }

        try
        {
            // La segunda apertura podría crear el archivo. Se hace sin soltar la primera: si FactuDesk está restaurando una copia, no lo puede apartar entre las dos
            using var sujeta = AbrirSiEsConocida(clave);
            using var bd = new BaseDatosSqlite(carpeta.BaseDatos, clave, reloj);
            return trabajo(bd);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(clave);
        }
    }

    private SqliteConnection AbrirSiEsConocida(byte[] clave)
    {
        SQLitePCL.Batteries_V2.Init();
        var cadena = new SqliteConnectionStringBuilder { DataSource = carpeta.BaseDatos, Mode = SqliteOpenMode.ReadOnly, Password = "raw:" + Convert.ToHexStringLower(clave), Pooling = false }.ToString();
        var hechas = new List<(int, string)>();
        var conexion = new SqliteConnection(cadena);
        try
        {
            conexion.Open();
            using var orden = conexion.CreateCommand();
            orden.CommandText = "SELECT version, sha256 FROM migracion ORDER BY version";
            using var filas = orden.ExecuteReader();
            while (filas.Read()) hechas.Add((filas.GetInt32(0), filas.GetString(1)));
        }
        catch (SqliteException e) when (e.SqliteErrorCode is 26 or 1) // No es una base de datos con esa clave, o está a medio crear
        {
            conexion.Dispose();
            throw new EnlaceException("No se pueden abrir los datos de FactuDesk. Ábrelo: él te dirá qué hacer.", e);
        }

        if (hechas.SequenceEqual(Conocidas)) return conexion;
        conexion.Dispose();
        throw new EnlaceException("Tus datos son de una versión de FactuDesk distinta de la que conoce este Enlace. No se ha tocado nada. Necesitas el Enlace que corresponde a tu versión.");
    }

    /// <summary>Las del código con el que se ha compilado, que es el congelado.</summary>
    private static IEnumerable<(int, string)> LeerConocidas()
    {
        var ensamblado = typeof(BaseDatosSqlite).Assembly;
        foreach (var nombre in ensamblado.GetManifestResourceNames().Where(n => n.EndsWith(".sql", StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            using var lector = new StreamReader(ensamblado.GetManifestResourceStream(nombre)!, Encoding.UTF8);
            yield return (int.Parse(nombre[..3], CultureInfo.InvariantCulture), Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(lector.ReadToEnd().ReplaceLineEndings("\n")))));
        }
    }
}

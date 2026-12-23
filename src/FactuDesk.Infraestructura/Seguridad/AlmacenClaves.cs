using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Infraestructura.BaseDatos;

namespace FactuDesk.Infraestructura.Seguridad;

/// <summary>Protege datos para que solo los lea este usuario en este ordenador.</summary>
public interface IProtectorLocal
{
    byte[] Proteger(byte[] datos);
    byte[] Desproteger(byte[] datos);
}

/// <summary>DPAPI: Windows cifra con una clave ligada a la cuenta del usuario.</summary>
[SupportedOSPlatform("windows")]
public sealed class ProtectorWindows : IProtectorLocal
{
    private static readonly byte[] Contexto = "FactuDesk"u8.ToArray();

    public byte[] Proteger(byte[] datos) => ProtectedData.Protect(datos, Contexto, DataProtectionScope.CurrentUser);

    public byte[] Desproteger(byte[] datos) => ProtectedData.Unprotect(datos, Contexto, DataProtectionScope.CurrentUser);
}

/// <summary>Dónde está cada archivo dentro de la carpeta de datos.</summary>
public sealed class CarpetaDatos(string raiz)
{
    public string Raiz { get; } = Path.GetFullPath(raiz);
    public string BaseDatos => Path.Combine(Raiz, "facturacion.db");
    public string Clave => Path.Combine(Raiz, "clave.dat");
    public string Recuperacion => Path.Combine(Raiz, "recuperacion.json");
    public string Secretos => Path.Combine(Raiz, "secretos.dat");
    public string Registros => Path.Combine(Raiz, "registros");
    public string Copias => Path.Combine(Raiz, "copias");
    public string Temporal => Path.Combine(Raiz, "temporal");
}

public enum EstadoDatos
{
    /// <summary>Primera vez: no hay nada.</summary>
    SinEstrenar,
    Disponibles,

    /// <summary>Hay datos, pero Windows no puede abrir la clave (otro usuario, otro ordenador o contraseña restablecida). Hace falta la hoja de recuperación.</summary>
    FaltaLaClave,
}

/// <summary>
/// La clave de la base de datos se guarda dos veces: protegida por la cuenta de Windows, para el uso diario, y cifrada con la clave de
/// recuperación. Nunca se escribe sin proteger.
/// </summary>
public sealed class AlmacenClaves(CarpetaDatos carpeta, IProtectorLocal protector)
{
    public EstadoDatos Estado()
    {
        if (!File.Exists(carpeta.BaseDatos)) return EstadoDatos.SinEstrenar;
        return Leer() is { } clave && Borrar(clave) ? EstadoDatos.Disponibles : EstadoDatos.FaltaLaClave;
    }

    /// <summary>Crea la clave de los datos y la de recuperación. La segunda hay que enseñarla e imprimirla: no se guarda en claro en ningún archivo.</summary>
    public (byte[] Clave, string Recuperacion) Crear()
    {
        if (File.Exists(carpeta.BaseDatos)) throw new InvalidOperationException("Ya hay datos en esta carpeta: crear otra clave los dejaría inaccesibles.");
        var clave = BaseDatosSqlite.NuevaClave();
        var recuperacion = ClaveRecuperacion.Generar();
        Guardar(clave, SobreClave.Cerrar(clave, recuperacion));
        return (clave, recuperacion);
    }

    public byte[] Abrir() => Leer() ?? throw new ClaveIncorrectaException("Windows no ha podido abrir la clave de tus datos. Hace falta la hoja de recuperación.");

    /// <summary>Abre los datos con la hoja de recuperación y vuelve a protegerlos para este usuario de Windows.</summary>
    public byte[] AbrirConRecuperacion(string recuperacion)
    {
        if (!File.Exists(carpeta.Recuperacion)) throw new FileNotFoundException("Falta el archivo «recuperacion.json» junto a los datos. Restaura una copia de seguridad.");
        var sobre = SobreClave.DeJson(File.ReadAllBytes(carpeta.Recuperacion));
        var clave = sobre.Abrir(recuperacion);
        Guardar(clave, sobre);
        return clave;
    }

    public SobreClave Sobre() => SobreClave.DeJson(File.ReadAllBytes(carpeta.Recuperacion));

    /// <summary>Después de restaurar: la clave que manda es la de la copia.</summary>
    public void Guardar(byte[] clave, SobreClave sobre)
    {
        ArgumentNullException.ThrowIfNull(sobre);
        Directory.CreateDirectory(carpeta.Raiz);
        Archivos.EscribirDeUnaVez(carpeta.Recuperacion, sobre.AJson());
        Archivos.EscribirDeUnaVez(carpeta.Clave, protector.Proteger(clave));
    }

    /// <summary>Clave de recuperación nueva. Las copias anteriores se siguen abriendo con la antigua.</summary>
    public string CambiarRecuperacion(byte[] clave)
    {
        var nueva = ClaveRecuperacion.Generar();
        Archivos.EscribirDeUnaVez(carpeta.Recuperacion, SobreClave.Cerrar(clave, nueva).AJson());
        return nueva;
    }

    private byte[]? Leer()
    {
        if (!File.Exists(carpeta.Clave)) return null;
        try
        {
            var clave = protector.Desproteger(File.ReadAllBytes(carpeta.Clave));
            return clave.Length == BaseDatosSqlite.LongitudClave ? clave : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private static bool Borrar(byte[] clave)
    {
        CryptographicOperations.ZeroMemory(clave);
        return true;
    }
}

/// <summary>Contraseña del correo y similares, en un archivo que solo abre este usuario de Windows.</summary>
public sealed class AlmacenSecretos(CarpetaDatos carpeta, IProtectorLocal protector) : ISecretos
{
    private readonly Lock _turno = new();

    public string? Leer(string referencia)
    {
        lock (_turno) return Cargar().GetValueOrDefault(referencia);
    }

    public void Guardar(string referencia, string valor)
    {
        lock (_turno)
        {
            var todos = Cargar();
            todos[referencia] = valor;
            Escribir(todos);
        }
    }

    public void Quitar(string referencia)
    {
        lock (_turno)
        {
            var todos = Cargar();
            if (todos.Remove(referencia)) Escribir(todos);
        }
    }

    private Dictionary<string, string> Cargar()
    {
        if (!File.Exists(carpeta.Secretos)) return [];
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(protector.Desproteger(File.ReadAllBytes(carpeta.Secretos))) ?? [];
        }
        catch (Exception e) when (e is CryptographicException or JsonException)
        {
            return []; // Otro ordenador u otro usuario: la contraseña se vuelve a pedir
        }
    }

    private void Escribir(Dictionary<string, string> todos)
    {
        Directory.CreateDirectory(carpeta.Raiz);
        Archivos.EscribirDeUnaVez(carpeta.Secretos, protector.Proteger(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(todos))));
    }
}

public static class Archivos
{
    /// <summary>El archivo queda entero o como estaba: se escribe aparte, se vuelca al disco y se renombra.</summary>
    public static void EscribirDeUnaVez(string ruta, ReadOnlySpan<byte> contenido)
    {
        var temporal = ruta + ".tmp";
        using (var flujo = new FileStream(temporal, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            flujo.Write(contenido);
            flujo.Flush(flushToDisk: true);
        }

        File.Move(temporal, ruta, overwrite: true);
    }
}

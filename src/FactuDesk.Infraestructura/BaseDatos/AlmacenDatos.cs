using System.Security.Cryptography;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Dominio.Tiempo;
using FactuDesk.Infraestructura.Copias;
using FactuDesk.Infraestructura.Seguridad;
using Microsoft.Data.Sqlite;

namespace FactuDesk.Infraestructura.BaseDatos;

/// <summary>Los datos existen, pero no se pueden leer. No se toca nada: se ofrece restaurar una copia.</summary>
public sealed class DatosDanadosException : Exception
{
    public DatosDanadosException() : base("Hemos detectado un problema en tus datos y no vamos a tocarlos.")
    {
    }

    public DatosDanadosException(string mensaje) : base(mensaje)
    {
    }

    public DatosDanadosException(string mensaje, Exception interna) : base(mensaje, interna)
    {
    }
}

/// <summary>Primer paso al abrir el programa: decide si hay datos, si se pueden abrir y los pone al día.</summary>
public sealed class AlmacenDatos(CarpetaDatos carpeta, AlmacenClaves claves, BaseDatosActual bd, ServicioCopias copias, IReloj reloj)
{
    /// <summary>Remata lo que quedara a medias la última vez y dice en qué situación están los datos.</summary>
    public EstadoDatos Revisar()
    {
        Directory.CreateDirectory(carpeta.Raiz);
        ServicioCopias.Rematar(carpeta, claves, reloj);
        return claves.Estado();
    }

    public void Abrir()
    {
        AbrirCon(claves.Abrir());
        // Se fue la luz justo al crear los datos, antes de enseñar la hoja: se hace otra.
        if (bd.Leer(s => s.Preferencias().ClaveRecuperacion) is null) CambiarRecuperacion();
    }

    /// <summary>Windows no puede abrir la clave: se usa la hoja de recuperación y queda protegida otra vez para este usuario.</summary>
    public void AbrirConRecuperacion(string claveRecuperacion) => AbrirCon(claves.AbrirConRecuperacion(claveRecuperacion));

    /// <summary>Datos nuevos y vacíos. Devuelve la clave de la hoja de recuperación, que también queda dentro para poder imprimirla otra vez.</summary>
    public string Crear()
    {
        var (clave, recuperacion) = claves.Crear();
        AbrirCon(clave);
        bd.Escribir(s =>
        {
            s.Preferencias().ClaveRecuperacion = recuperacion;
            s.Preferencias().IdDatos = Guid.NewGuid().ToString("N");
            s.Auditoria.Anotar("DATOS_CREADOS");
            return true;
        });
        return recuperacion;
    }

    /// <summary>Hoja de recuperación nueva. Las copias que ya hay se siguen abriendo con la antigua.</summary>
    public string CambiarRecuperacion()
    {
        var clave = claves.Abrir();
        try
        {
            var nueva = claves.CambiarRecuperacion(clave);
            bd.Escribir(s =>
            {
                s.Preferencias().ClaveRecuperacion = nueva;
                s.Preferencias().HojaComprobada = false;
                s.Auditoria.Anotar("CLAVE_DE_RECUPERACION_CAMBIADA");
                return true;
            });
            return nueva;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(clave);
        }
    }

    private void AbrirCon(byte[] clave)
    {
        var abierta = new BaseDatosSqlite(carpeta.BaseDatos, clave, reloj);
        try
        {
            abierta.Preparar(() => copias.HacerAntesDeActualizar(abierta));
            if (abierta.Leer(s => ((Sesion)s).Sql.Valor<string>("PRAGMA quick_check(1)")) != "ok") throw new DatosDanadosException();
            bd.Poner(abierta);
        }
        catch (SqliteException e)
        {
            abierta.Dispose();
            throw new DatosDanadosException("Hemos detectado un problema en tus datos y no vamos a tocarlos.", e);
        }
        catch
        {
            abierta.Dispose();
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(clave);
        }
    }
}

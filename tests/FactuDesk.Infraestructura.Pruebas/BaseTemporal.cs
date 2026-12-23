using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Tiempo;
using FactuDesk.Infraestructura.BaseDatos;

namespace FactuDesk.Infraestructura.Pruebas;

internal sealed class RelojFijo(DateTimeOffset ahora) : IReloj
{
    public DateTimeOffset Ahora { get; set; } = ahora;
    public DateOnly Hoy => DateOnly.FromDateTime(Ahora.DateTime);
}

/// <summary>Carpeta propia que desaparece al terminar la prueba.</summary>
internal sealed class CarpetaTemporal : IDisposable
{
    public CarpetaTemporal() => Directory.CreateDirectory(Ruta);

    public string Ruta { get; } = Path.Combine(Path.GetTempPath(), "factudesk-" + Guid.NewGuid().ToString("N"));

    public string En(params string[] partes) => Path.Combine([Ruta, .. partes]);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Ruta, recursive: true);
        }
        catch (IOException)
        {
            // Windows puede tardar en soltar un archivo; la carpeta temporal se limpia sola.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

/// <summary>Base de datos real, cifrada y en disco, con las migraciones aplicadas.</summary>
internal sealed class BaseTemporal : IDisposable
{
    private readonly CarpetaTemporal _carpeta = new();

    public BaseTemporal()
    {
        Bd = new BaseDatosSqlite(_carpeta.En("facturacion.db"), Clave, Reloj);
        Bd.Preparar();
    }

    public byte[] Clave { get; } = BaseDatosSqlite.NuevaClave();
    public RelojFijo Reloj { get; } = new(new DateTimeOffset(2027, 1, 15, 10, 20, 30, TimeSpan.FromHours(1)));
    public BaseDatosSqlite Bd { get; }
    public string Carpeta => _carpeta.Ruta;

    public void ConSql(Action<Sql> trabajo) => Bd.Escribir(s => trabajo(((Sesion)s).Sql));

    public void Dispose()
    {
        Bd.Dispose();
        _carpeta.Dispose();
    }
}

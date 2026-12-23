using System.Reflection;
using System.Text.RegularExpressions;
using FactuDesk.Aplicacion.Facturas;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Fiscal.Verifactu;
using FactuDesk.Infraestructura.BaseDatos;

namespace FactuDesk.Escritorio.Pruebas;

/// <summary>El orden de las piezas (docs/ARCHITECTURE.md §6) se vigila solo: romperlo sin querer es muy fácil y arreglarlo después, muy caro.</summary>
public partial class CapasPruebas
{
    [Fact]
    public void Cada_capa_solo_conoce_a_las_de_abajo()
    {
        static string[] Conoce(Assembly a) => [.. a.GetReferencedAssemblies().Select(r => r.Name!).Where(n => n.StartsWith("FactuDesk", StringComparison.Ordinal)).Order(StringComparer.Ordinal)];
        Assert.Empty(Conoce(typeof(Factura).Assembly));
        Assert.Equal(["FactuDesk.Dominio"], Conoce(typeof(ServicioFacturas).Assembly));
        Assert.Equal(["FactuDesk.Aplicacion", "FactuDesk.Dominio"], Conoce(typeof(ModuloVerifactu).Assembly));
        Assert.Equal(["FactuDesk.Aplicacion", "FactuDesk.Dominio"], Conoce(typeof(BaseDatosSqlite).Assembly));
    }

    [Fact]
    public void Las_reglas_y_los_casos_de_uso_no_dependen_de_bibliotecas_de_nadie()
    {
        foreach (var a in (Assembly[])[typeof(Factura).Assembly, typeof(ServicioFacturas).Assembly])
            Assert.All(a.GetReferencedAssemblies(), r => Assert.True(r.Name!.StartsWith("System", StringComparison.Ordinal) || r.Name.StartsWith("FactuDesk", StringComparison.Ordinal), $"{a.GetName().Name} usa {r.Name}"));
    }

    [Fact]
    public void La_interfaz_no_toca_la_base_de_datos_ni_calcula_impuestos()
    {
        Assert.DoesNotContain(typeof(Programa).Assembly.GetReferencedAssemblies(), r => r.Name!.Contains("Sqlite", StringComparison.OrdinalIgnoreCase));
        var carpeta = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../src/FactuDesk.Escritorio"));
        var archivos = Directory.GetFiles(carpeta, "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)).ToList();
        Assert.True(archivos.Count > 50);
        foreach (var f in archivos)
        {
            var texto = File.ReadAllText(f);
            Assert.False(Prohibido().Match(texto) is { Success: true } mal && mal.Length > 0, $"{Path.GetFileName(f)}: {Prohibido().Match(texto).Value}");
        }
    }

    [GeneratedRegex(@"\bSELECT\b.+\bFROM\b|\bINSERT INTO\b|\bUPDATE\b.+\bSET\b|\bDELETE FROM\b|MidpointRounding|Math\.Round\(")]
    private static partial Regex Prohibido();
}

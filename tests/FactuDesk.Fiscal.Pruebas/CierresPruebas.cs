using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Infraestructura.BaseDatos;
using FactuDesk.Infraestructura.Pdf;
using Microsoft.Data.Sqlite;

namespace FactuDesk.Fiscal.Verifactu.Pruebas;

/// <summary>El programa se mata de verdad, desde fuera y sin avisar, mientras emite facturas.</summary>
public class CierresPruebas
{
    private const string Variable = "FACTUDESK_EMITIR_EN";
    private static readonly byte[] Clave = SHA256.HashData("clave de prueba"u8);

    [Fact]
    public async Task Matar_el_programa_mientras_emite_no_deja_ninguna_factura_a_medias()
    {
        var carpeta = Directory.CreateTempSubdirectory("factudesk-").FullName;
        try
        {
            await MatarVariasVecesAsync(carpeta);
        }
        finally
        {
            Directory.Delete(carpeta, recursive: true);
        }
    }

    private static async Task MatarVariasVecesAsync(string carpeta)
    {
        var anotadas = Path.Combine(carpeta, "emitidas.txt");
        for (var vez = 0; vez < 5; vez++)
        {
            var habia = Lineas(anotadas).Length;
            var programa = Environment.ProcessPath!;
            var orden = new ProcessStartInfo(programa) { RedirectStandardOutput = true, Environment = { [Variable] = carpeta } };
            if (Path.GetFileNameWithoutExtension(programa).Equals("dotnet", StringComparison.OrdinalIgnoreCase)) orden.ArgumentList.Add(typeof(CierresPruebas).Assembly.Location);
            foreach (var a in (string[])["-method", $"*{nameof(Emite_hasta_que_lo_matan)}", "-explicit", "only"]) orden.ArgumentList.Add(a);
            using var otro = Process.Start(orden)!;
            var limite = Stopwatch.StartNew();
            while (Lineas(anotadas).Length < habia + 5)
            {
                Assert.False(otro.HasExited, otro.HasExited ? await otro.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken) : null);
                Assert.True(limite.Elapsed < TimeSpan.FromSeconds(60), "No llega a emitir");
                await Task.Delay(20, TestContext.Current.CancellationToken);
            }

            await Task.Delay(RandomNumberGenerator.GetInt32(120), TestContext.Current.CancellationToken); // En cualquier punto de la siguiente
            otro.Kill(entireProcessTree: true);
            await otro.WaitForExitAsync(TestContext.Current.CancellationToken);

            using var bd = new BaseDatosSqlite(Path.Combine(carpeta, "facturacion.db"), Clave, new RelojMovil());
            using var e = Abrir(bd, nueva: false);
            Assert.Equal("ok", Revisar(bd.Ruta));
            Assert.True(e.Integridad.Comprobar().Correcto, string.Join(" ", e.Integridad.Comprobar().Problemas));
            var facturas = e.Facturas.Listar(new FiltroFacturas { Limite = 10_000 }).Where(f => f.Estado == EstadoFactura.Emitida).ToList();
            Assert.Equal(Enumerable.Range(1, facturas.Count).Select(n => $"F-2027-{n:0000}"), facturas.Select(f => f.NumSerie!).Order(StringComparer.Ordinal));
            Assert.InRange(facturas.Count, Lineas(anotadas).Length, Lineas(anotadas).Length + vez + 1); // Lo que se dijo que estaba emitido, está. A lo sumo sobra una por cada corte
            foreach (var f in facturas) Assert.NotEmpty(e.Facturas.PdfOriginal(f.Id)!);
        }
    }

    /// <summary>No es una prueba: es el programa que se mata en la de arriba.</summary>
    [Fact(Explicit = true)]
    public void Emite_hasta_que_lo_matan()
    {
        if (Environment.GetEnvironmentVariable(Variable) is not { } carpeta) return;
        using var bd = new BaseDatosSqlite(Path.Combine(carpeta, "facturacion.db"), Clave, new RelojMovil());
        var nueva = !File.Exists(bd.Ruta);
        bd.Preparar();
        using var e = Abrir(bd, nueva);
        var cliente = e.Clientes.Listar(new FiltroClientes()).First(c => c.Nombre == "Estudio Norte SL");
        using var anotadas = new StreamWriter(Path.Combine(carpeta, "emitidas.txt"), append: true) { AutoFlush = true };
        for (var i = 0; i < 2000; i++)
        {
            var borrador = e.Facturas.Guardar(e.Facturas.NuevaPara(cliente.Id) with { Lineas = [e.Linea("1", i.ToString(CultureInfo.InvariantCulture) + ".5")] });
            anotadas.WriteLine(e.Facturas.Emitir(borrador.Id, borrador.Revision).NumSerie);
        }
    }

    private static Entorno Abrir(BaseDatosSqlite bd, bool nueva)
    {
        var e = new Entorno(conDatos: nueva, bd: bd, pdf: new GeneradorPdf(), fiscal: x => new ModuloVerifactu(Montaje.Productor, EntornoAeat.Pruebas, x.Certificados, new MarcaDePrueba(), x.Reloj));
        foreach (var t in e.Configuracion.Tratamientos()) e.Tratamiento[t.Codigo] = t.Id;
        return e;
    }

    private static string Revisar(string ruta)
    {
        using var conexion = new SqliteConnection($"Data Source={ruta};Password=raw:{Convert.ToHexStringLower(Clave)};Pooling=False");
        conexion.Open();
        using var orden = conexion.CreateCommand();
        orden.CommandText = "PRAGMA integrity_check";
        return (string)orden.ExecuteScalar()!;
    }

    private static string[] Lineas(string archivo)
    {
        if (!File.Exists(archivo)) return [];
        using var flujo = new StreamReader(new FileStream(archivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        return flujo.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }
}

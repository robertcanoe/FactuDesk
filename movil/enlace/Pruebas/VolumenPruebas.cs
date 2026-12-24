using System.Diagnostics;
using FactuDesk.Enlace.Contrato;

namespace FactuDesk.Enlace.Pruebas;

/// <summary>Con años de facturas tiene que seguir siendo cosa de un momento. FACTURAS=2000 para medirlo.</summary>
public class VolumenPruebas(ServidorDePrueba servidor) : IClassFixture<ServidorDePrueba>
{
    [Fact]
    public async Task Muchas_facturas()
    {
        var cuantas = int.TryParse(Environment.GetEnvironmentVariable("FACTURAS"), out var n) ? n : 200;
        var e = new Entorno();
        var clientes = new[] { e.Norte, e.Marta, e.Sol, e.Mar };
        for (var i = 0; i < cuantas; i++)
            e.Emitir(new DateOnly(2027, 1, 1).AddDays(i * 5 * 365 / cuantas).ToString("yyyy-MM-dd", null), clientes[i % 4], [.. Enumerable.Range(1, 5).Select(l => e.Linea($"{l}", $"{i + l}.25", descripcion: $"Concepto número {l} de la factura {i}"))]);
        using var pc = await Ordenador.ActivarAsync(servidor, e);
        var t = Stopwatch.StartNew();
        await pc.PasarAsync();
        var primera = t.ElapsedMilliseconds;
        t.Restart();
        Assert.Equal(new ResultadoPasada(0, 0, 0, 0, 0), await pc.PasarAsync());
        var repetida = t.ElapsedMilliseconds;
        using var m = await pc.EmparejarAsync();
        t.Restart();
        await m.DescargarAsync();
        Assert.Equal(cuantas, m.Facturas.Count);
        Assert.Equal(Serializacion.Centimos(e.Pendiente()), m.Pendiente);
        TestContext.Current.SendDiagnosticMessage($"{cuantas} facturas: primera pasada {primera} ms, sin cambios {repetida} ms, el móvil descarga y abre en {t.ElapsedMilliseconds} ms");
        Assert.True(repetida < 200 + cuantas * 5, $"Una pasada sin cambios tarda {repetida} ms");
    }
}

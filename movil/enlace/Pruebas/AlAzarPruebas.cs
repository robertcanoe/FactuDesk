using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Enlace.Contrato;
using static FactuDesk.Pruebas.Entorno;

namespace FactuDesk.Enlace.Pruebas;

/// <summary>Una red que se corta sin orden: unas veces antes de que llegue la petición y otras después, cuando ya se ha hecho.</summary>
internal sealed class RedMala(Random azar, double fallos) : DelegatingHandler(new SocketsHttpHandler())
{
    public bool Cortada { get; set; } = true;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (Cortada && azar.NextDouble() < fallos) throw new HttpRequestException("Corte antes de llegar");
        var respuesta = await base.SendAsync(request, cancellationToken);
        if (!Cortada || azar.NextDouble() >= fallos) return respuesta;
        respuesta.Dispose();
        throw new HttpRequestException("Corte después de llegar");
    }
}

/// <summary>
/// Cobros en los dos sitios, repetidos, deshechos y contestados sin orden, con cortes de red y con el ordenador apagándose a mitad. Al final los
/// dos lados tienen que ver lo mismo, y ningún cobro puede haberse perdido ni contado dos veces.
/// </summary>
public class AlAzarPruebas(ServidorDePrueba servidor) : IClassFixture<ServidorDePrueba>
{
    /// <summary>En cada cambio, unas pocas semillas. Para muchas más: SEMILLAS=500.</summary>
    public static TheoryData<int> Semillas => [.. Enumerable.Range(1, int.TryParse(Environment.GetEnvironmentVariable("SEMILLAS"), out var n) ? n : 6)];

    [Theory]
    [MemberData(nameof(Semillas))]
    public async Task Los_dos_lados_acaban_igual(int semilla)
    {
#pragma warning disable CA5394 // No es para cifrar: tiene que poder repetirse
        var azar = new Random(semilla);
        RedMala? red = null;
        using var pc = await Ordenador.ActivarAsync(servidor, Escenarios.JuegoDeDatos(), () => red = new RedMala(new Random(semilla), 0.25));
        red!.Cortada = false;
        await pc.PasarAsync();
        using var m = await pc.EmparejarAsync();
        await m.DescargarAsync();
        string[] facturas = ["F-2027-0003", "F-2027-0007", "F-2027-0008"];
        var (cobros, sobres, enElOrdenador) = (new List<Operacion>(), new Dictionary<Guid, byte[]>(), new List<(string Numero, decimal Importe)>());
        async Task Enviar(Operacion o) => await m.EnviarAsync(o.Uid, sobres[o.Uid] = m.Cerrar(o));

        red.Cortada = true;
        for (var paso = 0; paso < 40; paso++)
        {
            var numero = facturas[azar.Next(3)];
            switch (azar.Next(10))
            {
                case < 4:
                    var o = m.Cobro(numero, $"{azar.Next(1, 150)}.{azar.Next(100):00}", "2027-04-30");
                    cobros.Add(o);
                    await Enviar(o);
                    break;
                case 4 when sobres.Count > 0:
                    var (uid, sobre) = sobres.ElementAt(azar.Next(sobres.Count));
                    await m.EnviarAsync(uid, sobre);
                    break;
                case 5 when cobros.Count > 0:
                    await Enviar(MovilDePrueba.Deshacer(cobros[azar.Next(cobros.Count)]));
                    break;
                case 6 when cobros.Count > 0:
                    await Enviar(MovilDePrueba.Contestar(cobros[azar.Next(cobros.Count)], azar.Next(2) == 0 ? DecisionMovil.Aplicar : DecisionMovil.Descartar));
                    break;
                case 7:
                    var debe = pc.F.Factura(numero).Pendiente;
                    var importe = Math.Min(debe, azar.Next(1, 120));
                    if (importe <= 0) break;
                    pc.F.Cobrar(pc.F.Factura(numero).Id, "2027-04-30", importe.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    enElOrdenador.Add((numero, importe));
                    break;
                default:
                    if (azar.Next(3) == 0)
                    {
                        pc.Reiniciar();
                        red.Cortada = true;
                    }

                    try
                    {
                        await pc.PasarAsync();
                    }
                    catch (EnlaceException) // Cuatro cortes seguidos: ya lo intentará en la siguiente
                    {
                    }

                    break;
            }
        }

        pc.Reiniciar();
        red.Cortada = false;
        await pc.PasarAsync();
        await m.DescargarAsync();

        // Lo mismo en los dos lados
        Assert.Equal(Serializacion.Centimos(pc.F.Pendiente()), m.Pendiente);
        var enFactuDesk = facturas.SelectMany(n => pc.F.Cobros.De(pc.F.Factura(n).Id).Select(c => (Numero: n, Cobro: c))).ToList();
        foreach (var n in facturas) Assert.Equal(Serializacion.Centimos(pc.F.Factura(n).Pendiente), m.Facturas[n].APagar - m.Facturas[n].Cobrado);

        // Cada cobro del móvil tiene una respuesta, y lo que se dice es lo que hay
        foreach (var o in cobros)
        {
            var hay = enFactuDesk.Where(x => x.Cobro.Uid == o.Uid).ToList();
            var respuesta = m.Respuestas[o.Uid];
            Assert.True(respuesta.Estado == EstadoOperacion.Aplicada ? hay is [{ Cobro.Anulado: false }] : hay.Count == 0 || (respuesta.Estado == EstadoOperacion.Descartada && hay is [{ Cobro.Anulado: true }]), $"{o}: {respuesta}");
            if (hay is [var c]) Assert.Equal((o.Numero, Serializacion.Euros(o.Importe!.Value)), (c.Numero, c.Cobro.Importe));
        }

        // Y no hay ninguno que no haya puesto alguien
        Assert.Equal(enElOrdenador.Select(x => x.Importe).Append(200m).Order(), enFactuDesk.Where(x => cobros.All(o => o.Uid != x.Cobro.Uid)).Select(x => x.Cobro.Importe).Order());
        Assert.True(pc.F.Integridad.Comprobar().Correcto);
        Assert.All(m.Facturas.Values, f => Assert.Equal(f.Cobrado, f.Cobros.Where(c => !c.Anulado).Sum(c => c.Importe)));
#pragma warning restore CA5394
    }
}

using System.Globalization;
using System.Xml.Linq;
using FactuDesk.Aplicacion.Contratos;

namespace FactuDesk.Fiscal.Verifactu.Pruebas;

/// <summary>Varios años de facturas seguidas, con los registros de verdad y no con unos de imitación.</summary>
public class CadenaLargaPruebas
{
    private const int Facturas = 1005; // Un envío lleno, que admite mil, y cinco más

    [Fact]
    public async Task Mil_facturas_seguidas_no_dejan_huecos_ni_rompen_la_cadena()
    {
        using var e = Montaje.Crear();
        var aeat = new ServidorAeatDePrueba(() => e.Reloj.Ahora);
        using var hacienda = new ServicioHacienda(e.Bd, e.Modulo(), e.Certificados, aeat, e.Reloj);
        e.Certificados.Lista.Add(new CertificadoInfo("AA", "Ana Ejemplo Ficticio", "89890001K", new DateOnly(2030, 1, 1), "Pruebas"));
        e.Configuracion.Cambiar(p => p.CertificadoHuella = "AA");

        for (var i = 0; i < Facturas; i++)
        {
            e.Reloj.Ahora = e.Reloj.Ahora.AddHours(18); // De enero de 2027 a febrero de 2029
            e.Emitir(e.Borrador(i % 3 == 0 ? e.Marta : e.Norte, e.Linea("1", (10 + i % 90).ToString(CultureInfo.InvariantCulture))));
        }

        // Cada año empieza en el 1 y no se salta ninguno
        var emitidas = e.Facturas.Listar(new FiltroFacturas { Limite = 5000 });
        Assert.Equal(Facturas, emitidas.Count);
        Assert.Equal([2029, 2028, 2027], emitidas.Select(f => f.Fecha!.Value.Year).Distinct());
        Assert.All(emitidas.GroupBy(f => f.Fecha!.Value.Year), anio =>
            Assert.Equal(Enumerable.Range(1, anio.Count()).Select(n => $"F-{anio.Key}-{n:0000}"), anio.Select(f => f.NumSerie!).Order(StringComparer.Ordinal)));

        // Una sola cadena, aunque cambie el año
        var registros = e.Bd.Leer(s => s.Registros.Pendientes(5000));
        Assert.Equal(Enumerable.Range(1, Facturas).Select(n => (long)n), registros.Select(r => (long)r.Secuencia));
        for (var i = 1; i < registros.Count; i++) Assert.Equal(registros[i - 1].Huella, registros[i].Xml().Valor("Encadenamiento/RegistroAnterior/Huella"));
        Assert.Empty(e.Bd.Leer(e.Modulo().ComprobarCadenas));
        Assert.True(e.Integridad.Comprobar().Correcto);

        // Y se comunica entera, sin pasar de mil por envío
        while ((await hacienda.ComunicarAsync(false, TestContext.Current.CancellationToken)).Pendientes > 0) e.Reloj.Ahora = e.Reloj.Ahora.AddMinutes(1);
        Assert.Equal([1000, 5], aeat.Recibidos.Select(m => m.Elements(Espacios.Envio + "RegistroFactura").Count()));
        Assert.Equal(Facturas, aeat.Registro.Count);
        Assert.All(aeat.Registro.Values, r => Assert.Equal("Correcto", r.Estado));
    }
}

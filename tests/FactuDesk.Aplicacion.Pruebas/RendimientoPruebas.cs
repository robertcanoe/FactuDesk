using System.Diagnostics;
using FactuDesk.Aplicacion.Clientes;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Informes;
using FactuDesk.Dominio.Clientes;

namespace FactuDesk.Aplicacion.Pruebas;

/// <summary>
/// Diez años de un autónomo que factura mucho. Tarda en prepararse: solo se ejecuta si se pide
/// («dotnet run --project tests/FactuDesk.Aplicacion.Pruebas -- -explicit only -showLiveOutput»). El resultado está en docs/EXPERIMENTS.md.
/// </summary>
public class RendimientoPruebas
{
    private const int Facturas = 5000;
    private const int Clientes = 5000;

    [Fact(Explicit = true)]
    public void Con_cinco_mil_facturas_todo_sigue_respondiendo_al_momento()
    {
        using var e = new Entorno();
        var clientes = Enumerable.Range(1, Clientes).Select(i => e.Clientes.Guardar(new Cliente { Tipo = TipoCliente.Empresa, Nombre = $"Cliente número {i} SL", Direccion = "C/ Ficticia", CodigoPostal = "14001", Localidad = "Córdoba", IdNumero = Cif(i) }).Cliente).ToList();
        var inicio = new DateOnly(2027, 1, 2);
        for (var i = 0; i < Facturas; i++)
        {
            e.Reloj.Poner(inicio.AddDays(i * 3650 / Facturas).ToString("yyyy-MM-dd", null));
            var f = e.Borrador(clientes[i % Clientes], e.Linea("2", "50", descripcion: $"Trabajo {i}"), e.Linea("1", "12.5", descripcion: "Desplazamiento"));
            e.Facturas.Emitir(f.Id, f.Revision);
        }

        var salida = TestContext.Current.TestOutputHelper!;
        void Medir(string que, int maximo, Action accion)
        {
            accion(); // La primera vez calienta
            var t = Stopwatch.StartNew();
            for (var i = 0; i < 5; i++) accion();
            var ms = t.ElapsedMilliseconds / 5;
            salida.WriteLine($"{que}: {ms} ms");
            Assert.True(ms <= maximo, $"{que}: {ms} ms, y el máximo son {maximo}");
        }

        var anio = e.Reloj.Hoy.Year;
        Medir("Inicio", 300, () => e.Inicio.Resumen());
        Medir("Facturas de un año", 150, () => e.Facturas.Listar(new FiltroFacturas { Anio = anio }));
        Medir("Todas las facturas", 500, () => e.Facturas.Listar(new FiltroFacturas { Limite = 5000 }));
        Medir("Buscar en todos los años", 300, () => e.Facturas.Listar(new FiltroFacturas { Texto = "trabajo 4999" }));
        Medir("Recuento", 300, () => e.Facturas.Contar(new FiltroFacturas()));
        Medir("Clientes", 300, () => e.Clientes.Listar(new FiltroClientes(Limite: Clientes)));
        Medir("Buscar un cliente", 200, () => e.Clientes.Listar(new FiltroClientes("numero 4999", Limite: Clientes)));
        Medir("Clientes recientes", 100, () => e.Clientes.Recientes(""));
        Medir("IVA de un trimestre", 200, () => e.Informes.Iva(Periodo.Trimestre(anio, 1)));
        Medir("Emitir", 200, () =>
        {
            var f = e.Borrador(clientes[0], e.Linea("1", "10"));
            e.Facturas.Emitir(f.Id, f.Revision);
        });
        Medir("Comprobar la integridad", 15_000, () => Assert.True(e.Integridad.Comprobar().Correcto));
    }

    private static string Cif(int n)
    {
        var cifras = n.ToString("0000000", null);
        var suma = cifras.Select((c, i) => i % 2 == 0 ? ((c - '0') * 2 / 10) + ((c - '0') * 2 % 10) : c - '0').Sum();
        return $"B{cifras}{(10 - (suma % 10)) % 10}";
    }
}

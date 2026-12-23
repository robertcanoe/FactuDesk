using FactuDesk.Aplicacion.Cobros;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Dominio.Presupuestos;

namespace FactuDesk.Escritorio.Pruebas;

/// <summary>Medio año de trabajo inventado, para ver las pantallas con contenido.</summary>
internal static class Muestrario
{
    public static async Task<Escenario> ConMedioAnoAsync()
    {
        var e = new Escenario(fecha: "2027-01-11").Estrenado();
        var norte = e.Cliente(email: "admin@norte.example");
        var plaza = e.Cliente("Bar La Plaza SL", "B87654323");
        var marta = e.Cliente("Marta Gil Pérez", "12345678Z", TipoCliente.Particular, email: "marta@ejemplo.example");
        var sol = e.Cliente("Comunidad de Propietarios Sol 5", "H12345674", TipoCliente.Entidad);
        var mar = e.Cliente("Hotel Mar SA", "A12345674");
        e.Articulo("Diseño web", 48, unidad: "HUR");
        e.Articulo("Mantenimiento mensual", 89.95m);
        e.Articulo("Logotipo", 350);
        e.Articulo("Manual impreso", 14.95m, "IVA_4");
        void Cobrar(long f, decimal? importe = null, string? dia = null) => e.P.Cobros.Registrar(new PeticionCobro(Guid.NewGuid(), f, importe ?? e.P.Cobros.Pendiente(f), dia is null ? e.Reloj.Hoy : DateOnly.Parse(dia, null), 1), confirmado: true);

        Cobrar(e.Factura(norte, 1200, "Diseño de la tienda en línea", 30));
        e.Reloj.Poner("2027-02-09");
        Cobrar(e.Factura(mar, 2350, "Web del hotel, primera parte", 30));
        Cobrar(e.Factura(plaza, 100, "Carta en PDF", 15));
        e.Reloj.Poner("2027-03-18");
        Cobrar(e.Factura(mar, 1800, "Web del hotel, segunda parte", 30));
        e.Reloj.Poner("2027-04-06");
        Cobrar(e.Factura(sol, 640, "Página de la comunidad", 30));
        var parcial = e.Factura(mar, 1000, "Fotografías", 60);
        Cobrar(parcial, 500);
        e.Reloj.Poner("2027-05-20");
        var devuelta = e.Factura(plaza, 200, "Carteles", 15);
        Cobrar(devuelta);
        var vencida = e.Factura(norte, 400, "Mantenimiento de primavera", 12);
        e.Reloj.Poner("2027-05-28");
        var abono = e.P.Correcciones.PrepararRectificativa(devuelta, QueHaPasado.DevolucionODescuento, "Devuelve la mitad de los carteles");
        abono = e.P.Facturas.Guardar(abono with { Lineas = [e.Linea("Carteles devueltos", -1, 80)] });
        e.P.Facturas.Emitir(abono.Id, abono.Revision);
        var mal = e.Factura(sol, 90, "Cartel de la piscina");
        e.P.Correcciones.Anular(mal, "Se hizo dos veces");
        e.Reloj.Poner("2027-06-14");
        e.Factura(marta, 250, "Invitaciones de boda", 10);
        e.P.Facturas.Guardar(e.P.Facturas.NuevaPara(plaza.Id) with { Lineas = [e.Linea("Carta de verano", 1, 120)] });

        long Presupuesto(Cliente c, string titulo, decimal precio)
        {
            var p = e.P.Presupuestos.Guardar(e.P.Presupuestos.NuevoPara(c.Id) with { Titulo = titulo, Lineas = [e.Linea(titulo, 1, precio)] });
            return e.P.Presupuestos.Entregar(p).PresupuestoId!.Value;
        }

        e.P.Presupuestos.Rechazar(Presupuesto(plaza, "Rótulo de la entrada", 900));
        e.P.Presupuestos.Aceptar(Presupuesto(mar, "Folleto de temporada", 780));
        Presupuesto(marta, "Álbum de fotos", 300);
        await e.P.Hacienda.ComunicarAsync(yaMismo: true, TestContext.Current.CancellationToken);
        e.Reloj.Poner("2027-06-15");
        e.Factura(norte, 500, "Mantenimiento de verano", 30);
        Directory.CreateDirectory(e.En("usb"));
        e.P.Copias.GuardarDestino(e.En("usb"));
        e.P.Copias.Hacer(FactuDesk.Aplicacion.Contratos.OrigenCopia.Manual);
        Directory.CreateDirectory(e.En("Facturas"));
        _ = (vencida, new Presupuesto());
        return e;
    }
}

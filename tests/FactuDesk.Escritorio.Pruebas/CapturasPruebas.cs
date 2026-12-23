using Avalonia.Headless.XUnit;
using FactuDesk.Escritorio.Modelos;

namespace FactuDesk.Escritorio.Pruebas;

/// <summary>Recorre todas las secciones con datos. Con la variable CAPTURAS guarda una imagen de cada una para revisarlas a ojo.</summary>
public class CapturasPruebas
{
    [AvaloniaFact]
    public async Task Todas_las_secciones_se_abren_con_datos_y_sin_problemas()
    {
        await using var e = await Muestrario.ConMedioAnoAsync();
        await e.AbrirAsync();
        foreach (var (seccion, nombre) in new[] { ("Inicio", "01-inicio"), ("Facturas", "02-facturas"), ("Clientes", "03-clientes"), ("Presupuestos", "04-presupuestos"), ("Productos y servicios", "05-articulos"), ("Informes", "06-informes"), ("Configuración", "07-configuracion") })
        {
            await e.IrAAsync(seccion);
            Assert.True(e.Pagina.Error is null, $"{seccion}: {e.Pagina.Error}");
            e.Captura(nombre);
        }
    }

    [AvaloniaFact]
    public async Task Todas_las_pantallas_de_configuracion_se_abren_sin_problemas()
    {
        await using var e = await Muestrario.ConMedioAnoAsync();
        await e.AbrirAsync();
        var n = 10;
        foreach (var pagina in new[] { "Mis datos", "Impuestos", "Numeración", "Formas de pago", "Hacienda", "Correo", "Copias de seguridad", "Seguridad", "Historial", "Ayuda y versión" })
        {
            await e.IrAAsync("Configuración");
            await e.PulsarAsync(pagina);
            Assert.Equal(pagina, e.Pagina.Titulo);
            Assert.True(e.Pagina.Error is null, $"{pagina}: {e.Pagina.Error}");
            e.Captura($"{n++}-{pagina.ToLowerInvariant().Replace(' ', '-')}");
        }
    }
}

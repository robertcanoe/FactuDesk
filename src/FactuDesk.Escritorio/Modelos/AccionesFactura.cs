using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Facturas;

namespace FactuDesk.Escritorio.Modelos;

/// <summary>Lo que se puede hacer con una factura emitida, igual desde la lista, el detalle o recién emitida.</summary>
public sealed class AccionesFactura(Programa p, IAnfitrion ventana)
{
    public static Pagina PantallaDe(Programa p, IAnfitrion ventana, FacturaResumen f) =>
        f.Estado == EstadoFactura.Borrador ? new ModeloEditor(p, ventana, f.Id) : new ModeloDetalleFactura(p, ventana, f.Id);

    /// <summary>El PDF que se guardó al emitir, en la carpeta Facturas. Si alguien lo borró de ahí, se vuelve a dejar.</summary>
    public string Publicar(long facturaId)
    {
        var d = p.Facturas.DocumentoOriginal(facturaId) ?? throw new Dominio.ReglaNegocioException("Esta factura no tiene PDF. Puedes adjuntarlo desde su detalle.");
        return p.CarpetaFacturas.Guardar(p.Facturas.Obtener(facturaId)!.FechaExpedicion!.Value.Year, d.NombreArchivo, d.Contenido);
    }

    public async Task AbrirPdfAsync(long facturaId) => p.Entorno.Escritorio.Abrir(await Task.Run(() => Publicar(facturaId)));

    public async Task GuardarPdfAsync(long facturaId)
    {
        var d = await Task.Run(() => p.Facturas.DocumentoOriginal(facturaId)) ?? throw new Dominio.ReglaNegocioException("Esta factura no tiene PDF.");
        if (await ventana.Archivos.GuardarComoAsync("Guardar el PDF", d.NombreArchivo, "PDF", "pdf") is not { } ruta) return;
        await File.WriteAllBytesAsync(ruta, d.Contenido);
        ventana.Avisar("PDF guardado");
    }

    public async Task ImprimirAsync(long facturaId)
    {
        var d = await Task.Run(() => p.Facturas.DocumentoOriginal(facturaId)) ?? throw new Dominio.ReglaNegocioException("Esta factura no tiene PDF.");
        await ventana.PreguntarAsync(new DialogoImprimir(p, ventana, d.NombreArchivo, d.Contenido));
    }

    public async Task DuplicadoAsync(long facturaId)
    {
        var d = await Task.Run(() => p.Facturas.Duplicado(facturaId));
        await ventana.PreguntarAsync(new DialogoImprimir(p, ventana, d.NombreArchivo, d.Contenido));
    }

    public async Task<bool> EnviarAsync(long facturaId) => await ventana.PreguntarAsync(new DialogoCorreo(p, ventana, await Task.Run(() => p.Correo.PrepararFactura(facturaId)), esFactura: true));

    public async Task<bool> CobrarAsync(long facturaId) => await ventana.PreguntarAsync(new DialogoCobro(p, ventana, facturaId));

    public async Task OtraIgualAsync(long facturaId) => await ventana.IrASeccionAsync(Seccion.Facturas, new ModeloEditor(p, ventana, await Task.Run(() => p.Facturas.Duplicar(facturaId))));

    /// <summary>Pregunta qué ha pasado y abre lo que corresponda.</summary>
    public async Task<bool> CorregirAsync(long facturaId)
    {
        if (await ventana.PreguntarAsync(new DialogoCorregir(p, ventana, facturaId)) is not { } resultado) return false;
        if (resultado.BorradorId is { } id) await ventana.IrAsync(new ModeloEditor(p, ventana, id));
        else p.Fondo.Avisar();
        ventana.Refrescar();
        return true;
    }
}

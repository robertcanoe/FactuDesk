using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Impuestos;
using FactuDesk.Dominio.Tiempo;

namespace FactuDesk.Aplicacion.Informes;

/// <summary>Cifras para uno mismo y para el asesor. Qué fecha cuenta en cada informe está en docs/ARCHITECTURE.md §8.</summary>
public sealed class ServicioInformes(IBaseDatos bd, IReloj reloj)
{
    public Informe Ventas(Periodo p) => bd.Leer(s =>
    {
        var meses = s.Informes.VentasPorMes(p.Desde, p.Hasta);
        return new Informe
        {
            Titulo = "Ventas por meses", Periodo = p.Nombre, Columnas = [new("Mes"), new("Facturas", TipoColumna.Entero), new("Base, sin IVA", TipoColumna.Importe)],
            Filas = [.. meses.Select(m => new object?[] { Periodo.Mes(m.Anio, m.Mes).Nombre, m.Facturas, m.Base })], Totales = ["Total", meses.Sum(m => m.Facturas), meses.Sum(m => m.Base)],
            Notas = ["Por fecha de factura y sin IVA. Las rectificativas ya están restadas y las anuladas no cuentan."],
        };
    });

    public Informe PorCliente(Periodo p) => bd.Leer(s =>
    {
        var clientes = s.Informes.VentasPorCliente(p.Desde, p.Hasta);
        return new Informe
        {
            Titulo = "Ventas por cliente", Periodo = p.Nombre,
            Columnas = [new("Cliente"), new("NIF"), new("Facturas", TipoColumna.Entero), new("Base", TipoColumna.Importe), new("IVA", TipoColumna.Importe), new("Total", TipoColumna.Importe)],
            Filas = [.. clientes.Select(c => new object?[] { c.Nombre, c.IdNumero, c.Facturas, c.Base, c.Cuota, c.Base + c.Cuota })],
            Totales = ["Total", null, clientes.Sum(c => c.Facturas), clientes.Sum(c => c.Base), clientes.Sum(c => c.Cuota), clientes.Sum(c => c.Base + c.Cuota)],
            Notas = ["Por fecha de factura.", "Si con un cliente pasas de 3.005,06 € al año, IVA incluido, puede tocar declararlo en el modelo 347. Tu asesor lo sabe."],
        };
    });

    public Informe Iva(Periodo p) => bd.Leer(s =>
    {
        var tipos = s.Informes.Iva(p.Desde, p.Hasta);
        return new Informe
        {
            Titulo = "IVA repercutido", Periodo = p.Nombre, Columnas = [new("Tipo"), new("Base", TipoColumna.Importe), new("Cuota", TipoColumna.Importe), new("Recargo", TipoColumna.Importe)],
            Filas = [.. tipos.Select(t => new object?[] { Nombre(t), t.Base, t.Calificacion == "S1" ? t.Cuota : null, t.Recargo == 0 && t.PorcentajeRecargo is null ? null : t.Recargo })],
            Totales = ["Total", tipos.Sum(t => t.Base), tipos.Sum(t => t.Cuota), tipos.Sum(t => t.Recargo) is var r && r == 0 ? null : r],
            Notas =
            [
                "Cuenta la fecha en que se hizo el trabajo, no la de la factura. Las rectificativas cuentan cuando se emiten.",
                "Solo incluye tus ventas. Faltan tus gastos para calcular el modelo 303.",
            ],
        };
    });

    public Informe Retenciones(Periodo p) => bd.Leer(s =>
    {
        var clientes = s.Informes.Retenciones(p.Desde, p.Hasta);
        return new Informe
        {
            Titulo = "Retenciones de IRPF que te han hecho", Periodo = p.Nombre, Columnas = [new("Cliente"), new("NIF"), new("Base", TipoColumna.Importe), new("Retención", TipoColumna.Importe)],
            Filas = [.. clientes.Select(c => new object?[] { c.Nombre, c.IdNumero, c.BaseRetencion, c.Retencion })],
            Totales = ["Total", null, clientes.Sum(c => c.BaseRetencion), clientes.Sum(c => c.Retencion)],
            Notas = ["Por fecha de factura. Tu cliente ingresa la retención cuando te paga: compáralo con el certificado que te envíe."],
        };
    });

    public Informe Cobros(Periodo p) => bd.Leer(s =>
    {
        var cobros = s.Informes.Cobros(p.Desde, p.Hasta);
        return new Informe
        {
            Titulo = "Cobros", Periodo = p.Nombre, Columnas = [new("Fecha", TipoColumna.Fecha), new("Factura"), new("Cliente"), new("Cómo"), new("Importe", TipoColumna.Importe)],
            Filas = [.. cobros.Select(c => new object?[] { c.Fecha, c.NumSerie, c.ClienteNombre, c.FormaPago, c.Importe })], Totales = ["Total", null, null, null, cobros.Sum(c => c.Importe)],
            Notas = ["Lo que ha entrado de verdad, por fecha de cobro. Los ajustes entre facturas no cuentan."],
        };
    });

    /// <summary>Lo que se debe hoy, de cualquier año.</summary>
    public Informe Pendiente() => bd.Leer(s =>
    {
        var facturas = s.Facturas.Listar(new FiltroFacturas { Vista = VistaFacturas.Pendientes, Ascendente = true, Limite = 100_000 }, reloj.Hoy);
        return new Informe
        {
            Titulo = "Pendiente de cobro", Periodo = $"A {Formato.Fecha(reloj.Hoy)}",
            Columnas = [new("Factura"), new("Fecha", TipoColumna.Fecha), new("Vence", TipoColumna.Fecha), new("Cliente"), new("Total", TipoColumna.Importe), new("Cobrado", TipoColumna.Importe), new("Pendiente", TipoColumna.Importe)],
            Filas = [.. facturas.Select(f => new object?[] { f.NumSerie, f.Fecha, f.Vencimiento, f.ClienteNombre, f.TotalPagar, f.Cobrado, f.Pendiente })],
            Totales = ["Total", null, null, null, facturas.Sum(f => f.TotalPagar), facturas.Sum(f => f.Cobrado), facturas.Sum(f => f.Pendiente)],
            Notas = ["Importes que paga el cliente, con IVA y sin la retención."],
        };
    });

    public Informe Facturas(FiltroFacturas filtro) => bd.Leer(s =>
    {
        var facturas = s.Facturas.Listar(filtro with { Limite = 100_000 }, reloj.Hoy);
        var vigentes = facturas.Where(f => f.Estado == Dominio.Facturas.EstadoFactura.Emitida).ToList();
        return new Informe
        {
            Titulo = "Facturas", Periodo = filtro.Vista switch
            {
                VistaFacturas.Pendientes => "Pendientes de cobro",
                VistaFacturas.Vencidas => "Vencidas",
                VistaFacturas.ADevolver => "A devolver",
                VistaFacturas.Borradores => "Borradores",
                VistaFacturas.Descartadas => "Descartadas",
                _ => filtro.Anio is { } a ? Periodo.Anio(a).Nombre : "Todas",
            },
            Columnas = [new("Número"), new("Fecha", TipoColumna.Fecha), new("Cliente"), new("Total factura", TipoColumna.Importe), new("A pagar", TipoColumna.Importe), new("Cobrado", TipoColumna.Importe), new("Pendiente", TipoColumna.Importe), new("Situación")],
            Filas = [.. facturas.Select(f => new object?[] { f.NumSerie ?? "Borrador", f.Fecha, f.ClienteNombre, f.TotalFactura, f.TotalPagar, f.Cobrado, f.Pendiente, Situacion(f) })],
            Totales = ["Total", null, null, vigentes.Sum(f => f.TotalFactura), vigentes.Sum(f => f.TotalPagar), vigentes.Sum(f => f.Cobrado), vigentes.Sum(f => f.Pendiente), null],
            Notas = ["Las anuladas aparecen, pero no suman."],
        };
    });

    /// <summary>
    /// Libro registro desde el 1 de enero hasta el final del periodo elegido: para importarlo en el modelo 303 o el 130, la AEAT no admite que
    /// se parta por trimestres.
    /// </summary>
    public LibroExpedidas Libro(Periodo p) => bd.Leer(s =>
    {
        var emisor = s.Emisores.Vigente() ?? throw new ReglaNegocioException("Rellena antes tus datos en Configuración.");
        var perfil = s.Preferencias().PerfilFiscal;
        DateOnly desde = new(p.Hasta.Year, 1, 1), hasta = p.Hasta;
        return new LibroExpedidas(emisor.Nif, emisor.NombreFiscal, hasta.Year, new Periodo(desde, hasta, $"Del {Formato.Fecha(desde)} al {Formato.Fecha(hasta)}"), perfil.Actividad, perfil.Epigrafe, s.Informes.Libro(desde, hasta));
    });

    private string Situacion(FacturaResumen f) => f.Estado switch
    {
        Dominio.Facturas.EstadoFactura.Anulada => "Anulada",
        Dominio.Facturas.EstadoFactura.Borrador => "Borrador",
        Dominio.Facturas.EstadoFactura.Descartada => "Descartada",
        _ => f.Cobro(reloj.Hoy) switch
        {
            Dominio.Cobros.SituacionCobro.Cobrada => "Cobrada",
            Dominio.Cobros.SituacionCobro.Vencida => "Vencida",
            Dominio.Cobros.SituacionCobro.Parcial => "Parcial",
            Dominio.Cobros.SituacionCobro.ADevolver => "A devolver",
            _ => "Pendiente",
        },
    };

    private static string Nombre(IvaTipo t) => t.Exencion switch
    {
        "E5" => "Venta a otro país de la UE",
        "E2" => "Exportación",
        not null => "Exento",
        _ when t.Calificacion == "S2" => "Lo declara el cliente",
        _ when t.Calificacion is "N1" or "N2" => "No sujeto",
        _ when t.PorcentajeRecargo is { } r => $"{Porcentaje.Texto(t.Tipo ?? 0)} + recargo {Porcentaje.Texto(r)}",
        _ => Porcentaje.Texto(t.Tipo ?? 0),
    };
}

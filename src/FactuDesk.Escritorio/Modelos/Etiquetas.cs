using Avalonia;
using Avalonia.Media;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Cobros;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Presupuestos;

namespace FactuDesk.Escritorio.Modelos;

public enum Tono
{
    Neutro,
    Bien,
    Dato,
    Ojo,
    Mal,
}

/// <summary>El estado de algo, siempre con icono y palabra. Los colores salen del sistema visual.</summary>
public sealed record Etiqueta(string Texto, string Icono, Tono Tono)
{
    public IBrush? Tinta => Recurso<IBrush>(Tono.ToString());

    public IBrush? Fondo => Recurso<IBrush>(Tono + "Fondo");

    public Geometry? Dibujo => Recurso<Geometry>("Icono." + Icono);

    internal static T? Recurso<T>(string clave) where T : class => Application.Current is { } app && app.TryGetResource(clave, app.ActualThemeVariant, out var valor) ? valor as T : null;
}

public static class Etiquetas
{
    public static readonly Etiqueta Borrador = new("Borrador", "Editar", Tono.Neutro);
    public static readonly Etiqueta Anulada = new("Anulada", "Anulada", Tono.Neutro);
    public static readonly Etiqueta Descartada = new("Descartada", "Borrar", Tono.Neutro);

    public static Etiqueta De(FacturaResumen f, DateOnly hoy) => f.Estado switch
    {
        EstadoFactura.Borrador => Borrador,
        EstadoFactura.Anulada => Anulada,
        EstadoFactura.Descartada => Descartada,
        _ => f.Cobro(hoy) switch
        {
            SituacionCobro.Cobrada => new("Cobrada", "Hecho", Tono.Bien),
            SituacionCobro.Parcial => new("Parcial", "Parcial", Tono.Dato),
            SituacionCobro.Vencida => new("Vencida", "Aviso", Tono.Mal),
            SituacionCobro.ADevolver => new("A devolver", "Deshacer", Tono.Ojo),
            _ => new("Pendiente", "Circulo", Tono.Dato),
        },
    };

    public static Etiqueta? De(SituacionHacienda situacion) => situacion switch
    {
        SituacionHacienda.Comunicada => new("Comunicada", "Hecho", Tono.Bien),
        SituacionHacienda.EnEspera => new("En espera", "Reloj", Tono.Neutro),
        SituacionHacienda.Revisar => new("Revisar", "Aviso", Tono.Ojo),
        SituacionHacienda.Rechazada => new("Rechazada", "Error", Tono.Mal),
        _ => null,
    };

    public static Etiqueta De(PresupuestoResumen p, DateOnly hoy)
    {
        ArgumentNullException.ThrowIfNull(p);
        return p.Estado switch
        {
            EstadoPresupuesto.Aceptado => new("Aceptado", "Hecho", Tono.Bien),
            EstadoPresupuesto.Rechazado => new("Rechazado", "Cerrar", Tono.Neutro),
            EstadoPresupuesto.Facturado => new(p.FacturaNumero is null ? "Facturado" : $"Facturado: {p.FacturaNumero}", "Adelante", Tono.Bien),
            EstadoPresupuesto.Borrador => Borrador,
            EstadoPresupuesto.Descartado => Descartada,
            _ when p.ValidoHasta is { } v && v < hoy => new("Caducado", "Aviso", Tono.Ojo),
            _ when p.ValidoHasta is { } v && v.DayNumber - hoy.DayNumber <= 7 => new(v == hoy ? "Esperando, vence hoy" : $"Esperando, vence en {Aplicacion.Documentos.Formato.Plural(v.DayNumber - hoy.DayNumber, "día", "días")}", "Reloj", Tono.Dato),
            _ => new("Esperando respuesta", "Reloj", Tono.Dato),
        };
    }
}

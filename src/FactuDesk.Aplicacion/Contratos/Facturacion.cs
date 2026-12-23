using FactuDesk.Dominio.Cobros;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Presupuestos;

namespace FactuDesk.Aplicacion.Contratos;

/// <summary>Cómo va la comunicación de una factura con Hacienda. Es independiente del cobro.</summary>
public enum SituacionHacienda
{
    /// <summary>Borrador, importada o recuperada: no hay nada que comunicar.</summary>
    NoProcede,
    EnEspera,
    Comunicada,

    /// <summary>Aceptada, pero con un dato que hay que arreglar.</summary>
    Revisar,
    Rechazada,
}

public sealed record FacturaResumen
{
    public long Id { get; init; }
    public EstadoFactura Estado { get; init; }
    public Procedencia Procedencia { get; init; }
    public TipoFactura Tipo { get; init; }
    public string? NumSerie { get; init; }
    public DateOnly? Fecha { get; init; }
    public DateOnly? Vencimiento { get; init; }
    public long? ClienteId { get; init; }
    public string ClienteNombre { get; init; } = "";
    public decimal TotalFactura { get; init; }
    public decimal TotalPagar { get; init; }
    public decimal Cobrado { get; init; }
    public decimal Pendiente => TotalPagar - Cobrado;
    public SituacionHacienda Hacienda { get; init; }
    public DateTimeOffset ActualizadaEn { get; init; }

    public SituacionCobro Cobro(DateOnly hoy) => ReglasCobro.Situacion(TotalPagar, Cobrado, Vencimiento, hoy);
}

public enum VistaFacturas
{
    Todas,
    Pendientes,
    Vencidas,

    /// <summary>Se ha cobrado de más: por una devolución, un descuento o una equivocación.</summary>
    ADevolver,
    Cobradas,
    Borradores,
    Descartadas,
}

public enum OrdenFacturas
{
    Fecha,
    Numero,
    Cliente,
    Total,
}

public sealed record FiltroFacturas
{
    public VistaFacturas Vista { get; init; }
    public string Texto { get; init; } = "";

    /// <summary>Solo para las listas de todas y de cobradas. Lo que se debe se debe, sea del año que sea, y los borradores aún no son de ninguno.</summary>
    public int? Anio { get; init; }
    public long? ClienteId { get; init; }
    public DateOnly? Desde { get; init; }
    public DateOnly? Hasta { get; init; }
    public decimal? ImporteMinimo { get; init; }
    public decimal? ImporteMaximo { get; init; }
    public OrdenFacturas Orden { get; init; }
    public bool Ascendente { get; init; }
    public int Limite { get; init; } = 500;
}

/// <param name="DeOtrosAnios">Las que saldrían en la misma lista si no se mirara el año.</param>
public sealed record RecuentoFacturas(int Todas, int Pendientes, int Vencidas, int ADevolver, int Cobradas, int Borradores, int DeOtrosAnios);

public interface IFacturas
{
    Factura? Obtener(long id);
    long InsertarBorrador(Factura borrador, string textoBusqueda);

    /// <summary>Devuelve falso si otro cambio se adelantó (la revisión no coincide).</summary>
    bool ActualizarBorrador(Factura borrador, string textoBusqueda);
    void CambiarEstadoBorrador(long id, EstadoFactura nuevo, DateTimeOffset cuando);

    /// <summary>Congela el borrador con todos sus datos definitivos.</summary>
    void Emitir(Factura definitiva, string textoBusqueda);
    void Anular(long id, string motivo, DateTimeOffset cuando);
    void CambiarNotaInterna(long id, string? nota, DateTimeOffset cuando);
    IReadOnlyList<FacturaResumen> Listar(FiltroFacturas filtro, DateOnly hoy);
    RecuentoFacturas Contar(FiltroFacturas filtro, DateOnly hoy);
    FacturaResumen? Resumen(long id);
    IReadOnlyList<int> Ejercicios();

    /// <summary>Las que corrigen o sustituyen a esta.</summary>
    IReadOnlyList<FacturaResumen> QueCorrigen(long id);

    /// <summary>Un borrador a medias que corrige a esta factura.</summary>
    long? BorradorQueCorrige(long id);
    FacturaResumen? PorNumero(string numSerie, int anio);
    long? DePresupuesto(long presupuestoId);
    DateOnly? UltimaFecha(long serieId);

    /// <summary>Id de las facturas emitidas con este programa, para repasar su integridad.</summary>
    IReadOnlyList<long> Emitidas();
}

public interface ICobros
{
    Cobro? Obtener(long id);
    IReadOnlyList<Cobro> DeFactura(long facturaId);
    bool Existe(Guid uid);
    long Insertar(Cobro cobro);
    void Anular(long id, string motivo, DateTimeOffset cuando);
    decimal CobradoDe(long facturaId);
}

public sealed record PresupuestoResumen
{
    public long Id { get; init; }
    public EstadoPresupuesto Estado { get; init; }
    public string? NumSerie { get; init; }
    public DateOnly Fecha { get; init; }
    public DateOnly? ValidoHasta { get; init; }
    public long? ClienteId { get; init; }
    public string ClienteNombre { get; init; } = "";
    public string? Titulo { get; init; }
    public decimal Total { get; init; }
    public decimal TotalPagar { get; init; }
    public long? FacturaId { get; init; }
    public string? FacturaNumero { get; init; }
}

public enum VistaPresupuestos
{
    Todos,
    Esperando,
    Aceptados,
    Facturados,
    Rechazados,
    Borradores,
}

public interface IPresupuestos
{
    Presupuesto? Obtener(long id);
    long Insertar(Presupuesto presupuesto);
    bool Actualizar(Presupuesto presupuesto);
    void CambiarEstado(Presupuesto presupuesto);
    IReadOnlyList<PresupuestoResumen> Listar(VistaPresupuestos vista, string texto, long? clienteId, int limite);
    IReadOnlyDictionary<VistaPresupuestos, int> Contar();
}

public enum ClaseDocumento
{
    Factura,
    Duplicado,
    Presupuesto,
    FacturaElectronica,
}

public sealed record DocumentoGuardado
{
    public long Id { get; init; }
    public ClaseDocumento Clase { get; init; }
    public long? FacturaId { get; init; }
    public long? PresupuestoId { get; init; }
    public int RevisionDoc { get; init; } = 1;
    public string NombreArchivo { get; init; } = "";
    public string Mime { get; init; } = "application/pdf";
    public byte[] Contenido { get; init; } = [];
    public string Sha256 { get; init; } = "";
    public DateTimeOffset CreadoEn { get; init; }
}

/// <summary>PDF y otros archivos. Se añaden; nunca se cambian ni se borran.</summary>
public interface IDocumentos
{
    long Insertar(DocumentoGuardado documento);
    DocumentoGuardado? Obtener(long id);
    DocumentoGuardado? OriginalDeFactura(long facturaId);
    DocumentoGuardado? UltimoDePresupuesto(long presupuestoId);
}

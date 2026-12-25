namespace FactuDesk.Enlace.Contrato;

// Lo que ve el móvil. Los importes van en céntimos enteros; las cantidades y los porcentajes, como texto con punto decimal.
// Solo lo que hace falta: ni notas internas, ni borradores, ni cuentas bancarias, ni registros de Hacienda.

/// <summary>Un paquete publicado: su versión y la suma de su sobre cifrado.</summary>
public sealed record ReferenciaPaquete(int Version, string Suma);

/// <summary>El paquete que manda: totales, y qué versión de cada uno de los demás forma parte de la misma foto.</summary>
public sealed record Resumen
{
    public const string Paquete = "resumen";

    public int Formato { get; init; } = Serializacion.Formato;
    public required DateTimeOffset GeneradoEn { get; init; }
    public required EdicionDatos Edicion { get; init; }
    public required string Negocio { get; init; }
    public required IReadOnlyList<FormaDePago> FormasPago { get; init; }
    public required IReadOnlyList<ResumenAnio> Anios { get; init; }

    /// <summary>Lo que se debe hoy, para que el móvil compruebe que sus cuentas dan lo mismo.</summary>
    public required PendienteTotal Pendiente { get; init; }
    public IReadOnlyDictionary<string, ReferenciaPaquete> Paquetes { get; init; } = new Dictionary<string, ReferenciaPaquete>();
}

public enum EdicionDatos
{
    Pruebas,
    Real,
}

public sealed record FormaDePago(long Id, string Nombre, bool Efectivo);

public sealed record PendienteTotal(long Importe, int Facturas);

/// <summary>Las cifras de un año, tal como las da el escritorio. Doce posiciones, de enero a diciembre; cuatro, por trimestres.</summary>
public sealed record ResumenAnio
{
    public required int Anio { get; init; }

    /// <summary>Sin IVA y por fecha de factura, con las rectificativas ya restadas.</summary>
    public required IReadOnlyList<long> Facturado { get; init; }
    public required IReadOnlyList<int> Facturas { get; init; }

    /// <summary>Lo que ha entrado de verdad, por fecha de cobro.</summary>
    public required IReadOnlyList<long> Cobrado { get; init; }
    public required IReadOnlyList<VentasDeCliente> Clientes { get; init; }
    public required IReadOnlyList<Trimestre> Trimestres { get; init; }
}

/// <param name="Cliente">Nulo si no está en la lista: se facturó sin ficha, o está bloqueado.</param>
public sealed record VentasDeCliente(string Nombre, long Facturado, Guid? Cliente = null);

/// <param name="Base">Por la fecha que manda para el IVA, que no siempre es la de la factura.</param>
/// <param name="Recargo">De equivalencia. Casi siempre cero.</param>
/// <param name="Retenciones">Por fecha de factura.</param>
public sealed record Trimestre(long Base, long Iva, long Recargo, long Retenciones);

public sealed record PaqueteClientes(int Formato, IReadOnlyList<ClientePublicado> Clientes)
{
    public const string Paquete = "clientes";
}

public sealed record ClientePublicado
{
    public required Guid Uid { get; init; }
    public required string Nombre { get; init; }
    public required TipoDeCliente Tipo { get; init; }
    public string? Nif { get; init; }
    public string? Direccion { get; init; }
    public string? CodigoPostal { get; init; }
    public string? Localidad { get; init; }
    public string? Provincia { get; init; }
    public string? Pais { get; init; }
    public string? Email { get; init; }
    public string? Telefono { get; init; }

    /// <summary>Cuándo aceptó recibir las facturas en formato electrónico. Si no consta, el móvil avisa antes de compartir.</summary>
    public DateOnly? AceptaElectronica { get; init; }
    public bool Archivado { get; init; }
    public long FacturadoTotal { get; init; }
}

public enum TipoDeCliente
{
    Empresa,
    Particular,
    Entidad,
    Administracion,
}

public sealed record PaqueteFacturas(int Formato, int Anio, IReadOnlyList<FacturaPublicada> Facturas)
{
    public static string Paquete(int anio) => $"facturas-{anio:0000}";
}

public sealed record FacturaPublicada
{
    public required Guid Uid { get; init; }
    public required string Numero { get; init; }
    public required EstadoPublicado Estado { get; init; }
    public bool Rectificativa { get; init; }
    public required DateOnly Fecha { get; init; }

    /// <summary>Cuándo se hizo el trabajo, si no fue el mismo día.</summary>
    public DateOnly? FechaTrabajo { get; init; }
    public DateOnly? Vence { get; init; }
    public Guid? Cliente { get; init; }
    public required string ClienteNombre { get; init; }
    public string? ClienteNif { get; init; }
    public long Base { get; init; }
    public long Iva { get; init; }
    public long Recargo { get; init; }
    public long Total { get; init; }
    public string? PorcentajeRetencion { get; init; }
    public long Retencion { get; init; }
    public long Suplidos { get; init; }

    /// <summary>Lo que paga el cliente: el total, menos la retención, más los suplidos.</summary>
    public required long APagar { get; init; }
    public required long Cobrado { get; init; }
    public string? FormaPago { get; init; }
    public string? Observaciones { get; init; }
    public IReadOnlyList<LineaPublicada> Lineas { get; init; } = [];
    public IReadOnlyList<CobroPublicado> Cobros { get; init; } = [];
    public IReadOnlyList<ReferenciaFactura>? Corrige { get; init; }
    public IReadOnlyList<ReferenciaFactura>? CorregidaPor { get; init; }

    /// <summary>Nulo si el PDF no se sube: es antigua, o ocupa demasiado. Está en el ordenador.</summary>
    public DocumentoPublicado? Pdf { get; init; }
}

public enum EstadoPublicado
{
    Emitida,
    Anulada,
}

public sealed record ReferenciaFactura(Guid Uid, string Numero);

/// <param name="Suma">SHA-256 del PDF original. El móvil comprueba que comparte exactamente ese archivo.</param>
public sealed record DocumentoPublicado(string Id, string Nombre, int Tamano, string Suma);

/// <param name="Cantidad">Nula en las líneas que solo llevan texto.</param>
public sealed record LineaPublicada(string Descripcion, string? Cantidad = null, string? Unidad = null, string? Precio = null, string? Descuento = null, long? Importe = null, string? Iva = null);

public sealed record CobroPublicado
{
    public required Guid Uid { get; init; }
    public required ClaseDeCobro Clase { get; init; }
    public required DateOnly Fecha { get; init; }
    public required long Importe { get; init; }
    public string? Forma { get; init; }
    public string? Nota { get; init; }
    public bool Anulado { get; init; }
    public string? MotivoAnulacion { get; init; }

    /// <summary>Se apuntó desde el móvil: se puede deshacer desde él.</summary>
    public bool DelMovil { get; init; }
}

public enum ClaseDeCobro
{
    Cobro,
    Devolucion,

    /// <summary>Saldo que el programa pasa de una factura a otra al corregirla. No es dinero.</summary>
    Ajuste,
}

public sealed record PaquetePresupuestos(int Formato, int Anio, IReadOnlyList<PresupuestoPublicado> Presupuestos)
{
    public static string Paquete(int anio) => $"presupuestos-{anio:0000}";
}

public sealed record PresupuestoPublicado
{
    public required Guid Uid { get; init; }
    public required string Numero { get; init; }
    public int Revision { get; init; }
    public required EstadoDePresupuesto Estado { get; init; }
    public required DateOnly Fecha { get; init; }
    public DateOnly? ValidoHasta { get; init; }
    public Guid? Cliente { get; init; }
    public required string ClienteNombre { get; init; }
    public string? Titulo { get; init; }
    public long Base { get; init; }
    public long Iva { get; init; }
    public long Recargo { get; init; }
    public long Total { get; init; }
    public long Retencion { get; init; }
    public long APagar { get; init; }
    public string? Observaciones { get; init; }
    public IReadOnlyList<LineaPublicada> Lineas { get; init; } = [];
    public string? Factura { get; init; }
    public DocumentoPublicado? Pdf { get; init; }
}

public enum EstadoDePresupuesto
{
    Entregado,
    Aceptado,
    Rechazado,
    Facturado,
}

/// <summary>Qué ha hecho el ordenador con lo que apuntó el móvil.</summary>
public sealed record PaqueteCobrosMovil(int Formato, IReadOnlyList<OperacionResuelta> Operaciones)
{
    public const string Paquete = "cobros-movil";
}

/// <param name="Cobro">Solo en las que esperan respuesta: el cobro entero. Así se puede contestar desde otro móvil, si el que lo apuntó se ha perdido.</param>
public sealed record OperacionResuelta(Guid Uid, EstadoOperacion Estado, DateTimeOffset En, MotivoOperacion? Motivo = null, Operacion? Cobro = null);

public enum EstadoOperacion
{
    Aplicada,

    /// <summary>No ha cambiado ningún importe. El móvil pregunta y contesta con otra operación.</summary>
    PorRevisar,
    Descartada,
}

public enum MotivoOperacion
{
    SuperaLoPendiente,
    PosibleRepetido,
    FacturaNoCobrable,
    FechaFutura,

    /// <summary>El usuario la deshizo o contestó que no era.</summary>
    Retirada,

    /// <summary>No se puede leer o le falta algo.</summary>
    NoValida,
}

/// <summary>Lo que pide el móvil. Llega cifrada.</summary>
public sealed record Operacion
{
    public int Formato { get; init; } = Serializacion.Formato;
    public required TipoOperacion Tipo { get; init; }
    public required Guid Uid { get; init; }
    public required DateTimeOffset CreadaEn { get; init; }

    /// <summary>De qué edición de FactuDesk eran los datos que veía. Un cobro de prueba no llega nunca a los datos reales.</summary>
    public EdicionDatos? Edicion { get; init; }

    /// <summary>La factura, por su identificador y por su número. Tienen que coincidir los dos: tras restaurar una copia, un número podría ser de otra.</summary>
    public Guid? Factura { get; init; }
    public string? Numero { get; init; }
    public DateOnly? FechaFactura { get; init; }

    /// <summary>Siempre positivo. Las devoluciones se apuntan en el ordenador.</summary>
    public long? Importe { get; init; }
    public DateOnly? Fecha { get; init; }
    public long? FormaPago { get; init; }
    public string? Nota { get; init; }

    /// <summary>Qué cobro del móvil se deshace, o qué duda se contesta. Al deshacer se repite también la factura.</summary>
    public Guid? Sobre { get; init; }
    public DecisionMovil? Decision { get; init; }

    /// <summary>A qué pregunta contesta: el momento en que se hizo. Si el ordenador ha vuelto a preguntar, la respuesta de antes no vale para la de ahora.</summary>
    public DateTimeOffset? Pregunta { get; init; }
}

public enum TipoOperacion
{
    Cobro,
    AnularCobro,
    Resolver,
}

public enum DecisionMovil
{
    Aplicar,
    Descartar,
}

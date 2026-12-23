namespace FactuDesk.Aplicacion.Documentos;

public enum ClaseImprimible
{
    Factura,
    FacturaRectificativa,
    FacturaSimplificada,
    Presupuesto,
}

/// <summary>Todo lo que se imprime, ya redactado y con sus importes. Quien lo dibuja no decide nada.</summary>
public sealed record DocumentoImprimible
{
    public ClaseImprimible Clase { get; init; }

    /// <summary>Vacío en la vista previa: el número solo existe al emitir.</summary>
    public string? Numero { get; init; }

    /// <summary>«BORRADOR», «DUPLICADO» o nulo.</summary>
    public string? Marca { get; init; }
    public string? Titulo { get; init; }
    public DateOnly Fecha { get; init; }
    public DateOnly? FechaOperacion { get; init; }
    public DateOnly? Vencimiento { get; init; }
    public DateOnly? ValidoHasta { get; init; }
    public Parte Emisor { get; init; } = new();
    public Parte Cliente { get; init; } = new();
    public byte[]? Logo { get; init; }
    public IReadOnlyList<LineaImprimible> Lineas { get; init; } = [];
    public IReadOnlyList<ImpuestoImprimible> Impuestos { get; init; } = [];
    public decimal Base { get; init; }
    public decimal TotalFactura { get; init; }
    public decimal PorcentajeRetencion { get; init; }
    public decimal BaseRetencion { get; init; }
    public decimal Retencion { get; init; }
    public decimal Suplidos { get; init; }
    public decimal TotalPagar { get; init; }

    /// <summary>Factura que se corrige y motivo.</summary>
    public string? Rectifica { get; init; }
    public IReadOnlyList<string> Menciones { get; init; } = [];
    public string? FormaPago { get; init; }
    public string? Iban { get; init; }
    public string? Observaciones { get; init; }
    public string? TextoPie { get; init; }

    /// <summary>Dirección de cotejo de la AEAT. Solo en facturas emitidas con registro.</summary>
    public string? UrlQr { get; init; }

    /// <summary>La versión de pruebas lo dice en el propio papel: no es una factura válida.</summary>
    public bool SinValidez { get; init; }

    public bool EsPresupuesto => Clase == ClaseImprimible.Presupuesto;

    public string NombreClase => Clase switch
    {
        ClaseImprimible.FacturaRectificativa => "Factura rectificativa",
        ClaseImprimible.FacturaSimplificada => "Factura simplificada",
        ClaseImprimible.Presupuesto => "Presupuesto",
        _ => "Factura",
    };
}

public sealed record Parte
{
    public string Nombre { get; init; } = "";

    /// <summary>Nombre comercial del emisor, si es distinto del fiscal.</summary>
    public string? NombreComercial { get; init; }
    public string? Identificacion { get; init; }
    public IReadOnlyList<string> Direccion { get; init; } = [];
    public IReadOnlyList<string> Contacto { get; init; } = [];
}

public sealed record LineaImprimible
{
    public string Descripcion { get; init; } = "";
    public string Cantidad { get; init; } = "";
    public string Precio { get; init; } = "";
    public string Descuento { get; init; } = "";
    public string Impuesto { get; init; } = "";
    public string Importe { get; init; } = "";

    /// <summary>Texto suelto, sin importes: ocupa todo el ancho.</summary>
    public bool SoloTexto { get; init; }
}

public sealed record ImpuestoImprimible(string Etiqueta, decimal Base, decimal? Cuota, decimal? PorcentajeRecargo, decimal Recargo);

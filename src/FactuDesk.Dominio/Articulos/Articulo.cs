namespace FactuDesk.Dominio.Articulos;

/// <summary>Producto o servicio guardado para no volver a escribirlo.</summary>
public sealed record Articulo
{
    public long Id { get; init; }
    public Guid Uid { get; init; }
    public string Nombre { get; init; } = "";

    /// <summary>Lo que se imprime en la factura. Si está vacío, el nombre.</summary>
    public string Descripcion { get; init; } = "";
    public decimal Precio { get; init; }
    public string UnidadCodigo { get; init; } = Unidad.PorDefecto;
    public long TratamientoId { get; init; }
    public bool LlevaRetencion { get; init; } = true;
    public int Usos { get; init; }
    public bool Archivado { get; init; }
    public DateTimeOffset CreadoEn { get; init; }
    public DateTimeOffset ActualizadoEn { get; init; }

    public IReadOnlyList<ErrorDato> Validar()
    {
        var errores = new List<ErrorDato>();
        if (string.IsNullOrWhiteSpace(Nombre)) errores.Add(new(nameof(Nombre), "Escribe el nombre."));
        if (Precio < 0) errores.Add(new(nameof(Precio), "El precio no puede ser negativo."));
        if (TratamientoId == 0) errores.Add(new(nameof(TratamientoId), "Elige el IVA."));
        return errores;
    }
}

/// <summary>Unidad de medida, con el código que exigirá la factura electrónica (UN/ECE Rec. 20).</summary>
public sealed record Unidad(string Codigo, string Nombre, string Abreviatura, int Orden)
{
    public const string PorDefecto = "C62";
}

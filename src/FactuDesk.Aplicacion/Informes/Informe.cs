namespace FactuDesk.Aplicacion.Informes;

public enum TipoColumna
{
    Texto,
    Fecha,
    Importe,
    Entero,
}

public sealed record ColumnaInforme(string Titulo, TipoColumna Tipo = TipoColumna.Texto);

/// <summary>Una tabla con su título, sus totales y lo que hay que saber para leerla. La pantalla, el Excel y el CSV salen de aquí.</summary>
public sealed record Informe
{
    public string Titulo { get; init; } = "";
    public string Periodo { get; init; } = "";
    public IReadOnlyList<ColumnaInforme> Columnas { get; init; } = [];
    public IReadOnlyList<IReadOnlyList<object?>> Filas { get; init; } = [];
    public IReadOnlyList<object?>? Totales { get; init; }

    /// <summary>Qué incluye y qué no.</summary>
    public IReadOnlyList<string> Notas { get; init; } = [];
}

/// <summary>Convierte informes en archivos para el asesor.</summary>
public interface IExportador
{
    byte[] Excel(Informe informe);
    byte[] Csv(Informe informe);

    /// <summary>Libro registro de facturas expedidas con la estructura que publica la AEAT.</summary>
    byte[] LibroExpedidas(LibroExpedidas libro);
}

public sealed record LibroExpedidas(string Nif, string Nombre, int Ejercicio, Periodo Periodo, IReadOnlyList<Contratos.FilaLibro> Filas);

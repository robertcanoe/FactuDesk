using System.Globalization;

namespace FactuDesk.Dominio.Series;

public enum UsoSerie
{
    Factura,
    Rectificativa,
    Simplificada,
    Presupuesto,
}

/// <summary>Numeración de un tipo de documento en un año. El código lleva el año, así que ningún número se repite.</summary>
public sealed record Serie
{
    public long Id { get; init; }
    public UsoSerie Uso { get; init; }
    public string Prefijo { get; init; } = "";
    public int Ejercicio { get; init; }
    public string Codigo { get; init; } = "";
    public int Digitos { get; init; } = 4;
    public int PrimerNumero { get; init; } = 1;
    public int SiguienteNumero { get; init; } = 1;
    public bool Predeterminada { get; init; }
    public bool Activa { get; init; } = true;

    /// <summary>«F-2027-0001».</summary>
    public string Numerar(int numero) =>
        $"{Codigo}-{numero.ToString(CultureInfo.InvariantCulture).PadLeft(Digitos, '0')}";

    public string Siguiente => Numerar(SiguienteNumero);

    /// <summary>La misma, empezada de nuevo en otro año.</summary>
    public Serie EnElAnio(int ejercicio) => this with { Id = 0, Ejercicio = ejercicio, Codigo = ComponerCodigo(Prefijo, ejercicio), PrimerNumero = 1, SiguienteNumero = 1 };

    public static string ComponerCodigo(string prefijo, int ejercicio) =>
        $"{prefijo}-{ejercicio.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>La AEAT solo admite ciertos caracteres; el programa se limita a mayúsculas, cifras, guion y barra.</summary>
    public static bool PrefijoValido(string prefijo) =>
        prefijo.Length is >= 1 and <= 20 && prefijo.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c is '-' or '/');
}

public sealed record FormaPago
{
    public long Id { get; init; }
    public string Nombre { get; init; } = "";
    public string? CodigoEn16931 { get; init; }

    /// <summary>Cómo se dice en la factura.</summary>
    public string TextoFactura { get; init; } = "";
    public bool MuestraIban { get; init; }
    public bool EsEfectivo { get; init; }
    public int DiasVencimiento { get; init; }
    public bool Activa { get; init; } = true;
    public int Orden { get; init; }
}

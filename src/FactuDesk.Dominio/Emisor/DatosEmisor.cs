using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Identificadores;

namespace FactuDesk.Dominio.Emisor;

/// <summary>Datos del autónomo que se imprimen en sus documentos. Cada cambio crea una versión nueva; las anteriores no se tocan.</summary>
public sealed record DatosEmisor
{
    public long Id { get; init; }
    public string NombreFiscal { get; init; } = "";
    public string? NombreComercial { get; init; }
    public string Nif { get; init; } = "";
    public string Direccion { get; init; } = "";
    public string CodigoPostal { get; init; } = "";
    public string Localidad { get; init; } = "";
    public string Provincia { get; init; } = "";
    public string Pais { get; init; } = "ES";
    public string? Telefono { get; init; }
    public string? Email { get; init; }
    public string? Web { get; init; }
    public string? Iban { get; init; }

    /// <summary>Hojas de quejas, protección de datos, número de colegiado…</summary>
    public string? TextoPie { get; init; }
    public byte[]? Logo { get; init; }
    public string? LogoMime { get; init; }
    public DateTimeOffset CreadoEn { get; init; }

    public string NombreVisible => string.IsNullOrWhiteSpace(NombreComercial) ? NombreFiscal : NombreComercial;

    public IReadOnlyList<ErrorDato> Validar()
    {
        var errores = new List<ErrorDato>();
        void Falta(string campo, string? valor, string mensaje)
        {
            if (string.IsNullOrWhiteSpace(valor)) errores.Add(new(campo, mensaje));
        }

        Falta(nameof(NombreFiscal), NombreFiscal, "Escribe tu nombre y apellidos.");
        if (NombreFiscal.Length > 120) errores.Add(new(nameof(NombreFiscal), "El nombre no puede pasar de 120 caracteres."));
        if (!Identificadores.Nif.EsValido(Nif)) errores.Add(new(nameof(Nif), "Este NIF no es correcto. Revisa los números y la letra."));
        Falta(nameof(Direccion), Direccion, "Escribe tu dirección fiscal.");
        if (!(CodigoPostal.Length == 5 && CodigoPostal.All(char.IsAsciiDigit))) errores.Add(new(nameof(CodigoPostal), "El código postal tiene cinco cifras."));
        Falta(nameof(Localidad), Localidad, "Escribe la localidad.");
        Falta(nameof(Provincia), Provincia, "Elige la provincia.");
        if (!string.IsNullOrWhiteSpace(Iban) && !Identificadores.Iban.EsValido(Iban)) errores.Add(new(nameof(Iban), "Este IBAN no es correcto. Revisa los números."));
        if (!string.IsNullOrWhiteSpace(Email) && !Cliente.CorreoValido(Email)) errores.Add(new(nameof(Email), "Este correo no parece correcto."));
        return errores;
    }
}

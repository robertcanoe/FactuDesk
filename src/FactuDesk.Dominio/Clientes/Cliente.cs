using FactuDesk.Dominio.Identificadores;

namespace FactuDesk.Dominio.Clientes;

/// <summary>Decide si retiene IRPF, el plazo para emitir y si le afectará la factura electrónica.</summary>
public enum TipoCliente
{
    /// <summary>Sociedad u otro autónomo.</summary>
    Empresa,
    Particular,

    /// <summary>Comunidad de propietarios, asociación o similar: no es una empresa, pero sí retiene.</summary>
    Entidad,
    Administracion,
}

public enum EstadoCliente
{
    Activo,
    Archivado,

    /// <summary>Ha pedido la supresión de sus datos, pero la ley obliga a conservar sus facturas.</summary>
    Bloqueado,
}

public sealed record Cliente
{
    public const string TipoIdNif = "NIF";
    public const string TipoIdNifIva = "02";

    public long Id { get; init; }
    public Guid Uid { get; init; }
    public TipoCliente Tipo { get; init; }
    public string Nombre { get; init; } = "";

    /// <summary>«NIF» si es español; si no, un código de la lista L7 de la AEAT («02» NIF-IVA, «03» pasaporte…).</summary>
    public string IdTipo { get; init; } = TipoIdNif;
    public string? IdNumero { get; init; }
    public string IdPais { get; init; } = "ES";
    public string? Direccion { get; init; }
    public string? CodigoPostal { get; init; }
    public string? Localidad { get; init; }
    public string? Provincia { get; init; }
    public string Pais { get; init; } = "ES";
    public string? Email { get; init; }

    /// <summary>Cuándo aceptó recibir facturas en formato electrónico. Nulo si no consta.</summary>
    public DateOnly? EmailAceptadoEn { get; init; }
    public string? Telefono { get; init; }
    public string? Observaciones { get; init; }
    public bool LlevaRetencion { get; init; }
    public long? TratamientoId { get; init; }
    public long? FormaPagoId { get; init; }
    public int? DiasVencimiento { get; init; }
    public EstadoCliente Estado { get; init; }
    public DateTimeOffset? NifComprobadoEn { get; init; }
    public DateTimeOffset CreadoEn { get; init; }
    public DateTimeOffset ActualizadoEn { get; init; }

    public bool EsEspanol => IdTipo == TipoIdNif;

    /// <summary>Empresas y profesionales: tienen más plazo para recibir la factura y límites de pago distintos.</summary>
    public bool EsEmpresaOProfesional => Tipo is TipoCliente.Empresa or TipoCliente.Administracion;

    /// <summary>Un particular nunca retiene.</summary>
    public bool PuedeRetener => Tipo != TipoCliente.Particular;

    public IReadOnlyList<ErrorDato> Validar()
    {
        var errores = new List<ErrorDato>();
        if (string.IsNullOrWhiteSpace(Nombre)) errores.Add(new(nameof(Nombre), "Escribe el nombre."));
        else if (Nombre.Length > 120) errores.Add(new(nameof(Nombre), "El nombre no puede pasar de 120 caracteres."));

        if (!string.IsNullOrWhiteSpace(IdNumero))
        {
            if (EsEspanol && !Nif.EsValido(IdNumero)) errores.Add(new(nameof(IdNumero), "Este NIF no es correcto. Revisa los números y la letra."));
            if (IdTipo == TipoIdNifIva && !NifIva.EsValido(IdNumero)) errores.Add(new(nameof(IdNumero), "Este NIF-IVA no es correcto. Empieza por las dos letras del país."));
            if (IdNumero.Length > 20) errores.Add(new(nameof(IdNumero), "El número no puede pasar de 20 caracteres."));
        }

        if (!string.IsNullOrWhiteSpace(Email) && !CorreoValido(Email)) errores.Add(new(nameof(Email), "Este correo no parece correcto."));
        if (DiasVencimiento is < 0 or > 365) errores.Add(new(nameof(DiasVencimiento), "Entre 0 y 365 días."));
        if (EsEspanol && Pais == "ES" && !string.IsNullOrWhiteSpace(CodigoPostal) && !(CodigoPostal.Length == 5 && CodigoPostal.All(char.IsAsciiDigit)))
            errores.Add(new(nameof(CodigoPostal), "El código postal tiene cinco cifras."));
        return errores;
    }

    public static bool CorreoValido(string texto)
    {
        var correo = texto.Trim();
        var arroba = correo.IndexOf('@', StringComparison.Ordinal);
        return arroba > 0 && arroba == correo.LastIndexOf('@') && !correo.Any(char.IsWhiteSpace)
            && correo[(arroba + 1)..] is { Length: > 3 } dominio && dominio.Contains('.', StringComparison.Ordinal)
            && dominio[0] != '.' && dominio[^1] != '.';
    }
}

using FactuDesk.Dominio.Identificadores;

namespace FactuDesk.Fiscal.Verifactu;

/// <summary>Lo que el usuario puede hacer ante un problema con la AEAT.</summary>
public enum SalidaHacienda
{
    /// <summary>La factura está bien: se vuelve a comunicar.</summary>
    VolverAComunicar,

    /// <summary>El NIF es correcto, pero la AEAT no lo conoce todavía. Solo para personas físicas.</summary>
    ElNifEsCorrecto,

    /// <summary>El error está en la factura: hace falta una rectificativa.</summary>
    CorregirFactura,
    ElegirCertificado,
    RevisarMisDatos,
}

/// <param name="Titulo">Qué ha pasado.</param>
/// <param name="Explicacion">Qué supone y qué se puede hacer.</param>
/// <param name="Detalle">El código y el texto de la AEAT, para el asesor o para el soporte.</param>
public sealed record ProblemaHacienda(string Titulo, string Explicacion, string Detalle, IReadOnlyList<SalidaHacienda> Salidas)
{
    /// <summary>Basta con esperar: sin internet, o con una avería suya. Lo demás no se arregla hasta que se haga algo.</summary>
    public bool SeArreglaSolo { get; init; }
}

/// <summary>Traduce los códigos de la AEAT (listado «errores.properties») a algo que se pueda entender y resolver.</summary>
public static class ExplicadorErrores
{
    public static ProblemaHacienda DeFactura(int? codigo, string? descripcion, string cliente, string? nifCliente, bool rechazada)
    {
        var supone = rechazada ? "La factura es tuya y está guardada, pero Hacienda aún no la tiene." : "Hacienda ya tiene la factura, pero falta arreglar este dato.";
        var detalle = $"Código {codigo?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "desconocido"}: {descripcion ?? "sin explicación"}";
        ProblemaHacienda P(string titulo, string explicacion, params SalidaHacienda[] salidas) => new(titulo, $"{supone} {explicacion}", detalle, salidas);

        return codigo switch
        {
            1109 or 1110 or 1123 or 1193 or 2001 when Nif.Clase(nifCliente) is ClaseNif.Dni or ClaseNif.Nie => P("Hacienda no encuentra a tu cliente",
                $"El NIF {nifCliente} de {cliente} no figura en su censo. Pregunta a tu cliente si está bien escrito. Si lo está, se lo indicamos a Hacienda; si no, hay que corregir la factura.",
                SalidaHacienda.ElNifEsCorrecto, SalidaHacienda.CorregirFactura),
            1109 or 1110 or 1123 or 1193 or 2001 => P("Hacienda no encuentra a tu cliente",
                $"El NIF {nifCliente} de {cliente} no figura en su censo. Pregunta a tu cliente si está bien escrito. Si es una empresa recién creada, puede tardar unos días en aparecer: vuelve a comunicarla entonces.",
                SalidaHacienda.VolverAComunicar, SalidaHacienda.CorregirFactura),
            1121 or 1103 or 1122 => P("El número de identificación de tu cliente no es válido",
                $"Hacienda no reconoce el {nifCliente} de {cliente}. Comprueba con tu cliente que está dado de alta en el registro europeo (VIES) y que lo has escrito bien.", SalidaHacienda.VolverAComunicar, SalidaHacienda.CorregirFactura),
            1124 or 1127 or (>= 1160 and <= 1170) => P("Hacienda no admite ese tipo de IVA", "El porcentaje de IVA o de recargo de la factura no vale para su fecha. Hay que corregirla.", SalidaHacienda.CorregirFactura),
            1105 or 1112 or 1125 or 1133 or 1134 or 1152 => P("Hacienda no admite la fecha", "La fecha de la factura o la del trabajo no es válida. Hay que corregirla.", SalidaHacienda.CorregirFactura),
            3000 => P("Hacienda ya tiene otra factura con este número",
                "Los datos que consta que recibió son distintos. Suele pasar al restaurar una copia antigua o al facturar con dos programas a la vez. Habla con tu asesor antes de seguir.", SalidaHacienda.VolverAComunicar),
            3001 => P("Hacienda ya la tiene por anulada", "No hay nada más que comunicar de esta factura."),
            3002 => P("Hacienda no encuentra la factura que se anula", "No le consta que existiera. Vuelve a comunicar la anulación: se le indicará.", SalidaHacienda.VolverAComunicar),
            2004 => P("El reloj de tu ordenador no va bien", "La hora de la factura no coincide con la de Hacienda. Pon en hora el ordenador. Esta factura no necesita nada más."),
            2000 or 2002 or 2003 or 2007 or 2008 => P("Hacienda ha detectado un fallo técnico del programa", "Tu factura es correcta. Guarda un informe de errores en Ayuda y revísalo antes de seguir facturando.", SalidaHacienda.VolverAComunicar),
            _ => P(rechazada ? "Hacienda no ha aceptado la factura" : "Hacienda pide revisar la factura", "Mira el detalle. Si el dato equivocado está en la factura, corrígela; si ya está arreglado, vuelve a comunicarla.",
                SalidaHacienda.VolverAComunicar, SalidaHacienda.CorregirFactura),
        };
    }

    /// <summary>El usuario ya confirmó que el NIF es correcto y la AEAT lo ha aceptado, a la espera de que el cliente figure en su censo.</summary>
    public static ProblemaHacienda EsperandoAlCenso(string cliente) => new("Hacienda aún no tiene a tu cliente en su censo",
        $"Ya le hemos dicho que el NIF de {cliente} es correcto, y ha aceptado la factura. No corre prisa: cuando tu cliente te confirme que ya figura, vuelve a comunicarla.", "Código 2001: aceptada, con el cliente como «no censado».",
        [SalidaHacienda.VolverAComunicar]);

    /// <summary>Cuando se rechaza el envío completo, o ni siquiera se llega a hablar con la AEAT.</summary>
    public static ProblemaHacienda DeEnvio(int? codigo, string mensaje)
    {
        var detalle = codigo is null ? mensaje : $"Código {codigo}: {mensaje}";
        return codigo switch
        {
            4112 or 4108 or 4132 or 4140 => new("Hacienda no acepta tu certificado", "El certificado tiene que ser tuyo, o de alguien autorizado por ti. Tus facturas se guardan y se comunicarán cuando elijas otro.", detalle, [SalidaHacienda.ElegirCertificado]),
            4104 or 4107 or 4109 or 4115 or 4116 or 1282 => new("Hacienda no reconoce tus datos", "Tu nombre o tu NIF no coinciden con los de su censo. Escríbelos igual que en tu certificado digital.", detalle, [SalidaHacienda.RevisarMisDatos]),
            4141 => new("Hacienda ha suspendido el acceso", "Su sistema ha bloqueado temporalmente las comunicaciones con tu certificado. Ponte en contacto con su soporte. Mientras tanto puedes seguir facturando.", detalle, []),
            4134 or 4139 or 3500 or 3501 or 4128 or 4110 or 4111 => new("El servicio de Hacienda no está disponible", "Es una avería suya. Puedes seguir facturando: lo comunicaremos en cuanto vuelva.", detalle, [SalidaHacienda.VolverAComunicar]) { SeArreglaSolo = true },
            null => new("No hemos podido hablar con Hacienda", "Puedes seguir facturando: lo comunicaremos en cuanto se pueda.", detalle, [SalidaHacienda.VolverAComunicar]) { SeArreglaSolo = true },
            _ => new("Hacienda ha rechazado el envío", "Es un fallo del programa o de su servicio, no de tus facturas, que están guardadas. Guarda un informe de errores en Ayuda.", detalle, [SalidaHacienda.VolverAComunicar]),
        };
    }
}

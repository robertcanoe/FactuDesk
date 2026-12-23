using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Unicode;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Emisor;

namespace FactuDesk.Aplicacion.Configuracion;

public enum FrecuenciaCopia
{
    AlCerrar,
    CadaDia,
    CadaSemana,
    Nunca,
}

/// <summary>Correo que se propone al enviar un documento. Admite {numero}, {importe}, {cliente} y {nombre}.</summary>
public sealed record PlantillaCorreo(string Asunto, string Mensaje)
{
    public static readonly PlantillaCorreo Factura = new("Factura {numero}", "Hola:\n\nTe adjunto la factura {numero}, de {importe}.\n\nUn saludo,\n{nombre}");
    public static readonly PlantillaCorreo Presupuesto = new("Presupuesto {numero}", "Hola:\n\nTe adjunto el presupuesto {numero}, de {importe}. Si te parece bien, respóndeme a este correo.\n\nUn saludo,\n{nombre}");

    public string AsuntoPara(string numero, string importe, string cliente, string nombre) => Poner(Asunto, numero, importe, cliente, nombre);

    public string MensajePara(string numero, string importe, string cliente, string nombre) => Poner(Mensaje, numero, importe, cliente, nombre);

    private static string Poner(string texto, string numero, string importe, string cliente, string nombre) => texto
        .Replace("{numero}", numero, StringComparison.OrdinalIgnoreCase).Replace("{importe}", importe, StringComparison.OrdinalIgnoreCase)
        .Replace("{cliente}", cliente, StringComparison.OrdinalIgnoreCase).Replace("{nombre}", nombre, StringComparison.OrdinalIgnoreCase);
}

/// <summary>Huella del PIN o de la contraseña. Nunca se guarda el PIN.</summary>
public sealed record HuellaPin(int Iteraciones, byte[] Sal, byte[] Huella);

/// <summary>Preferencias guardadas en la base de datos, con su tipo y su valor de fábrica.</summary>
public sealed class Preferencias(IAjustes ajustes)
{
    private static readonly JsonSerializerOptions Json = new()
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All), Converters = { new JsonStringEnumConverter() },
    };

    public PerfilFiscal PerfilFiscal { get => Leer("perfil_fiscal", new PerfilFiscal()); set => Guardar("perfil_fiscal", value); }
    public bool AsistenteTerminado { get => Leer("asistente.terminado", false); set => Guardar("asistente.terminado", value); }

    /// <summary>Paso en el que se quedó el asistente, para seguir otro día.</summary>
    public int AsistentePaso { get => Leer("asistente.paso", 0); set => Guardar("asistente.paso", value); }
    public long FormaPagoHabitual { get => Leer("forma_pago.habitual", 1L); set => Guardar("forma_pago.habitual", value); }
    public int DiasValidezPresupuesto { get => Leer("presupuesto.dias_validez", 30); set => Guardar("presupuesto.dias_validez", value); }
    public string? CarpetaFacturas { get => Leer<string?>("carpeta.facturas", null); set => Guardar("carpeta.facturas", value); }
    public string? ImpresoraHabitual { get => Leer<string?>("impresora", null); set => Guardar("impresora", value); }
    public FrecuenciaCopia FrecuenciaCopia { get => Leer("copias.frecuencia", FrecuenciaCopia.AlCerrar); set => Guardar("copias.frecuencia", value); }

    /// <summary>Cómo estaban los datos en la última copia. Si no ha cambiado nada, no hace falta otra.</summary>
    public string? MarcaUltimaCopia { get => Leer<string?>("copias.marca", null); set => Guardar("copias.marca", value); }

    /// <summary>Identifica estos datos dentro de sus copias, sin revelar de quién son.</summary>
    public string? IdDatos { get => Leer<string?>("datos.id", null); set => Guardar("datos.id", value); }

    /// <summary>Clave de la hoja de recuperación, para poder imprimirla otra vez. La base de datos que la guarda está cifrada.</summary>
    public string? ClaveRecuperacion { get => Leer<string?>("recuperacion.clave", null); set => Guardar("recuperacion.clave", value); }
    public bool HojaComprobada { get => Leer("recuperacion.comprobada", false); set => Guardar("recuperacion.comprobada", value); }
    public HuellaPin? Pin { get => Leer<HuellaPin?>("bloqueo.pin", null); set => Guardar("bloqueo.pin", value); }
    public int MinutosBloqueo { get => Leer("bloqueo.minutos", 15); set => Guardar("bloqueo.minutos", value); }
    public string? CertificadoHuella { get => Leer<string?>("certificado.huella", null); set => Guardar("certificado.huella", value); }
    public PlantillaCorreo CorreoFactura { get => Leer("correo.factura", PlantillaCorreo.Factura); set => Guardar("correo.factura", value); }
    public PlantillaCorreo CorreoPresupuesto { get => Leer("correo.presupuesto", PlantillaCorreo.Presupuesto); set => Guardar("correo.presupuesto", value); }

    /// <summary>Segundos que el reloj del ordenador va adelantado respecto al de la AEAT, según su última respuesta.</summary>
    public double DesfaseReloj { get => Leer("reloj.desfase", 0d); set => Guardar("reloj.desfase", value); }

    /// <summary>Fecha de la copia restaurada, mientras no se haya comprobado qué facturas se hicieron después. Impide emitir.</summary>
    public DateOnly? ConciliacionDesde { get => Leer<DateOnly?>("conciliacion.desde", null); set => Guardar("conciliacion.desde", value); }

    /// <summary>Año en que ya se avisó de que deja de corresponder la retención del 7 %.</summary>
    public int AvisoRetencionVisto { get => Leer("aviso.retencion", 0); set => Guardar("aviso.retencion", value); }

    private T Leer<T>(string clave, T fabrica) => ajustes.Leer(clave) is { } texto ? JsonSerializer.Deserialize<T>(texto, Json)! : fabrica;

    private void Guardar<T>(string clave, T valor)
    {
        if (valor is null) ajustes.Quitar(clave);
        else ajustes.Guardar(clave, JsonSerializer.Serialize(valor, Json));
    }
}

public static class PreferenciasExtensiones
{
    public static Preferencias Preferencias(this ISesion sesion) => new(sesion.Ajustes);
}

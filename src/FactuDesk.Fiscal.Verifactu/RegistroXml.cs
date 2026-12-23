using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Facturas;

namespace FactuDesk.Fiscal.Verifactu;

/// <summary>El registro anterior de la cadena, tal como lo cita el siguiente.</summary>
internal sealed record Eslabon(string NifEmisor, string NumSerie, string FechaExpedicion, string Huella);

/// <param name="ClienteNoCensado">El NIF del cliente es correcto, pero la AEAT aún no lo tiene en su censo.</param>
internal sealed record OpcionesAlta(bool Subsanacion = false, RechazoPrevio RechazoPrevio = RechazoPrevio.N, bool ClienteNoCensado = false);

internal sealed record OpcionesAnulacion(bool RechazoPrevio = false, bool SinRegistroPrevio = false);

/// <summary>
/// Traduce una factura emitida a los registros de la AEAT. El orden de los elementos es el del esquema. Los textos que salen de aquí son
/// los que se guardan, los que se envían y los que entran en la huella.
/// </summary>
internal static class RegistroXml
{
    private static readonly XNamespace N = Espacios.Informacion;

    public static XElement Alta(Factura f, DatosEmisor emisor, DatosProductor productor, string numeroInstalacion, Eslabon? anterior, string fechaHoraHuso, OpcionesAlta opciones)
    {
        string fecha = Fecha(f.FechaExpedicion!.Value), cuota = Importe(f.Cuota + f.Recargo), total = Importe(f.TotalFactura), tipo = f.Tipo.ToString();
        var sinDestinatario = f.Tipo is TipoFactura.F2 or TipoFactura.R5;
        return new XElement(N + "RegistroAlta", new XAttribute(XNamespace.Xmlns + "sum1", N.NamespaceName),
            E("IDVersion", "1.0"),
            new XElement(N + "IDFactura", E("IDEmisorFactura", emisor.Nif), E("NumSerieFactura", f.NumSerie!), E("FechaExpedicionFactura", fecha)),
            E("NombreRazonEmisor", Limpio(emisor.NombreFiscal, 120)),
            opciones.Subsanacion ? E("Subsanacion", "S") : null,
            opciones.RechazoPrevio == RechazoPrevio.N ? null : E("RechazoPrevio", opciones.RechazoPrevio.ToString()),
            E("TipoFactura", tipo),
            f.Rectificacion is { } modo ? E("TipoRectificativa", modo == ModoRectificacion.Sustitucion ? "S" : "I") : null,
            Relacionadas("FacturasRectificadas", "IDFacturaRectificada", ClaseRelacion.Rectifica, f, emisor),
            Relacionadas("FacturasSustituidas", "IDFacturaSustituida", ClaseRelacion.Sustituye, f, emisor),
            f.Rectificacion == ModoRectificacion.Sustitucion
                ? new XElement(N + "ImporteRectificacion", E("BaseRectificada", Importe(f.BaseRectificada!.Value)), E("CuotaRectificada", Importe(f.CuotaRectificada!.Value)),
                    f.RecargoRectificado is { } r && r != 0 ? E("CuotaRecargoRectificado", Importe(r)) : null)
                : null,
            f.FechaOperacion is { } operacion && operacion != f.FechaExpedicion ? E("FechaOperacion", Fecha(operacion)) : null,
            E("DescripcionOperacion", Limpio(f.DescripcionOperacion!, 500)),
            sinDestinatario ? null : new XElement(N + "Destinatarios", Destinatario(f.Cliente!, opciones.ClienteNoCensado)),
            new XElement(N + "Desglose", f.Impuestos.Select(Detalle)),
            E("CuotaTotal", cuota), E("ImporteTotal", total), Encadenamiento(anterior), Sistema(productor, numeroInstalacion), E("FechaHoraHusoGenRegistro", fechaHoraHuso), E("TipoHuella", "01"),
            E("Huella", Huella.DeAlta(emisor.Nif, f.NumSerie!, fecha, tipo, cuota, total, anterior?.Huella, fechaHoraHuso)));
    }

    public static XElement Anulacion(Factura f, DatosEmisor emisor, DatosProductor productor, string numeroInstalacion, Eslabon? anterior, string fechaHoraHuso, OpcionesAnulacion opciones)
    {
        var fecha = Fecha(f.FechaExpedicion!.Value);
        return new XElement(N + "RegistroAnulacion", new XAttribute(XNamespace.Xmlns + "sum1", N.NamespaceName),
            E("IDVersion", "1.0"),
            new XElement(N + "IDFactura", E("IDEmisorFacturaAnulada", emisor.Nif), E("NumSerieFacturaAnulada", f.NumSerie!), E("FechaExpedicionFacturaAnulada", fecha)),
            opciones.SinRegistroPrevio ? E("SinRegistroPrevio", "S") : null,
            opciones.RechazoPrevio ? E("RechazoPrevio", "S") : null,
            Encadenamiento(anterior), Sistema(productor, numeroInstalacion), E("FechaHoraHusoGenRegistro", fechaHoraHuso), E("TipoHuella", "01"),
            E("Huella", Huella.DeAnulacion(emisor.Nif, f.NumSerie!, fecha, anterior?.Huella, fechaHoraHuso)));
    }

    /// <summary>UTF-8 sin marca de orden, sin declaración y sin espacios añadidos.</summary>
    public static byte[] Escribir(XElement registro)
    {
        using var memoria = new MemoryStream();
        using (var escritor = XmlWriter.Create(memoria, new XmlWriterSettings { Encoding = new UTF8Encoding(false), OmitXmlDeclaration = true, Indent = false }))
            registro.WriteTo(escritor);
        return memoria.ToArray();
    }

    public static Eslabon EslabonDe(XElement registro)
    {
        var id = registro.Element(N + "IDFactura")!;
        var fin = registro.Name.LocalName == "RegistroAnulacion" ? "Anulada" : "";
        return new Eslabon(id.Element(N + ("IDEmisorFactura" + fin))!.Value, id.Element(N + ("NumSerieFactura" + fin))!.Value, id.Element(N + ("FechaExpedicionFactura" + fin))!.Value, registro.Element(N + "Huella")!.Value);
    }

    public static string Fecha(DateOnly fecha) => fecha.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture);

    public static string FechaHoraHuso(DateTimeOffset momento) => momento.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);

    public static string Importe(decimal importe) => importe.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Porcentaje(decimal valor) => valor.ToString("0.##", CultureInfo.InvariantCulture);

    private static XElement E(string nombre, string valor) => new(N + nombre, valor);

    private static XElement Detalle(DesgloseImpuesto i)
    {
        var conCuota = i.Calificacion is "S1" or "S2"; // En exentas y no sujetas la AEAT rechaza que se informe tipo o cuota
        return new XElement(N + "DetalleDesglose", E("Impuesto", i.Impuesto), E("ClaveRegimen", i.ClaveRegimen),
            i.Exencion is { } exencion ? E("OperacionExenta", exencion) : E("CalificacionOperacion", i.Calificacion!),
            conCuota ? E("TipoImpositivo", Porcentaje(i.Tipo ?? 0)) : null,
            E("BaseImponibleOimporteNoSujeto", Importe(i.Base)),
            conCuota ? E("CuotaRepercutida", Importe(i.Cuota)) : null,
            i is { Calificacion: "S1", PorcentajeRecargo: { } recargo } ? E("TipoRecargoEquivalencia", Porcentaje(recargo)) : null,
            i is { Calificacion: "S1", PorcentajeRecargo: not null } ? E("CuotaRecargoEquivalencia", Importe(i.Recargo)) : null);
    }

    private static XElement Destinatario(DatosCliente c, bool noCensado)
    {
        var destinatario = new XElement(N + "IDDestinatario", E("NombreRazon", Limpio(c.Nombre, 120)));
        destinatario.Add(c.IdTipo switch
        {
            Cliente.TipoIdNif when !noCensado => E("NIF", c.IdNumero!),
            Cliente.TipoIdNif => new XElement(N + "IDOtro", E("CodigoPais", "ES"), E("IDType", "07"), E("ID", c.IdNumero!)),
            // Con NIF-IVA el país va en el propio número. En Grecia no coinciden (EL y GR) y la AEAT lo rechazaría.
            Cliente.TipoIdNifIva => new XElement(N + "IDOtro", E("IDType", "02"), E("ID", c.IdNumero!)),
            _ => new XElement(N + "IDOtro", E("CodigoPais", c.IdPais), E("IDType", c.IdTipo), E("ID", Limpio(c.IdNumero!, 20))),
        });
        return destinatario;
    }

    private static XElement? Relacionadas(string grupo, string elemento, ClaseRelacion clase, Factura f, DatosEmisor emisor)
    {
        var todas = f.Relaciones.Where(r => r.Clase == clase)
            .Select(r => new XElement(N + elemento, E("IDEmisorFactura", emisor.Nif), E("NumSerieFactura", r.NumSerie), E("FechaExpedicionFactura", Fecha(r.FechaExpedicion)))).ToList();
        return todas.Count == 0 ? null : new XElement(N + grupo, todas);
    }

    private static XElement Encadenamiento(Eslabon? anterior) => new(N + "Encadenamiento", anterior is null
        ? E("PrimerRegistro", "S")
        : new XElement(N + "RegistroAnterior", E("IDEmisorFactura", anterior.NifEmisor), E("NumSerieFactura", anterior.NumSerie), E("FechaExpedicionFactura", anterior.FechaExpedicion), E("Huella", anterior.Huella)));

    private static XElement Sistema(DatosProductor p, string numeroInstalacion) => new(N + "SistemaInformatico", E("NombreRazon", Limpio(p.NombreRazon, 120)), E("NIF", p.Nif),
        E("NombreSistemaInformatico", Limpio(p.NombreSistema, 30)), E("IdSistemaInformatico", p.IdSistema), E("Version", p.Version), E("NumeroInstalacion", numeroInstalacion),
        E("TipoUsoPosibleSoloVerifactu", "S"), E("TipoUsoPosibleMultiOT", "N"), E("IndicadorMultiplesOT", "N"));

    /// <summary>Una línea, sin caracteres que el XML no admite y sin pasar del máximo.</summary>
    internal static string Limpio(string texto, int maximo)
    {
        var limpio = new StringBuilder(texto.Length);
        for (var i = 0; i < texto.Length; i++)
        {
            if (char.IsHighSurrogate(texto[i]) && i + 1 < texto.Length && char.IsLowSurrogate(texto[i + 1])) limpio.Append(texto[i]).Append(texto[++i]);
            else limpio.Append(char.IsControl(texto[i]) || !XmlConvert.IsXmlChar(texto[i]) ? ' ' : texto[i]);
        }

        return Dominio.Texto.Normalizador.UnaLinea(limpio.ToString(), maximo);
    }
}

using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;

namespace FactuDesk.Fiscal.Verifactu;

/// <summary>El XML generado o recibido no cumple el esquema de la AEAT. Es un fallo del programa, no de la factura.</summary>
public sealed class EsquemaException : Exception
{
    public EsquemaException()
    {
    }

    public EsquemaException(string mensaje) : base(mensaje)
    {
    }

    public EsquemaException(string mensaje, Exception interna) : base(mensaje, interna)
    {
    }
}

/// <summary>Valida contra los XSD oficiales, que van dentro del programa.</summary>
internal static class EsquemasAeat
{
    private static readonly Lazy<XmlSchemaSet> Esquemas = new(Cargar);

    public static void Validar(XElement elemento)
    {
        var errores = new List<string>();
        var ajustes = new XmlReaderSettings { ValidationType = ValidationType.Schema, Schemas = Esquemas.Value, DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        ajustes.ValidationFlags |= XmlSchemaValidationFlags.ReportValidationWarnings; // Un elemento desconocido solo daría un aviso
        ajustes.ValidationEventHandler += (_, e) => errores.Add(e.Message);
        using var origen = elemento.CreateReader();
        using var lector = XmlReader.Create(origen, ajustes);
        while (lector.Read())
        {
        }

        if (errores.Count > 0) throw new EsquemaException($"{elemento.Name.LocalName}: {string.Join(" · ", errores)}");
    }

    /// <summary>Lee XML ajeno sin DTD ni entidades externas.</summary>
    public static XDocument LeerSeguro(byte[] xml)
    {
        using var memoria = new MemoryStream(xml, writable: false);
        using var lector = XmlReader.Create(memoria, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 200_000_000 });
        return XDocument.Load(lector);
    }

    private static XmlSchemaSet Cargar()
    {
        var conjunto = new XmlSchemaSet { XmlResolver = null };
        var ensamblado = typeof(EsquemasAeat).Assembly;
        foreach (var nombre in ensamblado.GetManifestResourceNames().Where(n => n.StartsWith("aeat/", StringComparison.Ordinal)))
        {
            using var flujo = ensamblado.GetManifestResourceStream(nombre)!;
            using var lector = XmlReader.Create(flujo, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
            conjunto.Add(XmlSchema.Read(lector, null)!);
        }

        conjunto.Compile();
        return conjunto;
    }
}

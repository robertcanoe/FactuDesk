using FactuDesk.Aplicacion.Documentos;

namespace FactuDesk.Fiscal.Verifactu;

/// <summary>
/// Declaración responsable de esta versión (Orden HAC/1177/2024, art. 15), con la redacción que la AEAT propone para una persona física.
/// Es un acto del productor: el programa muestra el texto, pero los datos y la decisión de suscribirla son suyos.
/// </summary>
public static class DeclaracionResponsable
{
    public const string Titulo = "DECLARACIÓN RESPONSABLE DEL SISTEMA INFORMÁTICO DE FACTURACIÓN";
    private const string Ref = "a que se refiere esta declaración responsable";

    /// <summary>Apartados en el orden obligatorio, con su texto delante.</summary>
    public static IReadOnlyList<(string Apartado, string Texto)> Apartados(DatosProductor p)
    {
        ArgumentNullException.ThrowIfNull(p);
        return
        [
            ($"1.a) Nombre del sistema informático {Ref}:", O(p.NombreSistema)),
            ("1.b) Código identificador del sistema informático a que se refiere el apartado a) de esta declaración responsable:", O(p.IdSistema)),
            ($"1.c) Identificador completo de la versión concreta del sistema informático {Ref}:", O(p.Version)),
            ($"1.d) Componentes, hardware y software, de que consta el sistema informático {Ref}, junto con una breve descripción de lo que hace dicho sistema informático y de sus principales funcionalidades:",
                "Se trata únicamente de un software que permite facturar y gestionar la facturación realizada, y que se instala en un ordenador con Windows de quien lo usa. Funciona de forma autónoma en ese ordenador, con una base de datos local cifrada, y no "
                + "necesita servidores propios. Permite preparar, expedir, rectificar, anular y consultar facturas, llevar clientes, productos, presupuestos y cobros, imprimir las facturas en PDF con su código QR, remitir los registros de facturación a la "
                + "Agencia Tributaria en el momento de expedirlas, exportar los datos y hacer copias de seguridad."),
            ($"1.e) Indicación de si el sistema informático {Ref} se ha producido de tal manera que, a los efectos de cumplir con el Reglamento, solo pueda funcionar exclusivamente como «VERI*FACTU»:", "S - Sí"),
            ("1.f) Indicación de si el sistema informático a que se refiere la declaración responsable permite ser usado por varios obligados tributarios o por un mismo usuario para dar soporte a la facturación de varios obligados tributarios:", "N - No"),
            ($"1.g) Tipos de firma utilizados para firmar los registros de facturación y de evento en el caso de que el sistema informático {Ref} no sea utilizado como «VERI*FACTU»:",
                "Dado que se trata de un producto de facturación que solo puede ser utilizado exclusivamente en la modalidad de «VERI*FACTU», no se realiza una firma electrónica expresa de los registros de facturación generados, ya que la normativa considera que "
                + "quedan firmados al ser remitidos correctamente a los servicios electrónicos de la Agencia Tributaria con la debida autenticación mediante el adecuado certificado electrónico cualificado."),
            ($"1.h) Nombre y apellidos de la persona productora del sistema informático {Ref}:", O(p.NombreRazon)),
            ($"1.i) Número de identificación fiscal (NIF) español de la persona productora del sistema informático {Ref}:", O(p.Nif)),
            ($"1.j) Dirección postal completa de contacto de la persona productora del sistema informático {Ref}:", string.IsNullOrWhiteSpace(p.Direccion) || string.IsNullOrWhiteSpace(p.Localidad) ? O("") : $"{p.Direccion}\n{p.Localidad}\nEspaña"),
            ($"1.k) La persona productora del sistema informático {Ref} hace constar que:",
                "Dicho sistema informático, en la versión indicada en ella, cumple con lo dispuesto en el artículo 29.2.j) de la Ley 58/2003, de 17 de diciembre, General Tributaria, en el Reglamento que establece los requisitos que deben adoptar los sistemas y "
                + "programas informáticos o electrónicos que soporten los procesos de facturación de empresarios y profesionales, y la estandarización de formatos de los registros de facturación, aprobado por el Real Decreto 1007/2023, de 5 de diciembre, en la "
                + "Orden HAC/1177/2024, de 17 de octubre, y en la sede electrónica de la Agencia Estatal de Administración Tributaria para todo aquello que complete las especificaciones de dicha orden."),
            ("1.l) Fecha y lugar en que la persona productora de este sistema informático suscribe esta declaración responsable del mismo:", p.FechaDeclaracion is { } f && !string.IsNullOrWhiteSpace(p.LugarDeclaracion) ? $"{Formato.FechaLarga(f)}\n{p.LugarDeclaracion}" : O("")),
        ];
    }

    /// <summary>¿Puede presentarse como declaración de esta versión? La de pruebas nunca: no está suscrita por nadie.</summary>
    public static bool EstaSuscrita(DatosProductor p, EntornoAeat entorno) => entorno == EntornoAeat.Produccion && p.Validar().Count == 0;

    public static HojaImprimible Hoja(DatosProductor p, EntornoAeat entorno)
    {
        var bloques = Apartados(p).Select(a => new BloqueHoja(a.Apartado, a.Texto)).ToList();
        if (!EstaSuscrita(p, entorno))
            bloques.Insert(0, new BloqueHoja("SIN VALOR", "Esta es una versión de pruebas, con datos ficticios. Nadie ha suscrito esta declaración: solo muestra cómo será.", EstiloBloque.Aviso));
        return new HojaImprimible(Titulo, null, bloques);
    }

    private static string O(string valor) => string.IsNullOrWhiteSpace(valor) ? "PENDIENTE" : valor;
}

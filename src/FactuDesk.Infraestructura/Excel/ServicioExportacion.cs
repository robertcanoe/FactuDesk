using System.Globalization;
using System.IO.Compression;
using System.Text;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Aplicacion.Informes;
using FactuDesk.Dominio.Tiempo;
using FactuDesk.Infraestructura.BaseDatos;
using Microsoft.Data.Sqlite;

namespace FactuDesk.Infraestructura.Excel;

/// <summary>
/// Saca todo en formatos que abre cualquier programa: PDF, Excel, CSV y XML. Es la garantía de que los datos no quedan presos aquí. El archivo
/// no va cifrado, y así se avisa.
/// </summary>
public sealed class ServicioExportacion(BaseDatosActual bd, ServicioInformes informes, IExportador exportador, EdicionPrograma edicion, IReloj reloj)
{
    private const string SusFacturas = "factura_id IN (SELECT id FROM factura WHERE cliente_id = @c)";
    private const string SusPresupuestos = "presupuesto_id IN (SELECT id FROM presupuesto WHERE cliente_id = @c)";

    /// <summary>Tablas y qué filas son de un cliente. Lo que no está aquí no sale: ajustes internos, claves y la cuenta de correo.</summary>
    private static readonly (string Tabla, string? DelCliente)[] Tablas =
    [
        ("emisor_version", null), ("cliente", "id = @c"), ("articulo", null), ("unidad", null), ("tratamiento_fiscal", null), ("forma_pago", null), ("serie", null),
        ("factura", "cliente_id = @c"), ("factura_linea", SusFacturas), ("factura_impuesto", SusFacturas), ("factura_relacion", SusFacturas), ("cobro", SusFacturas),
        ("presupuesto", "cliente_id = @c"), ("presupuesto_linea", SusPresupuestos), ("correo_envio", $"documento_id IN (SELECT id FROM documento WHERE {SusFacturas} OR {SusPresupuestos})"),
        ("registro_facturacion", null), ("envio_aeat", null), ("envio_aeat_registro", null), ("auditoria", null),
    ];

    public void Todo(string ruta) => Crear(ruta, (zip, s) =>
    {
        Escribir(zip, "LEEME.txt", Encoding.UTF8.GetBytes(Leeme(DateOnly.FromDateTime(reloj.Ahora.DateTime))));
        Escribir(zip, "Facturas.xlsx", exportador.Excel(informes.Facturas(new FiltroFacturas { Limite = int.MaxValue, Ascendente = true })));
        foreach (var (tabla, _) in Tablas) Escribir(zip, $"datos/{tabla}.csv", Csv(s.Sql, $"SELECT * FROM {tabla} ORDER BY 1", null));
        Documentos(zip, s.Sql, "1 = 1", null);
        foreach (var id in s.Sql.Lista("SELECT id FROM registro_facturacion ORDER BY id", f => f.Entero("id")))
        {
            var (nombre, xml) = s.Sql.Lista("SELECT r.clase, r.xml, f.num_serie FROM registro_facturacion r JOIN factura f ON f.id = r.factura_id WHERE r.id = @id", f => ($"{id:000000} {f.Texto("clase").ToLowerInvariant()} {f.Texto("num_serie")}.xml", f.Bytes("xml")), ("id", id))[0];
            Escribir(zip, "hacienda/" + Limpio(nombre), xml);
        }
    });

    /// <summary>Lo que hay guardado de una persona, por si lo pide (RGPD, artículos 15 y 20).</summary>
    public void DeCliente(long clienteId, string ruta) => Crear(ruta, (zip, s) =>
    {
        Escribir(zip, "LEEME.txt", Encoding.UTF8.GetBytes("Datos guardados sobre este cliente: su ficha, sus facturas y presupuestos, los cobros y los correos enviados.\nLos .csv se abren con Excel o con cualquier hoja de cálculo.\n"));
        foreach (var (tabla, filtro) in Tablas) if (filtro is not null) Escribir(zip, $"datos/{tabla}.csv", Csv(s.Sql, $"SELECT * FROM {tabla} WHERE {filtro} ORDER BY 1", clienteId));
        Documentos(zip, s.Sql, $"{SusFacturas} OR {SusPresupuestos}", clienteId);
    });

    /// <summary>Se escribe aparte y se pone el nombre al final: nunca queda un archivo a medias que parezca bueno.</summary>
    private void Crear(string ruta, Action<ZipArchive, Sesion> llenar)
    {
        var temporal = ruta + ".tmp";
        try
        {
            using (var zip = ZipFile.Open(temporal, ZipArchiveMode.Create)) bd.Leer(s =>
            {
                llenar(zip, (Sesion)s);
                return true;
            });
            File.Move(temporal, ruta, overwrite: true);
        }
        finally
        {
            File.Delete(temporal);
        }
    }

    private static void Documentos(ZipArchive zip, Sql sql, string filtro, long? clienteId)
    {
        var usados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in sql.Lista($"SELECT id FROM documento WHERE {filtro} ORDER BY id", f => f.Entero("id"), ("c", clienteId)))
        {
            var (carpeta, nombre, contenido) = sql.Lista("SELECT nombre_archivo, contenido, creado_en FROM documento WHERE id = @id", f => (f.Momento("creado_en").Year.ToString(CultureInfo.InvariantCulture), Limpio(f.Texto("nombre_archivo")), f.Bytes("contenido")), ("id", id))[0];
            var ruta = $"pdf/{carpeta}/{nombre}";
            if (!usados.Add(ruta)) ruta = $"pdf/{carpeta}/{Path.GetFileNameWithoutExtension(nombre)} ({id}){Path.GetExtension(nombre)}";
            Escribir(zip, ruta, contenido);
        }
    }

    /// <summary>Una tabla tal cual, con los importes ya en euros y sin las columnas internas de búsqueda ni los archivos.</summary>
    private static byte[] Csv(Sql sql, string consulta, long? clienteId)
    {
        var t = new StringBuilder();
        int[]? columnas = null;
        sql.Recorrer(consulta, lector =>
        {
            if (columnas is null)
            {
                columnas = [.. Enumerable.Range(0, lector.FieldCount).Where(i => lector.GetName(i) is var n && !n.EndsWith("busqueda", StringComparison.Ordinal) && n is not ("xml" or "logo" or "respuesta_xml" or "contenido"))];
                t.AppendJoin(';', columnas.Select(i => SinSufijo(lector.GetName(i)))).Append("\r\n");
            }

            if (lector.HasRows && lector.FieldCount > 0) t.AppendJoin(';', columnas.Select(i => ExportadorInformes.Campo(Valor(lector, i)))).Append("\r\n");
        }, ("c", clienteId));
        return [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(t.ToString())];
    }

    private static string Valor(SqliteDataReader lector, int i)
    {
        if (lector.IsDBNull(i)) return "";
        var nombre = lector.GetName(i);
        decimal? numero = nombre.EndsWith("_c", StringComparison.Ordinal) || nombre.EndsWith("_bp", StringComparison.Ordinal) ? lector.GetInt64(i) / 100m : nombre.EndsWith("_e4", StringComparison.Ordinal) ? lector.GetInt64(i) / 10_000m : null;
        return numero is { } n ? n.ToString("0.00##", CultureInfo.InvariantCulture).Replace('.', ',') : lector.GetValue(i) is byte[] b ? Convert.ToHexString(b) : Convert.ToString(lector.GetValue(i), CultureInfo.InvariantCulture)!;
    }

    private static string SinSufijo(string columna) => columna switch
    {
        _ when columna.EndsWith("_c", StringComparison.Ordinal) => columna[..^2],
        _ when columna.EndsWith("_e4", StringComparison.Ordinal) => columna[..^3],
        _ when columna.EndsWith("_bp", StringComparison.Ordinal) => columna[..^3] + "_porcentaje",
        _ => columna,
    };

    private static void Escribir(ZipArchive zip, string nombre, byte[] contenido)
    {
        using var salida = zip.CreateEntry(nombre, CompressionLevel.Optimal).Open();
        salida.Write(contenido);
    }

    private static string Limpio(string nombre) => string.Concat(nombre.Select(c => Path.GetInvalidFileNameChars().Contains(c) || c is '/' or '\\' or ':' or '*' or '?' or '"' or '<' or '>' or '|' ? '-' : c));

    private string Leeme(DateOnly fecha) => $"""
        Todo lo que hay en {edicion.NombrePrograma}, a {Formato.Fecha(fecha)}

        ESTE ARCHIVO NO VA CIFRADO. Contiene datos de tus clientes: guárdalo en un sitio seguro.
        No sustituye a la copia de seguridad: el programa no puede recuperarse a partir de él.

        Facturas.xlsx   Una fila por factura, para leerla.
        pdf/            Todos los PDF que se han guardado, por años, tal como los recibió cada cliente.
        hacienda/       Los registros comunicados a la Agencia Tributaria, en su formato oficial (XML), con su huella.
        datos/          Todo lo demás, una tabla por archivo. Se abren con Excel. Los importes van en euros.

        Las tablas se enlazan por sus identificadores: «factura_id» en factura_linea.csv es la columna «id» de factura.csv.
        """;
}

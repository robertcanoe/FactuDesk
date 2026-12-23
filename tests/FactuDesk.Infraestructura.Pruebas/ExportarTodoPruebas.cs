using System.IO.Compression;
using System.Text;
using ClosedXML.Excel;
using FactuDesk.Aplicacion.Clientes;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Infraestructura.Excel;

namespace FactuDesk.Infraestructura.Pruebas;

/// <summary>Los datos no quedan presos: salen en formatos abiertos, y las listas de otros programas entran.</summary>
public class ExportarTodoPruebas
{
    private static ServicioExportacion Exportacion(Equipo q) => new(q.Bd, q.E.Informes, new ExportadorInformes(), q.Edicion, q.Reloj);

    private static Dictionary<string, byte[]> Abrir(string ruta)
    {
        using var zip = ZipFile.OpenRead(ruta);
        return zip.Entries.ToDictionary(e => e.FullName, e =>
        {
            using var m = new MemoryStream();
            using var s = e.Open();
            s.CopyTo(m);
            return m.ToArray();
        });
    }

    [Fact]
    public void Todo_sale_con_los_importes_en_euros_y_sin_secretos()
    {
        using var q = new Equipo();
        q.E.Emitir("2027-01-15", q.E.Norte, [q.E.Linea("2", "50.25", descripcion: "Con; punto y coma \"y comillas\"")]);
        q.E.Clientes.Guardar(q.E.Marta with { Observaciones = "=1+1" });
        var ruta = q.Carpeta.En("todo.zip");
        Exportacion(q).Todo(ruta);

        var dentro = Abrir(ruta);
        Assert.Contains("NO VA CIFRADO", Encoding.UTF8.GetString(dentro["LEEME.txt"]), StringComparison.Ordinal);
        Assert.Contains(dentro.Keys, k => k.StartsWith("pdf/2027/", StringComparison.Ordinal));
        Assert.Contains(dentro.Keys, k => k.StartsWith("hacienda/000001 alta F-2027-0001", StringComparison.Ordinal));
        var facturas = Encoding.UTF8.GetString(dentro["datos/factura.csv"]);
        Assert.Contains("total_factura;", facturas, StringComparison.Ordinal);
        Assert.Contains(";121,61;", facturas, StringComparison.Ordinal);
        Assert.DoesNotContain("_busqueda", facturas, StringComparison.Ordinal);
        Assert.Contains("\"Con; punto y coma \"\"y comillas\"\"\"", Encoding.UTF8.GetString(dentro["datos/factura_linea.csv"]), StringComparison.Ordinal);
        Assert.Contains(";'=1+1;", Encoding.UTF8.GetString(dentro["datos/cliente.csv"]), StringComparison.Ordinal); // Excel no lo ejecuta
        Assert.True(dentro["datos/presupuesto.csv"].Length > 20); // Vacía, pero con sus títulos

        // Ni la clave de recuperación, ni el PIN, ni la cuenta de correo
        Assert.DoesNotContain(dentro.Keys, k => k.Contains("ajuste", StringComparison.Ordinal) || k.Contains("cuenta", StringComparison.Ordinal));
        Assert.DoesNotContain(dentro.Values, v => Encoding.UTF8.GetString(v).Contains(q.Hoja, StringComparison.Ordinal));
        Assert.False(File.Exists(ruta + ".tmp"));
        using var libro = new XLWorkbook(new MemoryStream(dentro["Facturas.xlsx"]));
        Assert.Contains(libro.Worksheets.First().CellsUsed(), c => c.GetString() == "F-2027-0001");
    }

    [Fact]
    public void De_un_cliente_sale_lo_suyo_y_nada_de_los_demas()
    {
        using var q = new Equipo();
        q.E.Emitir("2027-01-15", q.E.Norte, [q.E.Linea("1", "100")]);
        q.E.Emitir("2027-01-15", q.E.Marta, [q.E.Linea("1", "200")]);
        var ruta = q.Carpeta.En("marta.zip");
        Exportacion(q).DeCliente(q.E.Marta.Id, ruta);

        var dentro = Abrir(ruta);
        var todo = string.Concat(dentro.Values.Select(Encoding.UTF8.GetString));
        Assert.Contains("Marta Gil Pérez", todo, StringComparison.Ordinal);
        Assert.Contains("F-2027-0002", todo, StringComparison.Ordinal);
        Assert.DoesNotContain("Estudio Norte", todo, StringComparison.Ordinal);
        Assert.DoesNotContain("F-2027-0001", todo, StringComparison.Ordinal);
        Assert.Single(dentro.Keys, k => k.StartsWith("pdf/", StringComparison.Ordinal));
        Assert.DoesNotContain("datos/auditoria.csv", dentro.Keys);
    }

    [Fact]
    public void Si_no_se_puede_escribir_no_deja_nada_a_medias()
    {
        using var q = new Equipo();
        var ruta = Path.Combine(q.Carpeta.En("no-existe"), "todo.zip");
        Assert.ThrowsAny<IOException>(() => Exportacion(q).Todo(ruta));
        Assert.False(File.Exists(ruta));
    }

    private static ImportadorClientes Importador(Equipo q) => new(q.Bd, q.E.Clientes, new LectorTablas());

    [Fact]
    public void Importa_de_excel_reconociendo_las_columnas()
    {
        using var q = new Equipo();
        var ruta = q.Carpeta.En("clientes.xlsx");
        using (var libro = new XLWorkbook())
        {
            var h = libro.AddWorksheet("Hoja1");
            h.Cell(1, 1).SetValue("Mis clientes");
            string[] titulos = ["Razón social", "C.P.", "CIF", "Población", "Teléfono", "E-mail"];
            for (var i = 0; i < titulos.Length; i++) h.Cell(3, i + 1).SetValue(titulos[i]);
            h.Cell(4, 1).SetValue("Bar La Plaza SL");
            h.Cell(4, 2).SetValue(4001); // Excel ha guardado el código postal como número
            h.Cell(4, 3).SetValue("b-87654323");
            h.Cell(4, 4).SetValue("Almería");
            h.Cell(4, 5).SetValue(600000000);
            h.Cell(4, 6).SetValue("bar@ejemplo.example");
            h.Cell(5, 1).SetValue("Comunidad Luna 3");
            h.Cell(5, 3).SetValue("H87654323");
            h.Cell(6, 1).SetValue("Estudio Norte SL");
            h.Cell(6, 3).SetValue("B12345674");
            h.Cell(7, 3).SetValue("12345678Z");
            libro.SaveAs(ruta);
        }

        var leidos = Importador(q).Leer(ruta);
        Assert.Equal(1, leidos.YaEstaban);
        Assert.Equal(["Bar La Plaza SL", "Comunidad Luna 3"], leidos.Clientes.Select(c => c.Nombre));
        var bar = leidos.Clientes[0];
        Assert.Equal((TipoCliente.Empresa, "B87654323", "04001", "Almería", "Almería", "600000000"), (bar.Tipo, bar.IdNumero, bar.CodigoPostal, bar.Localidad, bar.Provincia, bar.Telefono));
        Assert.Contains(leidos.Avisos, a => a.StartsWith("Fila 7: no tiene nombre", StringComparison.Ordinal));
        Assert.Equal(4, q.E.Clientes.Listar(new FiltroClientes()).Count); // Leer no guarda nada
        Assert.Equal(2, Importador(q).Guardar(leidos));
        Assert.Empty(Importador(q).Leer(ruta).Clientes); // Repetirlo no duplica
    }

    [Theory]
    [InlineData("Nombre,NIF\nPeña e Hijos,B87654323\n")]
    [InlineData("Nombre\tNIF\r\n\"Peña e Hijos\"\tB87654323\r\n")]
    [InlineData("\uFEFFNombre;NIF\n\"Peña e Hijos\";B87654323")]
    public void Importa_csv_con_cualquier_separador(string texto)
    {
        using var q = new Equipo();
        var ruta = q.Carpeta.En("clientes.csv");
        File.WriteAllText(ruta, texto);
        Assert.Equal(("Peña e Hijos", "B87654323"), Importador(q).Leer(ruta).Clientes.Select(c => (c.Nombre, c.IdNumero)).Single());
        File.WriteAllBytes(ruta, Encoding.Latin1.GetBytes(texto.TrimStart('\uFEFF'))); // Como lo guarda un Excel antiguo
        Assert.Equal("Peña e Hijos", Importador(q).Leer(ruta).Clientes.Single().Nombre);
    }

    [Fact]
    public void Lo_que_no_entiende_lo_dice()
    {
        using var q = new Equipo();
        var ruta = q.Carpeta.En("raro.csv");
        File.WriteAllText(ruta, "a;b\n1;2\n");
        Assert.Contains("columna con el nombre", Assert.Throws<ReglaNegocioException>(() => Importador(q).Leer(ruta)).Message, StringComparison.Ordinal);
        File.WriteAllText(ruta, "Nombre;NIF;Correo\nMal Escrito;B00000001;sin arroba\nOtro;87654321X;\n");
        var r = Importador(q).Leer(ruta);
        Assert.Null(r.Clientes[0].IdNumero);
        Assert.Contains("NIF por revisar: B00000001", r.Clientes[0].Observaciones, StringComparison.Ordinal);
        Assert.Null(r.Clientes[0].Email);
        Assert.Contains(r.Avisos, a => a.Contains("entran como particulares", StringComparison.Ordinal));
        var falso = q.Carpeta.En("falso.xlsx");
        File.WriteAllText(falso, "esto no es un Excel");
        Assert.Throws<ReglaNegocioException>(() => Importador(q).Leer(falso));
    }
}

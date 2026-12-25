using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization.Metadata;
using FactuDesk.Enlace.Cifrado;
using FactuDesk.Enlace.Contrato;

namespace FactuDesk.Enlace.Pruebas;

/// <summary>El formato que comparten el Enlace y la app. Los archivos de movil/contrato los comprueban los dos.</summary>
public class CifradoPruebas
{
    private static readonly bool Rehacer = Environment.GetEnvironmentVariable("REHACER_CONTRATO") == "1";
    private static readonly JsonSerializerOptions Legible = new(Serializacion.Opciones) { WriteIndented = true, IndentSize = 2, NewLine = "\n", TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

    private sealed record Vector(string Uso, string Contexto, string Contenido, string Nonce, string Sobre);

    private sealed record Vectores(string Nota, string Clave, IReadOnlyList<Vector> Sobres, string SumaPdf, string IdDocumento, string Secreto, string Huella, string CodigoConexion);

    [Fact]
    public void Los_vectores_del_contrato_se_cumplen_en_los_dos_sentidos()
    {
        var archivo = Path.Combine(ServidorDePrueba.Movil, "contrato", "vectores.json");
        if (Rehacer) File.WriteAllText(archivo, JsonSerializer.Serialize(Hacer(), Legible) + "\n");
        var v = JsonSerializer.Deserialize<Vectores>(File.ReadAllText(archivo), Legible)!;
        var claves = new ClavesMovil(Base64Url.DecodeFromChars(v.Clave));
        Assert.True(v.Sobres.Count >= 5);
        foreach (var s in v.Sobres)
        {
            var uso = Enum.Parse<Uso>(s.Uso, ignoreCase: true);
            var (contenido, sobre) = (Convert.FromBase64String(s.Contenido), Convert.FromBase64String(s.Sobre));
            Assert.Equal(contenido, claves.Abrir(uso, s.Contexto, sobre));
            Assert.Equal(sobre, claves.Cerrar(uso, s.Contexto, contenido, Convert.FromHexString(s.Nonce)));
        }

        Assert.Equal(v.IdDocumento, claves.IdDocumento(v.SumaPdf));
        Assert.Equal(v.Huella, Credencial.Huella(v.Secreto));
        var codigo = CodigoConexion.Leer(v.CodigoConexion);
        Assert.Equal((v.CodigoConexion, "buzon.ejemplo.example", v.Clave), (codigo.Texto, codigo.Servidor.Host, Base64Url.EncodeToString(codigo.Clave)));
    }

    [Fact]
    public void Los_esquemas_del_contrato_son_los_del_codigo()
    {
        var archivo = Path.Combine(ServidorDePrueba.Movil, "contrato", "datos.schema.json");
        var definiciones = new JsonObject();
        foreach (var (nombre, tipo) in new[]
        {
            ("resumen", typeof(Resumen)), ("clientes", typeof(PaqueteClientes)), ("facturas", typeof(PaqueteFacturas)), ("presupuestos", typeof(PaquetePresupuestos)),
            ("cobros-movil", typeof(PaqueteCobrosMovil)), ("operacion", typeof(Operacion)),
        })
            definiciones[nombre] = EnSuSitio(Legible.GetJsonSchemaAsNode(tipo, new JsonSchemaExporterOptions { TreatNullObliviousAsNonNullable = true }), nombre);
        var esquema = new JsonObject
        {
            ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
            ["title"] = "Lo que viaja dentro de los sobres cifrados (formato 1)",
            ["description"] = "Sale del código del Enlace (movil/enlace/Enlace/Contrato). Una prueba avisa si dejan de coincidir. Importes en céntimos; cantidades y porcentajes, como texto.",
            ["$defs"] = definiciones,
        };
        var texto = esquema.ToJsonString(Legible) + "\n";
        if (Rehacer) File.WriteAllText(archivo, texto);
        Assert.Equal(File.ReadAllText(archivo).ReplaceLineEndings("\n"), texto);
    }

    /// <summary>Cada esquema se genera suelto. Al juntarlos, sus referencias internas tienen que apuntar a donde queda.</summary>
    private static JsonNode EnSuSitio(JsonNode nodo, string nombre)
    {
        switch (nodo)
        {
            case JsonObject o:
                if (o["$ref"] is { } r) o["$ref"] = $"#/$defs/{nombre}{r.GetValue<string>()[1..]}";
                foreach (var hijo in o.Where(p => p.Value is not null).Select(p => p.Value!)) EnSuSitio(hijo, nombre);
                break;
            case JsonArray a:
                foreach (var hijo in a.OfType<JsonNode>()) EnSuSitio(hijo, nombre);
                break;
        }

        return nodo;
    }

    /// <summary>La otra mitad está en ContratoTest.kt, con los mismos textos. Si cambiara algo, el Enlace no haría caso de ninguna respuesta.</summary>
    [Fact]
    public void La_hora_de_una_pregunta_va_al_movil_y_vuelve_igual()
    {
        var en = new DateTimeOffset(2027, 4, 30, 10, 0, 0, TimeSpan.FromHours(2)).AddTicks(1_234_567);
        var va = Encoding.UTF8.GetString(Serializacion.AJson(new OperacionResuelta(Guid.Empty, EstadoOperacion.PorRevisar, en, null, null)));
        Assert.Contains("\"en\":\"2027-04-30T10:00:00.1234567+02:00\"", va, StringComparison.Ordinal);
        var vuelve = Serializacion.DeJson<Operacion>("""{"tipo":"RESOLVER","uid":"00000000-0000-0000-0000-000000000001","creadaEn":"2027-04-30T08:05:00Z","pregunta":"2027-04-30T08:00:00.123456700Z"}"""u8.ToArray());
        Assert.Equal(en, vuelve.Pregunta);
    }

    [Fact]
    public void Un_sobre_solo_se_abre_con_su_clave_en_su_sitio_y_entero()
    {
        var (raiz, claves) = Nuevas();
        var sobre = claves.Cerrar(Uso.Paquetes, ClavesMovil.DePaquete("facturas-2027", 17), "contenido"u8);
        Assert.Equal("contenido"u8, claves.Abrir(Uso.Paquetes, "facturas-2027|17", sobre));
        Assert.Equal("contenido"u8, new ClavesMovil(raiz).Abrir(Uso.Paquetes, "facturas-2027|17", sobre));

        void NoSeAbre(ClavesMovil con, Uso uso, string contexto, byte[] que) => Assert.ThrowsAny<CryptographicException>(() => con.Abrir(uso, contexto, que));
        NoSeAbre(Nuevas().Claves, Uso.Paquetes, "facturas-2027|17", sobre);
        NoSeAbre(claves, Uso.Documentos, "facturas-2027|17", sobre);
        foreach (var otro in new[] { "facturas-2027|16", "facturas-2026|17", "facturas-2027|170", "", "clientes|17" }) NoSeAbre(claves, Uso.Paquetes, otro, sobre);
        for (var i = 0; i < sobre.Length; i++)
        {
            var tocado = (byte[])sobre.Clone();
            tocado[i] ^= 0x40;
            NoSeAbre(claves, Uso.Paquetes, "facturas-2027|17", tocado);
            NoSeAbre(claves, Uso.Paquetes, "facturas-2027|17", sobre[..i]);
        }
    }

    [Fact]
    public void Cifrar_dos_veces_lo_mismo_no_se_parece()
    {
        var (_, claves) = Nuevas();
        var sobres = Enumerable.Range(0, 5_000).Select(_ => claves.Cerrar(Uso.Operaciones, "x", "lo mismo"u8)).ToList();
        Assert.Equal(sobres.Count, sobres.Select(s => Convert.ToHexString(s, 4, 12)).Distinct().Count());
        Assert.Equal(sobres.Count, sobres.Select(s => Convert.ToHexString(s, 16, 8)).Distinct().Count());
    }

    [Fact]
    public void El_nombre_de_un_PDF_depende_de_su_contenido_y_de_la_clave_y_no_dice_nada()
    {
        var (_, claves) = Nuevas();
        var suma = new string('a', 64);
        Assert.Matches("^[0-9a-f]{32}$", claves.IdDocumento(suma));
        Assert.Equal(claves.IdDocumento(suma), claves.IdDocumento(suma));
        Assert.NotEqual(claves.IdDocumento(suma), claves.IdDocumento(new string('b', 64)));
        Assert.NotEqual(claves.IdDocumento(suma), Nuevas().Claves.IdDocumento(suma));
    }

    [Theory]
    [InlineData("")]
    [InlineData("FACTUDESK1")]
    [InlineData("https://buzon.ejemplo.example")]
    [InlineData("FACTUDESK2;https://buzon.ejemplo.example;AAAAAAAAAAAAAAAAAAAAAA;AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("FACTUDESK1;no es una dirección;AAAAAAAAAAAAAAAAAAAAAA;AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("FACTUDESK1;https://buzon.ejemplo.example;corto;AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("FACTUDESK1;https://buzon.ejemplo.example;AAAAAAAAAAAAAAAAAAAAAA;ñAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public void Un_codigo_que_no_es_de_conexion_se_rechaza(string texto) => Assert.Throws<FormatException>(() => CodigoConexion.Leer(texto));

    [Fact]
    public void Una_bomba_comprimida_no_llena_la_memoria()
    {
        var bomba = Serializacion.Comprimir(new byte[40 * 1024 * 1024]);
        Assert.True(bomba.Length < 100_000);
        Assert.Throws<InvalidDataException>(() => Serializacion.Descomprimir(bomba));
    }

    [Fact]
    public void Un_importe_con_mas_de_dos_decimales_no_se_redondea_a_escondidas()
    {
        Assert.Equal((-24_200L, 40L, 0L), (Serializacion.Centimos(-242m), Serializacion.Centimos(0.4m), Serializacion.Centimos(0)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Serializacion.Centimos(0.005m));
    }

    private static (byte[] Raiz, ClavesMovil Claves) Nuevas() => ClavesMovil.Nueva() is var raiz ? (raiz, new ClavesMovil(raiz)) : default;

    /// <summary>Los que se guardan en el contrato. La clave es pública: solo sirve para esto.</summary>
    private static Vectores Hacer()
    {
        var raiz = SHA256.HashData("Clave de ejemplo de FactuDesk Mobile: no protege nada"u8);
        var claves = new ClavesMovil(raiz);
        Vector V(Uso uso, string contexto, byte[] contenido, int n)
        {
            var nonce = Enumerable.Range(0, 12).Select(i => (byte)(n * 16 + i)).ToArray();
#pragma warning disable CA1308 // En el contrato van en minúsculas
            return new(uso.ToString().ToLowerInvariant(), contexto, Convert.ToBase64String(contenido), Convert.ToHexStringLower(nonce), Convert.ToBase64String(claves.Cerrar(uso, contexto, contenido, nonce)));
#pragma warning restore CA1308
        }

        var secreto = Base64Url.EncodeToString(SHA256.HashData("Un secreto de ejemplo"u8));
        var suma = Convert.ToHexStringLower(SHA256.HashData("%PDF-1.7 de ejemplo"u8));
        return new Vectores("Los comprueban las pruebas del Enlace y las de la app. La clave es pública y no protege nada.", Base64Url.EncodeToString(raiz),
        [
            V(Uso.Paquetes, ClavesMovil.DePaquete("facturas-2027", 17), Encoding.UTF8.GetBytes("""{"ñ":"€","importe":40700}"""), 1),
            V(Uso.Paquetes, ClavesMovil.DePaquete("resumen", 1), [], 2),
            V(Uso.Documentos, ClavesMovil.DeDocumento(claves.IdDocumento(suma)), "%PDF-1.7 de ejemplo"u8.ToArray(), 3),
            V(Uso.Operaciones, ClavesMovil.DeOperacion(Guid.Parse("9b1e4c52-0f3a-4d7e-8a11-2b6c7d8e9f01"), "kX2vAAAAAAAAAAAAAAAAAA"), Enumerable.Range(0, 256).Select(i => (byte)i).ToArray(), 4),
            V(Uso.Nombres, ClavesMovil.DeNombre("kX2vAAAAAAAAAAAAAAAAAA"), Encoding.UTF8.GetBytes("Samsung de Ana"), 5),
        ], suma, claves.IdDocumento(suma), secreto, Credencial.Huella(secreto), new CodigoConexion(new Uri("https://buzon.ejemplo.example"), "AAECAwQFBgcICQoLDA0ODw", raiz).Texto);
    }
}

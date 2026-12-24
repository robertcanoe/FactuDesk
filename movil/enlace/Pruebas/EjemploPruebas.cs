using System.IO.Compression;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using FactuDesk.Aplicacion.Cobros;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Enlace.Cifrado;
using FactuDesk.Enlace.Contrato;
using FactuDesk.Infraestructura.Pdf;
using static FactuDesk.Pruebas.Entorno;

namespace FactuDesk.Enlace.Pruebas;

/// <summary>
/// Los datos de ejemplo que lleva la app: año y medio de un negocio que no existe. Los hace FactuDesk 1.0, con sus PDF, y los publica el Enlace en el
/// servidor de verdad; lo que se guarda es lo que un móvil descargaría. <c>REHACER_EJEMPLO=1</c> los vuelve a hacer.
/// </summary>
public class EjemploPruebas(ServidorDePrueba servidor) : IClassFixture<ServidorDePrueba>
{
    /// <summary>El «hoy» de los datos de ejemplo.</summary>
    private const string Hoy = "2027-06-15";
    private static readonly string Archivo = Path.Combine(ServidorDePrueba.Movil, "android", "datos", "src", "main", "resources", "ejemplo.zip");

    /// <summary>Pública a propósito: no protege nada.</summary>
    private static readonly byte[] Clave = SHA256.HashData("Datos de ejemplo de FactuDesk Mobile: nada de esto es real"u8);

    [Fact]
    public async Task Los_datos_de_ejemplo_estan_completos_y_son_inventados()
    {
        if (Environment.GetEnvironmentVariable("REHACER_EJEMPLO") == "1") await HacerAsync();

        // Lo que la app espera encontrar, leído aquí por otro programa
        using var zip = ZipFile.OpenRead(Archivo);
        var claves = new ClavesMovil(Leer(zip, "clave"));
        T Abrir<T>(string nombre, int version) => Serializacion.DeJson<T>(Serializacion.Descomprimir(claves.Abrir(Uso.Paquetes, ClavesMovil.DePaquete(nombre, version), Leer(zip, $"paquetes/{nombre}.{version}"))));
        var resumen = Abrir<Resumen>(Resumen.Paquete, 1);
        Assert.Equal((EdicionDatos.Pruebas, F(Hoy)), (resumen.Edicion, DateOnly.FromDateTime(resumen.GeneradoEn.DateTime)));
        var facturas = resumen.Paquetes.Where(p => p.Key.StartsWith("facturas-", StringComparison.Ordinal)).SelectMany(p => Abrir<PaqueteFacturas>(p.Key, p.Value.Version).Facturas).ToList();
        var clientes = Abrir<PaqueteClientes>(PaqueteClientes.Paquete, resumen.Paquetes[PaqueteClientes.Paquete].Version).Clientes;
        foreach (var (nombre, r) in resumen.Paquetes) Assert.Equal(r.Suma, Convert.ToHexStringLower(SHA256.HashData(Leer(zip, $"paquetes/{nombre}.{r.Version}"))));

        // Hay de todo, para que se vea cada pantalla con contenido
        long Debe(FacturaPublicada f) => f.Estado == EstadoPublicado.Emitida ? f.APagar - f.Cobrado : 0;
        Assert.Equal(resumen.Pendiente.Importe, facturas.Sum(f => Math.Max(Debe(f), 0)));
        Assert.InRange(facturas.Count, 35, 60);
        Assert.Contains(facturas, f => Debe(f) > 0 && f.Vence < F(Hoy));
        Assert.Contains(facturas, f => Debe(f) > 0 && f.Vence >= F(Hoy) && f.Cobrado > 0);
        Assert.Contains(facturas, f => Debe(f) < 0);
        Assert.Contains(facturas, f => f.Estado == EstadoPublicado.Anulada);
        Assert.Contains(facturas, f => f.CorregidaPor is not null);
        Assert.Contains(facturas, f => f.Rectificativa);
        foreach (var f in facturas)
        {
            Assert.NotNull(f.Pdf);
            var pdf = claves.Abrir(Uso.Documentos, ClavesMovil.DeDocumento(f.Pdf.Id), Leer(zip, $"documentos/{f.Pdf.Id}"));
            Assert.Equal((f.Pdf.Suma, f.Pdf.Tamano), (Convert.ToHexStringLower(SHA256.HashData(pdf)), pdf.Length));
        }

        // Nadie real: correos que no existen, teléfonos que no se pueden marcar
        Assert.All(clientes, c => Assert.True(c.Email is null || c.Email.EndsWith(".example", StringComparison.Ordinal), c.Email));
        Assert.All(clientes, c => Assert.True(c.Telefono is null || c.Telefono.StartsWith("000", StringComparison.Ordinal), c.Telefono));
        Assert.True(new FileInfo(Archivo).Length < 5_000_000, "Ocupa demasiado para ir dentro de la app");
    }

    private async Task HacerAsync()
    {
        using var e = Negocio();
        using var pc = await Ordenador.ActivarAsync(servidor, e);
        pc.Estado.Clave = Clave;
        await pc.PasarAsync();
        Directory.CreateDirectory(Path.GetDirectoryName(Archivo)!);
        File.Delete(Archivo);
        using var http = new HttpClient { BaseAddress = servidor.Direccion };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", $"{pc.Estado.Credencial.Id}.{pc.Estado.Credencial.Secreto}");
        using var zip = ZipFile.Open(Archivo, ZipArchiveMode.Create);
        var ct = TestContext.Current.CancellationToken;
        Escribir(zip, "clave", Clave);
        foreach (var p in await pc.Servidor.PaquetesAsync(ct)) Escribir(zip, $"paquetes/{p.Nombre}.{p.Version}", await http.GetByteArrayAsync(new Uri($"v1/paquetes/{p.Nombre}", UriKind.Relative), ct));
        foreach (var d in (await pc.Servidor.DocumentosAsync(ct)).Order(StringComparer.Ordinal)) Escribir(zip, $"documentos/{d}", await http.GetByteArrayAsync(new Uri($"v1/documentos/{d}", UriKind.Relative), ct));
    }

    private static Entorno Negocio()
    {
        var e = new Entorno(pdf: new GeneradorPdf(), reloj: new RelojMovil { Ahora = new(2026, 1, 8, 10, 0, 0, TimeSpan.FromHours(1)) });
        e.Configuracion.GuardarEmisor(Ana with { NombreComercial = "Ana Ejemplo · Diseño gráfico", TextoPie = null });
        Cliente Cliente(string nombre, string nif, TipoCliente tipo, string? correo = null, string? telefono = null, string direccion = "C/ Inventada 1", bool acepta = false) => e.Clientes.Guardar(new Cliente
        {
            Nombre = nombre, IdNumero = nif, Tipo = tipo, Email = correo, Telefono = telefono, Direccion = direccion, CodigoPostal = "14001", Localidad = "Córdoba", Provincia = "Córdoba",
            LlevaRetencion = tipo is not TipoCliente.Particular, EmailAceptadoEn = acepta ? F("2026-01-08") : null,
        }).Cliente;

        // Los cuatro que ya trae el entorno, con sus datos de contacto
        var norte = e.Clientes.Guardar(e.Norte with { Email = "administracion@norte.example", Telefono = "000 000 001", EmailAceptadoEn = F("2026-01-08") }).Cliente;
        var marta = e.Clientes.Guardar(e.Marta with { Email = "marta@correo.example", Telefono = "000 000 002", CodigoPostal = "14002", Localidad = "Córdoba", Provincia = "Córdoba" }).Cliente;
        var sol = e.Clientes.Guardar(e.Sol with { Telefono = "000 000 003" }).Cliente;
        var mar = e.Clientes.Guardar(e.Mar with { Email = "facturas@hotelmar.example", Telefono = "000 000 004", EmailAceptadoEn = F("2026-02-01") }).Cliente;
        var plaza = Cliente("Bar La Plaza Imaginaria SL", "B87654323", TipoCliente.Empresa, "hola@laplaza.example", "000 000 005", "Pza. Inventada 7");
        var libreria = Cliente("Librería Sin Nombre SL", "B00000018", TipoCliente.Empresa, "pedidos@sinnombre.example", "000 000 006", "C/ de los Ejemplos 12", acepta: true);
        var academia = Cliente("Academia Punto y Coma SL", "B00000026", TipoCliente.Empresa, "secretaria@puntoycoma.example", "000 000 007", "Av. Ficticia 30", acepta: true);
        var vecinal = Cliente("Asociación Vecinal El Ejemplo", "G00000042", TipoCliente.Entidad, "junta@elejemplo.example", null, "C/ Supuesta 5");
        var ayuntamiento = Cliente("Ayuntamiento de Villaficticia", "P0000005I", TipoCliente.Administracion, "registro@villaficticia.example", "000 000 008", "Pza. Mayor 1");
        var luis = Cliente("Luis Prueba Inventado", "00000001R", TipoCliente.Particular, "luis@correo.example", "000 000 009", "C/ Figurada 9", acepta: true);
        Cliente("Talleres Imaginarios SL", "B00000034", TipoCliente.Empresa, null, "000 000 010", "Pol. Ind. Inexistente 4");

        var cobros = new List<(long Factura, string Fecha, decimal? Importe, long Forma, string? Nota)>();
        long Factura(string fecha, Cliente c, string? cobrada, (string Concepto, decimal Cantidad, decimal Precio)[] lineas, decimal? parte = null, int plazo = 30, long forma = 1, string? nota = null, string iva = "IVA_21")
        {
            // Los cobros se apuntan a su tiempo, entre factura y factura
            foreach (var x in cobros.Where(x => string.CompareOrdinal(x.Fecha, fecha) <= 0).OrderBy(x => x.Fecha, StringComparer.Ordinal).ToList()) Cobrar(x);
            e.Reloj.Poner(fecha);
            var f = e.Emitir(e.Facturas.Guardar(e.Facturas.NuevaPara(c.Id) with { DiasVencimiento = plazo, Lineas = [.. lineas.Select(l => e.Linea("1", "1", iva, l.Concepto) with { Cantidad = l.Cantidad, Precio = l.Precio, UnidadCodigo = l.Cantidad > 1 ? "HUR" : "C62" })] }));
            if (cobrada is not null) cobros.Add((f.Id, cobrada, parte, forma, nota));
            return f.Id;
        }

        void Cobrar((long Factura, string Fecha, decimal? Importe, long Forma, string? Nota) x)
        {
            cobros.Remove(x);
            e.Reloj.Poner(x.Fecha);
            e.Cobros.Registrar(new PeticionCobro(Guid.NewGuid(), x.Factura, x.Importe ?? e.Cobros.Pendiente(x.Factura), F(x.Fecha), x.Forma, x.Nota), confirmado: true);
        }

        const string mantenimiento = "Mantenimiento de la web";
        Factura("2026-01-12", norte, "2026-02-10", [("Diseño de la tienda en línea", 1, 1200), ("Fotografías de producto", 6, 35)]);
        Factura("2026-01-26", marta, "2026-01-26", [("Invitaciones de boda", 1, 180)], plazo: 0, forma: 3);
        Factura("2026-02-09", mar, "2026-03-12", [("Web del hotel, primera parte", 1, 1850)]);
        Factura("2026-02-20", plaza, "2026-02-20", [("Carta en PDF", 1, 100)], plazo: 0, forma: 2, nota: "En mano");
        Factura("2026-03-05", norte, "2026-04-01", [(mantenimiento, 1, 120)]);
        Factura("2026-03-18", mar, "2026-04-20", [("Web del hotel, segunda parte", 1, 1600), ("Traducción al inglés", 8, 28)]);
        Factura("2026-04-08", sol, "2026-05-06", [("Página de la comunidad", 1, 540)]);
        Factura("2026-04-21", libreria, "2026-05-15", [("Marcapáginas y bolsas", 1, 260)]);
        Factura("2026-05-11", academia, "2026-06-09", [("Logotipo", 1, 350), ("Manual de uso", 5, 40)]);
        Factura("2026-05-29", vecinal, "2026-06-30", [("Cartel de las fiestas", 1, 190)]);
        Factura("2026-06-10", norte, "2026-07-08", [(mantenimiento, 1, 120)]);
        Factura("2026-06-23", luis, "2026-06-25", [("Restauración de fotos antiguas", 4, 32)], plazo: 7, forma: 3);
        Factura("2026-07-06", mar, "2026-08-10", [("Folletos de verano", 1, 680)]);
        Factura("2026-07-20", plaza, "2026-08-31", [("Rótulo de la terraza", 1, 420)]);
        Factura("2026-08-17", libreria, "2026-09-14", [("Escaparate de vuelta al cole", 1, 310)]);
        Factura("2026-09-07", norte, "2026-10-05", [(mantenimiento, 1, 120), ("Página de ofertas", 5, 42)]);
        Factura("2026-09-21", academia, "2026-10-20", [("Campaña del curso", 1, 890), ("Vídeo corto", 1, 260)]);
        Factura("2026-10-05", ayuntamiento, "2026-11-28", [("Programa de las jornadas", 1, 1150)], plazo: 60);
        Factura("2026-10-19", marta, "2026-10-19", [("Álbum de fotos", 1, 300)], plazo: 0, forma: 3);
        Factura("2026-11-09", mar, "2026-12-14", [("Fotografías de las habitaciones", 12, 38)]);
        Factura("2026-11-23", libreria, "2026-12-15", [("Catálogo de Navidad", 1, 520)]);
        Factura("2026-12-04", norte, "2027-01-08", [(mantenimiento, 1, 120)]);
        Factura("2026-12-16", plaza, "2027-01-20", [("Tarjetas y vales regalo", 1, 145)]);
        Factura("2027-01-11", mar, "2027-02-11", [("Renovación de la web, primera parte", 1, 2100)]);
        Factura("2027-01-25", academia, "2027-02-24", [("Carteles de matrícula", 1, 380)]);
        Factura("2027-02-08", norte, "2027-03-09", [("Rediseño de la tienda", 1, 1450), (mantenimiento, 1, 125)]);
        Factura("2027-02-22", luis, "2027-02-22", [("Tarjetas de visita", 1, 65)], plazo: 0, forma: 2);
        var sustituida = Factura("2027-03-08", libreria, null, [("Folleto informativo", 1, 240)]);
        e.Reloj.Poner("2027-03-10");
        var buena = e.Correcciones.PrepararRectificativa(sustituida, QueHaPasado.ImporteEquivocado, "Eran dos folletos");
        cobros.Add((e.Emitir(e.Facturas.Guardar(buena with { Lineas = [e.Linea("2", "240", descripcion: "Folleto informativo")] })).Id, "2027-04-07", null, 1, null));
        Factura("2027-03-15", mar, "2027-04-16", [("Renovación de la web, segunda parte", 1, 1900)]);
        Factura("2027-04-06", ayuntamiento, "2027-06-04", [("Señales del casco antiguo", 1, 1680)], plazo: 60);
        Factura("2027-04-14", libreria, "2027-04-14", [("Día del Libro: carteles y marcapáginas", 1, 270)], plazo: 0);
        var anulada = Factura("2027-04-20", sol, null, [("Cartel de la piscina", 1, 90)]);
        e.Correcciones.Anular(anulada, "Se hizo dos veces");
        Factura("2027-04-28", sol, "2027-05-20", [("Cartel de la piscina", 1, 90)]);
        Factura("2027-05-05", norte, null, [(mantenimiento, 1, 125), ("Página de primavera", 6, 45)], plazo: 30);
        var devuelta = Factura("2027-05-12", plaza, "2027-05-14", [("Carteles de los menús", 1, 200)], plazo: 0);
        Factura("2027-05-18", academia, "2027-06-01", [("Anuario del curso", 1, 960)], parte: 500, plazo: 45);
        Factura("2027-05-24", sol, null, [("Normas de la comunidad", 1, 160)], plazo: 15);
        e.Reloj.Poner("2027-05-28");
        var abono = e.Correcciones.PrepararRectificativa(devuelta, QueHaPasado.DevolucionODescuento, "Devuelve parte de los carteles");
        e.Emitir(e.Facturas.Guardar(abono with { Lineas = [e.Linea("-1", "60", descripcion: "Carteles devueltos")] }));
        Factura("2027-06-02", mar, null, [("Carta de verano", 1, 640), ("Traducción al francés", 6, 28)]);
        Factura("2027-06-08", marta, null, [("Participaciones de bautizo", 1, 140)], plazo: 10);
        Factura("2027-06-14", libreria, null, [("Ilustraciones para la web", 5, 55)]);
        foreach (var x in cobros.OrderBy(x => x.Fecha, StringComparer.Ordinal).ToList()) Cobrar(x);

        void Presupuesto(string fecha, Cliente c, string titulo, decimal precio, Action<long>? despues = null, int validez = 30)
        {
            e.Reloj.Poner(fecha);
            var p = e.Presupuestos.Guardar(e.Presupuestos.NuevoPara(c.Id) with { Titulo = titulo, ValidoHasta = F(fecha).AddDays(validez), Lineas = [e.Linea("1", "1", descripcion: titulo) with { Precio = precio }] });
            var id = e.Presupuestos.Entregar(p).PresupuestoId!.Value;
            despues?.Invoke(id);
        }

        // Los presupuestos llevan su propia numeración: no importa que se hagan después
        Presupuesto("2026-09-10", ayuntamiento, "Programa de las jornadas", 1150, id => e.Presupuestos.Aceptar(id));
        Presupuesto("2026-11-03", plaza, "Rótulo luminoso de la entrada", 900, id => e.Presupuestos.Rechazar(id));
        Presupuesto("2027-03-30", academia, "Vídeo de presentación", 1350, id => e.Presupuestos.Aceptar(id));
        Presupuesto("2027-05-03", luis, "Libro de recuerdos de la familia", 420, validez: 20);
        Presupuesto("2027-06-01", mar, "Folletos de otoño", 780);
        Presupuesto("2027-06-10", vecinal, "Cartel y programa de las fiestas", 310);
        e.Reloj.Ahora = new(2027, 6, 15, 18, 40, 0, TimeSpan.FromHours(2));
        return e;
    }

    private static byte[] Leer(ZipArchive zip, string nombre)
    {
        using var m = new MemoryStream();
        using var s = (zip.GetEntry(nombre) ?? throw new InvalidDataException($"Falta {nombre}")).Open();
        s.CopyTo(m);
        return m.ToArray();
    }

    /// <summary>Sin comprimir, porque está cifrado, y con la misma fecha siempre.</summary>
    private static void Escribir(ZipArchive zip, string nombre, byte[] contenido)
    {
        var entrada = zip.CreateEntry(nombre, CompressionLevel.NoCompression);
        entrada.LastWriteTime = new DateTimeOffset(2027, 6, 15, 0, 0, 0, TimeSpan.Zero);
        using var s = entrada.Open();
        s.Write(contenido);
    }
}

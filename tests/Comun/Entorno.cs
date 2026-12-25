using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using FactuDesk.Aplicacion.Articulos;
using FactuDesk.Aplicacion.Clientes;
using FactuDesk.Aplicacion.Cobros;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Correcciones;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Aplicacion.Facturas;
using FactuDesk.Aplicacion.Informes;
using FactuDesk.Aplicacion.Inicio;
using FactuDesk.Aplicacion.Presupuestos;
using FactuDesk.Aplicacion.Seguridad;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Tiempo;
using FactuDesk.Infraestructura.BaseDatos;

namespace FactuDesk.Pruebas;

internal sealed class RelojMovil : IReloj
{
    public DateTimeOffset Ahora { get; set; } = new(2027, 1, 15, 10, 20, 30, TimeSpan.FromHours(1));
    public DateOnly Hoy => DateOnly.FromDateTime(Ahora.DateTime);

    public void Poner(string fecha) => Ahora = new DateTimeOffset(DateTime.Parse(fecha, CultureInfo.InvariantCulture).AddHours(10), TimeSpan.FromHours(1));
}

/// <summary>Guarda lo que se le pide dibujar, para poder mirarlo.</summary>
internal sealed class PdfDePrueba : IGeneradorPdf
{
    public List<DocumentoImprimible> Dibujados { get; } = [];
    public DocumentoImprimible Ultimo => Dibujados[^1];
    public bool Falla { get; set; }
    public HojaImprimible? UltimaHoja { get; private set; }

    public byte[] Generar(IReadOnlyList<HojaImprimible> hojas) => Generar(hojas[0]);

    public byte[] Generar(HojaImprimible hoja)
    {
        UltimaHoja = hoja;
        return Encoding.UTF8.GetBytes("%PDF hoja");
    }

    public byte[] Generar(DocumentoImprimible documento)
    {
        if (Falla) throw new IOException("Sin memoria para dibujar");
        Dibujados.Add(documento);
        return Encoding.UTF8.GetBytes($"%PDF {documento.Numero} {documento.Marca}");
    }
}

/// <summary>Registros encadenados sin contenido real. El módulo de verdad tiene sus propias pruebas.</summary>
internal sealed class FiscalDePrueba(IReloj reloj) : IModuloFiscal
{
    public string? Impedimento { get; set; }

    public string? PorQueNoSePuedeEmitir(ISesion sesion) => Impedimento;

    public IReadOnlyList<AvisoEmision> Avisos(ISesion sesion) => [];

    public RegistroFacturacion GenerarAlta(ISesion sesion, Factura factura, DatosEmisor emisor) => Generar(sesion, factura, ClaseRegistro.Alta);

    public RegistroFacturacion GenerarAnulacion(ISesion sesion, Factura factura, DatosEmisor emisor) => Generar(sesion, factura, ClaseRegistro.Anulacion);

    public IReadOnlyList<string> ComprobarCadenas(ISesion sesion) => [];

    private RegistroFacturacion Generar(ISesion s, Factura f, ClaseRegistro clase)
    {
        if (s.Registros.InstalacionActiva() is null)
            s.Registros.AbrirInstalacion(new InstalacionSif { NumeroInstalacion = "PRUEBA-1", Motivo = MotivoInstalacion.Instalacion, Marca = "m", CreadaEn = reloj.Ahora });
        var instalacion = s.Registros.InstalacionActiva()!;
        var ultimo = s.Registros.Ultimo(instalacion.Id);
        return new RegistroFacturacion
        {
            InstalacionId = instalacion.Id, Secuencia = (ultimo?.Secuencia ?? 0) + 1, FacturaId = f.Id, Clase = clase, FechaHoraHuso = reloj.Ahora.ToString("yyyy-MM-ddTHH:mm:sszzz", CultureInfo.InvariantCulture),
            HuellaAnterior = ultimo?.Huella, Huella = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), Xml = "<x/>"u8.ToArray(), UrlQr = "https://ejemplo.example/qr?n=" + f.NumSerie, VersionPrograma = "1",
        };
    }
}

internal sealed class CertificadosDePrueba : ICertificados
{
    public List<CertificadoInfo> Lista { get; } = [];
    public IReadOnlyList<CertificadoInfo> Disponibles() => Lista;
    public CertificadoInfo? Buscar(string huella) => Lista.FirstOrDefault(c => c.Huella == huella);
    public X509Certificate2? Abrir(string huella) => Buscar(huella) is null ? null : Propio(huella);

    /// <summary>Firmado por sí mismo y sin ningún valor: se crea en cada prueba y no se guarda.</summary>
    public static X509Certificate2 Propio(string nombre) => X509CertificateLoader.LoadPkcs12(Hechos.GetOrAdd(nombre, Hacer), null);

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> Hechos = new();

    private static byte[] Hacer(string nombre)
    {
        using var clave = RSA.Create(2048);
        var peticion = new CertificateRequest($"CN={nombre}", clave, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var firmado = peticion.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return firmado.Export(X509ContentType.Pfx);
    }
}

/// <summary>El programa completo sin ventanas, sobre una base de datos cifrada de verdad. Ana Ejemplo Ficticio no existe.</summary>
internal sealed class Entorno : IDisposable
{
    private readonly BaseDatosSqlite? _propia;
    private readonly string _carpeta = Path.Combine(Path.GetTempPath(), "factudesk-" + Guid.NewGuid().ToString("N"));

    /// <param name="copiaDe">Empieza con los datos que tenía otro entorno: como restaurar una copia.</param>
    /// <param name="bd">Unos datos ya abiertos por otro. Si no, se crean unos propios.</param>
    public Entorno(bool conDatos = true, Func<Entorno, IModuloFiscal>? fiscal = null, IGeneradorPdf? pdf = null, (string Ruta, byte[] Clave)? copiaDe = null, IBaseDatos? bd = null, RelojMovil? reloj = null)
    {
        Reloj = reloj ?? new RelojMovil();
        Clave = copiaDe?.Clave ?? BaseDatosSqlite.NuevaClave();
        if (bd is null)
        {
            Directory.CreateDirectory(_carpeta);
            if (copiaDe is { } origen) File.Copy(origen.Ruta, Path.Combine(_carpeta, "facturacion.db"));
            _propia = new BaseDatosSqlite(Path.Combine(_carpeta, "facturacion.db"), Clave, Reloj);
            CadenaConexion = $"Data Source={_propia.Ruta};Password=raw:{Convert.ToHexStringLower(Clave)};Pooling=False";
            _propia.Preparar();
        }

        Bd = bd ?? _propia!;
        FiscalSimple = new FiscalDePrueba(Reloj);
        Fiscal = fiscal?.Invoke(this) ?? FiscalSimple;
        Dibujante = pdf ?? Pdf;
        Configuracion = new ServicioConfiguracion(Bd, Reloj);
        Clientes = new ServicioClientes(Bd, Reloj);
        Articulos = new ServicioArticulos(Bd, Reloj);
        Facturas = new ServicioFacturas(Bd, Reloj, Fiscal, Dibujante, Edicion);
        Correcciones = new ServicioCorrecciones(Bd, Reloj, Fiscal);
        Cobros = new ServicioCobros(Bd, Reloj);
        Presupuestos = new ServicioPresupuestos(Bd, Reloj, Dibujante, Edicion);
        Informes = new ServicioInformes(Bd, Reloj);
        Inicio = new ServicioInicio(Bd, Reloj, Certificados, Edicion);
        Integridad = new ServicioIntegridad(Bd, Fiscal);
        if (!conDatos) return;
        Configuracion.GuardarEmisor(Ana);
        Configuracion.PrepararNumeracion("F", 0);
        foreach (var t in Configuracion.Tratamientos()) Tratamiento[t.Codigo] = t.Id;
        Norte = Clientes.Guardar(new Cliente { Tipo = TipoCliente.Empresa, Nombre = "Estudio Norte SL", IdNumero = "B12345674", Direccion = "C/ Ficticia 2", CodigoPostal = "14001", Localidad = "Córdoba", Provincia = "Córdoba", LlevaRetencion = true }).Cliente;
        Marta = Clientes.Guardar(new Cliente { Tipo = TipoCliente.Particular, Nombre = "Marta Gil Pérez", IdNumero = "12345678Z", Direccion = "C/ Ficticia 3", CodigoPostal = "14001", Localidad = "Córdoba", Provincia = "Córdoba" }).Cliente;
        Sol = Clientes.Guardar(new Cliente { Tipo = TipoCliente.Entidad, Nombre = "Comunidad Sol 5", IdNumero = "H12345674", Direccion = "C/ Sol 5", CodigoPostal = "14002", Localidad = "Córdoba", Provincia = "Córdoba", LlevaRetencion = true }).Cliente;
        Mar = Clientes.Guardar(new Cliente { Tipo = TipoCliente.Empresa, Nombre = "Hotel Mar SA", IdNumero = "A12345674", Direccion = "Paseo Inventado 1", CodigoPostal = "11001", Localidad = "Cádiz", Provincia = "Cádiz", LlevaRetencion = true }).Cliente;
    }

    public static DatosEmisor Ana => new()
    {
        NombreFiscal = "Ana Ejemplo Ficticio", Nif = "89890001K", Direccion = "C/ Inventada 1", CodigoPostal = "14001", Localidad = "Córdoba", Provincia = "Córdoba",
        Email = "ana@ejemplo.example", Iban = "ES9121000418450200051332", TextoPie = "Texto al pie",
    };

    public EdicionPrograma Edicion { get; } = new(true, "1.0.0");
    public RelojMovil Reloj { get; }
    public PdfDePrueba Pdf { get; } = new();
    public CertificadosDePrueba Certificados { get; } = new();
    public FiscalDePrueba FiscalSimple { get; }
    public IModuloFiscal Fiscal { get; }
    public IGeneradorPdf Dibujante { get; }
    public IBaseDatos Bd { get; }
    public string CadenaConexion { get; } = "";
    public byte[] Clave { get; }
    public string Carpeta => _carpeta;

    /// <summary>Una copia de los datos en este momento.</summary>
    public (string Ruta, byte[] Clave) Copiar()
    {
        var ruta = Path.Combine(_carpeta, $"copia-{Guid.NewGuid():N}.db");
        _propia!.CopiarEn(ruta, Clave);
        return (ruta, Clave);
    }
    public ServicioConfiguracion Configuracion { get; }
    public ServicioClientes Clientes { get; }
    public ServicioArticulos Articulos { get; }
    public ServicioFacturas Facturas { get; }
    public ServicioCorrecciones Correcciones { get; }
    public ServicioCobros Cobros { get; }
    public ServicioPresupuestos Presupuestos { get; }
    public ServicioInformes Informes { get; }
    public ServicioInicio Inicio { get; }
    public ServicioIntegridad Integridad { get; }
    public Dictionary<string, long> Tratamiento { get; } = [];
    public Cliente Norte { get; } = new();
    public Cliente Marta { get; } = new();
    public Cliente Sol { get; } = new();
    public Cliente Mar { get; } = new();

    public LineaDocumento Linea(string cantidad, string precio, string iva = "IVA_21", string descripcion = "Trabajo", string descuento = "0") => new()
    {
        Descripcion = descripcion, Cantidad = D(cantidad), Precio = D(precio), Descuento = D(descuento), UnidadCodigo = "C62", TratamientoId = Tratamiento[iva],
    };

    public Factura Borrador(Cliente c, params LineaDocumento[] lineas) => Facturas.Guardar(Facturas.NuevaPara(c.Id) with { Lineas = lineas });

    public FacturaEmitida Emitir(Factura borrador) => Facturas.Emitir(borrador.Id, borrador.Revision);

    /// <summary>Emite en una fecha una factura de trabajo hecho ese mismo día, o antes si se indica.</summary>
    public FacturaEmitida Emitir(string fecha, Cliente c, LineaDocumento[] lineas, string? trabajo = null)
    {
        Reloj.Poner(fecha);
        return Emitir(Facturas.Guardar(Facturas.NuevaPara(c.Id) with { Lineas = lineas, FechaOperacion = trabajo is null ? null : F(trabajo) }));
    }

    public void Cobrar(long factura, string fecha, string importe, long formaPago = 1)
    {
        var antes = Reloj.Ahora;
        if (F(fecha) > Reloj.Hoy) Reloj.Poner(fecha);
        Assert.Empty(Cobros.Registrar(new PeticionCobro(Guid.NewGuid(), factura, D(importe), F(fecha), formaPago), confirmado: false).Preguntas);
        Reloj.Ahora = antes;
    }

    public static decimal D(string t) => decimal.Parse(t, CultureInfo.InvariantCulture);

    public static DateOnly F(string t) => DateOnly.Parse(t, CultureInfo.InvariantCulture);

    public void Dispose()
    {
        if (_propia is null) return;
        _propia.Dispose();
        try
        {
            Directory.Delete(_carpeta, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}

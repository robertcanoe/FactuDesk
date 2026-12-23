using FactuDesk.Aplicacion.Articulos;
using FactuDesk.Aplicacion.Clientes;
using FactuDesk.Aplicacion.Cobros;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Correcciones;
using FactuDesk.Aplicacion.Correo;
using FactuDesk.Aplicacion.Facturas;
using FactuDesk.Aplicacion.Informes;
using FactuDesk.Aplicacion.Inicio;
using FactuDesk.Aplicacion.Presupuestos;
using FactuDesk.Aplicacion.Seguridad;
using FactuDesk.Dominio.Tiempo;
using FactuDesk.Escritorio.Sistema;
using FactuDesk.Fiscal.Verifactu;
using FactuDesk.Infraestructura.BaseDatos;
using FactuDesk.Infraestructura.Copias;
using FactuDesk.Infraestructura.Correo;
using FactuDesk.Infraestructura.Excel;
using FactuDesk.Infraestructura.Pdf;
using FactuDesk.Infraestructura.Seguridad;
using FactuDesk.Infraestructura.Sistema;

namespace FactuDesk.Escritorio;

/// <summary>Lo que el programa necesita de fuera. En las pruebas se sustituye por imitaciones; en Windows, por lo de verdad.</summary>
public sealed record Entorno
{
    public required EdicionPrograma Edicion { get; init; }
    public required EntornoAeat Aeat { get; init; }
    public required DatosProductor Productor { get; init; }
    public required string CarpetaDatos { get; init; }

    /// <summary>Carpeta que desaparece al desinstalar.</summary>
    public required string CarpetaPrograma { get; init; }
    public required IProtectorLocal Protector { get; init; }
    public ICertificados Certificados { get; init; } = new CertificadosDelSistema();
    public ITransporteAeat Transporte { get; init; } = new TransporteHttps();
    public IEnviadorCorreo EnviadorCorreo { get; init; } = new EnviadorSmtp();
    public required IImpresora Impresora { get; init; }
    public IEscritorio Escritorio { get; init; } = new EscritorioDelSistema();
    public INubes Nubes { get; init; } = new Nubes();
    public IReloj Reloj { get; init; } = new RelojDelSistema();
    public string? CarpetaFacturas { get; init; }
    public IActualizador Actualizador { get; init; } = new SinActualizador();
}

/// <summary>Une las piezas. Es el único sitio que conoce todas.</summary>
public sealed class Programa : IDisposable
{
    public Programa(Entorno entorno)
    {
        ArgumentNullException.ThrowIfNull(entorno);
        Entorno = entorno;
        Edicion = entorno.Edicion;
        Reloj = entorno.Reloj;
        var carpeta = new CarpetaDatos(entorno.CarpetaDatos);
        CarpetaDatos = carpeta;
        Registro = new RegistroErrores(carpeta.Registros, Edicion.Version);
        Claves = new AlmacenClaves(carpeta, entorno.Protector);
        Copias = new ServicioCopias(Bd, Claves, carpeta, entorno.Nubes, Edicion, Reloj);
        Almacen = new AlmacenDatos(carpeta, Claves, Bd, Copias, Reloj);
        Secretos = new AlmacenSecretos(carpeta, entorno.Protector);
        Fiscal = new ModuloVerifactu(entorno.Productor, entorno.Aeat, entorno.Certificados, new Marca(new ArchivoDeMarca(entorno.CarpetaPrograma)), Reloj);
        Configuracion = new ServicioConfiguracion(Bd, Reloj);
        Clientes = new ServicioClientes(Bd, Reloj);
        Articulos = new ServicioArticulos(Bd, Reloj);
        Facturas = new ServicioFacturas(Bd, Reloj, Fiscal, Pdf, Edicion);
        Correcciones = new ServicioCorrecciones(Bd, Reloj, Fiscal);
        Cobros = new ServicioCobros(Bd, Reloj);
        Presupuestos = new ServicioPresupuestos(Bd, Reloj, Pdf, Edicion);
        Informes = new ServicioInformes(Bd, Reloj);
        Inicio = new ServicioInicio(Bd, Reloj, entorno.Certificados, Edicion);
        Bloqueo = new ServicioBloqueo(Bd, Reloj);
        Integridad = new ServicioIntegridad(Bd, Fiscal);
        Correo = new ServicioCorreo(Bd, Reloj, Secretos, entorno.EnviadorCorreo);
        Hacienda = new ServicioHacienda(Bd, Fiscal, entorno.Certificados, entorno.Transporte, Reloj);
        CarpetaFacturas = new CarpetaFacturas(() => Bd.HayDatos ? Configuracion.Preferencia(p => p.CarpetaFacturas) ?? entorno.CarpetaFacturas : entorno.CarpetaFacturas);
        Conciliacion = new ServicioConciliacion(Bd, Hacienda, Fiscal, CarpetaFacturas, Reloj);
        Exportacion = new ServicioExportacion(Bd, Informes, Exportador, Edicion, Reloj);
        Importacion = new ImportadorClientes(Bd, Clientes, new LectorTablas());
        Fondo = new TareasDeFondo(this);
    }

    public Entorno Entorno { get; }
    public EdicionPrograma Edicion { get; }
    public IReloj Reloj { get; }
    public CarpetaDatos CarpetaDatos { get; }
    public RegistroErrores Registro { get; }
    public BaseDatosActual Bd { get; } = new();
    public AlmacenClaves Claves { get; }
    public AlmacenDatos Almacen { get; }
    public ServicioCopias Copias { get; }
    public AlmacenSecretos Secretos { get; }
    public GeneradorPdf Pdf { get; } = new();
    public ExportadorInformes Exportador { get; } = new();
    public ModuloVerifactu Fiscal { get; }
    public ServicioConfiguracion Configuracion { get; }
    public ServicioClientes Clientes { get; }
    public ServicioArticulos Articulos { get; }
    public ServicioFacturas Facturas { get; }
    public ServicioCorrecciones Correcciones { get; }
    public ServicioCobros Cobros { get; }
    public ServicioPresupuestos Presupuestos { get; }
    public ServicioInformes Informes { get; }
    public ServicioInicio Inicio { get; }
    public ServicioBloqueo Bloqueo { get; }
    public ServicioIntegridad Integridad { get; }
    public ServicioCorreo Correo { get; }
    public ServicioHacienda Hacienda { get; }
    public ServicioConciliacion Conciliacion { get; }
    public ICarpetaFacturas CarpetaFacturas { get; }
    public ServicioExportacion Exportacion { get; }
    public ImportadorClientes Importacion { get; }
    public TareasDeFondo Fondo { get; }

    /// <summary>Restaura una copia, empieza una cadena de registros nueva y prohíbe emitir hasta comprobar qué se hizo después.</summary>
    public DateOnly Restaurar(string ruta, string claveRecuperacion) => Copias.Restaurar(ruta, claveRecuperacion, (s, dia) => ServicioConciliacion.Empezar(s, Fiscal, dia));

    public void Dispose()
    {
        Fondo.Dispose();
        Hacienda.Dispose();
        Bd.Dispose();
    }

    private sealed class Marca(ArchivoDeMarca archivo) : IMarcaInstalacion
    {
        public string Leer() => archivo.Leer();
    }
}

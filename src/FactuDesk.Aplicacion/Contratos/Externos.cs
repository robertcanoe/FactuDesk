using System.Security.Cryptography.X509Certificates;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Facturas;

namespace FactuDesk.Aplicacion.Contratos;

/// <summary>
/// Lo que la normativa de facturación añade a una factura. Hoy, VERI*FACTU; otro territorio sería otra implementación.
/// Se llama siempre dentro de la transacción que emite, corrige o anula.
/// </summary>
public interface IModuloFiscal
{
    /// <summary>Por qué no se puede emitir ahora mismo con esta versión y esta configuración, o nulo si se puede.</summary>
    string? PorQueNoSePuedeEmitir(ISesion sesion);

    /// <summary>Lo que conviene saber antes de emitir, sin impedirlo: certificado caducado, reloj desajustado…</summary>
    IReadOnlyList<AvisoEmision> Avisos(ISesion sesion);

    /// <summary>Genera el registro de alta encadenado y la dirección del QR. No lo guarda.</summary>
    RegistroFacturacion GenerarAlta(ISesion sesion, Factura factura, DatosEmisor emisor);

    /// <summary>Genera el registro de anulación encadenado. No lo guarda.</summary>
    RegistroFacturacion GenerarAnulacion(ISesion sesion, Factura factura, DatosEmisor emisor);

    /// <summary>Recalcula la huella de cada registro y comprueba que encadena con el anterior. Devuelve los problemas encontrados.</summary>
    IReadOnlyList<string> ComprobarCadenas(ISesion sesion);
}

/// <param name="Nif">El que figura en el certificado. Debe ser el del autónomo.</param>
public sealed record CertificadoInfo(string Huella, string Titular, string? Nif, DateOnly CaducaEl, string Emisor)
{
    public bool Caducado(DateOnly hoy) => CaducaEl < hoy;

    public int DiasQueLeQuedan(DateOnly hoy) => CaducaEl.DayNumber - hoy.DayNumber;
}

/// <summary>Certificados con clave privada del usuario. La clave nunca sale del almacén de Windows.</summary>
public interface ICertificados
{
    IReadOnlyList<CertificadoInfo> Disponibles();
    CertificadoInfo? Buscar(string huella);

    /// <summary>El certificado para identificarse ante la AEAT. Quien lo pide lo libera.</summary>
    X509Certificate2? Abrir(string huella);
}

/// <summary>Dibuja documentos en PDF. No calcula nada: recibe los textos ya preparados.</summary>
public interface IGeneradorPdf
{
    byte[] Generar(DocumentoImprimible documento);

    /// <summary>Una hoja de texto: la de recuperación o la declaración responsable.</summary>
    byte[] Generar(HojaImprimible hoja);

    /// <summary>Varias hojas en un solo PDF, cada una en su página.</summary>
    byte[] Generar(IReadOnlyList<HojaImprimible> hojas);
}

/// <summary>Copia de los PDF en una carpeta normal, para que el usuario los tenga a mano sin abrir el programa.</summary>
public interface ICarpetaFacturas
{
    string Raiz { get; }

    /// <summary>Guarda el PDF en la carpeta de su año y devuelve la ruta. Si ya estaba, no lo duplica.</summary>
    string Guardar(int anio, string nombreArchivo, byte[] contenido);

    /// <summary>El PDF de una factura, si sigue en la carpeta. Sirve para reconstruirla después de restaurar una copia.</summary>
    byte[]? Buscar(int anio, string numSerie);
}

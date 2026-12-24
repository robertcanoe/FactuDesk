using System.Security.Cryptography;
using System.Text.Json;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Tiempo;
using FactuDesk.Enlace.Cifrado;
using FactuDesk.Enlace.Cobros;
using FactuDesk.Enlace.Contrato;
using FactuDesk.Enlace.Datos;
using FactuDesk.Enlace.Servidor;

namespace FactuDesk.Enlace;

/// <param name="Recogidos">Cobros nuevos del móvil.</param>
/// <param name="PorRevisar">Cuántos esperan una respuesta en el móvil.</param>
/// <param name="Repuestos">Cobros que faltaban en FactuDesk porque se ha restaurado una copia antigua.</param>
/// <param name="Publicados">Paquetes que han cambiado.</param>
/// <param name="PdfSubidos">PDF nuevos.</param>
/// <param name="PdfSinSubir">PDF que el servidor no ha podido guardar. El móvil dirá que están en el ordenador.</param>
public sealed record ResultadoPasada(int Recogidos, int PorRevisar, int Repuestos, int Publicados, int PdfSubidos, int PdfSinSubir = 0);

/// <summary>
/// Una pasada completa: recoge los cobros del móvil, los apunta en FactuDesk y publica cómo queda todo. Se puede cortar en cualquier punto y
/// repetir: ni duplica cobros ni deja en el móvil una foto a medias, porque el resumen se publica al final.
/// </summary>
/// <param name="sitioParaPdf">
/// En el servidor ocupan un tercio más, y el plan gratuito da 500 MB para todo: así queda sitio de sobra para las listas y los cobros.
/// </param>
public sealed class Sincronizador(DatosFactuDesk datos, AlmacenEstado almacen, IReloj reloj, EdicionDatos edicion, long sitioParaPdf = 250_000_000)
{
    private const int MaximoPdf = 999_900; // Con el cifrado, el megabyte que admite el servidor
    private const int FallosSeguidos = 3;
    private static readonly TimeSpan SinNovedades = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan SeRecuerda = TimeSpan.FromDays(366);

    public async Task<ResultadoPasada> PasarAsync(Estado estado, ClienteServidor servidor, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(estado);
        ArgumentNullException.ThrowIfNull(servidor);
        var claves = new ClavesMovil(estado.Clave);
        var (recogidos, repuestos, ultima) = await RecogerAsync(estado, servidor, claves, ct).ConfigureAwait(false);
        var (publicados, pdf, sinSubir) = await PublicarAsync(estado, servidor, claves, ct).ConfigureAwait(false);

        // Solo ahora: ya están en FactuDesk, en el estado y en lo publicado
        if (ultima > 0) await servidor.OlvidarOperacionesAsync(ultima, ct).ConfigureAwait(false);
        return new ResultadoPasada(recogidos, estado.Operaciones.Count(a => a.Estado == EstadoOperacion.PorRevisar), repuestos, publicados, pdf, sinSubir);
    }

    /// <summary>Recoge y apunta lo que haya. Si se corta después, el servidor aún lo tiene todo y volver a recogerlo no lo duplica.</summary>
    private async Task<(int Recogidos, int Repuestos, long Ultima)> RecogerAsync(Estado estado, ClienteServidor servidor, ClavesMovil claves, CancellationToken ct)
    {
        var recibidas = new List<OperacionRecibida>();
        for (PaginaOperaciones? pagina = null; pagina?.HayMas ?? true;)
        {
            pagina = await servidor.OperacionesAsync(recibidas.LastOrDefault()?.Numero ?? 0, ct).ConfigureAwait(false);
            recibidas.AddRange(pagina.Operaciones);
        }

        estado.Operaciones.RemoveAll(a => reloj.Ahora - a.En > SeRecuerda);
        var antes = estado.Operaciones.Count;
        var repuestos = datos.Con(bd =>
        {
            var receptor = new Receptor(bd, reloj, estado);
            var faltaban = receptor.Reponer();
            foreach (var r in recibidas) receptor.Atender(Abrir(r, claves), r.Dispositivo);
            return faltaban;
        });
        return (estado.Operaciones.Count - antes, repuestos, recibidas.LastOrDefault()?.Numero ?? 0);
    }

    /// <summary>Lo que no se puede leer también tiene respuesta: si no, el móvil lo enviaría para siempre.</summary>
    private Operacion Abrir(OperacionRecibida r, ClavesMovil claves)
    {
        try
        {
            var o = Serializacion.DeJson<Operacion>(Serializacion.Descomprimir(claves.Abrir(Uso.Operaciones, ClavesMovil.DeOperacion(r.Uid, r.Dispositivo), r.Contenido)));
            if (o.Uid == r.Uid && o.Formato == Serializacion.Formato) return o;
        }
        catch (Exception e) when (e is CryptographicException or JsonException or InvalidDataException)
        {
        }

        return new Operacion { Tipo = TipoOperacion.Cobro, Uid = r.Uid, CreadaEn = reloj.Ahora };
    }

    private async Task<(int Paquetes, int Pdf, int SinSubir)> PublicarAsync(Estado estado, ClienteServidor servidor, ClavesMovil claves, CancellationToken ct)
    {
        var foto = datos.Con(bd => bd.Leer(s => new Lector(s, reloj.Ahora, edicion).Leer()));

        // Primero los PDF: lo que se publique después puede nombrarlos
        var enServidor = await servidor.DocumentosAsync(ct).ConfigureAwait(false);
        var (subidos, nuevos, sinSubir) = await SubirPdfAsync(foto.Pdf, enServidor, estado, servidor, claves, ct).ConfigureAwait(false);
        foto = foto.ConPdf(subidos);

        var publicador = new Publicador(estado, servidor, claves, await servidor.PaquetesAsync(ct).ConfigureAwait(false));
        await publicador.PublicarAsync(PaqueteClientes.Paquete, foto.Clientes, ct).ConfigureAwait(false);
        foreach (var f in foto.Facturas) await publicador.PublicarAsync(PaqueteFacturas.Paquete(f.Anio), f, ct).ConfigureAwait(false);
        foreach (var p in foto.Presupuestos) await publicador.PublicarAsync(PaquetePresupuestos.Paquete(p.Anio), p, ct).ConfigureAwait(false);
        await publicador.PublicarAsync(PaqueteCobrosMovil.Paquete, new PaqueteCobrosMovil(Serializacion.Formato, [.. estado.Operaciones.Select(a => new OperacionResuelta(a.Operacion.Uid, a.Estado, a.En, a.Motivo))]), ct).ConfigureAwait(false);

        // El resumen, al final: hasta que llega, el móvil sigue con la foto anterior. Sin novedades solo se repite de vez en cuando, para
        // que se sepa que el ordenador sigue ahí
        var resumen = foto.Resumen with { Paquetes = publicador.Vigentes };
        var huella = Publicador.Huella(resumen with { GeneradoEn = default });
        if (publicador.Cambiados > 0 || !publicador.EstaAlDia(Resumen.Paquete, huella) || reloj.Ahora - estado.UltimaPublicacion is not { } hace || hace >= SinNovedades || hace < TimeSpan.Zero)
        {
            await publicador.PublicarAsync(Resumen.Paquete, resumen, huella, ct).ConfigureAwait(false);
            estado.UltimaPublicacion = reloj.Ahora;
        }

        await publicador.RetirarSobrantesAsync(ct).ConfigureAwait(false);
        foreach (var sobra in enServidor.Except(subidos.Values.Select(d => d.Id))) await servidor.RetirarDocumentoAsync(sobra, ct).ConfigureAwait(false);
        almacen.Guardar(estado);
        return (publicador.Cambiados, nuevos, sinSubir);
    }

    /// <summary>Que no se pueda guardar un PDF no impide que lleguen las cifras ni los cobros. En la pasada siguiente se vuelve a intentar.</summary>
    private async Task<(Dictionary<string, DocumentoPublicado> Subidos, int Nuevos, int SinSubir)> SubirPdfAsync(
        IReadOnlyList<PdfPublicable> pedidos, IReadOnlySet<string> enServidor, Estado estado, ClienteServidor servidor, ClavesMovil claves, CancellationToken ct)
    {
        var subidos = new Dictionary<string, DocumentoPublicado>(StringComparer.Ordinal);
        var (nuevos, sinSubir, fallos, ocupado) = (0, 0, 0, 0L);
        foreach (var pedido in pedidos.OrderByDescending(p => p.Fecha)) // Si no caben todos, que estén los más recientes
        {
            byte[]? contenido = null;
            if (!estado.Documentos.TryGetValue(pedido.Clave, out var leido))
            {
                if (Buscar(pedido) is not { } d) continue; // Una factura de un programa anterior puede no tener PDF
                contenido = d.Contenido;
                estado.Documentos[pedido.Clave] = leido = new DocumentoLeido(d.NombreArchivo, contenido.Length, Convert.ToHexStringLower(SHA256.HashData(contenido)));
            }

            var id = claves.IdDocumento(leido.Suma);
            var publicado = leido.Tamano <= MaximoPdf && ocupado + leido.Tamano <= sitioParaPdf;
            if (publicado && !enServidor.Contains(id))
            {
                publicado = fallos < FallosSeguidos && await SubirAsync(id, contenido ?? Buscar(pedido)!.Contenido).ConfigureAwait(false);
                fallos = publicado ? 0 : fallos + 1;
                nuevos += publicado ? 1 : 0;
            }

            if (publicado)
            {
                ocupado += leido.Tamano;
                subidos[pedido.Clave] = new DocumentoPublicado(id, leido.Nombre, leido.Tamano, leido.Suma);
            }
            else
            {
                sinSubir++;
            }
        }

        return (subidos, nuevos, sinSubir);

        async Task<bool> SubirAsync(string id, byte[] contenido)
        {
            try
            {
                await servidor.SubirDocumentoAsync(id, claves.Cerrar(Uso.Documentos, ClavesMovil.DeDocumento(id), contenido), ct).ConfigureAwait(false);
                return true;
            }
            catch (ServidorException e) when (e.Codigo is "SIN_SITIO" or "DEMASIADO_GRANDE" or "ERROR_INTERNO" or ServidorException.Cloudflare)
            {
                return false;
            }
        }
    }

    private DocumentoGuardado? Buscar(PdfPublicable p) => datos.Con(bd => bd.Leer(s => p.FacturaId is { } f ? s.Documentos.OriginalDeFactura(f) : s.Documentos.UltimoDePresupuesto(p.PresupuestoId!.Value)));
}

/// <summary>Cifra y publica lo que ha cambiado, y lleva la cuenta de las versiones.</summary>
internal sealed class Publicador(Estado estado, ClienteServidor servidor, ClavesMovil claves, IReadOnlyList<PaqueteEnServidor> enServidor)
{
    private readonly Dictionary<string, PaqueteEnServidor> _enServidor = enServidor.ToDictionary(p => p.Nombre, StringComparer.Ordinal);
    private readonly SortedDictionary<string, ReferenciaPaquete> _vigentes = new(StringComparer.Ordinal);

    public int Cambiados { get; private set; }

    public IReadOnlyDictionary<string, ReferenciaPaquete> Vigentes => _vigentes;

    public static string Huella<T>(T contenido) => Convert.ToHexStringLower(SHA256.HashData(Serializacion.AJson(contenido)));

    /// <summary>¿Lo que hay en el servidor es esto mismo? Se mira allí: pueden haberlo vaciado.</summary>
    public bool EstaAlDia(string nombre, string huella) =>
        estado.Paquetes.GetValueOrDefault(nombre) is { } p && p.Huella == huella && _enServidor.GetValueOrDefault(nombre) is { } s && (s.Version, s.Suma) == (p.Version, p.Suma);

    public async Task PublicarAsync<T>(string nombre, T contenido, CancellationToken ct)
    {
        var huella = Huella(contenido);
        if (!EstaAlDia(nombre, huella))
        {
            await PublicarAsync(nombre, contenido, huella, ct).ConfigureAwait(false);
            Cambiados++;
        }

        var p = estado.Paquetes[nombre];
        _vigentes[nombre] = new ReferenciaPaquete(p.Version, p.Suma);
    }

    public async Task PublicarAsync<T>(string nombre, T contenido, string huella, CancellationToken ct)
    {
        var comprimido = Serializacion.Comprimir(Serializacion.AJson(contenido));
        var version = Math.Max(estado.Paquetes.GetValueOrDefault(nombre)?.Version ?? 0, _enServidor.GetValueOrDefault(nombre)?.Version ?? 0) + 1;
        for (var intento = 1; ; intento++)
        {
            var sobre = claves.Cerrar(Uso.Paquetes, ClavesMovil.DePaquete(nombre, version), comprimido);
            try
            {
                await servidor.PublicarAsync(nombre, version, sobre, ct).ConfigureAwait(false);
                estado.Paquetes[nombre] = new PaquetePublicado(version, Convert.ToHexStringLower(SHA256.HashData(sobre)), huella);
                return;
            }
            catch (ServidorException e) when (e is { Codigo: "VERSION_ANTIGUA", Version: { } hay } && intento < 3)
            {
                version = hay + 1;
            }
        }
    }

    public async Task RetirarSobrantesAsync(CancellationToken ct)
    {
        foreach (var nombre in _enServidor.Keys.Where(n => n != Resumen.Paquete && !_vigentes.ContainsKey(n)))
        {
            await servidor.RetirarPaqueteAsync(nombre, ct).ConfigureAwait(false);
            estado.Paquetes.Remove(nombre);
        }
    }
}

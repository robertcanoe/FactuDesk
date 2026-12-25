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
/// <param name="Ilegibles">Lo que ha llegado y no se puede leer. No cuenta como contestado: el móvil lo vuelve a enviar.</param>
/// <param name="Reparados">Lo que estaba estropeado en el servidor y se ha vuelto a subir.</param>
public sealed record ResultadoPasada(int Recogidos, int PorRevisar, int Repuestos, int Publicados, int PdfSubidos, int PdfSinSubir = 0, int Ilegibles = 0, int Reparados = 0);

/// <summary>
/// Una pasada completa: recoge los cobros del móvil, los apunta en FactuDesk y publica cómo queda todo. Se puede cortar en cualquier punto y
/// repetir: ni duplica cobros ni deja en el móvil una foto a medias, porque el resumen se publica al final.
/// </summary>
/// <param name="sitioParaPdf">
/// En el servidor ocupan un tercio más, y el plan gratuito da 500 MB para todo: así queda sitio de sobra para las listas y los cobros.
/// </param>
public sealed class Sincronizador(DatosFactuDesk datos, AlmacenEstado almacen, IReloj reloj, EdicionDatos edicion, long sitioParaPdf = 250_000_000)
{
    private const int MaximoPdf = 499_900; // Con el cifrado, los 500 KB que admite el servidor
    private const int FallosSeguidos = 3;
    private const int MaximoPorPasada = 10_000;
    private const int MaximoRespuestas = 5_000; // Son años de trabajo, y aun así caben de sobra en un paquete
    private static readonly TimeSpan SinNovedades = TimeSpan.FromMinutes(10);

    /// <summary>Lo que se recuerda de cada cobro del móvil. El móvil recuerda lo mismo.</summary>
    internal static readonly TimeSpan SeRecuerda = TimeSpan.FromDays(366);

    /// <param name="aunqueFalten">El usuario ya sabe que en FactuDesk faltan facturas que el móvil tiene, y quiere seguir.</param>
    /// <exception cref="FaltanFacturasException">Se han recogido los cobros, pero no se ha publicado nada: el móvil sigue con lo que tenía.</exception>
    public async Task<ResultadoPasada> PasarAsync(Estado estado, ClienteServidor servidor, CancellationToken ct, bool aunqueFalten = false)
    {
        ArgumentNullException.ThrowIfNull(estado);
        ArgumentNullException.ThrowIfNull(servidor);
        var claves = new ClavesMovil(estado.Clave);
        var (recogidos, repuestos, ilegibles, ultima) = await RecogerAsync(estado, servidor, claves, ct).ConfigureAwait(false);
        var reparados = await RepasarAsync(estado, servidor, claves, ct).ConfigureAwait(false);
        var (publicados, pdf, sinSubir) = await PublicarAsync(estado, servidor, claves, aunqueFalten, ct).ConfigureAwait(false);

        // Solo ahora: ya están en FactuDesk, en el estado y en lo publicado
        if (ultima > 0) await servidor.OlvidarOperacionesAsync(ultima, ct).ConfigureAwait(false);
        return new ResultadoPasada(recogidos, estado.Operaciones.Count(a => a.Estado == EstadoOperacion.PorRevisar), repuestos, publicados, pdf, sinSubir, ilegibles, reparados);
    }

    /// <summary>
    /// Baja una lista y un PDF de los que publicó, cada vez los siguientes, y mira que sigan enteros. Lo estropeado se vuelve a subir en esta misma pasada.
    /// Aquí está todo y no se perdería nada, pero el móvil no podría leerlo, y sin mirarlo nadie sabría por qué.
    /// </summary>
    /// <returns>Cuántos estaban mal.</returns>
    private static async Task<int> RepasarAsync(Estado estado, ClienteServidor servidor, ClavesMovil claves, CancellationToken ct)
    {
        var (turno, mal) = (estado.Repaso, 0);
        estado.Repaso = turno == int.MaxValue ? 0 : turno + 1;
        try
        {
            if (estado.Paquetes.Count > 0)
            {
                var (nombre, p) = estado.Paquetes.OrderBy(x => x.Key, StringComparer.Ordinal).ElementAt(turno % estado.Paquetes.Count);
                if (await servidor.PaqueteAsync(nombre, ct).ConfigureAwait(false) is { } sobre && Convert.ToHexStringLower(SHA256.HashData(sobre)) != p.Suma)
                {
                    estado.Paquetes[nombre] = p with { Huella = "" }; // Así deja de estar al día
                    mal++;
                }
            }

            if (estado.Documentos.Count > 0)
            {
                var suma = estado.Documentos.Values.Select(d => d.Suma).Order(StringComparer.Ordinal).ElementAt(turno % estado.Documentos.Count);
                var id = claves.IdDocumento(suma);
                if (await servidor.DocumentoAsync(id, ct).ConfigureAwait(false) is { } sobre && !EsElOriginal(id, sobre, suma))
                {
                    await servidor.RetirarDocumentoAsync(id, ct).ConfigureAwait(false);
                    mal++;
                }
            }
        }
        catch (Exception e) when (e is ServidorException or EnlaceException)
        {
            // Es una comprobación de más. Si el servidor no responde, lo dirá lo que viene ahora
        }

        return mal;

        bool EsElOriginal(string id, byte[] sobre, string suma)
        {
            try
            {
                return Convert.ToHexStringLower(SHA256.HashData(claves.Abrir(Uso.Documentos, ClavesMovil.DeDocumento(id), sobre))) == suma;
            }
            catch (CryptographicException)
            {
                return false;
            }
        }
    }

    /// <summary>Solo recoge y apunta, sin publicar nada: lo último que se hace con una clave antes de dejar de usarla.</summary>
    public async Task RecogerAsync(Estado estado, ClienteServidor servidor, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(estado);
        ArgumentNullException.ThrowIfNull(servidor);
        var (_, _, _, ultima) = await RecogerAsync(estado, servidor, new ClavesMovil(estado.Clave), ct).ConfigureAwait(false);
        almacen.Guardar(estado);
        if (ultima > 0) await servidor.OlvidarOperacionesAsync(ultima, ct).ConfigureAwait(false);
    }

    /// <summary>Recoge y apunta lo que haya. Si se corta después, el servidor aún lo tiene todo y volver a recogerlo no lo duplica.</summary>
    private async Task<(int Recogidos, int Repuestos, int Ilegibles, long Ultima)> RecogerAsync(Estado estado, ClienteServidor servidor, ClavesMovil claves, CancellationToken ct)
    {
        var recibidas = new List<OperacionRecibida>();
        for (PaginaOperaciones? pagina = null; (pagina?.HayMas ?? true) && recibidas.Count < MaximoPorPasada;)
        {
            var desde = recibidas.LastOrDefault()?.Numero ?? 0;
            pagina = await servidor.OperacionesAsync(desde, ct).ConfigureAwait(false);
            if (pagina.HayMas ? pagina.Operaciones.LastOrDefault()?.Numero <= desde || pagina.Operaciones.Count == 0 : pagina.Operaciones.Any(o => o.Numero <= desde)) throw new EnlaceException("El servidor no contesta como debe. No se ha apuntado nada.");
            recibidas.AddRange(pagina.Operaciones);
        }

        estado.Operaciones.RemoveAll(a => reloj.Ahora - a.En > SeRecuerda);
        var antes = estado.Operaciones.Count;
        var ilegibles = 0;
        var repuestos = datos.Con(bd =>
        {
            var receptor = new Receptor(bd, reloj, estado, edicion);
            var faltaban = receptor.Reponer();
            foreach (var r in recibidas)
                if (Abrir(r, claves) is { } o) receptor.Atender(o, r.Dispositivo);
                else ilegibles++;
            receptor.Terminar();
            return faltaban;
        });
        return (estado.Operaciones.Count - antes, repuestos, ilegibles, recibidas.LastOrDefault()?.Numero ?? 0);
    }

    /// <summary>
    /// Nulo si ha llegado estropeado, no es de un móvil nuestro o lo ha escrito una app más nueva que este Enlace. No se anota: su identificador
    /// quedaría gastado, y el cobro bueno, cuando el móvil lo repita, se daría por contestado.
    /// </summary>
    private static Operacion? Abrir(OperacionRecibida r, ClavesMovil claves)
    {
        try
        {
            var o = Serializacion.DeJson<Operacion>(Serializacion.Descomprimir(claves.Abrir(Uso.Operaciones, ClavesMovil.DeOperacion(r.Uid, r.Dispositivo), Convert.FromBase64String(r.Contenido))));
            return o.Uid == r.Uid && o.Formato == Serializacion.Formato ? o : null;
        }
        catch (Exception e) when (e is CryptographicException or JsonException or InvalidDataException or FormatException)
        {
            return null;
        }
    }

    private async Task<(int Paquetes, int Pdf, int SinSubir)> PublicarAsync(Estado estado, ClienteServidor servidor, ClavesMovil claves, bool aunqueFalten, CancellationToken ct)
    {
        var foto = datos.Con(bd => bd.Leer(s => new Lector(s, reloj.Ahora, edicion).Leer()));

        // Lo que publica el Enlace sustituye a lo que tiene el móvil. Tras restaurar una copia antigua, podría ser lo único que queda de las últimas facturas
        var facturas = Numeros(foto);
        if (!aunqueFalten) ComprobarQueEstan(estado.Facturas, facturas);
        estado.Facturas = facturas;

        // Primero los PDF: lo que se publique después puede nombrarlos
        var enServidor = await servidor.DocumentosAsync(ct).ConfigureAwait(false);
        var (subidos, nuevos, sinSubir) = await SubirPdfAsync(foto.Pdf, enServidor, estado, servidor, claves, ct).ConfigureAwait(false);
        foto = foto.ConPdf(subidos);

        var publicador = new Publicador(estado, servidor, claves, await servidor.PaquetesAsync(ct).ConfigureAwait(false));
        await publicador.PublicarAsync(PaqueteClientes.Paquete, foto.Clientes, ct).ConfigureAwait(false);
        foreach (var f in foto.Facturas) await publicador.PublicarAsync(PaqueteFacturas.Paquete(f.Anio), f, ct).ConfigureAwait(false);
        foreach (var p in foto.Presupuestos) await publicador.PublicarAsync(PaquetePresupuestos.Paquete(p.Anio), p, ct).ConfigureAwait(false);
        await publicador.PublicarAsync(PaqueteCobrosMovil.Paquete, new PaqueteCobrosMovil(Serializacion.Formato, [.. estado.Operaciones.TakeLast(MaximoRespuestas).Select(a => new OperacionResuelta(a.Operacion.Uid, a.Estado, a.En, a.Motivo, a.Estado == EstadoOperacion.PorRevisar ? a.Operacion : null))]), ct).ConfigureAwait(false);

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

    /// <summary>Que en FactuDesk siga estando todo lo que se publicó la última vez.</summary>
    /// <exception cref="FaltanFacturasException">Se ha restaurado una copia antigua.</exception>
    public void ComprobarFacturas(Estado estado)
    {
        ArgumentNullException.ThrowIfNull(estado);
        ComprobarQueEstan(estado.Facturas, Numeros(datos.Con(bd => bd.Leer(s => new Lector(s, reloj.Ahora, edicion).Leer()))));
    }

    private static Dictionary<Guid, string> Numeros(Foto foto) => foto.Facturas.SelectMany(a => a.Facturas).ToDictionary(f => f.Uid, f => f.Numero);

    private static void ComprobarQueEstan(Dictionary<Guid, string> publicadas, Dictionary<Guid, string> hay)
    {
        var faltan = publicadas.Where(f => !hay.ContainsKey(f.Key)).Select(f => f.Value).Order(StringComparer.Ordinal).ToList();
        if (faltan.Count > 0) throw new FaltanFacturasException(faltan);
    }

    /// <summary>Que no se pueda guardar un PDF no impide que lleguen las cifras ni los cobros. En la pasada siguiente se vuelve a intentar.</summary>
    private async Task<(Dictionary<string, DocumentoPublicado> Subidos, int Nuevos, int SinSubir)> SubirPdfAsync(
        IReadOnlyList<PdfPublicable> pedidos, IReadOnlySet<string> enServidor, Estado estado, ClienteServidor servidor, ClavesMovil claves, CancellationToken ct)
    {
        var subidos = new Dictionary<string, DocumentoPublicado>(StringComparer.Ordinal);
        var estan = new HashSet<string>(StringComparer.Ordinal); // Dos facturas de otro programa pueden llevar el mismo PDF: va una vez y ocupa una vez
        var (nuevos, sinSubir, fallos, ocupado) = (0, 0, 0, 0L);
        var recuerdos = pedidos.Select(p => p.Recuerdo).ToHashSet(StringComparer.Ordinal);
        foreach (var sobra in estado.Documentos.Keys.Where(k => !recuerdos.Contains(k)).ToList()) estado.Documentos.Remove(sobra);
        foreach (var pedido in pedidos.OrderByDescending(p => p.Fecha)) // Si no caben todos, que estén los más recientes
        {
            byte[]? contenido = null;
            if (!estado.Documentos.TryGetValue(pedido.Recuerdo, out var leido))
            {
                if (Buscar(pedido) is not { } d) continue; // Una factura de un programa anterior puede no tener PDF
                contenido = d.Contenido;
                estado.Documentos[pedido.Recuerdo] = leido = new DocumentoLeido(d.NombreArchivo, contenido.Length, Convert.ToHexStringLower(SHA256.HashData(contenido)));
            }

            var id = claves.IdDocumento(leido.Suma);
            var publicado = estan.Contains(id) || (leido.Tamano <= MaximoPdf && ocupado + leido.Tamano <= sitioParaPdf);
            if (publicado && !estan.Contains(id) && !enServidor.Contains(id))
            {
                publicado = fallos < FallosSeguidos && await SubirAsync(id, contenido ?? Buscar(pedido)!.Contenido).ConfigureAwait(false);
                fallos = publicado ? 0 : fallos + 1;
                nuevos += publicado ? 1 : 0;
            }

            if (publicado)
            {
                if (estan.Add(id)) ocupado += leido.Tamano;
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
    private const int SaltoMaximo = 1_000_000; // Publicando cada minuto, dos años. Más no es un ordenador restaurado: es un servidor que miente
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
        var mia = estado.Paquetes.GetValueOrDefault(nombre)?.Version ?? 0;
        var version = Math.Max(mia, _enServidor.GetValueOrDefault(nombre)?.Version is { } suya && EsCreible(suya) ? suya : 0) + 1;
        for (var intento = 1; ; intento++)
        {
            var sobre = claves.Cerrar(Uso.Paquetes, ClavesMovil.DePaquete(nombre, version), comprimido);
            try
            {
                await servidor.PublicarAsync(nombre, version, sobre, ct).ConfigureAwait(false);
                estado.Paquetes[nombre] = new PaquetePublicado(version, Convert.ToHexStringLower(SHA256.HashData(sobre)), huella);
                return;
            }
            catch (ServidorException e) when (e is { Codigo: "VERSION_ANTIGUA", Version: { } hay } && intento < 3 && EsCreible(hay))
            {
                version = hay + 1;
            }
        }

        bool EsCreible(int version) => version <= mia + SaltoMaximo;
    }

    public async Task RetirarSobrantesAsync(CancellationToken ct)
    {
        foreach (var nombre in _enServidor.Keys.Where(n => n != Resumen.Paquete && !_vigentes.ContainsKey(n)))
        {
            await servidor.RetirarPaqueteAsync(nombre, ct).ConfigureAwait(false);
            if (estado.Paquetes.GetValueOrDefault(nombre) is { } p) estado.Paquetes[nombre] = p with { Huella = "" }; // Si vuelve a hacer falta, que siga por donde iba
        }
    }
}

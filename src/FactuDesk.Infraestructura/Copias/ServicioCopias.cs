using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Copias;
using FactuDesk.Dominio.Tiempo;
using FactuDesk.Infraestructura.BaseDatos;
using FactuDesk.Infraestructura.Seguridad;
using Microsoft.Data.Sqlite;

namespace FactuDesk.Infraestructura.Copias;

/// <summary>
/// Copias de seguridad locales y cifradas. Una copia solo cuenta si, después de escrita, se ha vuelto a leer y es idéntica. Diseño en
/// docs/ARCHITECTURE.md §12, y cómo recuperarla, incluso sin este programa, en docs/RECUPERACION.md.
/// </summary>
public sealed partial class ServicioCopias(BaseDatosActual bd, AlmacenClaves claves, CarpetaDatos carpeta, INubes nubes, EdicionPrograma edicion, IReloj reloj)
{
    private const string NombreBase = "facturacion.db";
    private const string NombreManifiesto = "manifiesto.json";
    private const string NombreClave = "clave.json";
    private const string Marca = "factudesk-destino.txt";
    private const string Apartada = "anterior-";
    private static readonly string[] Sufijos = ["", "-wal", "-shm"];
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly Lock _turno = new();

    /// <summary>Cómo se crea el archivo en el destino. Las pruebas lo cambian para llenar el disco a la mitad.</summary>
    internal Func<string, Stream> Crear { get; init; } = ruta => new FileStream(ruta, FileMode.Create, FileAccess.Write, FileShare.None);

    /// <summary>Prefijo de los archivos. Las copias de pruebas se distinguen a simple vista.</summary>
    private string Prefijo => edicion.NombrePrograma;

    // ── Destinos ────────────────────────────────────────────────────────────

    public IReadOnlyList<DestinoCopia> Destinos() => bd.Leer(s => s.Copias.Destinos());

    /// <summary>Por qué no vale una carpeta, o nulo si vale.</summary>
    public string? PorQueNoVale(string ruta)
    {
        if (string.IsNullOrWhiteSpace(ruta) || !Path.IsPathFullyQualified(ruta)) return "Elige una carpeta.";
        if (nubes.QuienSincroniza(ruta) is { } nube) return $"Esta carpeta se sube a {nube}. Tus copias y los datos de tus clientes se quedan contigo: elige un USB o una carpeta de este ordenador.";
        try
        {
            Directory.CreateDirectory(ruta);
            var prueba = Path.Combine(ruta, $"prueba-{Guid.NewGuid():N}.tmp");
            File.WriteAllText(prueba, "x");
            File.Delete(prueba);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return "No se puede escribir en esa carpeta. Elige otra.";
        }
    }

    public DestinoCopia GuardarDestino(string ruta)
    {
        if (PorQueNoVale(ruta) is { } motivo) throw new CopiaException(motivo);
        var completa = Path.GetFullPath(ruta);
        if (Destinos().FirstOrDefault(d => d.Ruta.Equals(completa, StringComparison.OrdinalIgnoreCase) && EsSuMarca(completa, d.Id)) is { } ya) return ya;
        var (tipo, nombre) = Clasificar(completa);
        return bd.Escribir(s =>
        {
            // Dos USB que se turnan suelen tener la misma letra: cada uno es un destino distinto, con su marca dentro.
            var d = new DestinoCopia(0, nombre, completa, tipo, true);
            d = d with { Id = s.Copias.GuardarDestino(d) };
            File.WriteAllText(Path.Combine(completa, Marca), $"{Identificar(s)}/{d.Id}\n\nAquí guarda FactuDesk sus copias de seguridad. No borres este archivo: sirve para reconocer el disco aunque cambie de letra.\n");
            s.Auditoria.Anotar("DESTINO_DE_COPIA_AÑADIDO", null, null, new { d.Tipo });
            return d;
        });
    }

    public void QuitarDestino(long id) => bd.Escribir(s =>
    {
        s.Copias.QuitarDestino(id);
        s.Auditoria.Anotar("DESTINO_DE_COPIA_QUITADO");
        return true;
    });

    /// <summary>Dónde está ahora un destino, aunque el USB haya cambiado de letra. Nulo si no está conectado.</summary>
    public string? Localizar(DestinoCopia destino)
    {
        ArgumentNullException.ThrowIfNull(destino);
        var ruta = Path.GetFullPath(destino.Ruta);
        if (EsSuMarca(ruta, destino.Id)) return ruta;
        if (destino.Tipo != TipoDestino.Usb || Path.GetPathRoot(ruta) is not { Length: > 0 } raiz) return Directory.Exists(ruta) && !File.Exists(Path.Combine(ruta, Marca)) ? ruta : null;
        var dentro = Path.GetRelativePath(raiz, ruta);
        return Unidades().Select(u => Path.Combine(u, dentro)).FirstOrDefault(r => EsSuMarca(r, destino.Id));
    }

    // ── Hacer copias ────────────────────────────────────────────────────────

    /// <summary>¿Toca hacer una copia? Según lo elegido y si ha cambiado algo desde la última.</summary>
    /// <param name="alCerrar">El programa se está cerrando.</param>
    public bool Toca(bool alCerrar) => bd.HayDatos && bd.Leer(s =>
    {
        var p = s.Preferencias();
        var ultima = s.Copias.UltimaVerificada();
        var desde = ultima?.TerminadaEn is { } t ? reloj.Ahora - t : TimeSpan.MaxValue;
        // Se quedó aquí porque el USB no estaba. En cuanto vuelve, se lleva; si está pero falla, no se insiste a cada rato
        var seQuedoAqui = ultima is not null && s.Copias.UltimaEnDestino()?.IniciadaEn != ultima.IniciadaEn;
        if (seQuedoAqui && p.FrecuenciaCopia != FrecuenciaCopia.Nunca && (alCerrar || desde > TimeSpan.FromHours(1)) && s.Copias.Destinos().Any(d => d.Activo && Localizar(d) is not null)) return true;
        if (s.Copias.MarcaDeCambios() == p.MarcaUltimaCopia) return false;
        return p.FrecuenciaCopia switch
        {
            FrecuenciaCopia.Nunca => false,
            FrecuenciaCopia.AlCerrar => alCerrar || desde > TimeSpan.FromHours(24),
            FrecuenciaCopia.CadaDia => desde > TimeSpan.FromHours(20),
            _ => desde > TimeSpan.FromDays(7),
        };
    });

    /// <summary>
    /// Hace una copia y la guarda en todos los destinos conectados. Si no hay ninguno disponible, la deja en este ordenador y lo dice.
    /// </summary>
    /// <param name="otraCarpeta">Además, en esta carpeta elegida a mano.</param>
    public ResultadoCopia Hacer(OrigenCopia origen, string? otraCarpeta = null)
    {
        lock (_turno)
        {
            var inicio = reloj.Ahora;
            var trabajo = Path.Combine(carpeta.Temporal, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(trabajo);
            try
            {
                bd.Escribir(Identificar);
                var marca = bd.Leer(s => s.Copias.MarcaDeCambios());
                var (paquete, sha) = Empaquetar(bd.Abierta, trabajo);
                var hechas = new List<CopiaRealizada>();
                var problemas = new List<string>();
                var fuera = false;
                void Llevar(DestinoCopia? destino, string donde, bool esLocal)
                {
                    try
                    {
                        var ruta = Entregar(paquete, sha, donde, inicio);
                        hechas.Add(new CopiaRealizada { Origen = origen, DestinoId = destino?.Id, Ruta = ruta, Tamano = new FileInfo(ruta).Length, Sha256 = sha, Verificada = true, Correcta = true, IniciadaEn = inicio, TerminadaEn = reloj.Ahora });
                        fuera |= !esLocal;
                    }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException or CopiaException)
                    {
                        problemas.Add($"No hemos podido guardar la copia en {destino?.Nombre ?? donde}: {Motivo(e)}");
                    }
                }

                foreach (var d in Destinos().Where(d => d.Activo))
                {
                    if (Localizar(d) is { } ruta) Llevar(d, ruta, d.Tipo == TipoDestino.Local && MismoDisco(ruta));
                    else problemas.Add($"«{d.Nombre}» no está conectado.");
                }

                if (otraCarpeta is not null)
                {
                    if (PorQueNoVale(otraCarpeta) is { } motivo) throw new CopiaException(motivo);
                    Llevar(null, otraCarpeta, MismoDisco(otraCarpeta));
                }

                if (!fuera || origen is OrigenCopia.AntesDeActualizar or OrigenCopia.AntesDeRestaurar) Llevar(null, carpeta.Copias, esLocal: true);
                Anotar(hechas, problemas, origen, inicio, marca);
                foreach (var h in hechas) Limpiar(h.Ruta);

                // Con dos USB que se turnan, que falte uno es lo normal: solo es un problema si no se ha guardado en ninguno.
                return new ResultadoCopia(hechas, fuera ? [.. problemas.Where(p => !p.EndsWith("no está conectado.", StringComparison.Ordinal))] : problemas, !fuera);
            }
            finally
            {
                BorrarCarpeta(trabajo);
            }
        }
    }

    // ── Leer y restaurar ────────────────────────────────────────────────────

    /// <summary>Qué hay en una copia, sin necesidad de la clave.</summary>
    public static ResumenCopia Leer(string ruta)
    {
        try
        {
            using var zip = ZipFile.OpenRead(ruta);
            var manifiesto = JsonSerializer.Deserialize<ManifiestoCopia>(LeerEntrada(zip, NombreManifiesto), Json) ?? throw new CopiaException("La copia está dañada.");
            if (manifiesto.Formato != 1) throw new CopiaException("Esta copia es de una versión más nueva de FactuDesk. Instala la última versión para abrirla.");
            return new ResumenCopia(ruta, new FileInfo(ruta).Length, manifiesto);
        }
        catch (Exception e) when (e is InvalidDataException or JsonException)
        {
            throw new CopiaException("Ese archivo no es una copia de FactuDesk o está dañado. Prueba con otra copia.", e);
        }
    }

    /// <summary>Las copias que hay en una carpeta, de la más reciente a la más antigua.</summary>
    public static IReadOnlyList<ResumenCopia> Listar(string donde)
    {
        if (!Directory.Exists(donde)) return [];
        var lista = new List<ResumenCopia>();
        foreach (var archivo in Directory.EnumerateFiles(donde, "*.copia"))
        {
            try
            {
                lista.Add(Leer(archivo));
            }
            catch (Exception e) when (e is CopiaException or IOException or UnauthorizedAccessException)
            {
                // Un archivo que no se puede leer no aparece en la lista.
            }
        }

        return [.. lista.OrderByDescending(c => c.Manifiesto.CreadaEn)];
    }

    /// <summary>Las que hay en los sitios de siempre que estén conectados y en este ordenador, para no tener que buscarlas.</summary>
    public IReadOnlyList<ResumenCopia> ListarConocidas()
    {
        var donde = bd.HayDatos ? Destinos().Select(Localizar).OfType<string>().Append(carpeta.Copias) : [carpeta.Copias];
        return [.. donde.Distinct(StringComparer.OrdinalIgnoreCase).SelectMany(Listar).OrderByDescending(c => c.Manifiesto.CreadaEn)];
    }

    /// <summary>
    /// Comprueba de principio a fin que una copia se puede abrir con una hoja de recuperación. No cambia nada.
    /// </summary>
    public ResumenCopia Comprobar(string ruta, string claveRecuperacion)
    {
        var trabajo = Path.Combine(carpeta.Temporal, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(trabajo);
        try
        {
            var (resumen, _, clave, _) = Extraer(ruta, claveRecuperacion, trabajo);
            CryptographicOperations.ZeroMemory(clave);
            return resumen;
        }
        finally
        {
            BorrarCarpeta(trabajo);
        }
    }

    /// <summary>
    /// Sustituye los datos por los de una copia. Antes guarda los actuales. Si algo falla, todo queda como estaba.
    /// </summary>
    /// <param name="alAbrir">Se ejecuta en la primera transacción sobre los datos restaurados: abre la cadena nueva y prohíbe emitir hasta conciliar.</param>
    /// <returns>El día de la copia restaurada.</returns>
    public DateOnly Restaurar(string ruta, string claveRecuperacion, Action<ISesion, DateOnly> alAbrir)
    {
        ArgumentNullException.ThrowIfNull(alAbrir);
        lock (_turno)
        {
            var trabajo = Path.Combine(carpeta.Temporal, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(trabajo);
            try
            {
                var (dia, baseNueva, clave, sobre) = PrepararRestaurada(ruta, claveRecuperacion, trabajo, alAbrir);
                GuardarLoActual();
                var apartada = Path.Combine(carpeta.Temporal, Apartada + Guid.NewGuid().ToString("N"));
                Cambiar(PasosDelCambio(baseNueva, clave, sobre, apartada), baseNueva, apartada);
                return dia;
            }
            finally
            {
                BorrarCarpeta(trabajo);
            }
        }
    }

    /// <summary>
    /// Deja lista, aparte, la base de datos de la copia: puesta al día y <b>ya marcada como restaurada</b>. Así, aunque se vaya la luz en el
    /// peor momento, nunca hay en su sitio unos datos antiguos con los que se pueda emitir sin comprobar antes qué se hizo después.
    /// </summary>
    internal (DateOnly Dia, string Base, byte[] Clave, SobreClave Sobre) PrepararRestaurada(string ruta, string claveRecuperacion, string trabajo, Action<ISesion, DateOnly> alAbrir)
    {
        var (resumen, baseNueva, clave, sobre) = Extraer(ruta, claveRecuperacion, trabajo);
        var dia = DateOnly.FromDateTime(resumen.Manifiesto.CreadaEn.DateTime);
        using (var nueva = new BaseDatosSqlite(baseNueva, clave, reloj))
        {
            nueva.Preparar();
            nueva.Escribir(s =>
            {
                alAbrir(s, dia);
                return true;
            });
        }

        // Al cerrarse queda todo en un solo archivo, que es lo único que se mueve.
        return File.Exists(baseNueva + "-wal") ? throw new CopiaException("No hemos podido preparar los datos de la copia. Inténtalo otra vez.") : (dia, baseNueva, clave, sobre);
    }

    /// <summary>
    /// Las operaciones elementales que ponen unos datos en lugar de otros, en orden. De cualquier punto intermedio sabe salir
    /// <see cref="Rematar"/>: con los datos de antes o con los de la copia, enteros. Por eso la base de datos es lo primero que se aparta.
    /// </summary>
    internal IReadOnlyList<Action> PasosDelCambio(string baseNueva, byte[] clave, SobreClave sobre, string apartada) =>
    [
        () => claves.Preparar(clave, sobre),
        () => Directory.CreateDirectory(apartada),
        .. Sufijos.Select<string, Action>(s => () => Mover(carpeta.Raiz, apartada, s)),
        () => Archivos.Mover(baseNueva, carpeta.BaseDatos),
        .. claves.PasosParaConfirmar(),
    ];

    /// <summary>Da los pasos. Si alguno falla, los deshace y se sigue con los datos de antes.</summary>
    internal void Cambiar(IEnumerable<Action> pasos, string baseNueva, string apartada)
    {
        bd.Poner(null);
        try
        {
            foreach (var paso in pasos) paso();
            var puesta = new BaseDatosSqlite(carpeta.BaseDatos, claves.Abrir(), reloj);
            bd.Poner(puesta);
            puesta.Leer(s => s.Ajustes.Leer("x"));
        }
        catch
        {
            bd.Poner(null);
            if (!File.Exists(baseNueva)) foreach (var s in Sufijos) File.Delete(carpeta.BaseDatos + s); // Lo que hay en su sitio es lo de la copia
            Devolver(apartada);
            claves.Deshacer();
            if (File.Exists(carpeta.BaseDatos) && claves.Estado() == EstadoDatos.Disponibles) bd.Poner(new BaseDatosSqlite(carpeta.BaseDatos, claves.Abrir(), reloj));
            throw;
        }

        BorrarCarpeta(apartada); // Ya hay una copia de lo anterior
        claves.RematarRestauracion(seCambio: true, _ => true);
    }

    /// <summary>
    /// Al abrir el programa: si una restauración se cortó a la mitad, deja los datos de antes o los de la copia, pero enteros.
    /// </summary>
    internal static void Rematar(CarpetaDatos carpeta, AlmacenClaves claves, IReloj reloj)
    {
        var apartada = Directory.Exists(carpeta.Temporal) ? Directory.GetDirectories(carpeta.Temporal, Apartada + "*").FirstOrDefault(a => File.Exists(Path.Combine(a, NombreBase))) : null;
        var seCambio = File.Exists(carpeta.BaseDatos) && apartada is not null;
        if (apartada is not null && !seCambio) Devolver(apartada, carpeta);
        claves.RematarRestauracion(seCambio, clave =>
        {
            if (!File.Exists(carpeta.BaseDatos)) return false;
            try
            {
                using var prueba = new BaseDatosSqlite(carpeta.BaseDatos, clave, reloj);
                prueba.Leer(s => s.Ajustes.Leer("x"));
                return true;
            }
            catch (SqliteException)
            {
                return false;
            }
        });
        BorrarCarpeta(carpeta.Temporal);
    }

    // ── Detalle ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Copia previa a actualizar los datos a una versión nueva del programa. Solo usa lo que ha existido siempre en la base de datos, porque
    /// aún no está al día.
    /// </summary>
    public string HacerAntesDeActualizar(BaseDatosSqlite sinActualizar)
    {
        var trabajo = Path.Combine(carpeta.Temporal, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(trabajo);
        try
        {
            var (paquete, sha) = Empaquetar(sinActualizar, trabajo);
            return Entregar(paquete, sha, carpeta.Copias, reloj.Ahora);
        }
        finally
        {
            BorrarCarpeta(trabajo);
        }
    }

    private (string Paquete, string Sha) Empaquetar(BaseDatosSqlite origen, string trabajo)
    {
        var clave = claves.Abrir();
        try
        {
            var instantanea = Path.Combine(trabajo, NombreBase);
            origen.CopiarEn(instantanea, clave);
            var (facturas, numeros, esquema, id) = Verificar(instantanea, clave, estricta: true);
            var sobre = claves.SobreDe(clave, bd.HayDatos ? bd.Leer(s => s.Preferencias().ClaveRecuperacion) : null);

            var manifiesto = new ManifiestoCopia
            {
                Version = edicion.Version, DePruebas = edicion.EsDePruebas, CreadaEn = reloj.Ahora, IdDatos = id, Esquema = esquema, Facturas = facturas, UltimosNumeros = numeros, Sha256 = Resumen(instantanea),
            };
            var paquete = Path.Combine(trabajo, "paquete.copia");
            using (var zip = ZipFile.Open(paquete, ZipArchiveMode.Create))
            {
                zip.CreateEntryFromFile(instantanea, NombreBase, CompressionLevel.NoCompression); // Está cifrada: no se puede comprimir
                Escribir(zip, NombreManifiesto, JsonSerializer.SerializeToUtf8Bytes(manifiesto, Json));
                Escribir(zip, NombreClave, sobre.AJson());
                Escribir(zip, "LEEME.txt", Encoding.UTF8.GetBytes(Leeme(manifiesto)));
            }

            return (paquete, Resumen(paquete));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(clave);
        }
    }

    /// <summary>Escribe aparte, vuelca al disco, vuelve a leer del destino y solo entonces le pone su nombre.</summary>
    private string Entregar(string paquete, string sha, string donde, DateTimeOffset momento)
    {
        Directory.CreateDirectory(donde);
        var nombre = $"{Prefijo} {momento.ToString("yyyy-MM-dd HHmm", CultureInfo.InvariantCulture)}";
        var final = Path.Combine(donde, nombre + ".copia");
        for (var i = 2; File.Exists(final); i++) final = Path.Combine(donde, $"{nombre} ({i}).copia");
        var temporal = final + ".tmp";
        try
        {
            using (var origen = File.OpenRead(paquete))
            using (var destino = Crear(temporal))
            {
                origen.CopyTo(destino);
                if (destino is FileStream archivo) archivo.Flush(flushToDisk: true);
            }

            if (Resumen(temporal) != sha) throw new CopiaException("lo que se ha guardado no es igual que lo que se envió. Puede que el disco esté fallando.");
            Archivos.Mover(temporal, final);
            return final;
        }
        catch
        {
            if (File.Exists(temporal)) File.Delete(temporal);
            throw;
        }
    }

    private void Anotar(List<CopiaRealizada> hechas, List<string> problemas, OrigenCopia origen, DateTimeOffset inicio, string marca) => bd.Escribir(s =>
    {
        foreach (var h in hechas) s.Copias.Anotar(h);
        if (hechas.Count > 0) s.Preferencias().MarcaUltimaCopia = marca;
        if (problemas.Count > 0 && hechas.All(h => h.DestinoId is null))
            s.Copias.Anotar(new CopiaRealizada { Origen = origen, Ruta = "", Correcta = false, Error = string.Join(" ", problemas), IniciadaEn = inicio, TerminadaEn = reloj.Ahora });
        return true;
    });

    /// <summary>Abre la instantánea y comprueba que está entera. Lee de ella, no de los datos vivos, lo que irá en el manifiesto.</summary>
    /// <param name="estricta">Además, que no haya facturas incompletas. Al restaurar no se exige: mejor eso que nada.</param>
    private (int Facturas, IReadOnlyList<string> Numeros, int Esquema, string Id) Verificar(string archivo, byte[] clave, bool estricta)
    {
        try
        {
            using var copia = new BaseDatosSqlite(archivo, clave, reloj);
            return copia.Leer(s =>
            {
                var sql = ((Sesion)s).Sql;
                if (sql.Valor<string>("PRAGMA integrity_check") != "ok" || sql.Valor<int>("SELECT count(*) FROM pragma_foreign_key_check") > 0) throw new CopiaException("La copia no ha pasado la comprobación de integridad.");
                if (estricta && s.Copias.Incoherencias() is { Count: > 0 } mal) throw new CopiaException($"Hay facturas incompletas ({mal[0]}).");
                var numeros = sql.Lista("SELECT num_serie FROM factura f WHERE numero = (SELECT max(numero) FROM factura WHERE serie_id = f.serie_id AND estado IN ('EMITIDA','ANULADA')) AND fecha_expedicion >= "
                    + "(SELECT substr(max(fecha_expedicion), 1, 4) FROM factura) ORDER BY num_serie", f => f.Texto("num_serie"));
                return (sql.Valor<int>("SELECT count(*) FROM factura WHERE estado IN ('EMITIDA','ANULADA')"), (IReadOnlyList<string>)numeros, sql.Valor<int>("SELECT max(version) FROM migracion"), s.Preferencias().IdDatos ?? "");
            });
        }
        catch (SqliteException e)
        {
            throw new CopiaException("La copia no se puede abrir. No se ha guardado.", e);
        }
        finally
        {
            // Solo interesa el archivo principal, sin los auxiliares.
            foreach (var auxiliar in (string[])["-wal", "-shm"]) if (File.Exists(archivo + auxiliar)) File.Delete(archivo + auxiliar);
        }
    }

    private (ResumenCopia Resumen, string Base, byte[] Clave, SobreClave Sobre) Extraer(string ruta, string claveRecuperacion, string trabajo)
    {
        var resumen = Leer(ruta);
        if (resumen.Manifiesto.DePruebas != edicion.EsDePruebas)
            throw new CopiaException(edicion.EsDePruebas ? "Esta copia tiene datos reales, y esta es la versión de pruebas. Ábrela con la versión normal." : "Esta copia es de la versión de pruebas: no tiene facturas de verdad.");
        SobreClave sobre;
        var extraida = Path.Combine(trabajo, NombreBase);
        try
        {
            using var zip = ZipFile.OpenRead(ruta);
            sobre = SobreClave.DeJson(LeerEntrada(zip, NombreClave));
            (zip.GetEntry(NombreBase) ?? throw new CopiaException("A la copia le faltan los datos.")).ExtractToFile(extraida);
        }
        catch (InvalidDataException e)
        {
            throw new CopiaException("La copia está dañada. Prueba con otra.", e);
        }

        if (Resumen(extraida) != resumen.Manifiesto.Sha256) throw new CopiaException("La copia está dañada: su contenido ha cambiado desde que se hizo. Prueba con otra.");
        var clave = sobre.Abrir(claveRecuperacion);
        if (resumen.Manifiesto.Esquema > Migrador.Incrustadas[^1].Version) throw new CopiaException("Esta copia es de una versión más nueva de FactuDesk. Instala la última versión para abrirla.");
        var (facturas, _, _, _) = Verificar(extraida, clave, estricta: false);
        return facturas == resumen.Manifiesto.Facturas ? (resumen, extraida, clave, sobre) : throw new CopiaException("La copia no contiene lo que dice. Prueba con otra.");
    }

    /// <summary>Antes de restaurar. Si los datos actuales no se pueden abrir, se apartan tal cual están: nunca se tira nada.</summary>
    private void GuardarLoActual()
    {
        if (!File.Exists(carpeta.BaseDatos)) return;
        if (bd.HayDatos)
        {
            try
            {
                if (Hacer(OrigenCopia.AntesDeRestaurar).Correcta) return;
            }
            catch (Exception e) when (e is CopiaException or SqliteException or IOException)
            {
                // Datos dañados: es justo el motivo por el que se restaura.
            }
        }

        var aparte = Path.Combine(carpeta.Copias, $"Datos anteriores {reloj.Ahora.ToString("yyyy-MM-dd HHmmss", CultureInfo.InvariantCulture)}");
        Directory.CreateDirectory(aparte);
        foreach (var archivo in (string[])[carpeta.BaseDatos, carpeta.BaseDatos + "-wal", carpeta.Clave, carpeta.Recuperacion])
            if (File.Exists(archivo)) File.Copy(archivo, Path.Combine(aparte, Path.GetFileName(archivo)));
    }

    /// <summary>
    /// Conserva 7 diarias, 4 semanales, 12 mensuales y todas las anuales. Solo borra copias de estos mismos datos hechas por este programa.
    /// Nunca la que se acaba de hacer, aunque el reloj haya ido hacia atrás, ni una con más facturas que ella: sería lo único que queda de lo
    /// que había antes de restaurar por error una copia antigua.
    /// </summary>
    private void Limpiar(string recienHecha)
    {
        try
        {
            var id = bd.Leer(s => s.Preferencias().IdDatos);
            var facturas = Leer(recienHecha).Manifiesto.Facturas;
            var mias = Listar(Path.GetDirectoryName(recienHecha)!).Where(c => c.Manifiesto.IdDatos == id && NombreDeCopia().IsMatch(Path.GetFileName(c.Ruta))).ToList();
            foreach (var sobra in ASobrar(mias.Select(c => c.Manifiesto.CreadaEn).ToList()).Select(i => mias[i]))
                if (!sobra.Ruta.Equals(recienHecha, StringComparison.OrdinalIgnoreCase) && sobra.Manifiesto.Facturas <= facturas) File.Delete(sobra.Ruta);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Que no se pueda borrar una copia vieja no es un problema.
        }
    }

    /// <summary>Posiciones que sobran en una lista ordenada de la más reciente a la más antigua.</summary>
    internal static IReadOnlyList<int> ASobrar(IReadOnlyList<DateTimeOffset> fechas)
    {
        var quedan = new HashSet<int>();
        void Conservar(Func<DateTimeOffset, string> grupo, int cuantos)
        {
            // De cada día, semana, mes o año, la última.
            foreach (var g in fechas.Select((f, i) => (Clave: grupo(f), i)).GroupBy(x => x.Clave).Take(cuantos)) quedan.Add(g.First().i);
        }

        if (fechas.Count > 0) quedan.Add(0);
        Conservar(f => f.ToString("yyyyMMdd", CultureInfo.InvariantCulture), 7);
        Conservar(f => $"{ISOWeek.GetYear(f.DateTime)}-{ISOWeek.GetWeekOfYear(f.DateTime)}", 4);
        Conservar(f => f.ToString("yyyyMM", CultureInfo.InvariantCulture), 12);
        Conservar(f => f.ToString("yyyy", CultureInfo.InvariantCulture), int.MaxValue);
        return [.. Enumerable.Range(0, fechas.Count).Where(i => !quedan.Contains(i))];
    }

    private string Leeme(ManifiestoCopia m) => $"""
        COPIA DE SEGURIDAD DE {Prefijo.ToUpperInvariant()}
        Hecha el {m.CreadaEn:dd/MM/yyyy} a las {m.CreadaEn:HH:mm}. {m.Facturas} facturas. Últimos números: {(m.UltimosNumeros.Count == 0 ? "ninguno" : string.Join(", ", m.UltimosNumeros))}.

        CÓMO RECUPERAR TUS DATOS

        1. Instala FactuDesk en el ordenador nuevo y ábrelo.
        2. Elige «Recuperar mis datos de una copia» y busca este archivo.
        3. Escribe la clave de tu hoja de recuperación. Está en papel, donde la guardaste.

        Todo está cifrado. Sin esa clave no se puede abrir, y nadie más la tiene.
        No hace falta que descomprimas este archivo ni que cambies nada de lo que hay dentro.
        """.ReplaceLineEndings("\r\n");

    private static string Identificar(ISesion s)
    {
        var p = s.Preferencias();
        return p.IdDatos ??= Guid.NewGuid().ToString("N");
    }

    private bool EsSuMarca(string ruta, long id)
    {
        try
        {
            var archivo = Path.Combine(ruta, Marca);
            return File.Exists(archivo) && File.ReadLines(archivo).FirstOrDefault()?.Trim() == $"{bd.Leer(s => s.Preferencias().IdDatos)}/{id}";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private bool MismoDisco(string ruta) => string.Equals(Path.GetPathRoot(Path.GetFullPath(ruta)), Path.GetPathRoot(carpeta.Raiz), StringComparison.OrdinalIgnoreCase);

    private static (TipoDestino Tipo, string Nombre) Clasificar(string ruta)
    {
        var carpeta = Path.GetFileName(Path.TrimEndingDirectorySeparator(ruta)) is { Length: > 0 } ultima ? ultima : ruta;
        if (ruta.StartsWith(@"\\", StringComparison.Ordinal)) return (TipoDestino.Red, carpeta);
        try
        {
            var unidad = new DriveInfo(Path.GetPathRoot(ruta)!);
            var nombre = string.IsNullOrWhiteSpace(unidad.VolumeLabel) || unidad.VolumeLabel == unidad.Name ? carpeta : unidad.VolumeLabel;
            return unidad.DriveType switch
            {
                DriveType.Removable => (TipoDestino.Usb, nombre),
                DriveType.Network => (TipoDestino.Red, carpeta),
                // Muchos discos USB externos se anuncian como fijos: si no es el disco del sistema, puede cambiar de letra.
                DriveType.Fixed when OperatingSystem.IsWindows() && !ruta.StartsWith(Path.GetPathRoot(Environment.SystemDirectory)!, StringComparison.OrdinalIgnoreCase) => (TipoDestino.Usb, nombre),
                _ => (TipoDestino.Local, carpeta),
            };
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return (TipoDestino.Local, carpeta);
        }
    }

    private static IEnumerable<string> Unidades()
    {
        foreach (var u in DriveInfo.GetDrives())
        {
            bool lista;
            try
            {
                lista = u.IsReady && u.DriveType is DriveType.Removable or DriveType.Fixed;
            }
            catch (IOException)
            {
                continue;
            }

            if (lista) yield return u.RootDirectory.FullName;
        }
    }

    private static void Mover(string de, string a, string sufijo)
    {
        if (File.Exists(Path.Combine(de, NombreBase + sufijo))) Archivos.Mover(Path.Combine(de, NombreBase + sufijo), Path.Combine(a, NombreBase + sufijo));
    }

    private void Devolver(string apartada) => Devolver(apartada, carpeta);

    /// <summary>La base de datos vuelve la última: mientras no esté, se sabe que falta terminar.</summary>
    private static void Devolver(string apartada, CarpetaDatos carpeta)
    {
        foreach (var s in Sufijos.Reverse()) Mover(apartada, carpeta.Raiz, s);
    }

    private static string Motivo(Exception e) => e switch
    {
        CopiaException => e.Message,
        UnauthorizedAccessException => "Windows no deja escribir ahí.",
        IOException { HResult: unchecked((int)0x80070070) or unchecked((int)0x80070027) or 28 } => "no queda espacio.",
        _ => "el disco no responde o se ha desconectado.",
    };

    private static string Resumen(string archivo)
    {
        using var flujo = File.OpenRead(archivo);
        return Convert.ToHexStringLower(SHA256.HashData(flujo));
    }

    private static byte[] LeerEntrada(ZipArchive zip, string nombre)
    {
        var entrada = zip.GetEntry(nombre) ?? throw new CopiaException("Ese archivo no es una copia de FactuDesk.");
        if (entrada.Length > 1_000_000) throw new CopiaException("Ese archivo no es una copia de FactuDesk.");
        using var flujo = entrada.Open();
        using var m = new MemoryStream();
        flujo.CopyTo(m);
        return m.ToArray();
    }

    private static void Escribir(ZipArchive zip, string nombre, byte[] contenido)
    {
        using var flujo = zip.CreateEntry(nombre).Open();
        flujo.Write(contenido);
    }

    private static void BorrarCarpeta(string ruta)
    {
        try
        {
            if (Directory.Exists(ruta)) Directory.Delete(ruta, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Se intenta otra vez al abrir el programa.
        }
    }

    [GeneratedRegex(@"^FactuDesk( \(pruebas\))? \d{4}-\d{2}-\d{2} \d{4}( \(\d+\))?\.copia$")]
    private static partial Regex NombreDeCopia();
}

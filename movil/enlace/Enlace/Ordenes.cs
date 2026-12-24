using System.Security.Cryptography;
using System.Text;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Tiempo;
using FactuDesk.Enlace.Cifrado;
using FactuDesk.Enlace.Contrato;
using FactuDesk.Enlace.Datos;
using FactuDesk.Enlace.Servidor;
using FactuDesk.Infraestructura.Seguridad;
using FactuDesk.Infraestructura.Sistema;

namespace FactuDesk.Enlace;

/// <summary>Lo que cambia entre el ordenador del usuario y las pruebas.</summary>
public sealed record EntornoEnlace
{
    /// <summary>Donde FactuDesk guarda sus datos: <c>%LOCALAPPDATA%</c>.</summary>
    public required string CarpetaLocal { get; init; }
    public required IProtectorLocal Protector { get; init; }
    public required IConsola Consola { get; init; }
    public IReloj Reloj { get; init; } = new RelojDelSistema();
    public ITareaProgramada? Tarea { get; init; }
    public TimeSpan EntrePreguntas { get; init; } = TimeSpan.FromSeconds(2);
}

/// <summary>Las órdenes que entiende el programa.</summary>
public sealed class Ordenes(EntornoEnlace entorno)
{
    private const string Ayuda = """
        FactuDesk Enlace: une FactuDesk con la app del móvil. No cambia el programa ni sus facturas; solo apunta los cobros que hagas en el móvil.

          activar https://tu-servidor    Da de alta este ordenador en tu servidor. Pide la clave de instalación
          activar https://… --sustituir  Lo mismo, si el servidor ya tenía otro ordenador
          emparejar                      Enseña el código para conectar un móvil
          sincronizar                    Recoge los cobros del móvil y publica lo que haya cambiado
          estado                         Qué hay conectado y cuándo se publicó por última vez
          programar                      Sincroniza solo, cada 15 minutos, mientras el ordenador esté encendido
          desprogramar                   Deja de hacerlo
          desconectar                    Echa a todos los móviles y cambia la clave. Úsalo si pierdes el teléfono
          borrar-nube                    Borra todo lo publicado y desactiva el Enlace

        Si tienes las dos ediciones de FactuDesk, añade «--edicion pruebas» o «--edicion real».
        Sin escribir ninguna orden, el programa te lleva de la mano.
        """;

    // No «FactuDeskEnlace»: ahí se instala el programa, y al desinstalarlo Windows borra esa carpeta entera
    private const string Carpeta = "FactuDeskEnlaceDatos";
    private static readonly TimeSpan EsperarTurno = TimeSpan.FromMinutes(1);

    private static readonly (string Carpeta, string Nombre, EdicionDatos Edicion)[] Ediciones =
        [("FactuDeskPruebasDatos", "pruebas", EdicionDatos.Pruebas), ("FactuDeskDatos", "real", EdicionDatos.Real)];

    private readonly IConsola _consola = entorno.Consola;

    internal static IEnumerable<string> NombresDeEdicion => Ediciones.Select(e => e.Nombre);

    public static string Version { get; } = typeof(Ordenes).Assembly.GetName().Version!.ToString(3);

    /// <summary>Las ediciones de FactuDesk que se han usado en este ordenador.</summary>
    internal IReadOnlyList<string> ConDatos => [.. Ediciones.Where(HayDatos).Select(e => e.Nombre)];

    /// <returns>Cero si ha ido bien.</returns>
    public async Task<int> EjecutarAsync(IReadOnlyList<string> args, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(args);
        Opciones opciones;
        try
        {
            opciones = Opciones.Leer(args);
        }
        catch (EnlaceException e)
        {
            _consola.Escribir(e.Message);
            return 1;
        }

        if (opciones.Orden is "" && _consola.EsInteractiva) return await new Asistente(this, entorno).AbrirAsync(opciones.Edicion, ct).ConfigureAwait(false);
        if (opciones.Orden is "" or "ayuda" or "--ayuda" or "-h")
        {
            _consola.Escribir(Ayuda);
            return 0;
        }

        if (await IntentarAsync(opciones, ct).ConfigureAwait(false) is not { } fallo) return 0;
        _consola.Escribir(Explicar(fallo));
        return EsConocido(fallo) ? 1 : 2;
    }

    /// <summary>Hace lo que se pide.</summary>
    /// <returns>Qué lo ha impedido, ya anotado en el registro. Nulo si ha ido bien.</returns>
    internal async Task<Exception?> IntentarAsync(Opciones opciones, CancellationToken ct)
    {
        RegistroErrores? registro = null;
        try
        {
            var (carpeta, nombre, edicion) = Elegir(opciones.Edicion);
            registro = new RegistroErrores(Path.Combine(Raiz(nombre), "registros"), "Enlace " + Version);
            var almacen = Almacen(nombre);
            var s = new Sincronizador(Datos(carpeta), almacen, entorno.Reloj, edicion);
            using var turno = await ReservarAsync(almacen, opciones.Orden == "sincronizar" ? TimeSpan.Zero : EsperarTurno, ct).ConfigureAwait(false);
            if (turno is null)
            {
                if (opciones.Orden != "sincronizar") throw new EnlaceException("El Enlace ya está trabajando en otra ventana.");
                _consola.Escribir("El Enlace ya está trabajando en otra ventana.");
                return null;
            }

            await (opciones.Orden switch
            {
                "activar" => ActivarAsync(opciones, almacen, nombre, s, ct),
                "emparejar" => ConAsync(almacen, (e, c) => EmparejarAsync(e, c, s, opciones.Texto, ct)),
                "sincronizar" => ConAsync(almacen, async (e, c) => Contar(await s.PasarAsync(e, c, ct).ConfigureAwait(false))),
                "estado" => ConAsync(almacen, (e, c) => EstadoAsync(e, c, nombre, ct)),
                "desconectar" => ConAsync(almacen, (e, c) => DesconectarAsync(e, c, s, almacen, ct)),
                "borrar-nube" => ConAsync(almacen, (e, c) => BorrarAsync(c, almacen, nombre, ct)),
                "programar" => ProgramarAsync(almacen, nombre),
                "desprogramar" => DesprogramarAsync(nombre),
                _ => throw new EnlaceException($"No conozco la orden «{opciones.Orden}». Escribe «ayuda» para ver las que hay."),
            }).ConfigureAwait(false);
            return null;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            registro?.Anotar(EsConocido(e) ? "Aviso" : "Fallo", e);
            return e;
        }
    }

    /// <summary>¿Está FactuDesk listo para publicar sus datos? Se mira antes de pedir nada al usuario.</summary>
    /// <returns>Lo que falta. Nulo si está todo.</returns>
    internal Exception? ComprobarDatos(string pedida)
    {
        try
        {
            var (carpeta, _, edicion) = Elegir(pedida);
            Datos(carpeta).Con(bd => bd.Leer(s => new Lector(s, entorno.Reloj.Ahora, edicion).Leer()));
            return null;
        }
        catch (EnlaceException e)
        {
            return e;
        }
    }

    internal AlmacenEstado Almacen(string edicion) => new(Raiz(edicion), entorno.Protector);

    internal string Explicar(Exception e) => e switch
    {
        ServidorException s => Explicar(s),
        _ when EsConocido(e) => e.Message,
        _ => "Algo ha fallado y no se ha terminado. Se puede repetir sin peligro: no se duplica ningún cobro. El detalle está en la carpeta «registros» del Enlace.",
    };

    private static bool EsConocido(Exception e) => e is EnlaceException or ServidorException or ReglaNegocioException;

    private DatosFactuDesk Datos(string carpeta) => new(new CarpetaDatos(Path.Combine(entorno.CarpetaLocal, carpeta)), entorno.Protector, entorno.Reloj);

    private string Raiz(string edicion) => Path.Combine(entorno.CarpetaLocal, Carpeta, edicion);

    private bool HayDatos((string Carpeta, string Nombre, EdicionDatos Edicion) e) => File.Exists(new CarpetaDatos(Path.Combine(entorno.CarpetaLocal, e.Carpeta)).BaseDatos);

    /// <summary>La tarea programada puede estar a mitad de su pasada: a quien está delante de la pantalla se le espera el turno.</summary>
    private static async Task<IDisposable?> ReservarAsync(AlmacenEstado almacen, TimeSpan paciencia, CancellationToken ct)
    {
        for (var fin = DateTime.UtcNow + paciencia; ;)
        {
            if (almacen.Reservar() is { } turno) return turno;
            if (DateTime.UtcNow >= fin) return null;
            await Task.Delay(500, ct).ConfigureAwait(false);
        }
    }

    private string Explicar(ServidorException e) => e.Codigo switch
    {
        "CREDENCIAL_NO_VALIDA" or "SIN_CREDENCIAL" => "El servidor no reconoce la clave. Si estabas activando el Enlace, revisa la clave de instalación.",
        "ORDENADOR_SUSTITUIDO" => "Se ha activado otro ordenador en este servidor. Este ya no publica nada. Para que vuelva a ser este, usa «activar --sustituir».",
        "YA_HAY_ORDENADOR" => "Este servidor ya tiene un ordenador. Si es uno anterior que ya no usas, repite con «--sustituir»: se borrará lo publicado y habrá que volver a conectar los móviles.",
        "DEMASIADAS_PETICIONES" => "Demasiados intentos seguidos. Espera diez minutos.",
        "SIN_PREPARAR" => "Al servidor le falta la clave de instalación. Está en la guía de alojamiento.",
        ServidorException.LimiteDiario => $"El servidor ha llegado a su límite gratuito de hoy. Vuelve a funcionar solo a las {EnMadrid(new(entorno.Reloj.Ahora.UtcDateTime.Date.AddDays(1), TimeSpan.Zero)):H:mm}. No se pierde nada: entonces seguirá por donde iba.",
        _ => e.Message,
    };

    private (string Carpeta, string Nombre, EdicionDatos Edicion) Elegir(string? pedida)
    {
        var hay = Ediciones.Where(e => (pedida is null || e.Nombre == pedida) && HayDatos(e)).ToList();
        return hay switch
        {
            [var una] => una,
            [] => throw new EnlaceException(pedida is null ? "No hay datos de FactuDesk en este ordenador. Ábrelo una vez y vuelve a intentarlo." : $"No hay datos de la edición «{pedida}» de FactuDesk en este ordenador."),
            _ => throw new EnlaceException("Tienes las dos ediciones de FactuDesk. Añade «--edicion pruebas» o «--edicion real»."),
        };
    }

    private static async Task ConAsync(AlmacenEstado almacen, Func<Estado, ClienteServidor, Task> hacer)
    {
        var estado = almacen.Leer() ?? throw new EnlaceException("Falta activar el Enlace: «activar https://tu-servidor».");
        using var servidor = new ClienteServidor(estado.Servidor, estado.Credencial);
        await hacer(estado, servidor).ConfigureAwait(false);
    }

    private async Task ActivarAsync(Opciones o, AlmacenEstado almacen, string edicion, Sincronizador s, CancellationToken ct)
    {
        if (o.Direccion is null || !Uri.TryCreate(o.Direccion, UriKind.Absolute, out var direccion)) throw new EnlaceException("Escribe la dirección de tu servidor: «activar https://…».");
        ClienteServidor.Comprobar(direccion);
        if (!o.Sustituir && almacen.Leer() is { } ya) throw new EnlaceException($"El Enlace ya está activado en {ya.Servidor.Host}. Para empezar de cero, añade «--sustituir».");
        if (o.Sustituir && !_consola.Confirmar("Se borrará lo publicado en el servidor y habrá que volver a conectar los móviles. Tus datos de FactuDesk no cambian. ¿Seguir?")) throw new EnlaceException("No se ha cambiado nada.");

        var clave = o.Clave ?? _consola.LeerSecreto("Clave de instalación del servidor (no se ve al escribirla):").Trim();
        var estado = new Estado { Servidor = direccion, Credencial = Credencial.Nueva(), Clave = ClavesMovil.Nueva() };
        using (var alta = new ClienteServidor(direccion, null)) await alta.AltaAsync(clave, estado.Credencial, o.Sustituir, ct).ConfigureAwait(false);
        almacen.Guardar(estado);
        // El servidor es de un solo ordenador y de una sola edición: la otra, si estaba, ya no puede publicar
        foreach (var otra in NombresDeEdicion.Where(n => n != edicion)) Desactivar(otra);
        _consola.Escribir("Activado. Publicando tus datos, cifrados…");
        using var servidor = new ClienteServidor(direccion, estado.Credencial);
        Contar(await s.PasarAsync(estado, servidor, ct).ConfigureAwait(false));
        if (o.Clave is null) _consola.Escribir("Ahora conecta el móvil con «emparejar», y después usa «programar» para que se haga solo.");
    }

    private async Task EmparejarAsync(Estado estado, ClienteServidor servidor, Sincronizador s, bool texto, CancellationToken ct)
    {
        await s.PasarAsync(estado, servidor, ct).ConfigureAwait(false); // Que el móvil encuentre los datos al día nada más conectarse
        var antes = (await servidor.AparatosAsync(ct).ConfigureAwait(false)).Select(a => a.Id).ToHashSet(StringComparer.Ordinal);
        var codigo = new CodigoConexion(estado.Servidor, await servidor.CrearCodigoAsync(ct).ConfigureAwait(false), estado.Clave);
        var caduca = entorno.Reloj.Ahora.AddMinutes(10);
        _consola.Escribir("En el móvil: abre la app, toca «Conectar con el ordenador» y apunta a este código.");
        _consola.Escribir("Vale diez minutos y para un solo móvil. No lo fotografíes ni se lo enseñes a nadie: da acceso a todos tus datos.");
        _consola.Escribir();
        if (texto) _consola.Escribir(codigo.Texto);
        else _consola.EnsenarQr(codigo.Texto);
        while (entorno.Reloj.Ahora < caduca)
        {
            await Task.Delay(entorno.EntrePreguntas, ct).ConfigureAwait(false);
            if ((await servidor.AparatosAsync(ct).ConfigureAwait(false)).FirstOrDefault(a => a.EsMovilConectado && !antes.Contains(a.Id)) is not { } nuevo) continue;
            _consola.QuitarQr();
            _consola.Escribir($"Conectado: {Nombre(nuevo, new ClavesMovil(estado.Clave))}. Ya puedes cerrar esta ventana.");
            return;
        }

        _consola.QuitarQr();
        throw new EnlaceException("El código ha caducado sin que se conecte ningún móvil. Pide otro con «emparejar».");
    }

    private async Task EstadoAsync(Estado estado, ClienteServidor servidor, string edicion, CancellationToken ct)
    {
        var claves = new ClavesMovil(estado.Clave);
        _consola.Escribir($"Servidor: {estado.Servidor.Host}");
        _consola.Escribir(estado.UltimaPublicacion is { } u ? $"Última publicación: {Formato.FechaHora(u)}" : "Aún no se ha publicado nada.");
        if (entorno.Tarea is { } tarea) _consola.Escribir(tarea.Esta(edicion) ? "Se pone al día solo, cada 15 minutos." : "ATENCIÓN: no se está poniendo al día solo.");
        var moviles = (await servidor.AparatosAsync(ct).ConfigureAwait(false)).Where(a => a.EsMovilConectado).ToList();
        _consola.Escribir(moviles.Count == 0 ? "No hay ningún móvil conectado." : "Móviles conectados:");
        foreach (var m in moviles) _consola.Escribir($"  {Nombre(m, claves)} · desde el {Formato.FechaHora(EnMadrid(m.CreadoEn))}{(m.UltimoAcceso is { } a ? $" · visto el {Formato.FechaHora(EnMadrid(a))}" : "")}");
        var dudas = estado.Operaciones.Count(a => a.Estado == EstadoOperacion.PorRevisar);
        if (dudas > 0) _consola.Escribir($"{Formato.Plural(dudas, "cobro del móvil espera", "cobros del móvil esperan")} una respuesta. Se contesta en la app, en «Cobros del móvil».");
    }

    private async Task DesconectarAsync(Estado estado, ClienteServidor servidor, Sincronizador s, AlmacenEstado almacen, CancellationToken ct)
    {
        if (!_consola.Confirmar("Se desconectarán todos los móviles y borrarán sus datos en cuanto tengan conexión. ¿Seguir?")) return;
        // Lo primero, echarlos. Después, recoger lo que hubieran dejado, que aún va con la clave antigua
        foreach (var movil in (await servidor.AparatosAsync(ct).ConfigureAwait(false)).Where(a => a.EsMovilConectado)) await servidor.DesconectarAsync(movil.Id, ct).ConfigureAwait(false);
        _consola.Escribir("Móviles desconectados. Cambiando la clave…");
        await s.PasarAsync(estado, servidor, ct).ConfigureAwait(false);
        await servidor.VaciarAsync(ct).ConfigureAwait(false);
        estado.Clave = ClavesMovil.Nueva();
        almacen.Guardar(estado);
        await s.PasarAsync(estado, servidor, ct).ConfigureAwait(false);
        _consola.Escribir("Hecho. Lo publicado va ahora con otra clave. Para conectar un móvil, usa «emparejar».");
    }

    private async Task BorrarAsync(ClienteServidor servidor, AlmacenEstado almacen, string edicion, CancellationToken ct)
    {
        if (!_consola.Confirmar("Se borrará todo lo publicado en el servidor y en los móviles. Tus datos de FactuDesk no cambian. ¿Seguir?")) return;
        await servidor.VaciarAsync(ct).ConfigureAwait(false);
        await servidor.DespedirseAsync(ct).ConfigureAwait(false);
        Desactivar(edicion);
        _consola.Escribir("Borrado. El Enlace ha quedado desactivado.");
    }

    private void Desactivar(string edicion)
    {
        entorno.Tarea?.Quitar(edicion);
        if (Directory.Exists(Raiz(edicion))) Almacen(edicion).Borrar();
    }

    private Task ProgramarAsync(AlmacenEstado almacen, string edicion)
    {
        if (almacen.Leer() is null) throw new EnlaceException("Falta activar el Enlace: «activar https://tu-servidor».");
        (entorno.Tarea ?? throw new EnlaceException("Solo se puede programar en Windows.")).Poner(edicion);
        _consola.Escribir("Programado: se sincroniza cada 15 minutos mientras tengas la sesión abierta.");
        return Task.CompletedTask;
    }

    private Task DesprogramarAsync(string edicion)
    {
        (entorno.Tarea ?? throw new EnlaceException("Solo se puede programar en Windows.")).Quitar(edicion);
        _consola.Escribir("Ya no se sincroniza solo.");
        return Task.CompletedTask;
    }

    private void Contar(ResultadoPasada r)
    {
        if (r.Recogidos > 0) _consola.Escribir(Formato.Plural(r.Recogidos, "orden nueva del móvil", "órdenes nuevas del móvil"));
        if (r.Repuestos > 0) _consola.Escribir($"{Formato.Plural(r.Repuestos, "cobro que faltaba", "cobros que faltaban")} en FactuDesk, apuntado de nuevo. ¿Has restaurado una copia?");
        if (r.PorRevisar > 0) _consola.Escribir($"{Formato.Plural(r.PorRevisar, "cobro espera", "cobros esperan")} una respuesta en el móvil.");
        if (r.PdfSinSubir > 0) _consola.Escribir($"{r.PdfSinSubir} PDF no están en el móvil, porque el servidor no ha podido guardarlos. Las cifras y los cobros sí.");
        _consola.Escribir(r.Publicados + r.PdfSubidos == 0 ? "Todo al día." : $"Publicado: {Formato.Plural(r.Publicados, "lista", "listas")} y {r.PdfSubidos} PDF.");
    }

    private static string Nombre(Aparato a, ClavesMovil claves)
    {
        try
        {
            var nombre = Encoding.UTF8.GetString(claves.Abrir(Uso.Nombres, ClavesMovil.DeNombre(a.Id), Convert.FromBase64String(a.Nombre ?? "")));
            return new string([.. nombre.Where(c => !char.IsControl(c)).Take(60)]);
        }
        catch (Exception e) when (e is CryptographicException or FormatException)
        {
            return "Un móvil sin nombre";
        }
    }

    private static DateTimeOffset EnMadrid(DateTimeOffset t) => TimeZoneInfo.ConvertTime(t, TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid"));
}

/// <param name="Orden">Vacía si no se ha escrito ninguna.</param>
internal sealed record Opciones(string Orden, string? Direccion = null, string? Edicion = null, bool Sustituir = false, bool Texto = false)
{
    /// <summary>La de instalación, cuando la ha creado el asistente. No se puede escribir en la orden: quedaría a la vista.</summary>
    public string? Clave { get; init; }

    public static Opciones Leer(IReadOnlyList<string> args)
    {
        var (sueltos, edicion, sustituir, texto) = (new List<string>(), (string?)null, false, false);
        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--sustituir": sustituir = true; break;
                case "--texto": texto = true; break;
                case "--edicion" when i + 1 < args.Count && args[i + 1] is "pruebas" or "real": edicion = args[++i]; break;
                case ['-', '-', ..] otra when otra != "--ayuda": throw new EnlaceException($"No entiendo «{otra}». Escribe «ayuda».");
                case var suelto: sueltos.Add(suelto); break;
            }
        }

        return new(sueltos.ElementAtOrDefault(0) ?? "", sueltos.ElementAtOrDefault(1), edicion, sustituir, texto);
    }
}

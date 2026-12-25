using System.Security.Cryptography;
using System.Text;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Aplicacion.Seguridad;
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

    /// <summary>Las ediciones de FactuDesk que se han usado en este ordenador, o que el Enlace recuerda.</summary>
    internal IReadOnlyList<string> Conocidas => [.. Ediciones.Where(HayAlgo).Select(e => e.Nombre)];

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
        if (fallo is ServidorException { YaNoNosConoce: true }) _consola.Escribir("Para volver a conectarlo, usa «activar --sustituir». Para dejarlo, «borrar-nube».");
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
            var datos = Datos(carpeta);
            var s = new Sincronizador(datos, almacen, entorno.Reloj, edicion);
            // Se pregunta antes de reservar el turno: una ventana olvidada con la pregunta en el aire dejaría sin hacer todas las pasadas
            if (Aviso(opciones) is { } aviso && !_consola.Confirmar(aviso + " ¿Seguir?")) throw new EnlaceException("No se ha cambiado nada.");
            if (opciones is { Orden: "activar", Sustituir: true }) AvisarDeLasQueFaltan(almacen, s);
            if (opciones.Orden == "emparejar") PedirPin(datos);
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
                "emparejar" => ConClaveBuenaAsync((e, c) => EmparejarAsync(e, c, s, opciones.Texto, ct)),
                "sincronizar" => ConClaveBuenaAsync(async (e, c) => Contar(await PasarAsync(s, e, c, opciones.Solo, ct).ConfigureAwait(false))),
                "estado" => ConClaveBuenaAsync((e, c) => EstadoAsync(e, c, datos, nombre, ct)),
                "desconectar" => ConAsync(almacen, (e, c) => DesconectarAsync(e, c, s, almacen, ct)),
                "borrar-nube" => ConAsync(almacen, (e, c) => BorrarAsync(e, c, s, nombre, ct)),
                "programar" => ProgramarAsync(almacen, nombre),
                "desprogramar" => DesprogramarAsync(nombre),
                _ => throw new EnlaceException($"No conozco la orden «{opciones.Orden}». Escribe «ayuda» para ver las que hay."),
            }).ConfigureAwait(false);
            return null;

            Task ConClaveBuenaAsync(Func<Estado, ClienteServidor, Task> hacer) => ConAsync(almacen, async (e, c) =>
            {
                if (e.ClavePorCambiar) await CambiarClaveAsync(e, c, s, almacen, ct).ConfigureAwait(false);
                await hacer(e, c).ConfigureAwait(false);
            });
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

    /// <summary>Lo que hay que saber antes de hacer algo que no tiene vuelta atrás.</summary>
    private static string? Aviso(Opciones o) => o switch
    {
        { Orden: "activar", Sustituir: true } => "Se borrará lo publicado en el servidor, y el móvil borrará las facturas que tiene hasta que lo vuelvas a conectar. Si has recuperado una copia, mira antes en el móvil que su última factura está también en FactuDesk. Tus datos de FactuDesk no cambian.",
        { Orden: "desconectar" } => "Se desconectarán todos los móviles y borrarán sus datos en cuanto tengan conexión. Lo que hayan apuntado sin llegar a enviarlo lo guardan, cerrado, por si los vuelves a conectar.",
        { Orden: "borrar-nube" } => "Se borrará todo lo publicado en el servidor y en los móviles. Tus datos de FactuDesk no cambian. Si en la app queda algún cobro por llegar, ábrela antes con conexión.",
        _ => null,
    };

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

    /// <summary>También vale lo que recuerde el Enlace: aunque se haya quitado FactuDesk, hay que poder desconectar un móvil o borrar lo publicado.</summary>
    private bool HayAlgo((string Carpeta, string Nombre, EdicionDatos Edicion) e) => File.Exists(new CarpetaDatos(Path.Combine(entorno.CarpetaLocal, e.Carpeta)).BaseDatos) || Almacen(e.Nombre).Existe;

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
        ServidorException.ClaveNoValida => "El servidor no reconoce la clave de instalación. Mira que esté puesta en Cloudflare, y entera.",
        "ORDENADOR_SUSTITUIDO" => "Se ha activado otro ordenador en este servidor. Este ya no publica nada.",
        _ when e.YaNoNosConoce => "El servidor ya no conoce a este ordenador, así que aquí no se está publicando nada. Puede que se haya vaciado o que se haya empezado de cero.",
        "YA_HAY_ORDENADOR" => "Este servidor ya tiene un ordenador. Si es uno anterior que ya no usas, repite con «--sustituir»: se borrará lo publicado y habrá que volver a conectar los móviles.",
        "DEMASIADAS_PETICIONES" => "Demasiados intentos seguidos. Espera diez minutos.",
        "SIN_PREPARAR" => "Al servidor le falta la clave de instalación. Está en la guía de alojamiento.",
        "SIN_SITIO" => "En el servidor no cabe nada más.",
        "DEMASIADO_GRANDE" => "Algo de lo que hay que publicar ocupa demasiado.",
        "ERROR_INTERNO" => "Algo ha fallado en el servidor. Suele arreglarse solo: prueba dentro de un rato.",
        // Recién pasada la medianoche universal, Cloudflare puede tardar un poco en ponerlo a cero
        ServidorException.LimiteDiario when entorno.Reloj.Ahora.UtcDateTime.TimeOfDay < TimeSpan.FromMinutes(15) => "El servidor aún no ha estrenado el día. Prueba dentro de unos minutos: no se pierde nada.",
        ServidorException.LimiteDiario => $"El servidor ha llegado a su límite gratuito de hoy. Vuelve a funcionar solo a las {EnMadrid(new(entorno.Reloj.Ahora.UtcDateTime.Date.AddDays(1), TimeSpan.Zero)):H:mm}. No se pierde nada: entonces seguirá por donde iba.",
        _ => e.Message,
    };

    private (string Carpeta, string Nombre, EdicionDatos Edicion) Elegir(string? pedida)
    {
        var hay = Ediciones.Where(e => (pedida is null || e.Nombre == pedida) && HayAlgo(e)).ToList();
        return hay switch
        {
            [var una] => una,
            [] => throw new EnlaceException(pedida is null ? "No hay datos de FactuDesk en este ordenador. Ábrelo una vez y vuelve a intentarlo." : $"No hay datos de la edición «{pedida}» de FactuDesk en este ordenador."),
            _ => throw new EnlaceException("Tienes las dos ediciones de FactuDesk. Añade «--edicion pruebas» o «--edicion real»."),
        };
    }

    /// <summary>Al volver a activar este mismo ordenador se sabe lo que tenía el móvil. Con uno nuevo no, y por eso se pide mirarlo.</summary>
    private void AvisarDeLasQueFaltan(AlmacenEstado almacen, Sincronizador s)
    {
        try
        {
            if (Recordado(almacen) is { } estado) s.ComprobarFacturas(estado);
        }
        catch (FaltanFacturasException e)
        {
            _consola.Escribir(e.Message);
            if (!_consola.Confirmar("Si las necesitas, recupéralas antes: en el móvil, ábrelas y comparte su PDF. ¿Seguir sin ellas?")) throw new EnlaceException("No se ha cambiado nada.");
        }
    }

    /// <summary>Nulo si no recuerda nada, o si era de otra cuenta de Windows.</summary>
    private static Estado? Recordado(AlmacenEstado almacen)
    {
        try
        {
            return almacen.Leer();
        }
        catch (EnlaceException)
        {
            return null;
        }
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
        var clave = o.Clave ?? _consola.LeerSecreto("Clave de instalación del servidor (no se ve al escribirla):").Trim();
        var estado = new Estado { Servidor = direccion, Credencial = Credencial.Nueva(), Clave = ClavesMovil.Nueva(), Operaciones = Recordado(almacen)?.Operaciones ?? [] }; // Si es este mismo ordenador, lo que ya se decidió sigue decidido
        using (var alta = new ClienteServidor(direccion, null)) await alta.AltaAsync(clave, estado.Credencial, o.Sustituir, ct).ConfigureAwait(false);
        almacen.Guardar(estado);
        // El servidor es de un solo ordenador y de una sola edición: la otra, si estaba, ya no puede publicar
        foreach (var otra in NombresDeEdicion.Where(n => n != edicion)) Desactivar(otra);
        _consola.Escribir("Activado. Publicando tus datos, cifrados…");
        using var servidor = new ClienteServidor(direccion, estado.Credencial);
        Contar(await s.PasarAsync(estado, servidor, ct).ConfigureAwait(false));
        if (o.Clave is null) _consola.Escribir("Ahora conecta el móvil con «emparejar», y después usa «programar» para que se haga solo.");
    }

    /// <summary>Una pasada. Si faltan facturas que el móvil tiene, se pregunta, siempre que haya alguien delante.</summary>
    private async Task<ResultadoPasada> PasarAsync(Sincronizador s, Estado estado, ClienteServidor servidor, bool solo, CancellationToken ct)
    {
        try
        {
            return await s.PasarAsync(estado, servidor, ct).ConfigureAwait(false);
        }
        catch (FaltanFacturasException e) when (!solo)
        {
            _consola.Escribir(e.Message);
            if (!_consola.Confirmar("Si las necesitas, recupéralas antes: en el móvil, ábrelas y comparte su PDF. ¿Publicar ya lo que hay en FactuDesk? El móvil dejará de tenerlas.")) throw new EnlaceException("No se ha publicado nada. El móvil sigue con lo que tenía.");
            return await s.PasarAsync(estado, servidor, ct, aunqueFalten: true).ConfigureAwait(false);
        }
    }

    /// <summary>Si FactuDesk pide un PIN para ver las facturas, conectar un móvil no puede ser la forma de saltárselo.</summary>
    private void PedirPin(DatosFactuDesk datos)
    {
        if (!datos.Con(bd => new ServicioBloqueo(bd, entorno.Reloj).TienePin)) return;
        var pin = _consola.LeerSecreto("El PIN de FactuDesk (no se ve al escribirlo):").Trim();
        if (datos.Con(bd => new ServicioBloqueo(bd, entorno.Reloj).Comprobar(pin)) is { Correcto: false } r)
            throw new EnlaceException(r.EsperaSegundos > 0 ? $"Ese no es el PIN de FactuDesk. Espera {r.EsperaSegundos} segundos antes de volver a probar." : "Ese no es el PIN de FactuDesk.");
    }

    private async Task EmparejarAsync(Estado estado, ClienteServidor servidor, Sincronizador s, bool texto, CancellationToken ct)
    {
        await PasarAsync(s, estado, servidor, solo: false, ct).ConfigureAwait(false); // Que el móvil encuentre los datos al día nada más conectarse
        var antes = (await servidor.AparatosAsync(ct).ConfigureAwait(false)).Select(a => a.Id).ToHashSet(StringComparer.Ordinal);
        var codigo = new CodigoConexion(estado.Servidor, await servidor.CrearCodigoAsync(ct).ConfigureAwait(false), estado.Clave);
        var caduca = entorno.Reloj.Ahora.AddMinutes(10);
        _consola.Escribir("En el móvil: abre la app, toca «Conectar con el ordenador» y apunta a este código.");
        _consola.Escribir("Vale diez minutos y para un solo móvil. No lo fotografíes ni se lo enseñes a nadie: lleva la clave de tus datos.");
        _consola.Escribir();
        if (texto) _consola.Escribir(codigo.Texto);
        else _consola.EnsenarQr(codigo.Texto);
        IReadOnlyList<Aparato> moviles = [];
        try
        {
            while (!moviles.Any(m => !antes.Contains(m.Id)))
            {
                if (entorno.Reloj.Ahora >= caduca) throw new EnlaceException("El código ha caducado sin que se conecte ningún móvil. Pide otro.");
                await Task.Delay(entorno.EntrePreguntas, ct).ConfigureAwait(false);
                moviles = [.. (await servidor.AparatosAsync(ct).ConfigureAwait(false)).Where(a => a.EsMovilConectado)];
            }
        }
        finally
        {
            _consola.QuitarQr(); // Pase lo que pase, que no se quede a la vista
        }

        var claves = new ClavesMovil(estado.Clave);
        _consola.Escribir($"Conectado: {Nombre(moviles.First(m => !antes.Contains(m.Id)), claves)}.");
        if (moviles.Count == 1) return;
        _consola.Escribir($"Ahora hay {moviles.Count} móviles conectados: {string.Join(", ", moviles.Select(m => Nombre(m, claves)))}.");
        _consola.Escribir("Si alguno no es tuyo, o ya no lo usas, desconéctalos todos: se cambia la clave y vuelves a conectar solo el que quieras.");
    }

    private async Task EstadoAsync(Estado estado, ClienteServidor servidor, DatosFactuDesk datos, string edicion, CancellationToken ct)
    {
        var claves = new ClavesMovil(estado.Clave);
        _consola.Escribir($"Servidor: {estado.Servidor.Host}");
        _consola.Escribir(estado.UltimaPublicacion is { } u ? $"Última publicación: {Formato.FechaHora(u)}" : "Aún no se ha publicado nada.");
        // La tarea programada trabaja sin ventana: si algo la para, es aquí donde se tiene que ver
        var programada = entorno.Tarea?.Esta(edicion);
        if (programada is { } p) _consola.Escribir(p ? "Se pone al día solo, cada 15 minutos." : "ATENCIÓN: no se está poniendo al día solo.");
        if (programada is true && entorno.Reloj.Ahora - estado.UltimaPublicacion > TimeSpan.FromHours(1)) _consola.Escribir("ATENCIÓN: hace más de una hora que no se publica nada. Ponlo al día ahora y verás por qué.");
        try
        {
            datos.Con(_ => true);
        }
        catch (EnlaceException e)
        {
            _consola.Escribir($"ATENCIÓN: no se puede publicar. {e.Message}");
        }

        var moviles = (await servidor.AparatosAsync(ct).ConfigureAwait(false)).Where(a => a.EsMovilConectado).ToList();
        _consola.Escribir(moviles.Count == 0 ? "No hay ningún móvil conectado." : "Móviles conectados:");
        foreach (var m in moviles) _consola.Escribir($"  {Nombre(m, claves)} · desde el {Formato.FechaHora(EnMadrid(m.CreadoEn))}{(m.UltimoAcceso is { } a ? $" · visto el {Formato.FechaHora(EnMadrid(a))}" : "")}");
        var dudas = PorContestar(estado);
        if (dudas == 0) return;
        _consola.Escribir($"{Formato.Plural(dudas, "cobro del móvil espera", "cobros del móvil esperan")} una respuesta. Se contesta en la app, desde cualquier móvil conectado, en «Cobros del móvil»:");
        foreach (var o in estado.Operaciones.Where(a => a.Estado == EstadoOperacion.PorRevisar).Select(a => a.Operacion)) _consola.Escribir($"  {o.Numero}: {Formato.Euros(Serializacion.Euros(o.Importe ?? 0))}{(o.Fecha is { } f ? $", del {Formato.Fecha(f)}" : "")}");
        _consola.Escribir("Si ya no tienes ninguno, apúntalo tú en FactuDesk, en la factura.");
    }

    private async Task DesconectarAsync(Estado estado, ClienteServidor servidor, Sincronizador s, AlmacenEstado almacen, CancellationToken ct)
    {
        estado.ClavePorCambiar = true;
        almacen.Guardar(estado);
        await CambiarClaveAsync(estado, servidor, s, almacen, ct).ConfigureAwait(false);
    }

    /// <summary>Cada paso se puede repetir. Hasta que no se ha terminado el último, la siguiente orden vuelve a empezar por el primero.</summary>
    private async Task CambiarClaveAsync(Estado estado, ClienteServidor servidor, Sincronizador s, AlmacenEstado almacen, CancellationToken ct)
    {
        // Lo primero, echarlos. Después, recoger lo que hubieran dejado, que aún va con la clave antigua
        await EcharAsync(servidor, ct).ConfigureAwait(false);
        _consola.Escribir("Móviles desconectados. Cambiando la clave…");
        await s.RecogerAsync(estado, servidor, ct).ConfigureAwait(false);
        await servidor.VaciarAsync(ct).ConfigureAwait(false);
        (estado.Clave, estado.ClavePorCambiar) = (ClavesMovil.Nueva(), false);
        almacen.Guardar(estado);
        await s.PasarAsync(estado, servidor, ct, aunqueFalten: true).ConfigureAwait(false); // Ya no hay ningún móvil que pueda perder nada
        _consola.Escribir("Hecho. Lo publicado va ahora con otra clave, y ya puedes volver a conectar tu móvil.");
    }

    private static async Task EcharAsync(ClienteServidor servidor, CancellationToken ct)
    {
        foreach (var movil in (await servidor.AparatosAsync(ct).ConfigureAwait(false)).Where(a => a.EsMovilConectado)) await servidor.DesconectarAsync(movil.Id, ct).ConfigureAwait(false);
    }

    private async Task BorrarAsync(Estado estado, ClienteServidor servidor, Sincronizador s, string edicion, CancellationToken ct)
    {
        // Antes, lo que hayan dejado los móviles: no está en ningún otro sitio. Si FactuDesk ya no está en este ordenador, se puede borrar igual
        var recogido = true;
        try
        {
            await s.RecogerAsync(estado, servidor, ct).ConfigureAwait(false);
        }
        catch (ServidorException e) when (e.YaNoNosConoce)
        {
            // Allí no queda nada suyo que recoger ni que borrar. Si no se desactivara aquí, no habría forma de salir ni de empezar de nuevo
            _consola.Escribir(Explicar(e));
            Desactivar(edicion);
            _consola.Escribir("El Enlace ha quedado desactivado.");
            return;
        }
        catch (EnlaceException e)
        {
            _consola.Escribir(e.Message);
            if (!_consola.Confirmar("Si el móvil ha enviado algún cobro que aún no estaba en FactuDesk, se perderá. ¿Borrar igualmente?")) return;
            recogido = false;
        }

        var dudas = PorContestar(estado);
        if (dudas > 0 && !_consola.Confirmar($"{Formato.Plural(dudas, "cobro del móvil espera", "cobros del móvil esperan")} una respuesta y no se apuntará en FactuDesk. ¿Borrar igualmente?")) return;
        await EcharAsync(servidor, ct).ConfigureAwait(false);
        if (recogido) await s.RecogerAsync(estado, servidor, ct).ConfigureAwait(false); // Lo que haya llegado mientras tanto
        await servidor.VaciarAsync(ct).ConfigureAwait(false);
        try
        {
            await servidor.DespedirseAsync(ct).ConfigureAwait(false);
        }
        catch (ServidorException e) when (e.YaNoNosConoce)
        {
            // Ya se había despedido: lo que no llegó fue la respuesta
        }

        Desactivar(edicion);
        _consola.Escribir("Borrado. El Enlace ha quedado desactivado.");
    }

    private static int PorContestar(Estado estado) => estado.Operaciones.Count(a => a.Estado == EstadoOperacion.PorRevisar);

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
        if (r.Ilegibles > 0) _consola.Escribir($"{Formato.Plural(r.Ilegibles, "envío del móvil no se ha podido leer", "envíos del móvil no se han podido leer")}. El móvil lo repetirá. Si sigue pasando, puede que la app sea más nueva que este Enlace.");
        if (r.Reparados > 0) _consola.Escribir("Algo de lo que había en el servidor no estaba como se publicó. Se ha vuelto a subir.");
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
/// <param name="Solo">Lo llama la tarea programada: no hay nadie a quien preguntar.</param>
internal sealed record Opciones(string Orden, string? Direccion = null, string? Edicion = null, bool Sustituir = false, bool Texto = false, bool Solo = false)
{
    /// <summary>La de instalación, cuando la ha creado el asistente. No se puede escribir en la orden: quedaría a la vista.</summary>
    public string? Clave { get; init; }

    public static Opciones Leer(IReadOnlyList<string> args)
    {
        var (sueltos, edicion, sustituir, texto, solo) = (new List<string>(), (string?)null, false, false, false);
        for (var i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--sustituir": sustituir = true; break;
                case "--texto": texto = true; break;
                case "--solo": solo = true; break;
                case "--edicion" when i + 1 < args.Count && args[i + 1] is "pruebas" or "real": edicion = args[++i]; break;
                case ['-', '-', ..] otra when otra != "--ayuda": throw new EnlaceException($"No entiendo «{otra}». Escribe «ayuda».");
                case var suelto: sueltos.Add(suelto); break;
            }
        }

        return new(sueltos.ElementAtOrDefault(0) ?? "", sueltos.ElementAtOrDefault(1), edicion, sustituir, texto, solo);
    }
}

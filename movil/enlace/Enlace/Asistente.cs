using FactuDesk.Enlace.Cifrado;
using FactuDesk.Enlace.Servidor;

namespace FactuDesk.Enlace;

/// <summary>
/// Lo que sale al abrir el programa desde el menú Inicio. La primera vez lleva de la mano hasta tener el móvil conectado; después enseña cómo está
/// todo y lo que se puede hacer. Aquí solo se pregunta: cada cosa la hace la orden que le corresponde.
/// </summary>
internal sealed class Asistente(Ordenes ordenes, EntornoEnlace entorno)
{
    private static readonly Uri Panel = new("https://dash.cloudflare.com/?to=/:account/workers-and-pages");
    private readonly IConsola _consola = entorno.Consola;

    /// <summary>Lo que recordaba el Enlace no se puede leer.</summary>
    private bool _ilegible;

    /// <summary>En el servidor puede constar un ordenador que ya no es nadie. Hay que pedir que se sustituya.</summary>
    private bool _sustituir;

    /// <returns>Cero si ha quedado conectado.</returns>
    public async Task<int> AbrirAsync(string? pedida, CancellationToken ct)
    {
        _consola.Escribir($"FactuDesk Enlace {Ordenes.Version}. Une FactuDesk con la app del móvil. No cambia el programa ni sus facturas.");
        _consola.Escribir();
        if (Elegir(pedida) is not { } edicion) return 1;
        if (!Activado(edicion) && !await EstrenarAsync(edicion, ct).ConfigureAwait(false)) return 1;
        // Si la tarea programada lleva días sin poder, aquí se ve por qué
        while (await ordenes.IntentarAsync(new Opciones("sincronizar", Edicion: edicion), ct).ConfigureAwait(false) is { } fallo)
        {
            _consola.Escribir(ordenes.Explicar(fallo));
            if (fallo is not ServidorException { YaNoNosConoce: true } || !_consola.Confirmar("¿Quieres volver a conectar este ordenador?")) break;
            _sustituir = true;
            if (!await EstrenarAsync(edicion, ct).ConfigureAwait(false)) return 1;
        }

        return await MenuAsync(edicion, ct).ConfigureAwait(false);
    }

    private string? Elegir(string? pedida)
    {
        var hay = ordenes.Conocidas.Where(n => pedida is null || n == pedida).ToList();
        if (hay.Count == 1) return hay[0];
        if (hay.Count == 0)
        {
            _consola.Escribir("En este ordenador todavía no hay datos de FactuDesk. Ábrelo, rellena tus datos y vuelve a abrir el Enlace.");
            _consola.Leer("Pulsa Intro para cerrar.");
            return null;
        }

        while (true)
        {
            switch (_consola.Leer("Tienes las dos ediciones de FactuDesk. ¿Cuál quieres ver en el móvil? 1, la de pruebas. 2, la real:")?.Trim())
            {
                case "1": return "pruebas";
                case "2": return "real";
                case null: return null;
            }
        }
    }

    private bool Activado(string edicion)
    {
        try
        {
            return ordenes.Almacen(edicion).Leer() is not null;
        }
        catch (EnlaceException e)
        {
            if (!_ilegible) _consola.Escribir(e.Message);
            _ilegible = _sustituir = true;
            return false;
        }
    }

    /// <summary>Los cuatro pasos de la primera vez. Se puede cerrar la ventana en cualquiera: al volver, sigue por donde iba.</summary>
    private async Task<bool> EstrenarAsync(string edicion, CancellationToken ct)
    {
        _consola.Escribir($"Vamos a conectar FactuDesk (edición {(edicion == "real" ? "real" : "de pruebas")}) con tu móvil. Son cuatro pasos y solo se hacen una vez.");
        if (ordenes.ComprobarDatos(edicion) is { } falta)
        {
            _consola.Escribir(ordenes.Explicar(falta));
            _consola.Leer("Pulsa Intro para cerrar.");
            return false;
        }

        _consola.Escribir();
        _consola.Escribir("1 de 4 · LA DIRECCIÓN DE TU SERVIDOR");
        _consola.Escribir("Está en Cloudflare: Workers & Pages, «factudesk-movil», y arriba «Visit». Empieza por https:// y acaba en workers.dev");
        if (await PedirDireccionAsync(ct).ConfigureAwait(false) is not { } direccion) return false;

        _consola.Escribir();
        _consola.Escribir("2 de 4 · LA CLAVE DE INSTALACIÓN");
        _consola.Escribir("El servidor solo obedece a quien la tiene. He creado una y está copiada: hay que pegarla en Cloudflare.");
        _consola.Escribir("  1. En Workers & Pages, entra en «factudesk-movil» y después en «Settings».");
        _consola.Escribir("  2. En «Variables and Secrets», edita CLAVE_INSTALACION, borra lo que ponga y pega con Ctrl + V.");
        _consola.Escribir("  3. Pulsa «Deploy» y vuelve a esta ventana.");
        if (_consola.Leer("Pulsa Intro y te abro Cloudflare en el navegador.") is null) return false;
        if (!await ActivarAsync(direccion, edicion, ct).ConfigureAwait(false)) return Activado(edicion);

        _consola.Escribir();
        _consola.Escribir("3 de 4 · QUE SE HAGA SOLO");
        await HacerAsync("programar", edicion, ct).ConfigureAwait(false);

        _consola.Escribir();
        _consola.Escribir("4 de 4 · EL MÓVIL");
        await ConectarMovilAsync(edicion, ct).ConfigureAwait(false);
        return true;
    }

    private async Task<Uri?> PedirDireccionAsync(CancellationToken ct)
    {
        while (_consola.Leer("Dirección:") is { } escrito)
        {
            var texto = escrito.Trim();
            if (texto.Length == 0) continue;
            try
            {
                if (!Uri.TryCreate(texto.Contains("://", StringComparison.Ordinal) ? texto : "https://" + texto, UriKind.Absolute, out var direccion)) throw new EnlaceException("Eso no es una dirección.");
                using var servidor = new ClienteServidor(direccion, null);
                await servidor.ComprobarQueEsAsync(ct).ConfigureAwait(false);
                return direccion;
            }
            catch (Exception e) when (e is EnlaceException or ServidorException)
            {
                _consola.Escribir(ordenes.Explicar(e));
            }
        }

        return null;
    }

    private async Task<bool> ActivarAsync(Uri direccion, string edicion, CancellationToken ct)
    {
        var clave = Credencial.AlAzar(32);
        var pedido = new Opciones("activar", direccion.AbsoluteUri, edicion, Sustituir: _sustituir) { Clave = clave };
        _consola.Copiar(clave);
        _consola.Abrir(Panel);
        while (_consola.Leer("Cuando la hayas puesto, pulsa Intro.") is not null)
        {
            switch (await ordenes.IntentarAsync(pedido, ct).ConfigureAwait(false))
            {
                case null:
                    return true;
                case ServidorException { Codigo: ServidorException.ClaveNoValida or "SIN_PREPARAR" }:
                    _consola.Copiar(clave);
                    _consola.Escribir("El servidor aún no conoce esa clave. Mira que esté pegada entera y que hayas pulsado «Deploy»; a veces tarda un minuto. La he vuelto a copiar, por si acaso.");
                    break;
                case ServidorException { Codigo: "YA_HAY_ORDENADOR" }:
                    _consola.Escribir("Este servidor ya tenía un ordenador conectado, u otra edición de FactuDesk.");
                    pedido = pedido with { Sustituir = true };
                    break;
                case var otro:
                    _consola.Escribir(ordenes.Explicar(otro));
                    if (Activado(edicion)) return false; // Lo que ha fallado es publicar: se sigue desde el menú
                    break;
            }
        }

        return false;
    }

    private async Task ConectarMovilAsync(string edicion, CancellationToken ct)
    {
        while (_consola.Leer("Abre la app en el móvil y toca «Conectar con el ordenador». Cuando esté lista la cámara, pulsa Intro.") is not null)
        {
            if (await ordenes.IntentarAsync(new Opciones("emparejar", Edicion: edicion), ct).ConfigureAwait(false) is not { } fallo) return;
            _consola.Escribir(ordenes.Explicar(fallo));
            if (!_consola.Confirmar("¿Probamos otra vez?")) return;
        }
    }

    private async Task<int> MenuAsync(string edicion, CancellationToken ct)
    {
        while (true)
        {
            _consola.Escribir();
            await HacerAsync("estado", edicion, ct).ConfigureAwait(false);
            var solo = entorno.Tarea?.Esta(edicion) ?? false;
            _consola.Escribir();
            _consola.Escribir("  1  Poner al día ahora");
            _consola.Escribir("  2  Conectar un móvil");
            _consola.Escribir("  3  He perdido el móvil, o ya no lo uso");
            _consola.Escribir(solo ? "  4  Que deje de ponerse al día solo" : "  4  Que se ponga al día solo");
            _consola.Escribir("  5  Borrar lo publicado y desactivar el Enlace");
            _consola.Escribir("  0  Salir");
            switch (_consola.Leer("¿Qué quieres hacer?")?.Trim())
            {
                case "1": await HacerAsync("sincronizar", edicion, ct).ConfigureAwait(false); break;
                case "2": await ConectarMovilAsync(edicion, ct).ConfigureAwait(false); break;
                case "3": await HacerAsync("desconectar", edicion, ct).ConfigureAwait(false); break;
                case "4": await HacerAsync(solo ? "desprogramar" : "programar", edicion, ct).ConfigureAwait(false); break;
                case "5":
                    await HacerAsync("borrar-nube", edicion, ct).ConfigureAwait(false);
                    if (Activado(edicion)) break;
                    _consola.Leer("Pulsa Intro para cerrar.");
                    return 0;
                case "0" or null: return 0;
            }
        }
    }

    private async Task HacerAsync(string orden, string edicion, CancellationToken ct)
    {
        if (await ordenes.IntentarAsync(new Opciones(orden, Edicion: edicion), ct).ConfigureAwait(false) is { } fallo) _consola.Escribir(ordenes.Explicar(fallo));
    }
}

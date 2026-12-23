using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Tiempo;

namespace FactuDesk.Aplicacion.Seguridad;

/// <param name="EsperaSegundos">Cuánto hay que esperar para volver a intentarlo, tras varios fallos seguidos.</param>
public sealed record ResultadoPin(bool Correcto, int EsperaSegundos);

/// <summary>
/// PIN para que quien se siente ante el ordenador no vea las facturas. No sustituye a la contraseña de Windows ni al cifrado:
/// lo explica docs/ARCHITECTURE.md §13.2.
/// </summary>
public sealed class ServicioBloqueo(IBaseDatos bd, IReloj reloj)
{
    private const int Iteraciones = 600_000;
    private const int FallosLibres = 5;
    private const int MaximaEspera = 900;

    public bool TienePin => bd.Leer(s => s.Preferencias().Pin is not null);

    /// <summary>Por qué no vale, o nulo si vale: seis cifras como mínimo, u ocho caracteres si lleva letras.</summary>
    public static string? PorQueNoVale(string pin)
    {
        if (string.IsNullOrEmpty(pin)) return "Escribe un PIN.";
        if (pin.All(char.IsAsciiDigit))
        {
            if (pin.Length < 6) return "El PIN necesita al menos 6 cifras.";
            var pasos = pin.Zip(pin.Skip(1), (a, b) => b - a).Distinct().ToList();
            return pasos is [0 or 1 or -1] ? "Ese PIN es demasiado fácil de adivinar." : null;
        }

        return pin.Length < 8 ? "Con letras, necesita al menos 8 caracteres." : null;
    }

    public void Poner(string pin)
    {
        if (PorQueNoVale(pin) is { } motivo) throw new ReglaNegocioException([new(nameof(pin), motivo)]);
        var sal = RandomNumberGenerator.GetBytes(16);
        var huella = Derivar(pin, sal, Iteraciones);
        bd.Escribir(s =>
        {
            s.Preferencias().Pin = new HuellaPin(Iteraciones, sal, huella);
            Reiniciar(s);
            s.Auditoria.Anotar("PIN_ACTIVADO");
        });
    }

    public void Quitar() => bd.Escribir(s =>
    {
        s.Preferencias().Pin = null;
        Reiniciar(s);
        s.Auditoria.Anotar("PIN_QUITADO");
    });

    public ResultadoPin Comprobar(string pin)
    {
        var (guardado, espera) = bd.Leer(s => (s.Preferencias().Pin, Espera(s)));
        if (guardado is null) return new ResultadoPin(true, 0);
        if (espera > 0) return new ResultadoPin(false, espera);
        if (CryptographicOperations.FixedTimeEquals(Derivar(pin, guardado.Sal, guardado.Iteraciones), guardado.Huella))
        {
            bd.Escribir(Reiniciar);
            return new ResultadoPin(true, 0);
        }

        return bd.Escribir(s =>
        {
            var fallos = Fallos(s) + 1;
            s.Ajustes.Guardar("bloqueo.fallos", fallos.ToString(CultureInfo.InvariantCulture));
            if (fallos >= FallosLibres)
            {
                // 30 s, 1 min, 2 min… hasta 15 min. Se guarda: cerrar el programa no lo reinicia.
                var segundos = Math.Min(MaximaEspera, 30 * (1 << Math.Min(fallos - FallosLibres, 5)));
                s.Ajustes.Guardar("bloqueo.hasta", reloj.Ahora.AddSeconds(segundos).ToString("O", CultureInfo.InvariantCulture));
                s.Auditoria.Anotar("PIN_FALLADO", null, null, new { Fallos = fallos });
            }

            return new ResultadoPin(false, Espera(s));
        });
    }

    /// <summary>«He olvidado mi PIN»: la hoja de recuperación lo quita.</summary>
    public bool RestablecerCon(string claveRecuperacion)
    {
        var correcta = bd.Leer(s => s.Preferencias().ClaveRecuperacion);
        if (correcta is null || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Limpiar(claveRecuperacion)), Encoding.UTF8.GetBytes(Limpiar(correcta)))) return false;
        Quitar();
        return true;
    }

    private int Espera(ISesion s) =>
        s.Ajustes.Leer("bloqueo.hasta") is { } t && DateTimeOffset.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var hasta)
            // Si el reloj estaba mal y se ha corregido, la espera sería absurda: no se aplica.
            && (hasta - reloj.Ahora).TotalSeconds is > 0 and <= MaximaEspera and var segundos ? (int)Math.Ceiling(segundos) : 0;

    private static int Fallos(ISesion s) => int.TryParse(s.Ajustes.Leer("bloqueo.fallos"), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0;

    private static void Reiniciar(ISesion s)
    {
        s.Ajustes.Quitar("bloqueo.fallos");
        s.Ajustes.Quitar("bloqueo.hasta");
    }

    private static string Limpiar(string texto) => string.Concat(texto.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit));

    private static byte[] Derivar(string pin, byte[] sal, int iteraciones) => Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(pin), sal, iteraciones, HashAlgorithmName.SHA256, 32);
}

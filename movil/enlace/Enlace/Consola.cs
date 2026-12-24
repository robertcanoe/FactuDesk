using System.Diagnostics;
using System.Text;
using QRCoder;

namespace FactuDesk.Enlace;

/// <summary>Lo que se escribe y se lee en la ventana de texto. Las pruebas ponen otra.</summary>
public interface IConsola
{
    /// <summary>Hay alguien delante. Si no, lo ha llamado otro programa.</summary>
    bool EsInteractiva { get; }

    void Escribir(string texto = "");

    /// <returns>Lo escrito, o nulo si ya no hay quien conteste.</returns>
    string? Leer(string pregunta);

    /// <summary>Pide un texto sin que se vea al escribirlo.</summary>
    string LeerSecreto(string pregunta);

    bool Confirmar(string pregunta);

    /// <summary>Enseña un código QR que da acceso a todo, hasta que se llama a <see cref="QuitarQr"/>.</summary>
    void EnsenarQr(string contenido);
    void QuitarQr();

    /// <summary>Deja un texto listo para pegarlo en otro programa.</summary>
    void Copiar(string texto);

    /// <summary>Abre una página en el navegador.</summary>
    void Abrir(Uri pagina);
}

public sealed class ConsolaDelSistema : IConsola
{
    public bool EsInteractiva => !Console.IsInputRedirected && !Console.IsOutputRedirected;

    public void Escribir(string texto = "") => Console.WriteLine(AlAncho(texto));

    public string? Leer(string pregunta)
    {
        Console.Write(AlAncho(pregunta) + " ");
        return Console.ReadLine();
    }

    public string LeerSecreto(string pregunta)
    {
        Console.Write(AlAncho(pregunta) + " ");
        if (Console.IsInputRedirected) return Console.ReadLine() ?? "";
        var leido = new StringBuilder();
        while (Console.ReadKey(intercept: true) is { Key: not ConsoleKey.Enter } tecla)
        {
            if (tecla.Key == ConsoleKey.Backspace) leido.Length = Math.Max(0, leido.Length - 1);
            else if (!char.IsControl(tecla.KeyChar)) leido.Append(tecla.KeyChar);
        }

        Console.WriteLine();
        return leido.ToString();
    }

    public bool Confirmar(string pregunta)
    {
        Console.Write(AlAncho(pregunta + " (sí/no)") + " ");
        return EsSi(Console.ReadLine());
    }

    internal static bool EsSi(string? respuesta) => respuesta?.Trim().ToLowerInvariant() is "s" or "si" or "sí";

    private static string AlAncho(string texto) => Console.IsOutputRedirected ? texto : string.Join(Environment.NewLine, Partir(texto, Math.Max(Console.WindowWidth - 2, 40)));

    /// <summary>En varias líneas, sin cortar palabras y con la sangría de la primera.</summary>
    internal static IEnumerable<string> Partir(string texto, int ancho)
    {
        var sangria = new string(' ', texto.Length - texto.TrimStart().Length);
        var linea = new StringBuilder(sangria);
        foreach (var palabra in texto.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (linea.Length > sangria.Length && linea.Length + palabra.Length + 1 > ancho)
            {
                yield return linea.ToString();
                linea.Clear().Append(sangria);
            }

            linea.Append(linea.Length > sangria.Length ? " " : "").Append(palabra);
        }

        yield return linea.ToString();
    }

    public void EnsenarQr(string contenido)
    {
        // Negro sobre blanco también en una ventana oscura: hay cámaras que no leen los códigos invertidos
        foreach (var fila in DibujarQr(contenido))
        {
            (Console.BackgroundColor, Console.ForegroundColor) = (ConsoleColor.White, ConsoleColor.Black);
            Console.Write(fila);
            Console.ResetColor();
            Console.WriteLine();
        }
    }

    public void QuitarQr()
    {
        if (!Console.IsOutputRedirected) Console.Clear();
    }

    public void Copiar(string texto)
    {
        using var clip = Process.Start(new ProcessStartInfo("clip.exe") { UseShellExecute = false, RedirectStandardInput = true })!;
        clip.StandardInput.Write(texto);
        clip.StandardInput.Close();
        clip.WaitForExit();
    }

    public void Abrir(Uri pagina) => Process.Start(new ProcessStartInfo(pagina.AbsoluteUri) { UseShellExecute = true })?.Dispose();

    /// <summary>Cada letra son dos cuadros, uno encima de otro, para que salga cuadrado.</summary>
    internal static IEnumerable<string> DibujarQr(string contenido)
    {
        using var generador = new QRCodeGenerator();
        using var datos = generador.CreateQrCode(contenido, QRCodeGenerator.ECCLevel.L);
        var m = datos.ModuleMatrix;
        for (var y = 0; y < m.Count; y += 2)
        {
            var fila = new StringBuilder();
            for (var x = 0; x < m[y].Count; x++) fila.Append((m[y][x], y + 1 < m.Count && m[y + 1][x]) switch { (true, true) => '█', (true, false) => '▀', (false, true) => '▄', _ => ' ' });
            yield return fila.ToString();
        }
    }
}

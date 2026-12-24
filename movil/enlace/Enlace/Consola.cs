using System.Text;
using QRCoder;

namespace FactuDesk.Enlace;

/// <summary>Lo que se escribe y se lee en la ventana de texto. Las pruebas ponen otra.</summary>
public interface IConsola
{
    void Escribir(string texto = "");

    /// <summary>Pide un texto sin que se vea al escribirlo.</summary>
    string LeerSecreto(string pregunta);

    bool Confirmar(string pregunta);

    /// <summary>Enseña un código QR que da acceso a todo, hasta que se llama a <see cref="QuitarQr"/>.</summary>
    void EnsenarQr(string contenido);
    void QuitarQr();
}

public sealed class ConsolaDelSistema : IConsola
{
    public void Escribir(string texto = "") => Console.WriteLine(texto);

    public string LeerSecreto(string pregunta)
    {
        Console.Write(pregunta + " ");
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
        Console.Write(pregunta + " (sí/no) ");
        return (Console.ReadLine() ?? "").Trim().StartsWith("s", StringComparison.OrdinalIgnoreCase);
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

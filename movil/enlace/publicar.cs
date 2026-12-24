#!/usr/bin/env dotnet
#:property PublishAot=false
#:property TreatWarningsAsErrors=false
#:property RestorePackagesWithLockFile=false
#:property RuntimeIdentifiers=

// Crea el instalador del Enlace para Windows. Se ejecuta desde la carpeta del repositorio:
//
//   dotnet run movil/enlace/publicar.cs
//
// Opciones: --version 0.3.1   --destino carpeta
//
// Como el de FactuDesk, no se sube a internet: el repositorio es público y el programa es para uso propio.

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

var raiz = Environment.CurrentDirectory;
if (!File.Exists(Path.Combine(raiz, "FactuDesk.slnx"))) return Fallar("Ejecútalo desde la carpeta del repositorio.");
var version = Opcion("--version") ?? Regex.Match(File.ReadAllText(Path.Combine(raiz, "movil/enlace/Directory.Build.props")), "<Version>(.+?)</Version>").Groups[1].Value;
if (!Regex.IsMatch(version, @"^\d+\.\d+\.\d+$")) return Fallar($"«{version}» no es una versión como 1.0.0.");

var destino = Path.GetFullPath(Opcion("--destino") ?? Path.Combine(raiz, "publicado", "enlace"));
var compilado = Path.Combine(destino, "programa");
Directory.CreateDirectory(destino);
if (Directory.Exists(compilado)) Directory.Delete(compilado, recursive: true);
Hacer("Compilar", "dotnet", "publish", "movil/enlace/Enlace", "-c", "Release", "-r", "win-x64", "-o", compilado, $"-p:Version={version}");

Hacer("Preparar el empaquetador", "dotnet", "tool", "restore");
string[] cruzado = OperatingSystem.IsWindows() ? [] : ["[win]"];
// Solo en el menú Inicio: se abre el primer día y poco más
Hacer("Empaquetar", "dotnet", ["vpk", .. cruzado, "pack", "--packId", "FactuDeskEnlace", "--packVersion", version, "--packDir", compilado, "--mainExe", "FactuDeskEnlace.exe", "--packTitle", "FactuDesk Enlace", "--packAuthors", "FactuDesk",
    "--icon", "src/FactuDesk.Escritorio/Recursos/factudesk.ico", "--shortcuts", "StartMenuRoot", "--runtime", "win-x64", "--delta", "None", "--noPortable", "--outputDir", destino]);
Directory.Delete(compilado, recursive: true);

var instalador = Path.Combine(destino, "FactuDeskEnlace-win-Setup.exe");
using var lectura = File.OpenRead(instalador);
var suma = Convert.ToHexStringLower(SHA256.HashData(lectura));
File.WriteAllText(Path.Combine(destino, "LEEME.txt"), $"""
    FactuDesk Enlace {version}
    Código: {Salida("git", "rev-parse", "HEAD")}{(Salida("git", "status", "--porcelain").Length > 0 ? " (con cambios sin confirmar)" : "")}
    SHA-256 del instalador: {suma}

    Instalar: doble clic en {Path.GetFileName(instalador)}. Al terminar se abre solo y te lleva de la mano.
    Actualizar: lo mismo, con el instalador nuevo. Lo que recuerda el Enlace está en otra carpeta y no se toca.

    No publiques estos archivos.
    """);
Console.WriteLine($"\nListo: {instalador}\n{new FileInfo(instalador).Length / 1_048_576} MB · SHA-256 {suma}");
return 0;

string? Opcion(string nombre) => Array.IndexOf(args, nombre) is >= 0 and var i && i + 1 < args.Length ? args[i + 1] : null;

int Fallar(string motivo)
{
    Console.Error.WriteLine(motivo);
    return 1;
}

void Hacer(string que, string programa, params string[] argumentos)
{
    Console.WriteLine($"── {que}");
    using var p = Process.Start(new ProcessStartInfo(programa, argumentos) { WorkingDirectory = raiz })!;
    p.WaitForExit();
    if (p.ExitCode != 0) throw new InvalidOperationException($"{que}: ha fallado con el código {p.ExitCode}.");
}

string Salida(string programa, params string[] argumentos)
{
    using var p = Process.Start(new ProcessStartInfo(programa, argumentos) { WorkingDirectory = raiz, RedirectStandardOutput = true })!;
    var texto = p.StandardOutput.ReadToEnd().Trim();
    p.WaitForExit();
    return texto;
}

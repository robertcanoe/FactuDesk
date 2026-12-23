#!/usr/bin/env dotnet
#:property PublishAot=false
#:property TreatWarningsAsErrors=false
#:property RestorePackagesWithLockFile=false
#:property RuntimeIdentifiers=
#:package System.Security.Cryptography.ProtectedData

// Crea el instalador de FactuDesk para Windows. Se ejecuta desde la carpeta del repositorio:
//
//   dotnet run herramientas/publicar.cs -- pruebas          Edición de pruebas: habla con el entorno de pruebas de la AEAT
//   dotnet run herramientas/publicar.cs -- produccion       Edición real: exige productor.props
//
// Opciones: --version 1.0.1   --sin-pruebas   --sin-firma   --destino carpeta
//
// Los instaladores no se suben a internet: el repositorio es público y el programa es para uso propio (docs/INSTALACION.md).

using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

var edicion = args.FirstOrDefault() ?? "";
if (edicion is not ("pruebas" or "produccion")) return Fallar("Di qué edición quieres: pruebas o produccion.");
var esReal = edicion == "produccion";
var raiz = Environment.CurrentDirectory;
if (!File.Exists(Path.Combine(raiz, "FactuDesk.slnx"))) return Fallar("Ejecútalo desde la carpeta del repositorio.");
var version = Opcion("--version") ?? Regex.Match(File.ReadAllText(Path.Combine(raiz, "Directory.Build.props")), "<Version>(.+?)</Version>").Groups[1].Value;
if (!Regex.IsMatch(version, @"^\d+\.\d+\.\d+$")) return Fallar($"«{version}» no es una versión como 1.0.0.");
if (esReal && !File.Exists(Path.Combine(raiz, "productor.props"))) return Fallar("Falta productor.props con tus datos. Copia productor.ejemplo.props y rellénalo.");

var (paquete, titulo) = esReal ? ("FactuDesk", "FactuDesk") : ("FactuDeskPruebas", "FactuDesk (pruebas)");
var destino = Path.GetFullPath(Opcion("--destino") ?? Path.Combine(raiz, "publicado", edicion));
var compilado = Path.Combine(destino, "programa");
var indice = Path.Combine(destino, "releases.win.json");
Directory.CreateDirectory(destino);

var cambios = Salida("git", "status", "--porcelain");
if (esReal && cambios.Length > 0) return Fallar("Hay cambios sin confirmar en git. La versión que firmas en la declaración responsable tiene que poder recuperarse: confírmalos antes.");

if (!args.Contains("--sin-pruebas")) Hacer("Pruebas", "dotnet", "test", "--solution", "FactuDesk.slnx", "-c", "Release");

using var clave = args.Contains("--sin-firma") ? null : ClaveDePublicacion();
if (Directory.Exists(compilado)) Directory.Delete(compilado, recursive: true);
Hacer("Compilar", "dotnet", "publish", "src/FactuDesk.Escritorio", "-c", "Release", "-r", "win-x64", "-o", compilado, $"-p:EntornoAeat={(esReal ? "Produccion" : "Pruebas")}", $"-p:Version={version}",
    $"-p:ClavePublicacion={(clave is null ? "" : Convert.ToBase64String(clave.ExportSubjectPublicKeyInfo()))}");

Hacer("Preparar el empaquetador", "dotnet", "tool", "restore");
string[] cruzado = OperatingSystem.IsWindows() ? [] : ["[win]"];
Hacer("Empaquetar", "dotnet", ["vpk", .. cruzado, "pack", "--packId", paquete, "--packVersion", version, "--packDir", compilado, "--mainExe", "FactuDesk.exe", "--packTitle", titulo, "--packAuthors", "FactuDesk",
    "--icon", "src/FactuDesk.Escritorio/Recursos/factudesk.ico", "--shortcuts", "Desktop,StartMenuRoot", "--runtime", "win-x64", "--delta", "None", "--noPortable", "--outputDir", destino]);
Directory.Delete(compilado, recursive: true);

if (clave is not null) File.WriteAllText(indice + ".firma", Convert.ToBase64String(clave.SignData(File.ReadAllBytes(indice), HashAlgorithmName.SHA256)));

var instalador = Path.Combine(destino, $"{paquete}-win-Setup.exe");
using var lectura = File.OpenRead(instalador);
var suma = Convert.ToHexStringLower(SHA256.HashData(lectura));
File.WriteAllText(Path.Combine(destino, "LEEME.txt"), $"""
    {titulo} {version}
    Código: {Salida("git", "rev-parse", "HEAD")}{(cambios.Length > 0 ? " (con cambios sin confirmar)" : "")}
    SHA-256 del instalador: {suma}

    Instalar: cierra el programa si está abierto y haz doble clic en {Path.GetFileName(instalador)}.
    Actualizar desde el programa: Configuración, Ayuda y versión, «Instalar una versión nueva…», y elige esta carpeta.
    Los datos están en otra carpeta: instalar, actualizar y desinstalar no los tocan.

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

// La clave con la que se firman las versiones. Se crea la primera vez y se queda en este ordenador, protegida por Windows. Si se pierde no pasa
// nada grave: la versión siguiente se instala con su instalador en lugar de hacerlo desde el programa.
static ECDsa ClaveDePublicacion()
{
    var ruta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create), "FactuDesk publicación", "clave.dat");
    var clave = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    if (File.Exists(ruta))
    {
        var guardada = File.ReadAllBytes(ruta);
        clave.ImportPkcs8PrivateKey(OperatingSystem.IsWindows() ? ProtectedData.Unprotect(guardada, null, DataProtectionScope.CurrentUser) : guardada, out _);
        return clave;
    }

    Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
    var nueva = clave.ExportPkcs8PrivateKey();
    File.WriteAllBytes(ruta, OperatingSystem.IsWindows() ? ProtectedData.Protect(nueva, null, DataProtectionScope.CurrentUser) : nueva);
    if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(ruta, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    Console.WriteLine($"Clave de publicación nueva en {ruta}");
    return clave;
}

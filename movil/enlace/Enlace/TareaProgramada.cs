using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security;
using System.Text;
using Velopack;

namespace FactuDesk.Enlace;

/// <summary>Que se sincronice solo, sin tener que acordarse.</summary>
public interface ITareaProgramada
{
    bool Esta(string edicion);
    void Poner(string edicion);

    /// <summary>Si no estaba, no hace nada.</summary>
    void Quitar(string edicion);
}

/// <summary>
/// Una tarea del Programador de Windows, cada quince minutos. Corre con la sesión del usuario, que es la que puede abrir la clave de sus datos,
/// y sin contraseña ni permisos de administrador.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class TareaDeWindows(string programa) : ITareaProgramada
{
    /// <summary>Las tareas son de todo el ordenador: cada cuenta de Windows tiene la suya.</summary>
    public static string Nombre(string edicion) => $"FactuDesk Enlace ({edicion}) de {Environment.UserName}";

    public void Poner(string edicion)
    {
        var archivo = Path.GetTempFileName();
        try
        {
            File.WriteAllText(archivo, Xml(edicion), Encoding.Unicode);
            Ejecutar("/Create", "/TN", Nombre(edicion), "/XML", archivo, "/F");
        }
        finally
        {
            File.Delete(archivo);
        }
    }

    /// <summary>
    /// Si es el instalador quien ha abierto el programa, le atiende y sale. Quitarlo no puede dejar una tarea que llame a lo que ya no está, y al
    /// poner una versión nueva hay que volver a escribirla, por si ha cambiado.
    /// </summary>
    public void AtenderAlInstalador()
    {
        VelopackApp.Build().OnAfterInstallFastCallback(_ => Reponer()).OnAfterUpdateFastCallback(_ => Reponer()).OnBeforeUninstallFastCallback(_ => QuitarTodas()).Run();

        void Reponer()
        {
            foreach (var edicion in Ordenes.NombresDeEdicion.Where(Esta)) Poner(edicion);
        }

        void QuitarTodas()
        {
            foreach (var edicion in Ordenes.NombresDeEdicion) Quitar(edicion);
        }
    }

    public bool Esta(string edicion) => Lanzar("/Query", "/TN", Nombre(edicion)).Codigo == 0;

    public void Quitar(string edicion)
    {
        if (Esta(edicion)) Ejecutar("/Delete", "/TN", Nombre(edicion), "/F");
    }

    // «conhost --headless» lo ejecuta sin que aparezca una ventana negra cada cuarto de hora
    private string Xml(string edicion) => $"""
        <?xml version="1.0" encoding="UTF-16"?>
        <Task version="1.4" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
          <RegistrationInfo><Description>Lleva los cobros del móvil a FactuDesk y publica tus facturas, cifradas, para verlas en él.</Description></RegistrationInfo>
          <Triggers>
            <LogonTrigger><UserId>{SecurityElement.Escape(Environment.UserDomainName + "\\" + Environment.UserName)}</UserId><Delay>PT1M</Delay><Repetition><Interval>PT15M</Interval></Repetition></LogonTrigger>
            <TimeTrigger><StartBoundary>{DateTime.Now.AddMinutes(1):yyyy-MM-ddTHH:mm:ss}</StartBoundary><Repetition><Interval>PT15M</Interval></Repetition></TimeTrigger>
          </Triggers>
          <Principals><Principal id="Usuario"><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>
          <Settings>
            <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
            <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
            <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
            <StartWhenAvailable>true</StartWhenAvailable>
            <RunOnlyIfNetworkAvailable>true</RunOnlyIfNetworkAvailable>
            <ExecutionTimeLimit>PT10M</ExecutionTimeLimit>
          </Settings>
          <Actions Context="Usuario">
            <Exec><Command>%SystemRoot%\System32\conhost.exe</Command><Arguments>--headless "{SecurityElement.Escape(programa)}" sincronizar --edicion {edicion} --solo</Arguments></Exec>
          </Actions>
        </Task>
        """;

    private static void Ejecutar(params string[] argumentos)
    {
        if (Lanzar(argumentos) is { Codigo: not 0 } r) throw new EnlaceException($"Windows no ha dejado cambiar la tarea programada. Ha dicho: {r.Texto}");
    }

    private static (int Codigo, string Texto) Lanzar(params string[] argumentos)
    {
        using var p = Process.Start(new ProcessStartInfo("schtasks.exe", argumentos) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true })!;
        var texto = new StringBuilder();
        p.OutputDataReceived += (_, _) => { };
        p.ErrorDataReceived += (_, e) => texto.Append(e.Data);
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
        p.WaitForExit();
        return (p.ExitCode, texto.ToString().Trim());
    }
}

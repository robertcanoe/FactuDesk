# El día del ordenador nuevo, en un Windows de verdad y con datos inventados: instala el Enlace, lo conecta con el asistente, le pone encima una versión
# nueva con un cobro del móvil a medio camino, lo quita y lo vuelve a poner. Es para la integración continua: usa la carpeta de datos del usuario.
#
#   -Uno, -Dos   Carpetas con el instalador de dos versiones seguidas
#   -FactuDesk   El FactuDesk.exe congelado, compilado
#   -Movil       El programa de pruebas del Enlace, que hace de móvil
#   -Registro    Escribe también las capturas en el registro, en base 64, para poder verlas sin descargar nada
param([Parameter(Mandatory)] [string] $Uno, [Parameter(Mandatory)] [string] $Dos, [Parameter(Mandatory)] [string] $FactuDesk, [Parameter(Mandatory)] [string] $Movil, [Parameter(Mandatory)] [string] $Trabajo, [switch] $Registro)
$ErrorActionPreference = 'Stop'
$raiz = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$programa = Join-Path $env:LOCALAPPDATA 'FactuDeskEnlace'
$exe = Join-Path $programa 'current\FactuDeskEnlace.exe'
$recuerdo = Join-Path $env:LOCALAPPDATA 'FactuDeskEnlaceDatos'
$datos = Join-Path $env:LOCALAPPDATA 'FactuDeskPruebasDatos'
$tarea = "FactuDesk Enlace (pruebas) de $env:USERNAME"
$direccion = 'http://127.0.0.1:18080'
foreach ($c in $programa, $recuerdo, $datos) { if (Test-Path $c) { throw "En este ordenador ya existe ${c}: no se va a tocar." } }
New-Item -ItemType Directory -Force $Trabajo, (Join-Path $Trabajo 'capturas') | Out-Null

function Comprobar([string] $que, [bool] $bien) {
    if (-not $bien) { throw "MAL: $que" }
    Write-Host "bien: $que"
}

function Esperar([string] $que, [scriptblock] $condicion, [int] $segundos = 90) {
    $fin = (Get-Date).AddSeconds($segundos)
    while (-not (& $condicion)) {
        if ((Get-Date) -gt $fin) { throw "MAL: no ha llegado a ocurrir: $que" }
        Start-Sleep -Milliseconds 300
    }
    Write-Host "bien: $que"
}

function Ordenar([string[]] $orden, [string] $entrada = '') {
    $salida = ($entrada | & $exe @orden | Out-String)
    Write-Host ($salida -replace '(?m)^', '    | ')
    return @{ Codigo = $LASTEXITCODE; Texto = $salida }
}

function EnServidor([string] $sql) { node -e "const {DatabaseSync}=require('node:sqlite');const b=new DatabaseSync(process.argv[1]);b.exec('PRAGMA busy_timeout=5000');console.log(JSON.stringify(b.prepare(process.argv[2]).all()))" $env:DATOS $sql }

function Fotografiar([string] $nombre) {
    Add-Type -AssemblyName System.Drawing, System.Windows.Forms
    $pantalla = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $imagen = [System.Drawing.Bitmap]::new($pantalla.Width, $pantalla.Height)
    [System.Drawing.Graphics]::FromImage($imagen).CopyFromScreen($pantalla.Location, [System.Drawing.Point]::Empty, $pantalla.Size)
    $imagen.Save($nombre)
    if ($Registro -and $nombre -like '*\capturas\*') {
        $m = [IO.MemoryStream]::new()
        $imagen.Save($m, [System.Drawing.Imaging.ImageFormat]::Png)
        $texto = [Convert]::ToBase64String($m.ToArray())
        $titulo = Split-Path $nombre -LeafBase
        Write-Host "::group::captura $titulo"
        for ($i = 0; $i -lt $texto.Length; $i += 4000) { Write-Host "captura-$titulo $($texto.Substring($i, [Math]::Min(4000, $texto.Length - $i)))" }
        Write-Host '::endgroup::'
    }

    $imagen.Dispose()
}

# Como en el panel de Cloudflare: el mismo servidor, con otra clave
$script:servidor = $null
function PonerClave([string] $clave) {
    if ($script:servidor) { Stop-Process $script:servidor; $script:servidor.WaitForExit() }
    $env:CLAVE_INSTALACION = $clave
    $env:DATOS = Join-Path $Trabajo 'buzon.db'
    $env:PUERTO = '18080'
    $script:servidor = Start-Process node (Join-Path $raiz 'movil/servidor/src/node.ts') -PassThru -NoNewWindow
    Esperar 'el servidor contesta' { try { (Invoke-RestMethod "$direccion/v1/estado").api -eq 1 } catch { $false } } 30
}

function Instalar([string] $carpeta, [string] $version) {
    $p = Start-Process (Join-Path $carpeta 'FactuDeskEnlace-win-Setup.exe') '--silent' -PassThru -Wait
    Comprobar "el instalador termina bien ($($p.ExitCode))" ($p.ExitCode -eq 0)
    Esperar "está instalada la $version" { (Test-Path $exe) -and (Get-Item $exe).VersionInfo.FileVersion -like "$version*" } 30
}

function ConSuTarea { $null -ne (Get-ScheduledTask -TaskName $tarea -ErrorAction SilentlyContinue) }

function ComprobarTarea {
    $t = Get-ScheduledTask -TaskName $tarea
    Comprobar 'la tarea es del usuario y sin privilegios' ("$($t.Principal.RunLevel)" -eq 'Limited' -and "$($t.Principal.LogonType)" -eq 'Interactive')
    Comprobar 'y llama a lo instalado' ($t.Actions[0].Arguments -like "*`"$exe`" sincronizar --edicion pruebas --solo")
    EnServidor "DELETE FROM paquete WHERE nombre = 'clientes'" | Out-Null
    Start-ScheduledTask -TaskName $tarea
    Esperar 'la tarea vuelve a publicar sola lo que falta' { (EnServidor "SELECT count(*) AS n FROM paquete WHERE nombre = 'clientes'") -match '"n":1' } 60
    Esperar 'y termina bien' { (Get-ScheduledTask -TaskName $tarea).State -eq 'Ready' -and (Get-ScheduledTaskInfo -TaskName $tarea).LastTaskResult -eq 0 } 30
}

$versionUno, $versionDos = $Uno, $Dos | ForEach-Object { if ((Get-Content (Join-Path $_ 'LEEME.txt') -Raw) -match 'Enlace (\d+\.\d+\.\d+)') { $Matches[1] } }
$instalador = Join-Path $Uno 'FactuDeskEnlace-win-Setup.exe'
Write-Host "── El instalador, de la $versionUno a la $versionDos"
Write-Host "SHA-256: $((Get-FileHash $instalador).Hash.ToLowerInvariant()) · $([int]((Get-Item $instalador).Length / 1MB)) MB · firma digital: $((Get-AuthenticodeSignature $instalador).Status)"
$defensa = Join-Path $env:ProgramFiles 'Windows Defender\MpCmdRun.exe'
if (Test-Path $defensa) {
    try {
        & $defensa -Scan -ScanType 3 -File $instalador -DisableRemediation | Select-Object -Last 3 | ForEach-Object { Write-Host "  $_" }
        Write-Host "Windows Defender: código $LASTEXITCODE (0 es que no encuentra nada)"
    }
    catch { Write-Host "Windows Defender no ha podido mirarlo: $_" } # En estas máquinas puede estar apagado
}

try {
    PonerClave ([Guid]::NewGuid().ToString('N') * 2) # La que hay puesta no la conoce nadie, como en la cuenta de verdad

    Write-Host '── Instalar'
    Instalar $Uno $versionUno
    Comprobar 'está en el menú Inicio' (Test-Path (Join-Path ([Environment]::GetFolderPath('Programs')) 'FactuDesk Enlace.lnk'))
    Comprobar 'aparece en Aplicaciones instaladas' ($null -ne (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*' | Where-Object DisplayName -like 'FactuDesk Enlace*'))
    Comprobar 'lleva las licencias' ((Test-Path (Join-Path $programa 'current\LICENCIAS.txt')) -and (Test-Path (Join-Path $programa 'current\LICENCIAS-dotnet.txt')))
    Comprobar 'sin FactuDesk, lo dice' ((Ordenar @('sincronizar')).Texto -match 'No hay datos de FactuDesk')
    Comprobar 'todavía no hay ninguna tarea' (-not (ConSuTarea))

    Write-Host '── FactuDesk 1.0 crea unos datos inventados'
    $p = Start-Process $FactuDesk "--autoprueba `"$(Join-Path $Trabajo 'autoprueba')`"" -PassThru -Wait
    Comprobar "ha emitido una factura ($($p.ExitCode))" ($p.ExitCode -eq 0)
    Copy-Item (Join-Path $Trabajo 'autoprueba\datos') $datos -Recurse
    $suma = (Get-FileHash (Join-Path $datos 'facturacion.db')).Hash

    $codigo = Join-Path $Trabajo 'codigo.txt'
    if ($env:RUNNER_ARCH -eq 'ARM64') {
        Write-Host '── Conectar, con las órdenes: en esta máquina, la bienvenida de Windows tapa la pantalla'
        $clave = [Guid]::NewGuid().ToString('N')
        PonerClave $clave
        Comprobar 'se activa y publica' ((Ordenar @('activar', "$direccion/") $clave).Texto -match 'Publicado: 3 listas y 1 PDF')
        Comprobar 'se programa' ((Ordenar @('programar')).Codigo -eq 0)
        $asistente = Start-Process $exe 'emparejar --texto' -PassThru -NoNewWindow -RedirectStandardOutput (Join-Path $Trabajo 'emparejar.txt')
        Esperar 'da el código' { (Get-Content (Join-Path $Trabajo 'emparejar.txt') -Raw -ErrorAction SilentlyContinue) -match '(FACTUDESK1;\S+)' } 60
        (Get-Content (Join-Path $Trabajo 'emparejar.txt') -Raw) -match '(FACTUDESK1;\S+)' | Out-Null
        Set-Content $codigo $Matches[1] -NoNewline
    }
    else {
        Write-Host '── Conectar, con el asistente y el teclado, como lo hará el usuario'
        Add-Type -AssemblyName System.Windows.Forms
        $asistente = Start-Process $exe -PassThru
        function Teclear([string] $teclas, [int] $pausa = 1500) {
            (New-Object -ComObject WScript.Shell).AppActivate($asistente.Id) | Out-Null
            Start-Sleep -Milliseconds 700
            [System.Windows.Forms.SendKeys]::SendWait($teclas)
            Start-Sleep -Milliseconds $pausa
        }

        Start-Sleep -Seconds 4
        Fotografiar (Join-Path $Trabajo 'capturas\1-direccion.png')
        Teclear "$direccion{ENTER}" 3000
        Fotografiar (Join-Path $Trabajo 'capturas\2-clave.png')
        Teclear '{ENTER}' 6000
        Get-Process msedge, chrome, firefox -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue # El panel de Cloudflare, que se ha abierto delante
        Start-Sleep -Seconds 1
        $clave = [System.Windows.Forms.Clipboard]::GetText()
        Comprobar 'ha dejado copiada una clave de 256 bits' ($clave -cmatch '^[A-Za-z0-9_-]{43}$')
        Teclear '{ENTER}' 4000
        Comprobar 'mientras no esté puesta en el servidor, no se activa' (-not (Test-Path (Join-Path $recuerdo 'pruebas\estado.dat')))
        PonerClave $clave
        Teclear '{ENTER}' 1000
        Esperar 'se activa, publica y se programa' { (Test-Path (Join-Path $recuerdo 'pruebas\estado.dat')) -and (EnServidor 'SELECT count(*) AS n FROM paquete') -match '"n":4' -and (ConSuTarea) } 60
        Start-Sleep -Seconds 2
        Fotografiar (Join-Path $Trabajo 'capturas\3-movil.png')
        Teclear '{ENTER}' 5000
        Fotografiar (Join-Path $Trabajo 'pantalla.png') # Lleva el código a la vista. No se guarda: es de usar y tirar, pero así no hay que acordarse
    }

    Comprobar 'no ha cambiado la base de datos de FactuDesk' ((Get-FileHash (Join-Path $datos 'facturacion.db')).Hash -eq $suma)
    $guardado = [Text.Encoding]::Latin1.GetString([IO.File]::ReadAllBytes((Join-Path $recuerdo 'pruebas\estado.dat')))
    Comprobar 'lo que recuerda el Enlace está cifrado por Windows' ($guardado -notmatch 'servidor|127\.0\.0\.1|credencial')

    Write-Host '── El móvil lee el código, se conecta y apunta un cobro'
    $env:TRABAJO = $Trabajo
    $telefono = Start-Process $Movil '-explicit on -method "*Se_conecta_apunta_un_cobro_y_espera_la_respuesta" -noColor' -PassThru -NoNewWindow -RedirectStandardOutput (Join-Path $Trabajo 'movil.txt')
    $telefono.Handle | Out-Null # Sin esto, PowerShell no recuerda con qué código termina
    Esperar 'el cobro está en el servidor' { if ($telefono.HasExited) { Get-Content (Join-Path $Trabajo 'movil.txt') | Write-Host; throw 'MAL: el móvil no ha podido' }; Test-Path (Join-Path $Trabajo 'enviado.txt') } 90
    Start-Sleep -Seconds 3
    if ($env:RUNNER_ARCH -ne 'ARM64') { Fotografiar (Join-Path $Trabajo 'capturas\4-conectado.png') }
    Comprobar 'con la ventana del Enlace abierta' ($env:RUNNER_ARCH -eq 'ARM64' -or -not $asistente.HasExited)

    Write-Host "── Se instala encima la $versionDos, con ese cobro a medio camino"
    $antes = (Get-FileHash (Join-Path $recuerdo 'pruebas\estado.dat')).Hash
    Instalar $Dos $versionDos
    Comprobar 'lo que recordaba sigue igual' ((Get-FileHash (Join-Path $recuerdo 'pruebas\estado.dat')).Hash -eq $antes)
    Comprobar 'la tarea sigue puesta' (ConSuTarea)
    # Si la tarea se ha adelantado, ya lo ha recogido ella. Que está en FactuDesk, y una sola vez, lo dice después el móvil
    Comprobar 'la versión nueva se entiende con el servidor' ((Ordenar @('sincronizar')).Texto -match '1 orden nueva del móvil|Todo al día')
    Comprobar 'y el móvil sigue conectado' ((Ordenar @('estado')).Texto -match 'Samsung de Ana')
    Esperar 'el móvil ve el cobro apuntado, una sola vez' { $telefono.HasExited } 60
    Get-Content (Join-Path $Trabajo 'movil.txt') | Select-Object -Last 4 | Write-Host
    Comprobar "la prueba del móvil termina bien ($($telefono.ExitCode))" ($telefono.ExitCode -eq 0)
    ComprobarTarea

    Write-Host '── Desinstalar, como lo hace Windows'
    $quitar = (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*' | Where-Object DisplayName -like 'FactuDesk Enlace*').QuietUninstallString
    if ($quitar -notmatch '^"(.+?)"\s*(.*)$') { throw "MAL: no se entiende la orden para desinstalar: $quitar" }
    Start-Process $Matches[1] $Matches[2] -PassThru -Wait | Out-Null
    Esperar 'el programa desaparece' { -not (Test-Path $exe) } 60
    Comprobar 'y su tarea también: no se queda llamando a lo que ya no está' (-not (ConSuTarea))
    Comprobar 'lo que recuerda sigue ahí' ((Test-Path (Join-Path $recuerdo 'pruebas\estado.dat')))
    Comprobar 'y FactuDesk, con sus datos' (Test-Path (Join-Path $datos 'facturacion.db'))

    Write-Host '── Volver a instalarlo'
    Instalar $Dos $versionDos
    $r = Ordenar @('estado')
    Comprobar 'recuerda el servidor y el móvil, y avisa de que no se está poniendo al día solo' ($r.Texto -match 'Samsung de Ana' -and $r.Texto -match 'ATENCIÓN: no se está poniendo al día solo')
    Comprobar 'basta con volver a programarlo' ((Ordenar @('programar')).Codigo -eq 0)
    ComprobarTarea
    Comprobar 'no se repite ningún cobro' ((Ordenar @('sincronizar')).Texto -match 'Todo al día')
    Comprobar 'se borra lo publicado' ((Ordenar @('borrar-nube') 's').Codigo -eq 0 -and (EnServidor 'SELECT count(*) AS n FROM paquete') -match '"n":0' -and -not (ConSuTarea))

    # En el ordenador del usuario el programa no tendrá permisos de administrador, y aquí sí los tiene. Hay cosas del programador de tareas que sin ellos
    # no se pueden hacer: se repite lo que las usa con una cuenta que no los tiene. El nombre es a propósito: todo cuelga de C:\Users\Ana Peña Núñez
    Write-Host '── Con una cuenta de Windows sin permisos de administrador, y con espacios, eñes y tildes en el nombre'
    $otro = 'Ana Peña Núñez'
    $publica = 'C:\Users\Public\EnlaceSinPermisos'
    New-Item -ItemType Directory -Force $publica | Out-Null
    icacls $publica /grant '*S-1-5-32-545:(OI)(CI)M' | Out-Null
    Copy-Item $instalador $publica
    Copy-Item (Split-Path $FactuDesk) (Join-Path $publica 'factudesk') -Recurse
    $secreto = [Guid]::NewGuid().ToString('N').Substring(0, 10) + 'aA1!'
    net user $otro $secreto /add | Out-Null
    $contrasena = ConvertTo-SecureString $secreto -AsPlainText -Force
    $guion = Join-Path $publica 'guion.ps1'
    Set-Content $guion -Encoding utf8BOM @'
param([string] $Publica, [string] $Direccion, [string] $Clave)
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$ErrorActionPreference = 'Stop'
trap { "$_"; "$($_.InvocationInfo.PositionMessage)"; exit 1 } # Si no, el motivo no llega a «salida.txt»
function Comprobar([string] $que, [bool] $bien) { if (-not $bien) { throw "MAL: $que" }; "bien: $que" }
$soy = [Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()
Comprobar "la cuenta de $env:LOCALAPPDATA no es administradora" ($env:LOCALAPPDATA -match 'Ana Peña Núñez' -and -not $soy.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator))
$p = Start-Process "$Publica\FactuDeskEnlace-win-Setup.exe" '--silent' -PassThru -Wait
Comprobar "se instala ($($p.ExitCode))" ($p.ExitCode -eq 0)
$p = Start-Process "$Publica\factudesk\FactuDesk.exe" "--autoprueba `"$Publica\a`"" -PassThru -Wait
Comprobar "FactuDesk crea sus datos ($($p.ExitCode))" ($p.ExitCode -eq 0)
Copy-Item "$Publica\a\datos" "$env:LOCALAPPDATA\FactuDeskPruebasDatos" -Recurse
$exe = "$env:LOCALAPPDATA\FactuDeskEnlace\current\FactuDeskEnlace.exe"
$t = $Clave | & $exe activar "$Direccion/" | Out-String; $t
Comprobar 'se activa y publica' ($t -match 'Publicado: 3 listas y 1 PDF')
$t = & $exe programar | Out-String; $t
Comprobar 'se programa sin ser administrador' ($LASTEXITCODE -eq 0)
Comprobar 'y consta' ((& $exe estado | Out-String) -match 'Se pone al día solo')
Comprobar 'la segunda vez no hay nada que publicar' ((& $exe sincronizar | Out-String) -match 'Todo al día')
# Windows solo la lanza con la sesión abierta, y esta cuenta no la tiene: se ejecuta a mano, tal como está escrita
$tareas = New-Object -ComObject Schedule.Service
$tareas.Connect()
$hace = ([xml] $tareas.GetFolder('\').GetTask("FactuDesk Enlace (pruebas) de $env:USERNAME").Xml).Task.Actions.Exec
"$($hace.Command) $($hace.Arguments)"
$recuerdo = "$env:LOCALAPPDATA\FactuDeskEnlaceDatos\pruebas\estado.dat" # Lo escribe en cada pasada
$antes = (Get-Item $recuerdo).LastWriteTimeUtc
$p = Start-Process ([Environment]::ExpandEnvironmentVariables($hace.Command)) $hace.Arguments -PassThru -Wait
Comprobar "lo que hace la tarea funciona ($($p.ExitCode))" ((Get-Item $recuerdo).LastWriteTimeUtc -gt $antes)
Comprobar 'se desprograma' ((& $exe desprogramar | Out-String) -match 'Ya no se sincroniza solo')
& $exe programar | Out-Null
$q = (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*' | Where-Object DisplayName -like 'FactuDesk Enlace*').QuietUninstallString
if ($q -notmatch '^"(.+?)"\s*(.*)$') { throw "MAL: $q" }
Start-Process $Matches[1] $Matches[2] -PassThru -Wait | Out-Null
Start-Sleep -Seconds 5
Comprobar 'se desinstala' (-not (Test-Path $exe))
cmd.exe /c "schtasks /Query /TN `"FactuDesk Enlace (pruebas) de $env:USERNAME`" >nul 2>&1" # Sin cmd, PowerShell 5 toma por un fallo suyo que schtasks diga que no está
Comprobar 'y se lleva su tarea' ($LASTEXITCODE -ne 0)
'CORRECTO'
'@
    $clave = [Guid]::NewGuid().ToString('N')
    PonerClave $clave
    $i = [Diagnostics.ProcessStartInfo]::new('powershell.exe', "-NoProfile -ExecutionPolicy Bypass -Command `"& '$guion' -Publica '$publica' -Direccion '$direccion' -Clave '$clave' *> '$publica\salida.txt'`"")
    $i.UserName, $i.Domain, $i.Password, $i.LoadUserProfile, $i.UseShellExecute, $i.WorkingDirectory = $otro, $env:COMPUTERNAME, $contrasena, $true, $false, $publica
    $p = [Diagnostics.Process]::Start($i)
    if (-not $p.WaitForExit(240000)) { $p.Kill($true) }
    $salida = Get-Content (Join-Path $publica 'salida.txt') -Raw
    Write-Host ($salida -replace '(?m)^', '    | ')
    Comprobar 'todo funciona también sin permisos de administrador' ($salida -match '(?m)^CORRECTO')
}
finally {
    if ($script:servidor) { Stop-Process $script:servidor -ErrorAction SilentlyContinue }
    Get-ScheduledTask -TaskName $tarea -ErrorAction SilentlyContinue | Unregister-ScheduledTask -Confirm:$false
    Get-ChildItem $recuerdo -Recurse -Filter '*.log' -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "── $($_.Name)"; Get-Content $_.FullName }
    Get-ChildItem (Join-Path $env:LOCALAPPDATA 'velopack') -Filter '*.log' -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "── $($_.Name)"; Get-Content $_.FullName -Tail 40 }
    Remove-Item (Join-Path $Trabajo 'pantalla.png') -ErrorAction SilentlyContinue
}

Write-Host 'CORRECTO'

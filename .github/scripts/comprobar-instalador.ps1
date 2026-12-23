# Instala, comprueba, actualiza y desinstala FactuDesk en un Windows de verdad, con datos inventados.
# Con -Registro escribe también las capturas en el registro, en base 64, para poder verlas sin descargar nada.
param([Parameter(Mandatory)] [string] $Uno, [Parameter(Mandatory)] [string] $Dos, [Parameter(Mandatory)] [string] $Trabajo, [switch] $Registro)
$ErrorActionPreference = 'Stop'
$programa = Join-Path $env:LOCALAPPDATA 'FactuDeskPruebas'
$datos = Join-Path $env:LOCALAPPDATA 'FactuDeskPruebasDatos'
$exe = Join-Path $programa 'current\FactuDesk.exe'
$marca = Join-Path $programa 'instalacion.id'
New-Item -ItemType Directory -Force $Trabajo | Out-Null

function Comprobar([string] $que, [bool] $bien) {
    if (-not $bien) { throw "MAL: $que" }
    Write-Host "bien: $que"
}

function Esperar([string] $que, [scriptblock] $condicion, [int] $segundos = 120) {
    $fin = (Get-Date).AddSeconds($segundos)
    while (-not (& $condicion)) {
        if ((Get-Date) -gt $fin) { throw "MAL: no ha llegado a ocurrir: $que" }
        Start-Sleep -Milliseconds 300
    }
    Write-Host "bien: $que"
}

function Capturar([string] $nombre) {
    Add-Type -AssemblyName System.Drawing, System.Windows.Forms
    $pantalla = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $imagen = [System.Drawing.Bitmap]::new($pantalla.Width, $pantalla.Height)
    [System.Drawing.Graphics]::FromImage($imagen).CopyFromScreen($pantalla.Location, [System.Drawing.Point]::Empty, $pantalla.Size)
    New-Item -ItemType Directory -Force (Join-Path $Trabajo 'capturas') | Out-Null
    $imagen.Save((Join-Path $Trabajo "capturas\$nombre.png"))
    if (-not $Registro) { return }
    $m = [IO.MemoryStream]::new()
    $jpeg = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
    $calidad = [System.Drawing.Imaging.EncoderParameters]::new(1)
    $calidad.Param[0] = [System.Drawing.Imaging.EncoderParameter]::new([System.Drawing.Imaging.Encoder]::Quality, [long] 70)
    $imagen.Save($m, $jpeg, $calidad)
    $texto = [Convert]::ToBase64String($m.ToArray())
    Write-Host "::group::captura $nombre"
    for ($i = 0; $i -lt $texto.Length; $i += 4000) { Write-Host "captura-$nombre $($texto.Substring($i, [Math]::Min(4000, $texto.Length - $i)))" }
    Write-Host '::endgroup::'
}

function Teclear([string] $teclas, [int] $pausa = 900) {
    [System.Windows.Forms.SendKeys]::SendWait($teclas)
    Start-Sleep -Milliseconds $pausa
}

Write-Host '── Instalar'
$administrador = ([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
Write-Host "¿Se ejecuta como administrador? $administrador"
$p = Start-Process (Join-Path $Uno 'FactuDeskPruebas-win-Setup.exe') '--silent' -PassThru -Wait
Comprobar "el instalador termina bien ($($p.ExitCode))" ($p.ExitCode -eq 0)
Comprobar 'el programa está en la carpeta del usuario' (Test-Path $exe)
Comprobar 'tiene acceso directo en el escritorio' (Test-Path (Join-Path ([Environment]::GetFolderPath('Desktop')) 'FactuDesk (pruebas).lnk'))
Comprobar 'tiene acceso directo en el menú Inicio' (Test-Path (Join-Path ([Environment]::GetFolderPath('Programs')) 'FactuDesk (pruebas).lnk'))
Comprobar 'aparece en Aplicaciones instaladas' ($null -ne (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*' | Where-Object DisplayName -like 'FactuDesk (pruebas)*'))
Comprobar 'incluye las licencias' ((Test-Path (Join-Path $programa 'current\LICENCIAS.txt')) -and (Test-Path (Join-Path $programa 'current\LICENCIAS-dotnet.txt')))

Write-Host '── Abrirlo por primera vez'
Get-Process FactuDesk -ErrorAction SilentlyContinue | Stop-Process -Force
$reloj = [Diagnostics.Stopwatch]::StartNew()
$app = Start-Process $exe -PassThru
Esperar 'enseña su ventana' { $app.Refresh(); $app.MainWindowHandle -ne 0 } 60
$arranque = $reloj.ElapsedMilliseconds
Start-Sleep -Seconds 6
$app.Refresh()
Write-Host ("arranque: {0} ms · memoria: {1:N0} MB · título: {2}" -f $arranque, ($app.WorkingSet64 / 1MB), $app.MainWindowTitle)
Capturar 'primera-vez'
Comprobar 'sigue abierto' (-not $app.HasExited)
$otra = Start-Process $exe -PassThru
Esperar 'una segunda ventana no se abre' { $otra.HasExited } 30
$app.CloseMainWindow() | Out-Null
Esperar 'se cierra bien' { $app.HasExited } 30

Write-Host '── Comprobación completa de lo instalado'
$a = Join-Path $Trabajo 'a'
$p = Start-Process $exe "--autoprueba `"$a`"" -PassThru -Wait
Get-Content (Join-Path $a 'autoprueba.txt')
Comprobar 'todo lo instalado funciona' ($p.ExitCode -eq 0)
$antes = Get-Content $marca

Write-Host '── Una factura escrita con el teclado'
if ($env:RUNNER_ARCH -eq 'ARM64') { Write-Host 'omitido: en esta máquina, la bienvenida de Windows tapa el escritorio y se queda con el teclado' }
else {
if (Test-Path $datos) { Remove-Item -Recurse -Force $datos }
Copy-Item -Recurse (Join-Path $a 'datos') $datos
$carpetaFacturas = Join-Path $env:USERPROFILE 'Facturas de prueba'
$app = Start-Process $exe -PassThru
Esperar 'se abre con los datos' { $app.Refresh(); $app.MainWindowHandle -ne 0 } 60
Start-Sleep -Seconds 5
(New-Object -ComObject WScript.Shell).AppActivate($app.Id) | Out-Null
Start-Sleep -Seconds 1
Capturar 'inicio'
Teclear '^n' 2500
Teclear 'cli' 1500
Capturar 'elegir-cliente'
Teclear '{ENTER}' 2500
Teclear 'Trabajo desde el teclado' 800
Teclear '{TAB}2{TAB}{TAB}150' 1500
Capturar 'editor'
Teclear '^{ENTER}' 4000
Capturar 'vista-previa'
Teclear '^{ENTER}' 6000
Capturar 'emitida'
Comprobar 'la factura está emitida y su PDF en la carpeta' (@(Get-ChildItem -Recurse $carpetaFacturas -Filter 'F-*-0002*.pdf' -ErrorAction SilentlyContinue).Count -eq 1)
$app.CloseMainWindow() | Out-Null
Esperar 'se cierra bien' { $app.HasExited } 60
}
New-Item -ItemType Directory -Force $datos | Out-Null
'datos del usuario' | Set-Content (Join-Path $datos 'prueba.txt')

Write-Host '── Actualizar desde el programa'
$b = Join-Path $Trabajo 'b'
Start-Process $exe "--autoprueba `"$b`" `"$Dos`""
$despues = "$b-despues\autoprueba.txt"
Esperar 'se instala la versión nueva y vuelve a abrirse' { (Test-Path $despues) -and ((Get-Content $despues -Raw) -match 'CORRECTO|MAL') } 240
Get-Content $despues
Comprobar 'la versión nueva funciona' ((Get-Content $despues -Raw) -match '1\.0\.1' -and (Get-Content $despues -Raw) -match 'CORRECTO')
Comprobar 'actualizar conserva la marca de instalación' ((Get-Content $marca) -eq $antes)

Write-Host '── Instalar encima con el instalador'
Start-Sleep -Seconds 3
$p = Start-Process (Join-Path $Dos 'FactuDeskPruebas-win-Setup.exe') '--silent' -PassThru -Wait
Comprobar "se puede repetir la instalación ($($p.ExitCode))" ($p.ExitCode -eq 0 -and (Test-Path $exe))
Get-Process FactuDesk -ErrorAction SilentlyContinue | Stop-Process -Force
Write-Host "¿Reinstalar encima conserva la marca? $((Test-Path $marca) -and ((Get-Content $marca) -eq $antes))"

Write-Host '── Desinstalar'
$p = Start-Process (Join-Path $programa 'Update.exe') '--silent uninstall' -PassThru -Wait
Esperar 'el programa y su marca desaparecen' { -not (Test-Path $exe) -and -not (Test-Path $marca) } 60
Comprobar 'el acceso directo desaparece' (-not (Test-Path (Join-Path ([Environment]::GetFolderPath('Desktop')) 'FactuDesk (pruebas).lnk')))
Comprobar 'los datos del usuario siguen ahí' ((Get-Content (Join-Path $datos 'prueba.txt')) -eq 'datos del usuario')
Remove-Item -Recurse -Force $datos

# Lo normal es usar Windows con una cuenta de administrador, pero no debe hacer falta. Crea una cuenta nueva: solo en una máquina de usar y tirar.
if ($env:CI) {
Write-Host '── Con una cuenta de Windows sin permisos de administrador'
$otro = 'sinpermisos'
$publica = 'C:\Users\Public\FactuDeskSinPermisos'
New-Item -ItemType Directory -Force $publica | Out-Null
icacls $publica /grant '*S-1-5-32-545:(OI)(CI)M' | Out-Null
Copy-Item (Join-Path $Uno 'FactuDeskPruebas-win-Setup.exe') $publica
$texto = [Guid]::NewGuid().ToString('N').Substring(0, 10) + 'aA1!'
net user $otro $texto /add | Out-Null
Comprobar 'la cuenta se crea' ($LASTEXITCODE -eq 0)
$contrasena = ConvertTo-SecureString $texto -AsPlainText -Force

function ComoOtro([string] $programa, [string] $argumentos) {
    $i = [Diagnostics.ProcessStartInfo]::new($programa, $argumentos)
    $i.UserName = $otro
    $i.Domain = $env:COMPUTERNAME
    $i.Password = $contrasena
    $i.LoadUserProfile = $true
    $i.UseShellExecute = $false
    $i.WorkingDirectory = $publica
    $p = [Diagnostics.Process]::Start($i)
    if (-not $p.WaitForExit(240000)) { $p.Kill($true); throw "MAL: no termina: $programa" }
    $p.ExitCode
}

$intento = '-NoProfile -ExecutionPolicy Bypass -Command "try { [IO.File]::WriteAllText(''C:\Program Files\prueba.txt'', ''x''); exit 5 } catch [UnauthorizedAccessException] { exit 7 }"'
Comprobar 'esa cuenta no puede escribir en Archivos de programa' ((ComoOtro 'powershell.exe' $intento) -eq 7)
Comprobar 'el instalador termina bien' ((ComoOtro (Join-Path $publica 'FactuDeskPruebas-win-Setup.exe') '--silent') -eq 0)
Get-Process FactuDesk -ErrorAction SilentlyContinue | Stop-Process -Force
$sid = (Get-CimInstance Win32_UserAccount -Filter "Name='$otro' and LocalAccount=true").SID
$suya = Join-Path (Get-CimInstance Win32_UserProfile -Filter "SID='$sid'").LocalPath 'AppData\Local\FactuDeskPruebas'
Comprobar "el programa está en la carpeta de esa cuenta ($suya)" (Test-Path (Join-Path $suya 'current\FactuDesk.exe'))
$codigo = ComoOtro (Join-Path $suya 'current\FactuDesk.exe') "--autoprueba `"$publica\c`""
Get-Content (Join-Path $publica 'c\autoprueba.txt')
Comprobar 'todo lo instalado funciona también ahí' ($codigo -eq 0)
ComoOtro (Join-Path $suya 'Update.exe') '--silent uninstall' | Out-Null
Esperar 'y se desinstala' { -not (Test-Path (Join-Path $suya 'current\FactuDesk.exe')) } 60
net user $otro /delete | Out-Null
Remove-Item -Recurse -Force $publica
}

Write-Host 'TODO BIEN'

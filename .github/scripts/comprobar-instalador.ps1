# Instala, comprueba, actualiza y desinstala FactuDesk en un Windows de verdad, con datos inventados.
param([Parameter(Mandatory)] [string] $Uno, [Parameter(Mandatory)] [string] $Dos, [Parameter(Mandatory)] [string] $Trabajo)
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
Write-Host 'TODO BIEN'

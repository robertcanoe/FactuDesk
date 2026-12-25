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

# Toda conexión que abra un programa, la deje pasar Windows o no, queda en el registro de seguridad: al final se mira si este ha hablado con alguien
$conexiones = '{0CCE9226-69AE-11D9-BED3-505054503030}' # «Filtering Platform Connection», igual en todos los idiomas
wevtutil sl Security /ms:209715200
auditpol /set /subcategory:$conexiones /success:enable /failure:enable | Out-Null
$comienzo = Get-Date

# Las carpetas del ordenador en las que cualquier cuenta puede dejar algo, como están antes de empezar
function Comunes { @(Get-ChildItem 'C:\ProgramData', 'C:\Users\Public', 'C:\Windows\Temp' -Recurse -Force -File -ErrorAction SilentlyContinue) + @(Get-ChildItem 'C:\' -Force) }
$comunes = [Collections.Generic.HashSet[string]]::new([string[]]@(Comunes | ForEach-Object FullName))

Write-Host '── El instalador'
$instalador = Join-Path $Uno 'FactuDeskPruebas-win-Setup.exe'
Write-Host "SHA-256: $((Get-FileHash $instalador).Hash.ToLowerInvariant()) · versión: $((Get-Item $instalador).VersionInfo.FileVersion) · firma digital: $((Get-AuthenticodeSignature $instalador).Status)"
$defensa = Join-Path $env:ProgramFiles 'Windows Defender\MpCmdRun.exe'
if (Test-Path $defensa) {
    try {
        & $defensa -Scan -ScanType 3 -File $instalador -DisableRemediation | Select-Object -Last 4 | ForEach-Object { Write-Host "  $_" }
        Write-Host "Windows Defender: código $LASTEXITCODE (0 es que no encuentra nada) · definiciones del $((Get-MpComputerStatus).AntivirusSignatureLastUpdated)"
    }
    catch { Write-Host "Windows Defender no ha podido mirarlo: $_" } # En estas máquinas puede estar apagado
}

function Facturar([Diagnostics.Process] $app, [string] $carpetaFacturas) {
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
}

function Cerrar([Diagnostics.Process] $app) {
    $app.CloseMainWindow() | Out-Null
    Esperar 'se cierra bien' { $app.HasExited } 60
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
$firmas = @(Get-ChildItem $programa -Recurse -Include *.exe, *.dll | Get-AuthenticodeSignature)
Write-Host "Archivos por firma digital: $(($firmas | Group-Object Status | ForEach-Object { "$($_.Name) $($_.Count)" }) -join ' · ')"
$raras = @($firmas | Where-Object { "$($_.Status)" -notin 'Valid', 'NotSigned' } | ForEach-Object { "$(Split-Path $_.Path -Leaf) ($($_.Status))" })
Comprobar "los firmados por su fabricante siguen intactos $($raras -join ', ')" ($raras.Count -eq 0)
Write-Host '::group::Suma de cada archivo instalado, para compararlos con los de otro instalador'
Get-ChildItem (Join-Path $programa 'current'), (Join-Path $programa 'Update.exe') -File | ForEach-Object { Write-Host "suma $((Get-FileHash $_.FullName).Hash.ToLowerInvariant()) $($_.Name)" }
$lista = [string[]] @(Get-Content (Join-Path $programa 'current\FactuDesk.deps.json') | ForEach-Object { $_.Trim().TrimEnd(',') }) # El orden y el fin de línea cambian de un sistema a otro
[Array]::Sort($lista, [StringComparer]::Ordinal)
Write-Host "suma $([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($lista -join "`n"))).ToLowerInvariant()) FactuDesk.deps.json ordenado"
$latin = [Text.Encoding]::Latin1
$propios = Get-ChildItem (Join-Path $programa 'current') -Filter 'FactuDesk*.dll' | ForEach-Object { $latin.GetString([IO.File]::ReadAllBytes($_.FullName)) }
if (($propios -join '') -cmatch 'ClavePublicacion.([A-Za-z0-9+/=]{100,})') { Write-Host "clave pública $($Matches[1])" } # Con ella y la misma versión del SDK sale el mismo FactuDesk.dll
Write-Host '::endgroup::'
Comprobar 'lo propio no lleva dentro carpetas, cuentas ni enlaces de quien lo compila' ($propios.Count -eq 5 -and -not ($propios -cmatch 'MPDB|\.pdb|githubusercontent|\\Users\\|/home/'))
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
$app = Start-Process $exe -PassThru
Facturar $app (Join-Path $env:USERPROFILE 'Facturas de prueba')
Cerrar $app
}
New-Item -ItemType Directory -Force $datos | Out-Null
'datos del usuario' | Set-Content (Join-Path $datos 'prueba.txt')

Write-Host '── Actualizar desde el programa'
$b = Join-Path $Trabajo 'b'
Start-Process $exe "--autoprueba `"$b`" `"$Dos`""
$despues = "$b-despues\autoprueba.txt"
Esperar 'se instala la versión nueva y vuelve a abrirse' { (Test-Path $despues) -and ((Get-Content $despues -Raw) -match 'CORRECTO|MAL') } 240
Get-Content $despues
Comprobar 'la versión nueva funciona' ((Get-Content $despues -Raw) -match '9\.9\.9' -and (Get-Content $despues -Raw) -match 'CORRECTO')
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
$entrega = 'C:\FactuDeskPrueba' # Donde dice la guía
New-Item -ItemType Directory -Force $entrega | Out-Null
Copy-Item (Join-Path $Uno 'FactuDeskPruebas-win-Setup.exe') $entrega
$texto = [Guid]::NewGuid().ToString('N').Substring(0, 10) + 'aA1!'
net user $otro $texto /add | Out-Null
Comprobar 'la cuenta se crea' ($LASTEXITCODE -eq 0)
$contrasena = ConvertTo-SecureString $texto -AsPlainText -Force

function AbrirComoOtro([string] $programa, [string] $argumentos) {
    $i = [Diagnostics.ProcessStartInfo]::new($programa, $argumentos)
    $i.UserName = $otro
    $i.Domain = $env:COMPUTERNAME
    $i.Password = $contrasena
    $i.LoadUserProfile = $true
    $i.UseShellExecute = $false
    $i.WorkingDirectory = $publica
    [Diagnostics.Process]::Start($i)
}

function ComoOtro([string] $programa, [string] $argumentos) {
    $p = AbrirComoOtro $programa $argumentos
    if (-not $p.WaitForExit(240000)) { $p.Kill($true); throw "MAL: no termina: $programa" }
    $p.ExitCode
}

function GuionComoOtro([string] $texto) {
    $guion = Join-Path $publica 'guion.ps1'
    Set-Content $guion $texto -Encoding utf8BOM
    ComoOtro 'powershell.exe' "-NoProfile -ExecutionPolicy Bypass -File `"$guion`""
}

# La cuenta está recién creada: lo que aparezca en ella lo ha dejado el programa, o Windows al usarlo
function Archivos { Get-ChildItem $perfil -Recurse -Force -File -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName.Substring($perfil.Length + 1) } }
function Nuevos { Archivos | Where-Object { -not $virgen.Contains($_) } | Sort-Object }
function Ensenar([string] $titulo, [string[]] $rutas) {
    Write-Host "${titulo}: $($rutas.Count) archivos"
    $rutas | Group-Object { ($_ -split '\\' | Select-Object -SkipLast 1 | Select-Object -First 6) -join '\' } | ForEach-Object { Write-Host "    $($_.Count)  $($_.Name)" }
}
$delPrograma = 'factudesk|velopack|squirrel|facturas de prueba'

# Se ejecutan las mismas órdenes que da la documentación, no otras parecidas
$guia = Get-Content (Join-Path $PSScriptRoot '..\..\docs\PRUEBA_AISLADA.md') -Raw
function Orden([string] $marca) {
    if ($guia -notmatch "(?s)<!-- $marca -->\s*``````powershell\s*(.+?)``````") { throw "MAL: la guía no dice cómo $marca" }
    $orden = $Matches[1].Trim()
    Write-Host ($orden -replace '(?m)^', '    ')
    $orden
}

$intento = '-NoProfile -ExecutionPolicy Bypass -Command "try { [IO.File]::WriteAllText(''C:\Program Files\prueba.txt'', ''x''); exit 5 } catch [UnauthorizedAccessException] { exit 7 }"'
Comprobar 'esa cuenta no puede escribir en Archivos de programa' ((ComoOtro 'powershell.exe' $intento) -eq 7)
$sid = (Get-CimInstance Win32_UserAccount -Filter "Name='$otro' and LocalAccount=true").SID
$perfil = (Get-CimInstance Win32_UserProfile -Filter "SID='$sid'").LocalPath
$virgen = [Collections.Generic.HashSet[string]]::new([string[]]@(Archivos))
GuionComoOtro "& {`n$(Orden 'suma')`n} | Out-File '$publica\suma.txt' -Width 200" | Out-Null
$suma = Get-Content (Join-Path $publica 'suma.txt') -Raw
Comprobar 'las órdenes de la guía dan la suma del instalador y dicen que no va firmado' ($suma -match (Get-FileHash $instalador).Hash -and $suma -match 'NotSigned')
Comprobar 'el instalador termina bien' ((ComoOtro (Join-Path $entrega 'FactuDeskPruebas-win-Setup.exe') '--silent') -eq 0)
Get-Process FactuDesk -ErrorAction SilentlyContinue | Stop-Process -Force
$suya = Join-Path $perfil 'AppData\Local\FactuDeskPruebas'
Comprobar "el programa está en la carpeta de esa cuenta ($suya)" (Test-Path (Join-Path $suya 'current\FactuDesk.exe'))
$codigo = ComoOtro (Join-Path $suya 'current\FactuDesk.exe') "--autoprueba `"$publica\c`""
Get-Content (Join-Path $publica 'c\autoprueba.txt')
Comprobar 'todo lo instalado funciona también ahí' ($codigo -eq 0)

Write-Host '── Qué deja en el ordenador, y cómo se borra'
$preparar = @'
$datos = "$env:LOCALAPPDATA\FactuDeskPruebasDatos"
if (Test-Path $datos) { Remove-Item -Recurse -Force $datos }
Copy-Item -Recurse 'CARPETA\c\datos' $datos
'@.Replace('CARPETA', $publica)
Comprobar 'se le ponen datos en su carpeta de siempre' ((GuionComoOtro $preparar) -eq 0)
$app = AbrirComoOtro (Join-Path $suya 'current\FactuDesk.exe') ''
if ($env:RUNNER_ARCH -eq 'ARM64') { Esperar 'se abre con los datos' { $app.Refresh(); $app.MainWindowHandle -ne 0 } 60; Start-Sleep -Seconds 8 }
else { Facturar $app (Join-Path $perfil 'Facturas de prueba') }
Cerrar $app
Ensenar 'Tras usarlo' @(Nuevos)
$desinstalar = @'
$q = (Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*' | Where-Object DisplayName -like 'FactuDesk (pruebas)*').QuietUninstallString
$q | Out-File 'CARPETA\desinstalar.txt'
if ($q -notmatch '^"(.+?)"\s*(.*)$') { exit 9 }
exit (Start-Process $Matches[1] $Matches[2] -PassThru -Wait).ExitCode
'@.Replace('CARPETA', $publica)
Comprobar 'se desinstala con la orden que usa Windows' ((GuionComoOtro $desinstalar) -eq 0)
Write-Host "  $(Get-Content (Join-Path $publica 'desinstalar.txt'))"
Esperar 'y desaparece' { -not (Test-Path (Join-Path $suya 'current\FactuDesk.exe')) } 60
Start-Sleep -Seconds 5
$quedan = @(Nuevos | Where-Object { $_ -match $delPrograma })
Ensenar 'Al desinstalar quedan' $quedan
$quedan | ForEach-Object { Write-Host "      $_" }
$registros = @($quedan | Where-Object { $_ -match '\\velopack\\.+\.log$' } | ForEach-Object { Get-Content (Join-Path $perfil $_) })
Write-Host "Registro del instalador: $($registros.Count) líneas. Las últimas:"
$registros | Select-Object -Last 6 | ForEach-Object { Write-Host "      $_" }
Comprobar 'el registro del instalador no lleva datos de facturación' ($registros.Count -gt 0 -and -not ($registros -match 'Ficticio|89890001K|\b[FRP]-\d{4}-\d{4}\b'))
Comprobar 'los datos de prueba siguen ahí, sin tocar' (@($quedan | Where-Object { $_ -match 'FactuDeskPruebasDatos\\facturacion\.db$' }).Count -eq 1)

Comprobar 'las órdenes de la guía para borrarlo todo terminan bien' ((GuionComoOtro ("`$ErrorActionPreference = 'Stop'`n" + (Orden 'borrar'))) -eq 0)
$restos = @(Nuevos | Where-Object { $_ -match $delPrograma })
$restos | ForEach-Object { Write-Host "      $_" }
Comprobar 'no queda ningún archivo del programa ni de los datos' ($restos.Count -eq 0)
GuionComoOtro "$(Orden 'comprobar') | Out-File '$publica\quedan.txt'" | Out-Null
Comprobar 'y la orden de la guía para comprobarlo no devuelve nada' ((Test-Path (Join-Path $publica 'quedan.txt')) -and [string]::IsNullOrWhiteSpace((Get-Content (Join-Path $publica 'quedan.txt') -Raw)))
Ensenar 'Lo que ha dejado Windows por su cuenta' @(Nuevos)
GuionComoOtro "reg.exe query HKCU /s /f FactuDesk *> '$publica\registro.txt'; exit 0" | Out-Null
Write-Host 'En el registro de Windows de esa cuenta:'
Get-Content (Join-Path $publica 'registro.txt') | Where-Object { $_.Trim() } | ForEach-Object { Write-Host "    $_" }
Comprobar 'ya no consta como programa instalado' (-not (Select-String -Path (Join-Path $publica 'registro.txt') -Pattern 'Uninstall\\FactuDesk' -Quiet))
net user $otro /delete | Out-Null
Remove-Item -Recurse -Force $publica, $entrega
$nuevos = @(Comunes | Where-Object { -not $comunes.Contains($_.FullName) })
# .NET apunta en una carpeta suya, con archivos vacíos, qué bibliotecas usan los programas. Lo hace con todos
$marcas = @($nuevos | Where-Object FullName -match '\\NetFramework\\BreadcrumbStore\\')
Write-Host "Marcas de .NET: $($marcas.Count), $(($marcas | Measure-Object Length -Sum).Sum + 0) bytes en total. $(($marcas | Select-Object -First 4 | ForEach-Object Name) -join ' · ')"
Comprobar 'las marcas de .NET están vacías y no nombran a FactuDesk' (-not ($marcas | Where-Object { $_.Length -gt 0 -or $_.Name -match 'factudesk' }))
$fuera = @($nuevos | Where-Object { $_.FullName -match 'factudesk|velopack' -and $_.FullName -notmatch '\\BreadcrumbStore\\' } | ForEach-Object FullName)
$fuera | ForEach-Object { Write-Host "      $_" }
Comprobar 'ni ha dejado nada en las carpetas comunes del ordenador' ($fuera.Count -eq 0)
}

Write-Host '── ¿Con quién ha hablado?'
Invoke-WebRequest 'https://api.nuget.org/v3/index.json' -UseBasicParsing | Out-Null # Una conexión conocida: así se sabe que el registro funciona
Start-Sleep -Seconds 3
$vistas = @(Get-WinEvent -FilterHashtable @{ LogName = 'Security'; Id = 5152, 5156, 5157, 5158, 5159; StartTime = $comienzo } -ErrorAction SilentlyContinue)
$testigo = @($vistas | Where-Object { "$($_.Properties[1].Value)" -match 'pwsh' }).Count
$suyas = @($vistas | Where-Object { "$($_.Properties[1].Value)" -match 'factudesk' })
Write-Host "conexiones anotadas: $($vistas.Count) · de esta comprobación: $testigo · de FactuDesk: $($suyas.Count)"
$suyas | Select-Object -First 20 | ForEach-Object { Write-Host "  $($_.Id) $(($_.Properties | ForEach-Object Value) -join ' | ')" }
Comprobar 'el registro de conexiones funciona' ($testigo -gt 0)
Comprobar 'sin certificado ni correo, el programa no se ha conectado a nada' ($suyas.Count -eq 0)

Write-Host 'TODO BIEN'

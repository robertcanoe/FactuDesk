# El Enlace de verdad en un Windows de verdad: el FactuDesk congelado crea los datos, el cifrado es el de Windows y el servidor está en marcha.
# Es para la integración continua: usa la carpeta de datos del usuario. Si ya hay datos, no toca nada.
param([Parameter(Mandatory)] [string] $Enlace, [Parameter(Mandatory)] [string] $Trabajo)
$ErrorActionPreference = 'Stop'
$raiz = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$datos = Join-Path $env:LOCALAPPDATA 'FactuDeskPruebasDatos'
$tarea = "FactuDesk Enlace (pruebas) de $env:USERNAME"
if ((Test-Path $datos) -or (Test-Path (Join-Path $env:LOCALAPPDATA 'FactuDeskEnlaceDatos'))) { throw 'En este ordenador ya hay datos de FactuDesk o del Enlace: no se van a tocar.' }
New-Item -ItemType Directory -Force $Trabajo | Out-Null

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
    $salida = ($entrada | & $Enlace @orden | Out-String)
    Write-Host ($salida -replace '(?m)^', '    | ')
    return @{ Codigo = $LASTEXITCODE; Texto = $salida }
}

function EnServidor([string] $sql) { node -e "const {DatabaseSync}=require('node:sqlite');const b=new DatabaseSync(process.argv[1]);b.exec('PRAGMA busy_timeout=5000');console.log(JSON.stringify(b.prepare(process.argv[2]).all()))" $env:DATOS $sql }

Write-Host '── FactuDesk 1.0 crea unos datos inventados'
dotnet run --project (Join-Path $raiz 'src/FactuDesk.Escritorio') -c Release --no-build -- --autoprueba (Join-Path $Trabajo 'autoprueba')
Comprobar 'FactuDesk ha creado los datos y ha emitido una factura' ($LASTEXITCODE -eq 0)
Copy-Item (Join-Path $Trabajo 'autoprueba\datos') $datos -Recurse
$suma = (Get-FileHash (Join-Path $datos 'facturacion.db')).Hash

Write-Host '── El servidor'
$env:CLAVE_INSTALACION = 'clave-de-instalacion-inventada-para-pruebas'
$env:DATOS = Join-Path $Trabajo 'buzon.db'
$env:PUERTO = '18080'
$servidor = Start-Process node (Join-Path $raiz 'movil/servidor/src/node.ts') -PassThru -NoNewWindow
try {
    Esperar 'el servidor contesta' { try { (Invoke-RestMethod 'http://127.0.0.1:18080/v1/estado').api -eq 1 } catch { $false } } 30

    Write-Host '── Activar, publicar y programar'
    $r = Ordenar @('activar', 'http://127.0.0.1:18080/') $env:CLAVE_INSTALACION
    Comprobar 'se activa y publica' ($r.Codigo -eq 0 -and $r.Texto -match 'Publicado: 3 listas y 1 PDF')
    Comprobar 'la segunda vez no hay nada que publicar' ((Ordenar @('sincronizar')).Texto -match 'Todo al día')
    Comprobar 'no ha cambiado la base de datos de FactuDesk' ((Get-FileHash (Join-Path $datos 'facturacion.db')).Hash -eq $suma)
    $estado = [Text.Encoding]::Latin1.GetString([IO.File]::ReadAllBytes((Join-Path $env:LOCALAPPDATA 'FactuDeskEnlaceDatos\pruebas\estado.dat')))
    Comprobar 'lo que recuerda el Enlace está cifrado por Windows' ($estado -notmatch 'servidor|127\.0\.0\.1|credencial')

    Comprobar 'se programa' ((Ordenar @('programar')).Codigo -eq 0)
    $t = Get-ScheduledTask -TaskName $tarea
    Comprobar 'la tarea es del usuario y sin privilegios' ("$($t.Principal.RunLevel)" -eq 'Limited' -and "$($t.Principal.LogonType)" -eq 'Interactive')
    EnServidor 'DELETE FROM paquete' | Out-Null
    Start-ScheduledTask -TaskName $tarea
    Esperar 'la tarea programada vuelve a publicar sola' { (EnServidor 'SELECT count(*) AS n FROM paquete') -match '"n":4' } 60
    Esperar 'y termina bien' { (Get-ScheduledTask -TaskName $tarea).State -eq 'Ready' -and (Get-ScheduledTaskInfo -TaskName $tarea).LastTaskResult -eq 0 } 30
    Comprobar 'se desprograma' ((Ordenar @('desprogramar')).Codigo -eq 0 -and $null -eq (Get-ScheduledTask -TaskName $tarea -ErrorAction SilentlyContinue))
    Comprobar 'se borra lo publicado' ((Ordenar @('borrar-nube') 's').Codigo -eq 0 -and (EnServidor 'SELECT count(*) AS n FROM paquete') -match '"n":0')
}
finally {
    Stop-Process $servidor
    Get-ScheduledTask -TaskName $tarea -ErrorAction SilentlyContinue | Unregister-ScheduledTask -Confirm:$false
    Get-ChildItem (Join-Path $env:LOCALAPPDATA 'FactuDeskEnlaceDatos') -Recurse -Filter '*.log' -ErrorAction SilentlyContinue | ForEach-Object { Write-Host "── $($_.Name)"; Get-Content $_.FullName }
}

Write-Host 'CORRECTO'

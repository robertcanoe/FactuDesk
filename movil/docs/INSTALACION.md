# Instalar, actualizar y quitar

Para ponerlo todo en marcha por primera vez, desde un Windows recién puesto, sigue la **[GUIA](GUIA.md)**. Aquí está lo de después: versiones nuevas, quitarlo, y cómo se crean los archivos.

## 1. Los archivos, y cómo saber que son los buenos

| Archivo | Qué es |
|---|---|
| `FactuDeskEnlace-win-Setup.exe` | El Enlace, para el ordenador: Windows 11 de 64 bits y unos 250 MB. No pide permisos de administrador ni instalar nada más |
| `FactuDeskMobile-0.9.3.apk` | La app. Vale para Android 9 o posterior; el S23 salió con Android 13 y ya tiene Android 17 |

**No están en este repositorio**, que es público, ni en ninguna tienda. Cada entrega dice su suma SHA-256, y se comprueba así:

```powershell
Get-FileHash .\FactuDeskEnlace-win-Setup.exe, .\FactuDeskMobile-0.9.3.apk | Format-List
```

## 2. Actualizar

**Regla única: se instala encima. Nunca se desinstala antes.** Desinstalar la app borra los cobros que no hubieran salido del móvil.

Por orden, si hay de los tres: **primero el servidor, después el Enlace y al final la app.** Mezclar versiones unos días no estropea nada. Si algún día cambiara el formato de los datos, la app diría que hay que actualizarla y no enseñaría nada a medias.

### El Enlace

1. Haz una copia en FactuDesk: Configuración → Copias de seguridad → «Hacer copia ahora».
2. Cierra la ventana del Enlace, si está abierta, y haz doble clic en el instalador nuevo.
3. Abre *FactuDesk Enlace*. Arriba tiene que poner la versión nueva, tu servidor, «Se pone al día solo» y tu móvil conectado.

Conserva la conexión, la clave, el móvil y la tarea que lo pone al día. Lo que recuerda está en otra carpeta que el instalador no toca. **Un cobro que esté de camino llega igual, y una sola vez:** se prueba en cada cambio, en Windows.

### La app

1. Abre la app con conexión, y espera a que Inicio no diga «por llegar al ordenador». Aunque quedara alguno, no se perdería.
2. Abre el `.apk` nuevo en el móvil, igual que la [primera vez](GUIA.md#instalarla), o [por el cable](GUIA.md#si-android-no-la-deja-instalar-por-el-cable). Android preguntará si quieres **actualizar**.
3. Ábrela con la huella. Siguen tus datos y no hay que volver a conectarla.

Si Android dice que **no se puede actualizar** o que hay un conflicto con otra, el archivo no lleva la misma firma. **No la desinstales:** ese archivo no es el bueno.

### El servidor

No hace falta entrar en Cloudflare. [Se publica](ALOJAMIENTO.md#4-cómo-está-montado-y-cómo-se-maneja) sin parar el servicio y conservando los datos, la clave y la dirección. Si cambia su base de datos, lo hace él solo la primera vez que alguien lo llama.

### No se vuelve atrás

Si una versión sale mal, se arregla con otra más nueva. Android no deja instalar una app más antigua encima, y desinstalarla para ponerla borraría los cobros que no hubieran salido.

### En 2027 cambia cómo se instala la app

Google va a [exigir en todo el mundo](https://developer.android.com/developer-verification) que las apps de fuera de su tienda estén registradas, y esta no lo está. No ha dicho qué día en España. Leído en sus [preguntas frecuentes](https://developer.android.com/developer-verification/guides/faq) el 25-12-2026, para instalarla o actualizarla quedan dos caminos gratuitos y sin registro:

- **[El cable](GUIA.md#si-android-no-la-deja-instalar-por-el-cable)**, desde un ordenador. Sin esperas.
- **El procedimiento avanzado** del propio Android: se activa una sola vez en el móvil, y pide reiniciarlo y esperar un día.

Las demás opciones, en [ARCHITECTURE §16.8](../../docs/ARCHITECTURE.md#168-la-app-en-el-samsung).

## 3. Quitarlo

- **Del móvil:** Ajustes de la app → «Borrar los datos de este móvil», y desinstálala.
- **Del ordenador:** *FactuDesk Enlace → 5*, «Borrar lo publicado y desactivar el Enlace». Antes de borrar recoge los cobros que hubiera. Después, *Configuración → Aplicaciones → Aplicaciones instaladas → FactuDesk Enlace → Desinstalar*, y borra la carpeta `%LOCALAPPDATA%\FactuDeskEnlaceDatos`.

**FactuDesk no nota nada.** Los cobros que apuntaste desde el móvil siguen en él.

## 4. Compilar y firmar

Para quien lo desarrolla. Cómo se prueba cada parte, en [android/README](../android/README.md) y [enlace/README](../enlace/README.md).

### El Enlace

```text
dotnet run movil/enlace/publicar.cs
```

Hace falta el [SDK de .NET 10](https://dotnet.microsoft.com/download). El instalador queda en `publicado/enlace`. Compilado dos veces desde el mismo punto y con la misma versión del SDK sale idéntico, también en Linux: [con cuál se hizo cada entrega](../../docs/ESTADO.md#lo-que-está-en-github). Sin firma comprada, Windows avisa igual que con [FactuDesk](../../docs/INSTALACION.md#instalar).

La versión está en `movil/enlace/Directory.Build.props`.

### La app

**La firma es lo que demuestra a Android que una versión nueva es de quien hizo la anterior.** Quien la tenga puede hacer una app que se instale encima de la tuya. No está en el repositorio ni debe estarlo: es el archivo `FactuDeskMobile-firma.zip` de la entrega.

En Windows, con PowerShell. Es lo mismo que comprueba GitHub en cada cambio, en un ordenador donde no hay nada de Android:

1. Instala [Java 21](https://adoptium.net/temurin/releases/?version=21) y [Python 3](https://www.python.org/downloads/).
2. Descarga las [herramientas de línea de órdenes de Android](https://developer.android.com/studio) (abajo del todo, «Command line tools only») y descomprímelas de forma que quede `C:\android\cmdline-tools\latest\bin\sdkmanager.bat`. Acepta sus licencias; lo demás lo descarga él solo:

```powershell
$env:ANDROID_HOME = 'C:\android'
C:\android\cmdline-tools\latest\bin\sdkmanager.bat --licenses
```

3. Descomprime la firma en una carpeta sin tildes en el nombre, como `E:\firma`. En `firma.properties`, pon en `almacen` dónde está el `.jks`, **con barras normales**: `almacen=E:/firma/factudesk-movil.jks`.
4. En la carpeta del proyecto:

```powershell
cd movil\android
$env:FACTUDESK_FIRMA = 'E:\firma\firma.properties'
.\gradlew.bat :app:assembleRelease
python comprobar_apk.py app\build\outputs\apk\release\app-release.apk
```

En Linux es igual, con `./gradlew` y `./comprobar_apk.py`.

`comprobar_apk.py` rechaza un APK que pida más permisos de los previstos, se deje depurar, admita conexiones sin cifrar o abra otra puerta que la de su icono.

La firma con la que se entrega tiene esta huella SHA-256, que no es secreta: `1F5294BA799F3A2781F15FBD1F55D8F4F922AEF7D8CD94296970B22446115CFE`. `comprobar_apk.py` la enseña; si una versión nueva da otra, no se podrá instalar encima. Se creó así, por si hubiera que hacer una nueva:

```text
keytool -genkeypair -keystore factudesk-movil.jks -alias factudesk -keyalg RSA -keysize 4096 -validity 10950 -dname "CN=FactuDesk Mobile"
```

**En cada versión** hay que subir `versionCode` y `versionName` en `app/build.gradle.kts`. Android no instala una versión con un `versionCode` menor.

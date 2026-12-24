# Instalar la app y ponerla en marcha

La primera parte se puede hacer hoy, solo con el móvil. La segunda necesita un ordenador con Windows, FactuDesk 1.0 [validado](../../docs/TODO.md#ahora) y la clave del [servidor](ALOJAMIENTO.md), que ya está montado.

## 1. Instalarla en el Galaxy S23

Necesitas el archivo `FactuDeskMobile-0.9.1.apk`. **No está en este repositorio**, que es público, ni en ninguna tienda. Vale para Android 9 o posterior; el S23 salió con Android 13 y ya tiene Android 17.

1. **Guarda el archivo en el móvil** y ábrelo desde *Mis archivos* → *Descargas*.
2. Si dice que lo impide el **[Bloqueador automático](https://www.samsung.com/es/support/mobile-devices/protege-tu-dispositivo-galaxy-con-la-nueva-funcion-auto-blocker/)** de Samsung: *Ajustes → Seguridad y privacidad → Bloqueador automático*, y desactívalo. Solo deja instalar desde las tiendas.
3. Android dirá que esa app no puede instalar otras. Toca **Ajustes**, activa el permiso para esa fuente, vuelve atrás y sigue.
4. Si *Play Protect* avisa de que no conoce al desarrollador, es verdad: eres tú. **Más detalles → Instalar de todas formas**.
5. **Al terminar, deja las protecciones como estaban:** vuelve a activar el Bloqueador y quita el permiso del paso 3.
6. **Para que los cobros salgan aunque no abras la app**, sácala de las que Samsung «duerme»: *Ajustes → Batería → Límites de uso en segundo plano*, y añade FactuDesk a la lista de las que [nunca se suspenden](https://ushl.samsung.com/co/support/mobile-devices/sleeping-apps-on-your-galaxy-phone).

Los nombres exactos de los menús cambian según la versión de One UI. En emuladores de Android 9, 14, 16 y 17 se instala y funciona; el de Android 17, con la pantalla del S23. ⚠ En un Samsung de verdad no se ha podido probar.

Ábrela y toca **«Probar con datos de ejemplo»**.

**Comprobar que el archivo es el bueno.** Cada entrega dice su suma SHA-256 y la de su firma. En el ordenador:

```text
certutil -hashfile FactuDeskMobile-0.9.1.apk SHA256
```

### Qué mirar en tu móvil

Es lo que no se ha podido comprobar aquí:

- [ ] Se instala, y se ve bien con tu tamaño de letra y con el tema oscuro
- [ ] Los datos de ejemplo se abren, y una factura se marca como cobrada en dos toques
- [ ] El PDF se ve bien, y se comparte por WhatsApp y por correo
- [ ] Las listas y los cambios de pantalla van fluidos
- [ ] Con el móvil tumbado, el agujero de la cámara no tapa nada
- [ ] Al conectarla, pide la huella, y la cámara lee el código

### Actualizarla

Abre el archivo nuevo encima. Conserva los datos **solo si lleva la misma firma**. Con otra, Android no la deja instalar: habría que quitarla antes, y volver a conectarla.

**De momento se instala así, con el archivo, que es gratis (D-19).** Antes de que acabe 2027 cambiará: Google va a exigir en todo el mundo que las apps de fuera de su tienda estén registradas. Las opciones están en [ARCHITECTURE §16.8](../../docs/ARCHITECTURE.md#168-la-app-en-el-samsung). Alguna cuesta dinero, así que se decidirá entonces.

## 2. Ponerla en marcha con tus datos

**Nada de esto se ha hecho todavía.** Por orden:

### 2.1 El servidor

Ya está [montado en tu cuenta de Cloudflare](ALOJAMIENTO.md), gratis y vacío de datos reales. Falta ponerle una **clave de instalación** que solo conozcas tú: [cómo se hace](ALOJAMIENTO.md#4-cómo-está-montado-y-cómo-se-maneja). Guárdala donde guardas las hojas de recuperación. La dirección (`https://…workers.dev`) está en el panel de Cloudflare.

### 2.2 El Enlace, en el ordenador de FactuDesk

Con la misma cuenta de Windows con la que usas FactuDesk, doble clic en `FactuDeskEnlace-win-Setup.exe`. No pide permisos de administrador ni hay que instalar nada más. Como tampoco lleva una firma comprada, Windows avisa igual que con [FactuDesk](../../docs/INSTALACION.md#instalar).

Al terminar se abre solo y lleva de la mano, en cuatro pasos: la dirección del servidor, la clave de instalación (la crea él y la deja copiada para pegarla en Cloudflare), que se ponga al día solo cada 15 minutos, y el QR para el móvil. Se puede cerrar en cualquiera y volver a abrirlo desde el menú Inicio, donde se llama **FactuDesk Enlace**. Después de la primera vez es un menú.

Si no tienes el instalador, lo crea `dotnet run movil/enlace/publicar.cs`, con el [SDK de .NET 10](https://dotnet.microsoft.com/download). Como el de FactuDesk, no se publica en ningún sitio.

**Haz antes una copia de seguridad en FactuDesk**, y empieza con la [edición de pruebas](../../docs/INSTALACION.md#dos-ediciones). Si tienes las dos ediciones, añade `--edicion pruebas` o `--edicion real`.

Todo lo del menú se puede hacer también escribiendo órdenes: `FactuDeskEnlace ayuda` las explica. El programa está en `%LOCALAPPDATA%\FactuDeskEnlace\current`.

### 2.3 Antes de usarla con clientes de verdad

- [ ] FactuDesk 1.0 validado por ti y con su [puerta de producción](../../docs/DEVELOPMENT_PLAN.md#4-puerta-de-producción) superada
- [x] Contrato de encargado con quien aloja el servidor, y región en la UE ([detalles](ALOJAMIENTO.md#3-los-datos))
- [ ] El tratamiento, en tu registro de actividades, y el encargado, en la información a tus clientes ([qué falta](SEGURIDAD.md#6-protección-de-datos))
- [ ] La duda 13 de la [lista para el asesor](../../docs/LEGAL_REQUIREMENTS.md#12-dudas-abiertas-y-puntos-sin-verificar)
- [ ] Unos días con la edición de pruebas: cobros sin cobertura, con el ordenador apagado y desde los dos sitios a la vez

## 3. Quitarla

- **Del móvil:** Ajustes de la app → «Borrar los datos de este móvil», y desinstálala.
- **Del ordenador:** en FactuDesk Enlace, «Borrar lo publicado y desactivar el Enlace». Después, *Configuración → Aplicaciones → Aplicaciones instaladas → FactuDesk Enlace → Desinstalar*, y borra la carpeta `%LOCALAPPDATA%\FactuDeskEnlaceDatos`. **FactuDesk no nota nada:** los cobros que apuntaste desde el móvil siguen en él.

## 4. Compilar y firmar la app

Para quien la desarrolla. Cómo se compila y se prueba, en [android/README](../android/README.md).

**La firma es lo que demuestra a Android que una versión nueva es de quien hizo la anterior.** Quien la tenga puede hacer una app que se instale encima de la tuya. No está en el repositorio ni debe estarlo.

```text
keytool -genkeypair -keystore factudesk-movil.jks -alias factudesk -keyalg RSA -keysize 4096 -validity 10950 -dname "CN=FactuDesk Mobile"
```

Un archivo `firma.properties`, también fuera del repositorio, con `almacen` (la ruta del `.jks`), `alias` y `clave`. Y entonces:

```text
FACTUDESK_FIRMA=/ruta/firma.properties ./gradlew :app:assembleRelease
./comprobar_apk.py app/build/outputs/apk/release/app-release.apk
```

`comprobar_apk.py` rechaza un APK que pida más permisos de los previstos, se deje depurar, admita conexiones sin cifrar o abra otra puerta que la de su icono.

La firma con la que se entrega tiene esta huella SHA-256, que no es secreta: `1F5294BA799F3A2781F15FBD1F55D8F4F922AEF7D8CD94296970B22446115CFE`. `comprobar_apk.py` la enseña; si una versión nueva da otra, no se podrá instalar encima.

**En cada versión** hay que subir `versionCode` y `versionName` en `app/build.gradle.kts`. Android no instala una versión con un `versionCode` menor.

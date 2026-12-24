# Instalar la app y ponerla en marcha

La primera parte se puede hacer hoy, solo con el móvil. La segunda necesita un ordenador con Windows, FactuDesk 1.0 [validado](../../docs/TODO.md#ahora) y un servidor, que [aún no está decidido](ALOJAMIENTO.md).

## 1. Instalarla en el Samsung

Necesitas el archivo `FactuDeskMobile-0.9.0.apk`. **No está en este repositorio**, que es público, ni en ninguna tienda. Android 9 o posterior.

1. **Guarda el archivo en el móvil** y ábrelo desde *Mis archivos* → *Descargas*.
2. Android dirá que esa app no puede instalar otras. Toca **Ajustes**, activa el permiso para esa fuente, vuelve atrás y sigue.
3. Si dice que lo impide el **Bloqueador automático** de Samsung: *Ajustes → Seguridad y privacidad → Bloqueador automático*, y desactívalo.
4. Si *Play Protect* avisa de que no conoce al desarrollador, es verdad: eres tú. **Más detalles → Instalar de todas formas**.
5. **Al terminar, deja las protecciones como estaban:** vuelve a activar el Bloqueador y quita el permiso del paso 2.

Los nombres exactos de los menús cambian según la versión. En emuladores de Android 9 y 16 se instala y funciona. ⚠ En un Samsung no se ha podido probar.

Ábrela y toca **«Probar con datos de ejemplo»**. Eso es todo lo que se puede hacer hasta que haya servidor.

**Comprobar que el archivo es el bueno.** Cada entrega dice su suma SHA-256 y la de su firma. En el ordenador:

```text
certutil -hashfile FactuDeskMobile-0.9.0.apk SHA256
```

### Qué mirar en tu móvil

Es lo que no se ha podido comprobar aquí:

- [ ] Se instala, y se ve bien con tu tamaño de letra y con el tema oscuro
- [ ] Los datos de ejemplo se abren, y una factura se marca como cobrada en dos toques
- [ ] El PDF se ve bien, y se comparte por WhatsApp y por correo
- [ ] Las listas y los cambios de pantalla van fluidos

### Actualizarla

Abre el archivo nuevo encima. Conserva los datos **solo si lleva la misma firma**. Con otra, Android no la deja instalar: habría que quitarla antes, y volver a conectarla.

**Antes de que acabe 2027 esto cambiará.** Google va a exigir en todo el mundo que las apps de fuera de su tienda estén registradas. Las opciones están en [ARCHITECTURE §16.8](../../docs/ARCHITECTURE.md#168-la-app-en-el-samsung) y hay que elegir una (D-19).

## 2. Ponerla en marcha con tus datos

**Nada de esto se ha hecho todavía.** Por orden:

### 2.1 El servidor

Elige dónde y móntalo: [ALOJAMIENTO](ALOJAMIENTO.md#4-cómo-se-montará). Al acabar tienes una dirección (`https://…`) y una **clave de instalación** que has inventado tú. Guárdala donde guardas las hojas de recuperación.

### 2.2 El Enlace, en el ordenador de FactuDesk

Con la misma cuenta de Windows con la que usas FactuDesk. Para compilarlo hace falta el [SDK de .NET 10](https://dotnet.microsoft.com/download):

```text
git clone https://github.com/robertcanoe/FactuDesk.git
cd FactuDesk
dotnet publish movil\enlace\Enlace -c Release -o %LOCALAPPDATA%\FactuDeskEnlace\programa
cd %LOCALAPPDATA%\FactuDeskEnlace\programa
```

Después, una sola vez:

| Escribe | Qué hace |
|---|---|
| `FactuDeskEnlace activar https://tu-servidor` | Pide la clave de instalación, crea la clave de cifrado y publica tus datos, cifrados |
| `FactuDeskEnlace emparejar` | Enseña el QR para el móvil |
| `FactuDeskEnlace programar` | Desde ahora se pone al día solo cada 15 minutos |

**Haz antes una copia de seguridad en FactuDesk**, y empieza con la [edición de pruebas](../../docs/INSTALACION.md#dos-ediciones). Si tienes las dos ediciones, añade `--edicion pruebas` o `--edicion real`.

Otras órdenes: `sincronizar`, `estado`, `desconectar`, `borrar-nube` y `desprogramar`. `FactuDeskEnlace ayuda` las explica.

### 2.3 Antes de usarla con clientes de verdad

- [ ] FactuDesk 1.0 validado por ti y con su [puerta de producción](../../docs/DEVELOPMENT_PLAN.md#4-puerta-de-producción) superada
- [ ] Contrato de encargado con quien aloja el servidor, y región en la UE
- [ ] El tratamiento, en tu registro de actividades, y el encargado, en la información a tus clientes ([qué falta](SEGURIDAD.md#6-protección-de-datos))
- [ ] La duda 13 de la [lista para el asesor](../../docs/LEGAL_REQUIREMENTS.md#12-dudas-abiertas-y-puntos-sin-verificar)
- [ ] Unos días con la edición de pruebas: cobros sin cobertura, con el ordenador apagado y desde los dos sitios a la vez

## 3. Quitarla

- **Del móvil:** Ajustes de la app → «Borrar los datos de este móvil», y desinstálala.
- **Del ordenador:** `FactuDeskEnlace borrar-nube` borra lo publicado y desconecta los móviles. Después `FactuDeskEnlace desprogramar`, y borra su carpeta. **FactuDesk no nota nada:** los cobros que apuntaste desde el móvil siguen en él.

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

La firma con la que se ha entregado la 0.9.0 tiene esta huella SHA-256, que no es secreta: `1F5294BA799F3A2781F15FBD1F55D8F4F922AEF7D8CD94296970B22446115CFE`. `comprobar_apk.py` la enseña; si una versión nueva da otra, no se podrá instalar encima.

**En cada versión** hay que subir `versionCode` y `versionName` en `app/build.gradle.kts`. Android no instala una versión con un `versionCode` menor.

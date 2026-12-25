# App de Android

Kotlin y Jetpack Compose. Consulta, apunta cobros y comparte el PDF original; no factura. Cómo encaja, en [ARQUITECTURA](../docs/ARQUITECTURA.md); qué se ve, en [PANTALLAS](../docs/PANTALLAS.md).

| Módulo | Qué tiene | Android |
|---|---|---|
| `:dominio` | Importes, facturas, reglas de los cobros, listas y estadísticas | No |
| `:datos` | Contrato, cifrado, almacén, viajes al servidor y el ordenador de ejemplo | No |
| `:app` | Pantallas, claves del teléfono, huella, cámara, segundo plano y compartir | Sí |

```bash
cd movil/android                    # Hacen falta Java 21, el SDK de Android y Node 24
./gradlew :dominio:test :datos:test :app:testDebugUnitTest    # Reglas, datos y pantallas, sin emulador y contra el servidor de verdad
./gradlew :app:lintDebug            # Los avisos son errores
./gradlew :app:installDebug         # En un móvil o un emulador conectado. Se instala aparte, como «app.factudesk.movil.pruebas»
./gradlew :app:connectedDebugAndroidTest                      # Claves, PDF y archivos, con un emulador en marcha: ./emulador.sh preparar 36 y después arrancar 36
./probar_instalada.py app.apk --fotos carpeta                 # Usa desde fuera la versión final instalada
./probar_instalada.py app.apk --fotos carpeta --camara        # Lee un código con la cámara. El emulador, arrancado con CAMARA=virtualscene
../punta-a-punta.sh                 # FactuDesk 1.0 → Enlace → servidor → app, y vuelta. Con un APK de ensayo, instalado en el emulador
```

- **Capturas de cada pantalla**, en claro, en oscuro, con la letra al 200 %, en un móvil pequeño y tumbado: `app/build/capturas` después de las pruebas. Si una falla, su foto está en `fallos/`.
- **APK de ensayo:** `-Pensayo` hace una versión final que además puede hablar sin cifrar con un servidor del mismo ordenador. Es solo para probar.
- `comprobar_apk.py` mira por dentro el APK: permisos, puertas abiertas, red, copias y firma.
- `comprobar_api.py` avisa si `:dominio` o `:datos` usan algo de Java que no existe en Android 9. Lint no mira esos módulos.
- **La firma no está aquí.** `FACTUDESK_FIRMA` indica un archivo `.properties` con `almacen`, `alias` y `clave`. Sin él, `assembleRelease` compila igual, pero sale sin firmar.
- Los **datos de ejemplo** (`datos/src/main/resources/ejemplo.zip`) los hace FactuDesk 1.0. Para rehacerlos, `REHACER_EJEMPLO=1` al probar el Enlace.
- Si Maven Central limita las descargas, `ESPEJO_MAVEN` indica otro repositorio para lo que baja Robolectric.

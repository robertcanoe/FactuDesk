# Guía única: de un Windows recién puesto al primer cobro desde el Galaxy S23

Todo el recorrido, por orden, con la **edición de pruebas** y **datos inventados**. Hazlo entero así antes de pensar en los datos reales: el [paso 7](#7-pasar-a-los-datos-reales) dice qué falta para eso.

No hay que programar ni compilar nada. Marca cada casilla; si algo no sale como dice aquí, apunta qué ponía la pantalla y párate.

## 0. Tenlo a mano

- [ ] **Los archivos de la entrega.** No están en este repositorio, que es público, ni en ninguna tienda

| Archivo | Para qué | Si se ha perdido |
|---|---|---|
| `FactuDeskPruebas-win-Setup.exe` y su `LEEME.txt` | FactuDesk 1.0, edición de pruebas | [Se vuelve a crear](../../docs/INSTALACION.md#qué-hace-falta-para-compilar) |
| `FactuDeskEnlace-win-Setup.exe` | Une FactuDesk con el móvil | [Se vuelve a crear](INSTALACION.md#4-compilar-y-firmar) |
| `FactuDeskMobile-*.apk` | La app | [Se vuelve a crear](INSTALACION.md#4-compilar-y-firmar), con la misma firma |
| `FactuDeskMobile-firma.zip` | Solo para hacer versiones nuevas de la app. **Guárdala con las hojas de recuperación** | La versión siguiente no se podrá instalar encima: habrá que quitar la app y volver a conectarla |

- [ ] **Los códigos de recuperación de Cloudflare**, guardados fuera del móvil: [por qué importan tanto](RECUPERACION.md#la-cuenta-de-cloudflare)
- [ ] El S23 con **PIN y huella** puestos, y un cable USB que sirva para datos
- [ ] Un USB para las copias de FactuDesk
- [ ] **Un rato sin partidos de LaLiga.** Mientras se juegan, los operadores españoles bloquean direcciones de Cloudflare y el servidor podría no contestar: [por qué](ALOJAMIENTO.md#en-españa-puede-dejar-de-contestar-durante-el-fútbol-)

## 1. El ordenador

**Qué tiene que tener:** Windows 11 de 64 bits, 1 GB libre, un puerto USB e internet. Los instaladores llevan todo lo demás: no hay que instalar .NET ni ningún otro programa.

1. Termina de instalar Windows 11 y **todas sus actualizaciones**, y reinicia. Usa siempre la misma cuenta de Windows para FactuDesk y para el Enlace. No hace falta que sea administradora.
2. **Mira el control inteligente de aplicaciones:** *Seguridad de Windows → Control de aplicaciones y navegador → Control inteligente de aplicaciones*. En un ordenador nuevo suele estar activado o evaluándose, y activado [no deja abrir programas sin una firma comprada](https://learn.microsoft.com/es-es/windows/apps/develop/smart-app-control/overview), como estos. No admite excepciones.
   - **Desactivado:** sigue.
   - **Activado o en evaluación:** hay que desactivarlo para usar FactuDesk. En evaluación hoy dejaría, pero puede activarse solo más adelante. Windows dice en esa misma pantalla si después se podrá volver a activar. Si prefieres dejarlo, párate aquí: la salida es [firmar los programas](../../docs/ARCHITECTURE.md#windows-puede-bloquear-un-programa-sin-firmar), y cuesta dinero.
3. **Cifra el disco:** *Configuración → Privacidad y seguridad → Cifrado del dispositivo*. Guarda su clave de recuperación.

## 2. FactuDesk 1.0

[Su propia lista](../../docs/TODO.md#ahora) empieza por una prueba aislada, que se borra al terminar. Hazla antes que esto: aquí empieza la instalación que se queda.

1. Comprueba la suma e instala, como dice la [prueba aislada](../../docs/PRUEBA_AISLADA.md#1-comprueba-el-instalador) (apartados 1 y 3). Windows avisará de que no lo conoce: «Más información» → «Ejecutar de todas formas».
2. Rellena el asistente con los [datos inventados](../../docs/PRUEBA_AISLADA.md#4-el-asistente) y elige el USB para las copias. **En «Hacienda» no elijas ningún certificado**, y no conectes tu correo: sin certificado, el programa no se comunica con la AEAT.
3. Haz **dos facturas inventadas** y no apuntes ningún cobro. Quédate con lo que pone Inicio en «Pendiente de cobro»: es la cifra que tiene que salir en el móvil.

## 3. El Enlace

Doble clic en `FactuDeskEnlace-win-Setup.exe`. Al acabar se abre una ventana de texto que lleva de la mano. Son cuatro pasos:

| Paso | Qué hay que hacer |
|---|---|
| **1. La dirección de tu servidor** | Está en [Cloudflare](https://dash.cloudflare.com/?to=/:account/workers-and-pages): entra en `factudesk-movil` y copia la de *Visit*. Empieza por `https://` y acaba en `workers.dev`. Para pegar en la ventana, clic derecho |
| **2. La clave de instalación** | El Enlace crea una y la deja copiada. En Cloudflare, dentro de `factudesk-movil`: *Settings → Variables and Secrets*, edita `CLAVE_INSTALACION`, borra lo que ponga, **pega con Ctrl + V** y pulsa *Deploy*. Vuelve a la ventana y pulsa Intro. No hay que guardarla: [solo hace falta ahora](SEGURIDAD.md#la-clave-de-instalación). Al acabar, copia cualquier otra cosa para que no se quede en el portapapeles; si usas su [historial](https://support.microsoft.com/en-us/windows/apps/using-the-clipboard) (`Win + V`), bórrala ahí también |
| **3. Que se haga solo** | Nada: lo programa él. Desde ahora, cada quince minutos y al encender el ordenador |
| **4. El móvil** | **Espera en esta pantalla** y prepara el móvil con el apartado siguiente |

Si cierras la ventana no pasa nada: *Inicio → FactuDesk Enlace*, y sigue por donde iba.

## 4. La app en el Galaxy S23

### Instalarla

1. Descarga el `.apk` directamente en el móvil, o cópialo a su carpeta *Download* con el cable. Ábrelo desde *Mis archivos → Descargas*.
2. Si lo impide el **Bloqueador automático** de Samsung: *Ajustes → Seguridad y privacidad → Bloqueador automático*, y desactívalo un momento.
3. Android dirá que esa app no puede instalar otras: *Ajustes*, activa el permiso, vuelve atrás y sigue. Si *Play Protect* avisa, *Más detalles → Instalar de todas formas*.
4. **Al acabar, vuelve a activar el Bloqueador** y quita el permiso del punto 3.

### Si Android no la deja instalar: por el cable

A lo largo de 2027 Google [exigirá en todo el mundo](https://developer.android.com/developer-verification) que las apps de fuera de su tienda estén registradas, y esta no lo está. La regla no afecta a lo que se instala [por cable desde un ordenador](https://developer.android.com/developer-verification/guides/faq): es gratis y no hay que esperar. Sirve también para actualizar. (Sin cable también se puede, pero el móvil [hace esperar un día](INSTALACION.md#en-2027-cambia-cómo-se-instala-la-app).)

1. En el ordenador, descarga de Google las [SDK Platform-Tools para Windows](https://developer.android.com/tools/releases/platform-tools) y descomprímelas en `C:\platform-tools`.
2. En el S23: *Ajustes → Acerca del teléfono → Información de software*, y toca siete veces *Número de compilación*. Después, *Ajustes → Opciones de desarrollador → Depuración por USB*. El Bloqueador automático tiene que estar desactivado.
3. Conecta el cable y acepta en el móvil «¿Permitir depuración por USB?».
4. En el ordenador, en *Terminal*, con la carpeta donde esté el archivo:

```powershell
C:\platform-tools\adb.exe install -r "$env:USERPROFILE\Downloads\FactuDeskMobile-0.9.2.apk"
```

Tiene que contestar `Success`. **Después desactiva la depuración por USB** y vuelve a activar el Bloqueador.

### Dejar el móvil preparado

Lo particular del Galaxy S23. Los nombres de los menús cambian un poco con cada versión de One UI.

| | Cómo tiene que estar | Por qué |
|---|---|---|
| **Bloqueo** | PIN **y huella**, en *Ajustes → Seguridad y privacidad* | Sin bloqueo, la app no se conecta. **La cara no vale** ⚠: la del S23 no llega, que se sepa, al nivel que Android exige para guardar claves, y la app pedirá la huella o el PIN |
| **Cámara** | Al leer el código, *Mientras se usa la app* | Es el único permiso que pide. No guarda ni envía ninguna imagen |
| **Segundo plano** | *Ajustes → Batería → Límites de uso en segundo plano*, y añade FactuDesk a la lista de las que [nunca se suspenden](https://ushl.samsung.com/co/support/mobile-devices/sleeping-apps-on-your-galaxy-phone) | Samsung «duerme» lo que se usa poco. Sin esto, un cobro apuntado sin cobertura puede esperar a que abras la app |
| **Ahorro de datos** | Si lo tienes puesto, *Ajustes → Conexiones → Uso de datos → Ahorro de datos*, y permite FactuDesk | Lo mismo, fuera de casa |
| **Fecha y hora** | Automáticas | Con el reloj adelantado, el ordenador preguntará por los cobros «de mañana» |
| **Cambio de móvil** | Nada: ni *Smart Switch* ni la copia de Google se llevan los datos de esta app | Es a propósito. El móvil nuevo [se conecta de nuevo](RECUPERACION.md#cambias-de-móvil) |

### Conectarlo

1. En el móvil, abre la app y toca **«Conectar con el ordenador»**. Permite la cámara.
2. En el ordenador, la ventana del Enlace está esperando: pulsa Intro y sale el código. Vale diez minutos y para un solo móvil.
3. Apunta al código a **un palmo y medio de la pantalla**, con la ventana entera a la vista. Pon la huella o el PIN.
4. El móvil baja tus facturas, y el ordenador dice «Conectado: Samsung…».

**No le hagas una foto al código ni se lo enseñes a nadie.** Lleva la clave de todos tus datos, y esa clave no caduca. Si alguien lo ha visto, en el menú del Enlace elige «He perdido el móvil» y vuelve a conectarlo: se cambia.

**Si la cámara no lo lee:** aleja el móvil, sube el brillo de la pantalla o agranda la ventana con `Ctrl` y la rueda del ratón. Si ni así, este mismo programa lo enseña también escrito:

```powershell
& "$env:LOCALAPPDATA\FactuDeskEnlace\current\FactuDeskEnlace.exe" emparejar --texto
```

Guarda ese texto en un archivo, pásalo al móvil **por el cable USB**, ábrelo allí, cópialo y pégalo en la app con «Pegar el código». Después borra el archivo de los dos sitios. No lo mandes por correo ni por WhatsApp.

## 5. La primera sincronización

- [ ] **La cifra:** «Pendiente de cobro» en el móvil es la misma que la de Inicio en FactuDesk
- [ ] **Del móvil al ordenador:** abre una factura, «Cobro parcial», 10 €. En el Enlace, opción **1**: «1 orden nueva del móvil». En FactuDesk, la factura tiene ese cobro, con la referencia «Apuntado en el móvil»
- [ ] **Y de vuelta:** en el móvil, «Poner al día». El cobro deja de estar «por llegar»
- [ ] **Sin cobertura:** modo avión, apunta otro cobro, **apaga el móvil**, enciéndelo, pon el PIN y quita el modo avión. **Sin abrir la app**, espera unos minutos: la opción 1 del Enlace lo encuentra
- [ ] **Él solo:** apunta otro y no toques nada. Antes de un cuarto de hora está en FactuDesk
- [ ] **Tras un reinicio:** reinicia Windows, entra en tu cuenta y espera dos minutos. En el Enlace, «Última publicación» es de ahora
- [ ] **El PDF:** compártelo contigo mismo por WhatsApp y ábrelo. Es el del ordenador, con su «DOCUMENTO DE PRUEBA»
- [ ] **El mismo cobro en los dos sitios:** apúntalo en FactuDesk y en el móvil. No se suma dos veces: el móvil pregunta si es el mismo

Con todo marcado, está funcionando. Úsalo unos días así, con facturas inventadas.

## 6. El día a día

No hay que abrir nada en el ordenador: mientras tu sesión esté abierta, se pone al día cada quince minutos. Cómo se usa la app, en el [MANUAL](MANUAL.md).

- **Una vez al mes** abre *FactuDesk Enlace*. Si algo va mal lo dice arriba, con la palabra ATENCIÓN
- **Si se pierde, se rompe o se cambia algo:** [RECUPERACION](RECUPERACION.md)
- **Cuando haya una versión nueva:** [cómo se actualiza](INSTALACION.md#2-actualizar)

## 7. Pasar a los datos reales

**Aquí ya no manda el móvil, sino la ley.** La app y el Enlace valen igual para los datos reales, sin cambiar nada. Lo que falta es tuyo y de FactuDesk:

- [ ] Todo lo que pide FactuDesk [antes de la primera factura real](../../docs/INSTALACION.md#antes-de-la-primera-factura-real): certificado digital, prueba con la AEAT, asesor y puerta de producción
- [ ] Añadir el móvil y Cloudflare a tu registro de actividades y a la información para clientes. [El texto está escrito](../../docs/PROTECCION_DE_DATOS.md#si-usas-el-móvil)
- [ ] La duda 13 de la [lista para el asesor](../../docs/LEGAL_REQUIREMENTS.md#12-dudas-abiertas-y-puntos-sin-verificar)

Cuando esté:

1. **Crea la edición real** en ese ordenador, como dice [su documento](../../docs/INSTALACION.md#tus-datos-de-productor). Lleva tus datos de productor, y por eso no puede venir hecha. Hay que compilarla, pero no programar nada. Con un productor inventado, el 25-12-2026 salía sin tocar nada (SDK de .NET 10.0.116). Si el SDK que instales es mucho más nuevo y protesta, prueba con [ese o el 10.0.405](https://dotnet.microsoft.com/download/dotnet/10.0).
   - Si se para con un aviso **NU1901, NU1902, NU1903 o NU1904**, es que se ha publicado un fallo de seguridad en una biblioteca después de congelar la 1.0. Lee cuál es antes de seguir. Si no te afecta, se compila igual así:

```powershell
$env:NuGetAudit = 'false'; dotnet run herramientas/publicar.cs -- produccion
```

2. **Quita la edición de pruebas y sus datos** ([cómo](../../docs/PRUEBA_AISLADA.md#7-quítalo-y-bórralo-todo)), para no confundirte.
3. Abre *FactuDesk Enlace*. Pregunta por la edición real y repite los cuatro pasos del [apartado 3](#3-el-enlace), con otra clave. Dirá que el servidor ya tenía un ordenador: es el de pruebas, contesta que sí.
4. Conecta el móvil otra vez. Los cobros de prueba **no pasan** a los datos reales, aunque quedara alguno sin enviar.

## 8. Si algo no sale

| Qué pasa | Qué hacer |
|---|---|
| Windows no deja abrir el instalador y no ofrece «Más información» | Es el control inteligente de aplicaciones: [punto 2 del ordenador](#1-el-ordenador) |
| «Eso no es una dirección» o «Lo que hay en esa dirección no es el servidor» | Copia otra vez la de *Visit*, entera |
| «El servidor aún no conoce esa clave» | Mira en Cloudflare que hayas pulsado *Deploy*. A veces tarda un minuto. Ha vuelto a copiar la clave: pégala de nuevo |
| «En este ordenador todavía no hay datos de FactuDesk» | Abre FactuDesk y termina su asistente. Los dos tienen que estar en la misma cuenta de Windows |
| «No se puede conectar con el servidor» o «tarda demasiado en contestar», y hay internet | ¿Hay partido de LaLiga? Espera a que acabe, o prueba con otra conexión. [No se pierde nada](ALOJAMIENTO.md#en-españa-puede-dejar-de-contestar-durante-el-fútbol-) |
| El móvil dice «Este código ya no vale» | Han pasado diez minutos o ya se usó. En el Enlace, opción **2** |
| El móvil dice «Aún no hay datos» | En el Enlace, opción **1** |
| Conecta, pero los cobros tardan en salir con la app cerrada | El [segundo plano](#dejar-el-móvil-preparado) |
| «El servidor ya no conoce a este ordenador» o «Se ha activado otro ordenador» | Contesta que sí a «¿Quieres volver a conectar este ordenador?» y repite los cuatro pasos. Si has recuperado una copia, [mira antes el móvil](RECUPERACION.md#se-rompe-o-lo-cambias) |
| «ATENCIÓN: no se está poniendo al día solo» | En el Enlace, opción **4** |
| Otra cosa | Los fallos se apuntan en `%LOCALAPPDATA%\FactuDeskEnlaceDatos\pruebas\registros`. No llevan nombres, importes ni la dirección del servidor |

## 9. Lo que no se ha podido comprobar sin el ordenador ni el móvil

Todo lo demás está probado. Esto se verá por primera vez ese día, y para eso son las casillas de arriba.

| Qué | Hasta dónde se ha llegado | Qué falta |
|---|---|---|
| **FactuDesk 1.0 en tu ordenador** | Se instala y se prueba en cada cambio en ordenadores de GitHub con Windows | [Su propia lista](../../docs/TODO.md#ahora), entera |
| **El Enlace en tu ordenador** | En Windows, con procesador Intel y ARM, sin permisos de administrador y con espacios, eñes y tildes en el nombre de la cuenta: instalar, conectar con el asistente, actualizar con un cobro a medio camino, quitar y volver a poner | Tu Windows, con su antivirus y sus protecciones |
| **La cámara leyendo el código** | La app instalada lee ella sola un código colgado en la pared de una casa simulada, con la cámara de prueba de Android. Aparte, acierta con cientos de fotos torcidas, desenfocadas y de lejos, y se ha leído el que enseña Windows | La cámara del S23 delante de tu monitor |
| **La huella** | La app instalada pide el PIN y se abre con él, en Android 9, 14, 16 y 17 | La huella de verdad |
| **El segundo plano en un Samsung** | En esos Android, con la app cerrada y el teléfono recién encendido, el cobro sale solo | Las reglas propias de Samsung para ahorrar batería |
| **Instalarla con las protecciones de Samsung** | Se instala en los emuladores, y encima de la versión anterior | El Bloqueador automático y *Play Protect* del S23 |
| **Poner la clave en el panel de Cloudflare** | El servidor obedece a la clave nueva en cuanto se cambia. Se ha hecho desde la API, no desde el panel | Los nombres exactos de los botones |
| **Tu operador de internet** | El servidor contesta, y se ha usado de verdad, desde un ordenador que no está en España | Que tu wifi y tu operador móvil no lo corten durante los partidos |
| **Tu volumen** | Medido con dos mil facturas en dos años | Tus facturas. Hay sitio para unas dos mil **al año** |

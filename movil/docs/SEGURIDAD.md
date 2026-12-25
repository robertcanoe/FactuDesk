# Seguridad y protección de datos

Qué se protege, de quién y cómo. El formato exacto del cifrado (§3) lo cumplen el Enlace, en C#, y la app, en Kotlin; los [vectores](../contrato/vectores.json) comprueban que se entienden.

## 1. Qué podría pasar y qué lo impide

| Riesgo | Medida |
|---|---|
| Alguien entra en el servidor, o quien lo aloja mira los datos | **Cifrado de extremo a extremo.** El servidor no tiene la clave. Una prueba busca nombres, NIF e importes conocidos en su base de datos y no puede encontrar ninguno |
| Un extraño llama a la API | Cada aparato tiene su credencial, de 256 bits al azar. El servidor solo guarda su huella SHA-256 |
| El móvil hace más de lo que debe | Cada operación de la API dice qué papel la puede usar. Con la credencial del móvil no se puede publicar, borrar ni conectar otros aparatos. **La operación «emitir» no existe** |
| El servidor devuelve datos manipulados o mezclados | Cada paquete va autenticado con su nombre y su versión, y el `resumen` lleva la suma de todos los demás |
| El servidor devuelve datos antiguos | El móvil no cambia lo que enseña por algo que sea a la vez de una versión y de una fecha anteriores, tampoco después de cerrar la app; la fecha la pone el ordenador, dentro de lo cifrado. Lo nuevo se guarda aparte: nadie puede pisar los datos buenos que ya tiene. Siempre se ve de cuándo son |
| Un dato se estropea en el servidor | El ordenador baja en cada pasada una lista y un PDF, por turnos, y vuelve a subir lo que no esté como lo dejó |
| Se copia o se repite un cobro que viaja | Va atado a su identificador y al aparato que lo creó. Repetirlo no lo duplica |
| Se pierde o roban el móvil | La clave de los datos solo se libera con la huella o el PIN del teléfono, y no se puede sacar de él. Se revoca desde el ordenador ([qué hacer](RECUPERACION.md#lo-has-perdido-o-te-lo-han-robado)) |
| Alguien conecta un móvil a escondidas en tu ordenador | Si FactuDesk tiene PIN, el Enlace lo pide antes de enseñar el código. Al conectar uno dice cuántos hay y cómo se llaman |
| Otra app del móvil curiosea | Los datos están en la carpeta privada de la app y cifrados. El PDF se comparte solo con la app que se elige, solo para leer y sin dejar copia en claro |
| La copia automática de Android los sube a Google | Desactivada en esta app, también al cambiar de teléfono |
| Alguien lee la red | Solo HTTPS. La versión que se instala no admite conexiones sin cifrar |
| Se ve la pantalla en «Recientes» | La app se oculta en esa vista |
| El teclado aprende lo que se escribe y lo sube a la nube | La app le pide que no lo haga, en todos sus campos |
| Otra app se hace pasar por esta | Android solo instala encima una versión con la misma firma. Quién tiene esa firma, en [INSTALACION](INSTALACION.md#4-compilar-y-firmar) |
| Se cuela un secreto en el repositorio, que es público | Ni claves, ni credenciales, ni la firma de la app están en él. `comprobar_secretos.py` mira en cada cambio todos los archivos y la historia entera; también busca NIF y cuentas que no sean los inventados |

### Lo que no cubre

- **Un teléfono infectado, o desbloqueado en manos de otro.** Tampoco impide las capturas de pantalla: la app las permite, para que puedas hacerlas tú. Si usas un asistente que mira la pantalla, ve lo que tú veas.
- **Un programa malicioso en tu cuenta de Windows.** Puede leer lo mismo que FactuDesk y el Enlace, porque los dos se protegen con esa cuenta. Es el mismo riesgo que ya tiene FactuDesk sin el móvil.
- **Que alguien fotografíe el código al conectar.** El código caduca en diez minutos, pero **la clave de los datos que lleva dentro, no**. Sola no sirve: hace falta además entrar en el servidor. Si alguien lo ha visto, *He perdido el móvil* la cambia.
- **Que el proveedor deje de dar servicio.** No se pierde nada: [se publica en otro sitio](RECUPERACION.md#3-el-servidor).

## 2. Papeles y permisos

| | Sin credencial | Móvil | Ordenador |
|---|---|---|---|
| Saber que el servidor está en marcha | Sí | Sí | Sí |
| Leer paquetes y PDF (cifrados) | No | Sí | Sí |
| Publicar, sustituir o borrar paquetes y PDF | No | **No** | Sí |
| Dejar un cobro | No | Sí | No |
| Recoger los cobros | No | **No** | Sí |
| Conectar un móvil nuevo | Con un código de un solo uso | No | Crea el código |
| Ver los aparatos conectados | No | Solo el suyo | Sí |
| Desconectar un aparato | No | Solo el suyo | Cualquiera |
| Borrar todo | No | No | Sí |
| Dar de alta el ordenador | Con la clave de instalación | No | — |

La tabla está escrita también en el código, y una prueba recorre **todas** las combinaciones.

## 3. Cifrado (formato 1)

**Clave raíz:** 32 bytes al azar que crea el Enlace. Llega al móvil en el QR, de pantalla a cámara, sin pasar por el servidor.

**Claves derivadas:** `HKDF-SHA256(clave raíz, sin sal, «FactuDesk movil/1/<uso>», 32 bytes)`. Hay cinco usos: `paquetes`, `documentos`, `operaciones`, `nombres` (el de cada móvil) e `identificadores`.

`identificadores` no cifra nada: da nombre a los PDF. Un PDF se llama en el servidor como los 16 primeros bytes de `HMAC-SHA256(identificadores, SHA-256 del PDF)`. Así, a quien aloja el servidor el nombre no le dice nada, y un PDF distinto o una clave distinta son siempre otro documento.

**Sobre:** todo lo cifrado tiene la misma forma.

```text
46 44 4D 31  │ 12 bytes al azar │ contenido cifrado con AES-256-GCM │ 16 bytes de comprobación
  «FDM1»     │      nonce       │                                   │        etiqueta
```

**Datos autenticados:** no van en secreto, pero si no coinciden el sobre no se abre. Así un paquete no puede hacerse pasar por otro.

| Uso | Datos autenticados | Ejemplo |
|---|---|---|
| `paquetes` | nombre y versión | `FDM1\|paquetes\|facturas-2027\|17` |
| `documentos` | identificador | `FDM1\|documentos\|3f0c…\|1` |
| `operaciones` | identificador y aparato | `FDM1\|operaciones\|9b1e…\|kX2v…` |
| `nombres` | aparato | `FDM1\|nombres\|kX2v…\|1` |

Los datos van en JSON (UTF-8) comprimido con gzip. Los PDF, tal cual. Al descomprimir hay un límite de 32 MB.

## 4. Conectar el móvil

1. El Enlace inventa un código de 128 bits. Al servidor le manda solo su huella, y vale **10 minutos y una vez**.
2. Enseña un QR con la dirección del servidor, el código y la clave raíz.
3. La app lo lee, inventa su propia credencial y se registra con el código. Al servidor le manda la huella de la credencial, no la credencial.
4. El código deja de valer. Si se corta la conexión justo entonces, repetirlo con la misma credencial funciona; con otra, no.

**No hay que fotografiar el QR ni enseñárselo a nadie** ([por qué](#lo-que-no-cubre)).

### La clave de instalación

Es lo que le dice al servidor a qué ordenador tiene que obedecer. Se usa **una vez**, al conectarlo.

| | |
|---|---|
| **Quién la crea** | El Enlace, en tu ordenador, en el [segundo paso](GUIA.md#3-el-enlace): 256 bits al azar, que son 43 caracteres. Cada vez hace una distinta |
| **Por dónde pasa** | El Enlace la deja en el portapapeles y tú la pegas en el panel de Cloudflare. Después se la enseña él al servidor, una vez y por HTTPS, para demostrar que es quien la creó. No sale en la ventana, y no viaja por correo, por este repositorio ni por Claude |
| **Dónde se queda** | Solo en Cloudflare, como [secreto](https://developers.cloudflare.com/workers/configuration/secrets/): cifrada, y ni el panel ni la API la vuelven a enseñar. No está en ningún archivo del ordenador, ni en el móvil, ni en la base de datos del servidor. En el portapapeles sigue hasta que copies otra cosa |
| **Qué permite** | Poner un ordenador en lugar del que haya. Entonces se borra todo lo publicado, se desconectan los móviles y se estrena la clave de los datos. **No permite leer nada** |
| **Si se pierde** | Nada. No hay que guardarla: el Enlace hace otra |
| **Si alguien la ha visto** | Se cambia en el panel por cuarenta letras y números al azar, sin apuntarlos. Lo que ya está conectado sigue conectado |

El 25-12-2026 se siguió una de principio a fin: no aparece en ningún archivo del ordenador ni del servidor, deja de valer en cuanto se cambia, y quien tuviera la buena encontraría el servidor vacío.

### Cuando el móvil se queda fuera

El móvil distingue los dos motivos por los que puede quedarse fuera:

| Le dicen… | Qué hace |
|---|---|
| `DISPOSITIVO_REVOCADO`: lo has desconectado tú | Lo borra todo **menos los cobros que no hubieran salido**. Esos se quedan cerrados con la misma protección, dice cuántos son, y se envían si se vuelve a conectar. No están en ningún otro sitio |
| `ORDENADOR_SUSTITUIDO`: hay otro ordenador | Borra lo descargado, pero conserva los cobros que apuntaste, cifrados, para enviárselos al nuevo cuando lo conectes |

## 5. En el teléfono

Dos claves en el *Android Keystore*, que no salen del aparato (en su chip de seguridad, si lo tiene):

| Clave | Qué protege | Cuándo se puede usar |
|---|---|---|
| De los datos | La clave raíz | **Solo después de identificarse** con la huella o el PIN. También con la cara, en los teléfonos cuya cámara Android da por segura; la del S23, que se sepa, no lo es ⚠ |
| De la conexión | La dirección y la credencial del servidor | Con la app cerrada también, para enviar cobros en segundo plano |

- Lo descargado se queda en el disco **tal como llega, cifrado**. Se abre en memoria y se olvida al bloquear. Fuera de eso solo hay una lista con los nombres de esos archivos y cuándo se publicaron.
- El trabajo en segundo plano solo lleva y trae sobres cerrados. No puede leerlos.
- Hace falta que el móvil tenga bloqueo de pantalla. Si se quita, Android destruye la clave de los datos y hay que volver a conectar. Lo apuntado que no hubiera salido va cerrado para el ordenador desde el principio, así que sale igual en cuanto haya conexión. Hasta entonces solo queda eso en el móvil, y la app lo dice.
- La app no lleva estadísticas de uso, anuncios ni avisos de fallos a terceros. Lo único que pide a la persona es la cámara, para leer el QR, y se puede pegar el código en su lugar. Lo demás se concede al instalar: internet, saber si hay conexión, la huella y poder trabajar en segundo plano.
- El PDF se comparte desde la memoria, con una dirección que cambia cada vez y solo para la app que se elige. Deja de poder leerse cuando la app se cierra o se borran los datos.
- «Borrar los datos de este móvil» los borra en el momento, haya o no conexión. Después avisa al servidor.
- Lo que esté a medio escribir (una búsqueda, la nota de un cobro) se le entrega a Android al salir de la app, para que siga ahí al volver. Android lo tiene en memoria, no en el disco.

## 6. Protección de datos

El **responsable del tratamiento es el autónomo**. Quien aloje el servidor es **encargado**, aunque no pueda leer nada: guardar datos ya es tratarlos. El análisis legal está en [LEGAL_REQUIREMENTS](../../docs/LEGAL_REQUIREMENTS.md#el-móvil-y-la-nube).

| Obligación | Cómo se cumple | Qué falta |
|---|---|---|
| Seguridad adecuada (RGPD, art. 32) | Lo de este documento | |
| Solo lo necesario (art. 5.1.c) | No se publican notas, borradores, cuentas bancarias ni registros de Hacienda. Los clientes bloqueados salen sin nombre | |
| Contrato con el encargado (art. 28) | El de Cloudflare va incluido en las condiciones de la cuenta ([enlace](ALOJAMIENTO.md#3-los-datos)) | |
| Datos en la UE, o con garantías (arts. 44 a 46) | La base de datos se creó para guardar y procesar solo en la UE, y no se puede cambiar. Cloudflare es de EE. UU.: para lo demás, su contrato se apoya en el Marco de Privacidad de Datos y en las cláusulas tipo | |
| Conservar el tiempo justo (art. 5.1.e) | Los cobros se borran del servidor en cuanto el ordenador los recoge, y un PDF, cuando deja de hacer falta. Lo demás se puede borrar entero con una orden: los originales están en el ordenador. Lo borrado sigue siete días, cifrado, en el historial de la base de datos de Cloudflare | |
| Informar a los clientes (art. 13.1.e y f) | El texto está escrito: [qué cambiar](../../docs/PROTECCION_DE_DATOS.md#si-usas-el-móvil) en la información completa | Ponerlo antes de conectar tus datos, y que lo revise tu asesor |
| Registro de actividades (art. 30) | Lo mismo, en el modelo de registro | Ponerlo antes de conectar tus datos |
| Compartir la factura en formato electrónico | La app pregunta antes si no consta que el cliente lo acepte (Reglamento de facturación, art. 9.2). A un particular tiene que constarle de forma expresa (Ley de Consumidores, art. 63.3), y lo dice | |

**Qué puede ver quien aloja el servidor:** cuántos paquetes, PDF y cobros hay, su tamaño y su fecha; que los paquetes se llaman `clientes` o `facturas-2027`, y su versión; y desde qué dirección de internet se conectan los aparatos. No ve nombres, importes, conceptos ni cómo se llama tu móvil.

**Qué queda escrito en cada sitio:**

| | Datos | Registros |
|---|---|---|
| **Servidor** | Todo cifrado con una clave que no tiene | Ninguno: los de Cloudflare están apagados. Solo quedan sus cuentas de cuántas peticiones hubo y cuánto tardaron |
| **Ordenador, carpeta del Enlace** | La clave, la credencial y los cobros del último año, protegidos por tu cuenta de Windows | Los fallos, sin nombres, importes ni direcciones |
| **Móvil** | Los paquetes, los PDF y los cobros, cifrados | La app no escribe nada en el registro de Android. Las bibliotecas que lleva anotan cosas suyas; en cada cambio se comprueba, con la app instalada, que ahí no sale ningún dato |

El **IBAN** no se publica como dato, pero si lo pones en tus facturas está dentro del PDF, cifrado como todo lo demás.

**Conservación legal de las facturas:** los originales siguen en el ordenador. Lo del servidor y lo del móvil son copias de consulta.

## 7. Si pierdes el móvil

Los pasos, y qué pasa con los cobros que tuviera, están en [RECUPERACION](RECUPERACION.md#lo-has-perdido-o-te-lo-han-robado). Lo descargado sigue cifrado y solo se abre con tu huella o tu PIN. Si alguien conociera el PIN, sería una brecha de datos: [qué hacer](../../docs/PROTECCION_DE_DATOS.md#si-se-pierden-o-se-filtran-datos).

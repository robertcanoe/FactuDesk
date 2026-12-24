# Seguridad y protección de datos

Qué se protege, de quién y cómo. El formato exacto del cifrado (§3) lo cumplen el Enlace, en C#, y la app, en Kotlin; los [vectores](../contrato/vectores.json) comprueban que se entienden.

## 1. Qué podría pasar y qué lo impide

| Riesgo | Medida |
|---|---|
| Alguien entra en el servidor, o quien lo aloja mira los datos | **Cifrado de extremo a extremo.** El servidor no tiene la clave. Una prueba busca nombres, NIF e importes conocidos en su base de datos y no puede encontrar ninguno |
| Un extraño llama a la API | Cada aparato tiene su credencial, de 256 bits al azar. El servidor solo guarda su huella SHA-256 |
| El móvil hace más de lo que debe | Cada operación de la API dice qué papel la puede usar. Con la credencial del móvil no se puede publicar, borrar ni conectar otros aparatos. **La operación «emitir» no existe** |
| El servidor devuelve datos manipulados o mezclados | Cada paquete va autenticado con su nombre y su versión, y el `resumen` lleva la suma de todos los demás |
| El servidor devuelve datos antiguos | El móvil no acepta una versión anterior a la que ya tiene. Siempre se ve de cuándo son los datos |
| Se copia o se repite un cobro que viaja | Va atado a su identificador y al aparato que lo creó. Repetirlo no lo duplica |
| Se pierde o roban el móvil | La clave de los datos solo se libera con la huella, la cara o el PIN del teléfono, y no se puede sacar de él. Se revoca desde el ordenador ([qué hacer](#7-si-pierdes-el-móvil)) |
| Otra app del móvil curiosea | Los datos están en la carpeta privada de la app y cifrados. El PDF se comparte solo con la app que se elige, solo para leer y sin dejar copia en claro |
| La copia automática de Android los sube a Google | Desactivada en esta app, también al cambiar de teléfono |
| Alguien lee la red | Solo HTTPS. La versión que se instala no admite conexiones sin cifrar |
| Se ve la pantalla en «Recientes» | La app se oculta en esa vista |
| Otra app se hace pasar por esta | Android solo instala encima una versión con la misma firma. Quién tiene esa firma, en [INSTALACION](INSTALACION.md#4-compilar-y-firmar-la-app) |
| Se cuela un secreto en el repositorio, que es público | Ni claves, ni credenciales, ni la firma de la app están en él. `comprobar_secretos.py` mira en cada cambio todos los archivos y la historia entera; también busca NIF y cuentas que no sean los inventados |

**Lo que no cubre:** un teléfono ya infectado o desbloqueado en manos de otro, y que el proveedor deje de dar servicio. En lo segundo no se pierde nada: se publica en otro sitio.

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

**El QR da acceso a todo mientras vale.** No hay que fotografiarlo ni enseñarlo.

El ordenador se da de alta con una **clave de instalación** que se escribe al montar el servidor. Con ella se puede poner un ordenador nuevo en lugar del anterior; entonces se borra todo lo publicado, se desconectan los móviles y se estrena clave.

El móvil distingue los dos motivos por los que puede quedarse fuera:

| Le dicen… | Qué hace |
|---|---|
| `DISPOSITIVO_REVOCADO`: lo has desconectado tú | Lo borra **todo**, también los cobros por enviar |
| `ORDENADOR_SUSTITUIDO`: hay otro ordenador | Borra lo descargado, pero conserva los cobros que apuntaste, cifrados, para enviárselos al nuevo cuando lo conectes. No están en ningún otro sitio |

## 5. En el teléfono

Dos claves en el *Android Keystore*, que no salen del aparato (en su chip de seguridad, si lo tiene):

| Clave | Qué protege | Cuándo se puede usar |
|---|---|---|
| De los datos | La clave raíz | **Solo después de identificarse** con huella, cara o PIN |
| De la conexión | La dirección y la credencial del servidor | Con la app cerrada también, para enviar cobros en segundo plano |

- Lo descargado se queda en el disco **tal como llega, cifrado**. Se abre en memoria y se olvida al bloquear.
- El trabajo en segundo plano solo lleva y trae sobres cerrados. No puede leerlos.
- Hace falta que el móvil tenga bloqueo de pantalla. Si se quita, Android destruye la clave de los datos y hay que volver a conectar. Lo apuntado que no hubiera salido se intenta entregar antes, cerrado; si no se puede, la app dice cuánto se ha perdido.
- La app no lleva estadísticas de uso, anuncios ni avisos de fallos a terceros. Lo único que pide a la persona es la cámara, para leer el QR, y se puede pegar el código en su lugar. Lo demás se concede al instalar: internet, saber si hay conexión, la huella y poder trabajar en segundo plano.
- El PDF se comparte desde la memoria, con una dirección que cambia cada vez y solo para la app que se elige. Deja de poder leerse cuando la app se cierra.

## 6. Protección de datos

El **responsable del tratamiento es el autónomo**. Quien aloje el servidor es **encargado**, aunque no pueda leer nada: guardar datos ya es tratarlos. El análisis legal está en [LEGAL_REQUIREMENTS](../../docs/LEGAL_REQUIREMENTS.md#el-móvil-y-la-nube).

| Obligación | Cómo se cumple | Qué falta |
|---|---|---|
| Seguridad adecuada (RGPD, art. 32) | Lo de este documento | |
| Solo lo necesario (art. 5.1.c) | No se publican notas, borradores, cuentas bancarias ni registros de Hacienda. Los clientes bloqueados salen sin nombre | |
| Contrato con el encargado (art. 28) | El de Cloudflare va incluido en las condiciones de la cuenta ([enlace](ALOJAMIENTO.md#3-los-datos)) | |
| Datos en la UE, o con garantías (arts. 44 a 46) | La base de datos se creó para guardar y procesar solo en la UE, y no se puede cambiar. Cloudflare es de EE. UU.: para lo demás, su contrato se apoya en el Marco de Privacidad de Datos y en las cláusulas tipo | |
| Conservar el tiempo justo (art. 5.1.e) | Los cobros se borran del servidor en cuanto el ordenador los recoge, y un PDF, cuando deja de hacer falta. Lo demás se puede borrar entero con una orden: los originales están en el ordenador. Lo borrado sigue siete días, cifrado, en el historial de la base de datos de Cloudflare | |
| Informar a los clientes (art. 13.1.e) | | Citar al encargado en la información completa ([modelo](../../docs/PROTECCION_DE_DATOS.md)) |
| Registro de actividades (art. 30) | | Añadir el tratamiento cuando empiece |
| Compartir la factura en formato electrónico | La app avisa si no consta que el cliente lo acepte (Reglamento de facturación, art. 9.2) | |

**Qué puede ver quien aloja el servidor:** cuántos paquetes, PDF y cobros hay, su tamaño y su fecha, y desde qué dirección de internet se conectan los aparatos. No ve nombres, importes ni conceptos.

**Conservación legal de las facturas:** los originales siguen en el ordenador. Lo del servidor y lo del móvil son copias de consulta.

## 7. Si pierdes el móvil

1. **Desde el ordenador**, desconéctalo con el Enlace. Deja de poder entrar en ese momento, se cambia la clave y se publica todo de nuevo. Si el teléfono perdido se conecta, borra sus datos.
2. **Sin el ordenador a mano**, [para el servicio](ALOJAMIENTO.md#4-cómo-está-montado-y-cómo-se-maneja) desde el panel de Cloudflare. El móvil perdido no podrá bajar nada nuevo.
3. Bórralo a distancia con *SmartThings Find* de Samsung o *Encontrar mi dispositivo* de Google.

Lo que ya tuviera descargado sigue cifrado, y solo se abre con tu huella, tu cara o tu PIN. Si alguien conociera el PIN, sería una brecha de datos: [qué hacer](../../docs/PROTECCION_DE_DATOS.md#si-se-pierden-o-se-filtran-datos).

# Arquitectura de FactuDesk Mobile

Cómo se une el móvil con FactuDesk 1.0 **sin tocar el programa de escritorio**, y por qué está hecho así. Revisa el diseño previsto en [docs/ARCHITECTURE.md §16](../../docs/ARCHITECTURE.md#16-preparado-para-el-futuro): conserva sus reglas y cambia lo que la congelación de la 1.0 obliga a cambiar.

Otros documentos: [API](API.md) · [Seguridad y protección de datos](SEGURIDAD.md) · [Alojamiento y costes](ALOJAMIENTO.md) · [Pantallas](PANTALLAS.md) · [Plan y pruebas](PLAN.md).

## 1. En resumen

```mermaid
flowchart LR
    subgraph PC["Ordenador con Windows"]
        FD["FactuDesk 1.0<br/><b>congelado</b>"] --> BD[("Base de datos<br/>cifrada")]
        EN["Enlace<br/>programa aparte"] -->|"lee, y apunta cobros<br/>con las reglas de la 1.0"| BD
    end
    subgraph NUBE["Servidor · siempre encendido"]
        API["API con permisos"] --> D1[("Paquetes, PDF y cobros<br/><b>cifrados: no puede leerlos</b>")]
    end
    subgraph MOV["Móvil Samsung"]
        APP["App de Android"] --- LOC[("Copia cifrada,<br/>para ver sin conexión")]
    end
    EN -->|"1 · publica"| API
    API -->|"2 · descarga"| APP
    APP -->|"3 · deja un cobro"| API
    API -->|"4 · recoge"| EN
```

| Pieza | Carpeta | Con qué | Qué hace |
|---|---|---|---|
| **App** | `android/` | Kotlin y Jetpack Compose | Consulta, apunta cobros y comparte el PDF original. Funciona sin conexión |
| **Servidor** | `servidor/` | TypeScript | Un buzón con permisos. Guarda lo que publica el ordenador y lo que apunta el móvil, sin poder leerlo |
| **Enlace** | `enlace/` | C#, con las bibliotecas de la 1.0 | Publica lo que hay en FactuDesk y apunta en él los cobros del móvil |
| **Contrato** | `contrato/` | OpenAPI, esquemas JSON y vectores | Lo que los tres tienen que cumplir igual |

**Las reglas que no cambian:**

1. **El ordenador es el único que factura y el único que tiene la verdad.** El móvil no emite, numera, corrige ni fabrica facturas, PDF ni QR.
2. **El móvil no toca la base de datos.** Ni la del ordenador ni la del servidor: solo habla con la API.
3. **Nadie llama al ordenador.** Es él quien se conecta. No se abre ningún puerto.
4. **El servidor no puede leer nada.** Todo va cifrado con una clave que solo tienen el ordenador y el móvil.
5. **El servidor no guarda nada único.** Si se borra entero, el ordenador lo vuelve a publicar y el móvil vuelve a enviar sus cobros.
6. **Con dinero no vale «el último que escribe, gana».** Ante la duda no se cambia ningún importe: se pregunta.

## 2. Compatibilidad con FactuDesk 1.0

El diseño anterior metía la sincronización dentro del escritorio, con pantallas y tablas nuevas. **Con la 1.0 congelada no se puede, y no hace falta:** todo lo que se necesita ya está en ella y se puede usar desde fuera.

| El móvil necesita… | Cómo se consigue sin cambiar la 1.0 |
|---|---|
| Facturas, clientes, presupuestos, PDF y totales | El Enlace abre la misma base de datos con las **mismas bibliotecas** (`FactuDesk.Dominio`, `.Aplicacion` e `.Infraestructura`), compiladas desde el código congelado. Lee con una foto fija de los datos: no bloquea al programa |
| Que las cifras coincidan al céntimo | No se recalculan. Salen de los mismos servicios que usan Inicio e Informes |
| Apuntar un cobro | `ServicioCobros.Registrar`: el mismo caso de uso que la ventana de cobro, con sus reglas, sus disparadores y su auditoría. Cada cobro ya lleva un `uid`, y repetirlo no lo duplica |
| Deshacerlo | `ServicioCobros.Anular`. Queda anulado con su motivo; no se borra |
| Recordar qué se ha publicado | Un archivo **propio del Enlace**. En la base de datos de FactuDesk no se crea ni una tabla |

**Salvaguardas:**

- El Enlace solo trabaja con la versión exacta de la base de datos que conoce. Si algún día cambia, se para y lo dice.
- Se ejecuta con la misma cuenta de Windows: la clave de la base de datos está protegida para ella y no sale de ahí.
- Lo único que escribe son cobros y anulaciones de cobros. Una prueba compara la base de datos entera antes y después.
- **No lleva dentro el módulo fiscal.** No puede crear registros, huellas ni códigos QR, ni hablar con la AEAT. El PDF que se comparte es el que hizo FactuDesk al emitir, guardado en su base de datos, que no deja cambiarlo.
- FactuDesk puede estar abierto a la vez: SQLite pone en fila a quien escribe, y el programa vuelve a leer al cambiar de pantalla.
- Una comprobación automática avisa si cambia cualquier archivo del escritorio.

**Comprobado el 25-12-2026, con el módulo fiscal y los PDF de verdad:**

- Dos FactuDesk iguales facturaron lo mismo en los mismos segundos, uno solo y otro con el móvil enviando cobros antes de cada factura. Las 41 facturas y los 46 registros, con su XML, su huella, su encadenado y su QR, salieron **idénticos**. También los PDF, salvo la hora a la que se crea cada archivo, que cambia igual sin móvil.
- Se emitieron 120 facturas seguidas con el Enlace trabajando a la vez sin parar: ni un salto en la numeración, y ningún cobro perdido. La que más tardó, 0,2 segundos.

**Más adelante, si el usuario lo aprueba,** una versión 1.1 podría llevar esto dentro, con su pantalla en Configuración. Sería una versión nueva con su propia declaración responsable. Hasta entonces, el Enlace es un programa aparte y FactuDesk no sabe que existe.

## 3. Qué viaja y cómo

### 3.1 Paquetes: del ordenador al móvil

Un **paquete** es un trozo de información con nombre, versión y contenido cifrado:

| Paquete | Contenido | Cambia cuando… |
|---|---|---|
| `resumen` | Facturado y cobrado por meses y años, por cliente y por trimestre; formas de pago; y **la lista de los demás paquetes con su versión y su suma** | Cambia cualquier otro |
| `clientes` | Ficha, teléfono y lo facturado. Lo que deben se suma de sus facturas | Se toca un cliente o una factura |
| `facturas-2027` | Las de ese año, con sus líneas y cobros | Se emite, cobra, corrige o anula una |
| `presupuestos-2027` | Los de ese año | Cambia uno |
| `cobros-movil` | Qué ha pasado con cada cobro apuntado en el móvil | El ordenador recoge alguno |

- **El `resumen` manda.** El móvil no enseña nada nuevo hasta tener completos todos los paquetes que nombra. Así nunca mezcla una lista de facturas de hoy con unos totales de ayer, aunque se corte la conexión a mitad.
- Los **PDF** van aparte, uno por documento, y no cambian nunca. Se suben los de los dos últimos años y los de cualquier factura sin cobrar.
- Con 500 facturas al año, los datos ocupan unos 100 KB comprimidos. Se descargan solo los paquetes que cambian.
- **No se publica lo que no hace falta:** ni borradores, ni notas internas, ni cuentas bancarias, ni registros de Hacienda, ni las fichas de clientes bloqueados.

### 3.2 Operaciones: del móvil al ordenador

| Operación | Qué pide |
|---|---|
| `COBRO` | Apuntar un cobro, entero o parcial |
| `ANULAR_COBRO` | Deshacer uno hecho desde el móvil |
| `RESOLVER` | Contestar una duda del ordenador: «sí, apúntalo» o «no, descártalo» |

Cada una lleva un identificador que crea el móvil, y si es de los datos de prueba o de los reales: el Enlace rechaza las que no sean de los suyos. Se guarda cifrada en el teléfono **antes** de intentar enviarla, y no se borra hasta que el ordenador dice qué ha hecho con ella.

### 3.3 El viaje completo de un cobro

```mermaid
sequenceDiagram
    participant M as Móvil
    participant S as Servidor
    participant E as Enlace
    participant F as Base de datos de FactuDesk
    M->>M: Guarda el cobro cifrado y lo descuenta de lo pendiente
    Note over M: «1 cobro por llegar al ordenador»
    M->>S: Deja la operación (si se repite, no pasa nada)
    Note over S: El ordenador puede estar apagado días
    E->>S: ¿Hay algo nuevo?
    S-->>E: La operación, cifrada
    E->>F: ServicioCobros.Registrar, con el mismo uid
    E->>S: Publica la factura cobrada y el resultado
    M->>S: ¿Ha cambiado algo?
    S-->>M: Paquetes nuevos
    M->>M: El cobro ya consta: deja de descontarlo por su cuenta
```

El móvil descuenta sus cobros **solo hasta que aparecen en los datos del ordenador**. Como el resultado y la factura llegan en la misma foto, un cobro nunca cuenta dos veces ni desaparece un rato.

## 4. Conflictos

Solo los cobros se escriben en dos sitios, así que solo ahí puede haber conflicto. El Enlace aplica estas reglas, por orden. Son las del diseño anterior, con sus [14 casos](../../docs/TEST_CASES.md#5-cobros-desde-el-móvil):

| | Pregunta | Si es que sí |
|---|---|---|
| 1 | ¿Ya se había apuntado ese identificador? | No se hace nada: ya está |
| 2 | ¿La factura no existe, no está emitida o se anuló? | **Por revisar** |
| 3 | ¿La fecha es futura? | **Por revisar** |
| 4 | ¿Es más de lo que se debe? | **Por revisar**. Cubre la factura ya cobrada y la sustituida por otra |
| 5 | ¿Hay un cobro apuntado en el ordenador o desde otro móvil en esa factura, del mismo importe y con tres días o menos de diferencia? | **Por revisar**: quizá es el mismo |
| 6 | Si no | Se apunta |

**«Por revisar» no cambia ningún importe.** Se pregunta una cosa cada vez, y no se vuelve a preguntar lo ya contestado. **Cada respuesta dice a qué pregunta contesta**, y solo vale si la factura tiene los mismos cobros que al preguntar: si entretanto alguien lo ha apuntado a mano, o se toca dos veces, no se apunta otro, se pregunta de nuevo. La duda **se resuelve en el móvil**, en cualquiera que esté conectado: «Esta factura ya consta cobrada. ¿Es el mismo cobro?». El cobro viaja entero con la pregunta, por si el móvil que lo apuntó se ha perdido. Es un cambio sobre el diseño anterior, que lo preguntaba en el ordenador; así el Enlace no necesita ventanas y se contesta donde se sabe la respuesta.

Mirar lo que se debe y apuntar el cobro ocurre en la misma transacción: entre una cosa y otra no se puede colar un cobro hecho en el ordenador.

**Los cobros del móvil no se pierden:**

| Si… | Entonces |
|---|---|
| Se restaura una copia antigua de FactuDesk | El Enlace recuerda los de los últimos 12 meses. En cada pasada comprueba que siguen ahí y, si falta alguno, lo vuelve a apuntar con las mismas reglas. Los que se anularon a mano, no. Si faltan facturas que el móvil tiene, no publica nada hasta que alguien diga que sí |
| Se rompe el ordenador, con el Enlace dentro | El móvil también los guarda 12 meses. Al conectarlo al ordenador nuevo envía los que no aparezcan en sus facturas. Repetir uno que ya estaba no hace nada |
| Se vacía el servidor, o vuelve a una copia anterior | El Enlace lo publica todo otra vez, y el móvil envía lo que no tenga respuesta. Los números de versión pueden empezar de nuevo: el móvil acepta también lo que lleve una fecha posterior |
| Se estropea algo en el servidor | El Enlace baja en cada pasada una lista y un PDF, por turnos, y vuelve a subir lo que no esté como lo dejó |
| Se corta el cambio de un ordenador a otro | El móvil guarda la clave anterior hasta que ha vuelto a cerrar todos los cobros con la nueva. Si se corta, lo termina al abrir la app |
| Se desconecta el móvil con cobros sin enviar | Se quedan en él, cerrados, y salen al volver a conectarlo |

## 5. El servidor

**Es deliberadamente pequeño y tonto.** No sabe qué es una factura. Sabe quién llama, qué le está permitido, qué versión tiene de cada cosa y qué ha llegado después de qué. El contrato está en [API.md](API.md).

| Decisión | Elegido | Por qué |
|---|---|---|
| Lenguaje | TypeScript | El diseño anterior decía C#. Cambia por dónde se puede alojar: el mismo código funciona en **Cloudflare Workers** (0 €, siempre despierto, sin sistema que mantener y se puede poner en marcha desde un móvil) y en **cualquier servidor con Node** (un VPS, un mini PC en casa). En C# solo cabía lo segundo |
| Base de datos | SQLite: D1 en Cloudflare, un archivo en Node | El mismo SQL en los dos. Sobra para un ordenador y un móvil |
| Dependencias | Ninguna al ejecutarse | Una veintena de rutas no justifican una biblioteca: menos que vigilar y que actualizar |
| Lógica | Separada del alojamiento | `nucleo/` no sabe dónde corre. Cambiar de proveedor es cambiar un adaptador |

**Dónde se aloja lo decide el usuario** ([alternativas y costes](ALOJAMIENTO.md)). No se ha contratado nada.

## 6. La app

### 6.1 Capas

```mermaid
flowchart TB
    subgraph app[":app · Android"]
        UI["Pantallas en Compose"] --> SES["Sesión: qué hay abierto<br/>y cómo va la red"]
        PLAT["Keystore, huella, cámara,<br/>WorkManager, compartir"]
    end
    subgraph datos[":datos · Kotlin sin Android"]
        SYNC["Sincronización"] --> CIF["Cifrado"]
        SYNC --> CLI["Cliente de la API"]
        SYNC --> ALM["Almacén en archivos"]
    end
    subgraph dominio[":dominio · Kotlin sin nada"]
        REG["Facturas, cobros, importes,<br/>reglas y estadísticas"]
    end
    UI --> dominio
    SES --> datos
    SES --> PLAT
    datos --> dominio
```

- **`:dominio`** no depende de nada, ni de Android. **`:datos`** tampoco usa Android: se prueba entero en un ordenador, también contra el servidor de verdad. **`:app`** es lo único que solo corre en un móvil.
- Los módulos hacen cumplir el orden: si el dominio intentara usar la red, no compilaría.
- **`Sesion` es el único estado de la app:** sin conectar, bloqueada o abierta con sus datos. Las pantallas lo dibujan y le piden cosas; no guardan copias de nada.
- Las piezas se unen a mano en un solo sitio (`Contenedor`), como en el escritorio. Una biblioteca de inyección no aporta nada en una app de este tamaño.

### 6.2 Decisiones

| Decisión | Elegido | Por qué |
|---|---|---|
| Datos en el teléfono | **Los mismos paquetes cifrados que se descargan**, abiertos en memoria | Cinco mil facturas son unos megas. Una base de datos obligaría a descifrarlo todo para volver a cifrarlo con otra biblioteca nativa. Así, lo que hay en el disco nunca está en claro |
| Importes | Enteros en céntimos | Igual que en el escritorio. Nunca `Double` |
| Cálculos | Los hace el ordenador | El móvil solo descuenta sus cobros por llegar, y lo dice |
| PDF | Se abre desde la memoria y se comparte por un proveedor propio que descifra al vuelo | El PDF nunca se escribe en claro en el teléfono |
| Segundo plano | WorkManager | Envía los cobros al volver la conexión, aunque la app esté cerrada. **No necesita la clave de los datos**: solo mueve sobres cerrados |
| Red | OkHttp, solo HTTPS | |
| Lector de QR | CameraX y ZXing, sin conexión | Sin servicios de Google ni enviar imágenes a nadie |
| Android mínimo | 9 (API 28) | El del usuario es un Galaxy S23, que salió con Android 13. Se mantiene el 9, que cubre desde el Galaxy S8, porque no cuesta nada: se prueba en cada cambio |

### 6.3 Datos de ejemplo

La app se puede usar entera **sin servidor ni ordenador**, con medio año de facturas inventadas. No son una maqueta: las ha generado el código de FactuDesk 1.0, con sus PDF, y las ha empaquetado el Enlace con el mismo formato y cifrado que los datos de verdad. La app las lee por el mismo camino, y un ordenador imitado
contesta a los cobros con las reglas de §4. Un aviso fijo dice que son datos de ejemplo.

## 7. Decisiones

| N.º | Decisión | Estado |
|---|---|---|
| DM-01 | FactuDesk 1.0 no cambia. Lo une al móvil un programa aparte | Decidida por el usuario; la forma, propuesta aquí |
| DM-02 | El móvil no accede a ninguna base de datos | Decidida por el usuario |
| DM-03 | Kotlin y Jetpack Compose | Decidida por el usuario |
| DM-04 | Cifrado de extremo a extremo | Decidida en el diseño anterior |
| DM-05 | Servidor en TypeScript, que vale para Cloudflare y para Node | Propuesta. Cambia el C# del diseño anterior |
| DM-06 | Las dudas se resuelven en el móvil | Propuesta. Cambia el diseño anterior |
| DM-07 | Todo en `movil/`, dentro del mismo repositorio | Se puede separar en otro cuando se quiera, con su historia |
| **D-18** | Dónde se aloja el servidor, y quién es el titular de la cuenta | Decidida por el usuario el 24-12-2026: [Cloudflare Workers](ALOJAMIENTO.md), plan gratuito, a su nombre. Antes parado que pagar |
| **D-19** | Modelo del Samsung, versión de Android y forma de instalar la app | Galaxy S23, dicho por el usuario. De momento se [instala con el archivo](INSTALACION.md), que es gratis; en 2027 habrá que volver a mirarlo |

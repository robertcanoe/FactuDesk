# Cómo está el proyecto

A 25 de diciembre de 2026. **Lo que se podía hacer sin un ordenador con Windows está hecho.** Hasta que llegue no se añade nada ni se cambia nada, salvo para corregir un fallo de verdad.

Hay tres listas, y cada cosa está solo en una:

| | Qué quiere decir | Quién lo cierra |
|---|---|---|
| **[1. Terminado](#1-terminado-técnicamente)** | Programado y probado con máquinas y datos inventados | Ya está |
| **[2. Falta verlo en tu ordenador y en tu móvil](#2-falta-verlo-en-tu-ordenador-y-en-tu-móvil)** | Funciona en las pruebas, pero nadie lo ha visto donde se va a usar | Tú, siguiendo la guía |
| **[3. Falta la comprobación fiscal](#3-falta-la-comprobación-fiscal)** | Solo lo pueden decir la Agencia Tributaria y un asesor. **Sin esto no se hace ni una factura real** | Tú, con tu certificado y tu asesor |

**Terminar una lista no dice nada de la siguiente.** Que el programa pase todas sus pruebas no quiere decir que Hacienda lo acepte, y que funcione en tu ordenador tampoco.

## 1. Terminado técnicamente

| Pieza | Versión | Cómo se ha probado |
|---|---|---|
| **FactuDesk**, el programa de facturas | 1.0.2, congelada en `52d056d` | En Windows y en Linux, en cada cambio. Se instala, se usa, se actualiza y se desinstala en dos Windows ([resultados](EXPERIMENTS.md)) |
| **Enlace**, lo que lo une con el móvil | 0.3.0 | Igual, y con una cuenta sin permisos de administrador. Se conecta, se actualiza con un cobro a medias y se quita |
| **App** para el Galaxy S23 | 0.9.3 | Instalada en Android 9, 14, 16 y 17 simulados: conectar, cobrar sin conexión, apagar el teléfono y leer el código con la cámara |
| **Servidor** | 0.2.2 | Montado en Cloudflare, gratis y **vacío**. La cadena entera se ha usado allí con datos inventados |

Lo del móvil lo ha revisado además una [auditoría independiente](../movil/docs/AUDITORIA.md) en dos vueltas, hecha por revisores de inteligencia artificial. Lo que encontraron está corregido, salvo unas pocas cosas que se aceptan y se explican allí. No es una certificación.

**El móvil no toca las facturas.** El Enlace solo apunta y anula cobros; no lleva dentro el módulo fiscal, así que no puede crear registros ni códigos QR ([cómo se ha comprobado](../movil/docs/ARQUITECTURA.md#2-compatibilidad-con-factudesk-10)).

## 2. Falta verlo en tu ordenador y en tu móvil

Todo con la **edición de pruebas, datos inventados y sin certificado**. El orden y los pasos están en la [GUIA](../movil/docs/GUIA.md), y ahí se marcan.

| De | Qué falta ver |
|---|---|
| **FactuDesk 1.0.2** | Que tu Windows deje abrir el instalador, con sus protecciones y tu antivirus |
| | La [prueba aislada](PRUEBA_AISLADA.md), y después unos días de uso. Que la prueben también otras dos personas |
| | Una factura impresa en tu impresora: el QR mide entre 30 y 40 mm, y se lee con el móvil |
| | Un correo enviado a ti mismo con tu cuenta, cuando acabes la prueba aislada |
| | Una copia recuperada **en otro ordenador**, con tu hoja |
| **El Enlace** | Instalarlo, y poner la clave de instalación en el panel de Cloudflare |
| | Que se ponga al día solo, también después de reiniciar |
| **La app en el S23** | Instalarla con las protecciones de Samsung |
| | La cámara leyendo el código de tu pantalla, y la huella |
| | Que un cobro salga solo con la app cerrada, a pesar del ahorro de batería de Samsung |
| **Tu internet** | Que tu operador no corte el servidor durante los partidos de fútbol |

La lista entera de FactuDesk está en [TODO](TODO.md#ahora). La del móvil, con hasta dónde se ha llegado en cada cosa, en la [GUIA §9](../movil/docs/GUIA.md#9-lo-que-no-se-ha-podido-comprobar-sin-el-ordenador-ni-el-móvil).

## 3. Falta la comprobación fiscal

**Lo que FactuDesk hace con Hacienda se ha probado contra una imitación escrita para el proyecto.** Aplica las reglas que publica la AEAT y valida cada mensaje con sus esquemas, pero no es la AEAT. Nadie ha comprobado todavía que lo acepte.

| Qué | Con quién | Dónde se explica |
|---|---|---|
| Que la AEAT acepte los registros: facturas, rectificativas, anulaciones y correcciones. Que su página reconozca el QR. Que se recuperen las facturas posteriores a una copia | El **entorno de pruebas de la AEAT**, con tu certificado digital. No tiene efectos | [Experimento E1](EXPERIMENTS.md#e1--hablar-con-la-aeat-de-verdad) |
| Las dudas 6 a 9: qué hace con un NIF que no está en el censo, con el orden de los apellidos, con el QR de un importe negativo y con el recargo de equivalencia | Lo mismo | [LEGAL_REQUIREMENTS §12](LEGAL_REQUIREMENTS.md#12-dudas-abiertas-y-puntos-sin-verificar) |
| La duda 4: cómo seguir la cadena de registros al recuperar una copia | Una consulta a la AEAT | Ahí mismo |
| Las dudas 1, 2, 3 y 5: tu actividad y tu régimen, cómo se declara una rectificativa y el texto al pie de tus facturas. Y que mire una factura y una rectificativa | Tu **asesor** | Ahí mismo |
| La duda 13: que la app y el Enlace quedan fuera del sistema de facturación. Hace falta antes de usar **el móvil** con datos reales, no antes de facturar | Tu asesor, o la AEAT | [El móvil y la nube](LEGAL_REQUIREMENTS.md#el-móvil-y-la-nube) |
| La **declaración responsable**, con tus datos | La firmas tú | [INSTALACION](INSTALACION.md#tus-datos-de-productor) |
| El registro de actividades de tratamiento y la información a tus clientes, con el móvil y Cloudflare | Tú | [PROTECCION_DE_DATOS](PROTECCION_DE_DATOS.md), [SEGURIDAD §6](../movil/docs/SEGURIDAD.md#6-protección-de-datos) |

Para el ensayo con la AEAT hay que crear en tu ordenador otra edición de pruebas, con tus datos de productor. La que tienes lleva uno inventado, y la rechazaría. No hay que programar nada, solo [crearla](INSTALACION.md#qué-hace-falta-para-compilar).

Con todo eso, y con la lista 2 terminada, queda la [puerta de producción](DEVELOPMENT_PLAN.md#4-puerta-de-producción): si falta una sola de sus condiciones, se sigue facturando con el programa de ahora.

## 4. Qué hace falta para recuperarlo, actualizarlo y volver a compilarlo

### Lo que está en GitHub

El código, las pruebas, la documentación, las versiones exactas de cada biblioteca y las órdenes para crear cada pieza. **Se ha comprobado haciéndolo:** el 25-12-2026 se descargó en una carpeta vacía, sin nada guardado de antes, se creó todo otra vez y se comparó con lo entregado.

| Lo entregado | Sale del punto | Hecho con | Al repetirlo |
|---|---|---|---|
| El instalador de FactuDesk | `52d056d` | SDK de .NET 10.0.405, con `--sin-firma` | Idéntico |
| El instalador del Enlace | `16501a0` | SDK de .NET 10.0.116 | Idéntico |
| La app | `45da2e5` | Java 21, Android 37.2 | El mismo programa, archivo por archivo, y la misma firma. La suma del archivo entero sí cambia: las herramientas de Google le añaden la lista de bibliotecas, cifrada de forma distinta cada vez |
| Lo publicado en Cloudflare | `16501a0` | Node 24 | Idéntico |

La suma SHA-256 de cada archivo, para saber que es el bueno:

```text
22443c2620d7cf239afbef2d1e35d5c36820977971e9a0967d0b3c990c2c1d9c  FactuDeskPruebas-win-Setup.exe
571a90819413cbf37dd0a4a7f55a25c743229ad8637a6cc5629a21d9f29bf089  FactuDeskEnlace-win-Setup.exe
f7b12d86d1a6759f8913f1b656c53c66fbb3476be6b1c3fae350b649da32d26b  FactuDeskMobile-0.9.3.apk
```

### Con qué se compila

En Windows 11. También sirve Linux.

| Pieza | Qué hay que instalar | Comprobado |
|---|---|---|
| [FactuDesk](INSTALACION.md#qué-hace-falta-para-compilar) y [el Enlace](../movil/docs/INSTALACION.md#el-enlace-1) | [SDK de .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0) | En Windows y en Linux, en cada cambio |
| [La app](../movil/docs/INSTALACION.md#la-app-1) | Java 21, Python 3, las herramientas de Android y la firma | Igual. En Windows, partiendo de uno sin nada de Android |
| [El servidor](../movil/docs/ALOJAMIENTO.md#publicar-una-versión-nueva) | [Node 24](https://nodejs.org) | Se ha publicado de verdad con Claude. Sin él, solo en seco ⚠ |

### Lo que no está en GitHub, y hay que guardar

El repositorio es público, así que esto no puede estar en él.

| Qué | Dónde tiene que estar | Si se pierde |
|---|---|---|
| **La firma de la app** (`FactuDeskMobile-firma.zip`) | Con las hojas de recuperación, en un USB | Antes de instalar la app, nada: se hace otra. Después, la versión siguiente no se podrá poner encima: habrá que quitar la app y conectarla de nuevo |
| **Los códigos de recuperación de Cloudflare** | Con las hojas, fuera del móvil | Si además pierdes el segundo paso, pierdes la cuenta. Se [monta otra](../movil/docs/RECUPERACION.md#la-cuenta-de-cloudflare), sin perder facturas |
| **La cuenta de GitHub**, con sus códigos de recuperación | Igual | Es donde está el código. Descargarlo en tu ordenador ya es una segunda copia |
| Los instaladores y la app | Donde quieras | Se vuelven a crear, como arriba |
| La dirección del servidor | En la guía privada | Se mira en el panel de Cloudflare |

**Cuando factures de verdad, además:**

| Qué | Dónde tiene que estar | Si se pierde |
|---|---|---|
| **Las copias de FactuDesk y sus hojas** | [Como dice su documento](RECUPERACION.md#lo-que-hay-que-tener) | Se pierden tus datos |
| **El instalador de tu edición real**, `productor.props` y la declaración firmada | Con las copias. No los tiene nadie más | Hay que volver a crearlo desde GitHub, con tus datos de productor. Mientras tanto, las copias se pueden abrir [sin el programa](RECUPERACION.md#abrir-una-copia-sin-el-programa) |
| Tu certificado digital | Donde te diga quien lo emite | Se pide otro |
| La clave con la que se firman las versiones de FactuDesk | La crea y la guarda tu ordenador | La versión siguiente se instala con su instalador en lugar de hacerlo desde el programa |

**No hay que guardar** la clave de instalación del servidor, ni nada del servidor, del móvil ni de la carpeta del Enlace: se crean de nuevo.

# Manual de FactuDesk

Para hacer facturas y presupuestos, saber quién te debe dinero y no perder nada. No hace falta saber de facturación ni de informática. Dentro del programa, **F1** abre la ayuda de cada pantalla.

Los nombres y números de las imágenes son inventados. Cómo es cada pantalla, en [Las pantallas](PANTALLAS.md).

## Tu primer día

Al abrirlo por primera vez, el programa pregunta cinco cosas. Puedes cerrar en cualquier momento y seguir otro día.

1. **Tus datos.** Los que saldrán en tus facturas. A la derecha ves cómo quedan.
2. **Cómo tributas.** Escribe tu oficio y contesta. Si dudas, marca «No lo sé»: queda apuntado para tu asesor.
3. **Numeración.** Si este año ya has hecho facturas con otro programa, di qué número llevaba la última. Usa letras distintas de las del otro programa: así no se repetirá ninguna.
4. **Hacienda.** Elige tu certificado digital. ¿No tienes? Es gratis, y el programa te explica cómo pedirlo.
5. **Copias de seguridad.** Conecta un USB y elígelo. Después imprime las dos **hojas de recuperación** y guárdalas en dos sitios distintos.

<img src="img/tus-datos.webp" width="860" alt="El primer paso del asistente: tus datos y, al lado, cómo queda la factura">

> **La hoja de recuperación es lo más importante de este manual.** Tus datos van cifrados. Si se rompe el ordenador, la copia del USB solo se abre con esa hoja. No hay otra llave, y nadie puede hacerte una.

<img src="img/inicio.webp" width="860" alt="La pantalla de inicio">

## Hacer una factura

1. Pulsa **«+ Nueva factura»**, o `Ctrl+N` desde cualquier sitio.
2. **Elige el cliente.** Los últimos están a un clic. Si es nuevo, «Cliente nuevo».
3. **Escribe el trabajo**: qué has hecho, cuánto y a qué precio, sin IVA. El IVA, la retención, la forma de pago y el vencimiento ya vienen puestos.
4. **«Vista previa y emitir».** Mírala bien. Si falta algo, a la derecha dice qué y te lleva a arreglarlo.
5. **«Emitir factura».** Recibe su número, se guarda para siempre y se comunica a Hacienda.
6. **Imprímela o envíala.** También queda el PDF en tu carpeta `Facturas`.

<img src="img/editor.webp" width="860" alt="Escribir una factura">

Mientras escribes se guarda sola como **borrador**. Un borrador se puede cambiar o descartar. Lo encontrarás en Facturas → Borradores, y en Inicio.

**Una factura emitida no se puede cambiar ni borrar.** Es la ley, no el programa. Si hay un error se corrige con otra factura ([más abajo](#me-he-equivocado-en-una-factura)).

### Trucos

- **¿Tienes el precio con IVA?** En los tres puntos de la línea, «Escribir el precio con IVA…».
- **¿Repites siempre lo mismo?** En los tres puntos, «Guardar en mis productos…». La próxima vez, con dos letras te lo propone.
- **¿Una factura igual cada mes?** En la lista, tres puntos → «Hacer otra igual».
- **Cuentas:** en cantidad y precio puedes escribir `3*14,95`.
- **Fechas:** escribe `15-1-27`, `15/1`, `15 de enero` o `ayer`. Si no la entiende, la casilla se pone en rojo.
- **¿El trabajo fue otro día?** Indícalo en «¿Cuándo se hizo el trabajo?». La fecha de la factura es siempre la de hoy.
- **Con el teclado:** `Ctrl+N`, tres letras del cliente, `Intro`, el concepto, `Tab`, la cantidad… y `Ctrl+Intro` para seguir. `Intro` en el precio crea otra línea.

<img src="img/vista-previa.webp" width="860" alt="Vista previa de una factura">

### Clientes con otro IVA

Cada línea lleva el IVA que usas siempre. Si un cliente lleva **siempre otro**, elígelo en su ficha, en «IVA», y saldrá solo en sus facturas. Si es solo una vez, cámbialo en la línea; ¿no está el que buscas? «Más opciones» → «Ver todos los casos de IVA».

| Cliente | IVA |
|---|---|
| Obra en la que el IVA lo declara el cliente | «El IVA lo declara el cliente (inversión del sujeto pasivo)» |
| Tienda con recargo de equivalencia | «IVA 21 % + recargo 5,2 %», o el de su tipo. Solo si es de un autónomo o de una comunidad de bienes: a una sociedad o a un particular el programa no deja ponérselo |
| Empresa de otro país de la Unión Europea | Marca «Es de otro país» y escribe su NIF-IVA. Se propone «Servicio a empresa de otro país de la UE»; si le vendes productos, «Venta de bienes a empresa de otro país de la UE» |
| Empresa de fuera de la Unión Europea | «Servicio a empresa de fuera de la UE», o «Exportación fuera de la UE» si le envías productos |

**Antes de la primera, habla con tu asesor.** Cada caso tiene sus requisitos, y algunos llevan otra declaración, como el modelo 349.

## ¿Quién me debe dinero?

En Inicio, pulsa **«Pendiente de cobro»**. O en Clientes, **«Me deben dinero»**: sale quién, cuánto y desde cuándo.

<img src="img/me-deben.webp" width="860" alt="Los clientes que deben dinero, con cuánto y desde cuándo">

Cuando te paguen, abre la factura y pulsa **«Registrar cobro»**. Viene puesto el total. Si te han pagado una parte, cambia el importe: el resto sigue pendiente. ¿Lo has apuntado mal? En el historial de la factura, «Anular».

<img src="img/cobro.webp" width="860" alt="Registrar un cobro parcial">

## Me he equivocado en una factura

Ábrela, tres puntos → **«Corregir…»**, y di qué ha pasado. El programa hace lo que manda la ley en cada caso:

| Qué ha pasado | Qué hace |
|---|---|
| El cliente devuelve algo, le haces un descuento o se cancela | Una factura en negativo por esa parte. Si llevaba suplidos y no se los devuelves, borra su línea |
| Pusiste mal el precio, la cantidad u otro dato | Una factura que sustituye a la primera |
| Pusiste un IVA que no era | Lo mismo. A Hacienda se le comunica con otra clave, y por eso va aparte |
| El nombre, el NIF o la dirección están mal | Lo mismo. **Corrige antes su ficha** |
| No debió existir, y el cliente **no la tiene** | La anula |
| No te pagan | Te explica los requisitos. Habla con tu asesor antes de hacer nada |

La primera se conserva siempre. Envía la nueva a tu cliente.

**¿Ya te la había pagado?** Lo que le sobra sale como «A devolver», en Inicio y en Facturas. Cuando le des su dinero, abre la factura y pulsa «Registrar devolución».

**¿La hiciste con tu programa anterior?** Búscala por su número en Facturas. Al no encontrarla, pulsa «Es de mi programa anterior y la quiero corregir» y cópiala tal como está. No se vuelve a comunicar a Hacienda; después se corrige como cualquier otra.

<img src="img/corregir.webp" width="860" alt="Corregir una factura: el programa pregunta qué ha pasado">

## Presupuestos

Se escriben igual que una factura. Al **entregarlo** recibe su número y se guarda el PDF.

- ¿Te pide un cambio? «Editar» y vuelve a entregarlo. Será la revisión 2, y la primera se conserva.
- ¿Te dice que sí? «Aceptado» y después **«Hacer factura»**. Se copia todo; tú solo revisas y emites.

<img src="img/presupuesto.webp" width="860" alt="Un presupuesto entregado, a la espera de respuesta">

## Enviar por correo

La primera vez, «Conectar mi correo». Con Gmail, Yahoo o Apple hace falta una «contraseña de aplicación», que se crea en su web: el programa te dice dónde. La guarda Windows, cifrada.

Si no quieres conectar nada, «Abrir en mi programa de correo»: escribe el mensaje y te abre la carpeta para que arrastres el PDF. **Con Outlook.com y Hotmail es la única forma.**

**A un particular no le mandes la factura por correo sin que lo acepte.** Lo exige la ley, y siempre puede pedirla en papel. El programa te ayuda a pedírselo y apunta cuándo dijo que sí.

<img src="img/correo.webp" width="860" alt="Enviar una factura por correo, con el aviso de que falta la aceptación del cliente">

## Hacienda

No tienes que hacer nada. Cada factura se comunica al emitirla. Abajo a la izquierda ves cómo va:

| Se lee | Significa |
|---|---|
| **Hacienda al día** | Todo comunicado |
| **2 por comunicar** | Están en camino, o esperan a que vuelva internet. Puedes seguir facturando |
| **1 por revisar** | Hay algo que arreglar. Púlsalo: dice qué ocurre y qué puedes hacer |
| **Sin certificado** | Falta elegirlo, en Configuración → Hacienda |
| **Hacienda no lo admite** | Ha contestado que no, casi siempre por el certificado. Púlsalo: dice qué hacer |

Si queda algo por comunicar, lo dice siempre, aunque sea en una segunda línea.

Lo más habitual es que Hacienda no encuentre el NIF de tu cliente. Pregúntale si está bien. Si lo está, pulsa «El NIF es correcto». Si no, «Corregir factura»: al emitir la nueva, la primera deja de salir por revisar.

<img src="img/por-revisar.webp" width="860" alt="Aviso de que Hacienda no encuentra al cliente, con las dos salidas">

El certificado dura cuatro años. Un mes antes de que caduque, el programa avisa. **Renuévalo antes:** se hace por internet. **Con el certificado caducado, o si no está en el ordenador, el programa no te deja emitir** hasta que elijas uno que valga: la ley no lo permite. Quedarte sin internet es otra cosa: puedes seguir facturando.

## Los impuestos, cada trimestre

En **Informes**, elige el trimestre arriba a la derecha:

- **IVA**: lo que has cobrado de IVA, para el modelo 303. Faltan tus gastos: el programa no los lleva.
- **Retenciones**: lo que tus clientes han ingresado por ti.
- **Libro de facturas para Hacienda o tu asesor**: el libro registro, en el formato oficial. Va siempre desde el 1 de enero.

**¿Empezaste a usar el programa a mitad de año?** Aquí solo está lo que has hecho con él. Dale también a tu asesor la lista de tu programa anterior.

Todo se guarda en Excel para mandárselo a tu asesor.

<img src="img/informes.webp" width="860" alt="Informe de ventas de un trimestre">

## Las copias de seguridad

Con lo que elegiste el primer día, **cada vez que cierras el programa se hace una copia en el USB**. Solo tienes que:

- **Dejar el USB conectado** al cerrar. Si no está, el programa avisa y guarda la copia en el ordenador mientras tanto. Cuando lo conectes, saldrá sola.
- **Tener dos USB y turnarlos**, con uno siempre fuera de casa. Un robo o un incendio se llevan el ordenador y lo que haya al lado.
- **Una vez al año, comprobar una**: Configuración → Copias de seguridad → «Comprobar una copia…».

No uses una carpeta de OneDrive, Google Drive o Dropbox: el programa no la acepta. Son datos de tus clientes y se quedan contigo.

**¿Se ha roto el ordenador?** Sigue [estos pasos](RECUPERACION.md#qué-hacer-en-cada-caso). Tardarás más en instalar la impresora.

## Seguridad

Lo que hay dentro del programa y las copias van cifrados. **Los PDF de tu carpeta `Facturas` no**, porque están para que los abras. Si el ordenador puede perderse, activa el cifrado de Windows: *Configuración de Windows → Privacidad y seguridad → Cifrado de dispositivo*, o BitLocker.

Si más gente usa tu ordenador, pon un PIN en Configuración → Seguridad. Si lo olvidas, la hoja de recuperación lo quita.

## Un año nuevo

No hay que hacer nada. El 1 de enero la numeración empieza sola en `F-2028-0001`. Las facturas de otros años siguen ahí: cambia el año arriba a la derecha, en Facturas. Las que te deben salen siempre en «Pendientes», sean del año que sean.

Si empezaste hace poco y tu retención es del 7 %, el programa la pasa sola al 15 % cuando toca, y te avisa.

## Un cliente te pide sus datos, o que los borres

En su ficha, tres puntos:

- **«Guardar todo lo que hay de él…»** crea un archivo con sus datos y sus facturas, para dárselo.
- **«Ha pedido que borre sus datos…»**. Las facturas hay que conservarlas por ley. Se borra lo demás y queda bloqueado. Contéstale en el plazo de un mes.

Qué contestar en cada caso, y lo que tienes que tener preparado, en [Protección de datos](PROTECCION_DE_DATOS.md).

## Si algo falla

| Qué pasa | Qué hacer |
|---|---|
| «No hemos podido hablar con Hacienda», o «Sin conexión» abajo a la izquierda | Nada. Lo reintenta solo cada hora |
| «No encontramos tu certificado» | Instálalo otra vez en Windows y elígelo en Configuración → Hacienda |
| Avisa de que el reloj del ordenador va adelantado o atrasado | Ponlo en hora en Windows antes de emitir: la hora va en la factura |
| «No se ha podido guardar la copia» | Conecta el USB y pulsa «Hacer copia ahora» |
| «Windows no puede abrir tus datos» | Escribe la clave de tu hoja de recuperación |
| «Hay un problema con tus datos» | No toques nada. Recupera la última copia con el botón |
| Otra cosa | Configuración → Ayuda y versión → «Guardar un informe de errores…». No lleva nombres ni facturas |

## Atajos

| Tecla | Hace | Tecla | Hace |
|---|---|---|---|
| `Ctrl+N` | Nueva factura | `Ctrl+P` | Imprimir |
| `Ctrl+B` | Buscar | `Esc` | Cerrar o volver |
| `Ctrl+Intro` | Vista previa, y después emitir | `F1` | Ayuda |

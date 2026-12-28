# Las pantallas

Cómo es FactuDesk, pantalla por pantalla. Para saber cómo se usa está el [manual](MANUAL.md), y para saber por qué es así, el [plan de interfaz](UX_UI_PLAN.md).

- [El primer día](#el-primer-día)
- [Inicio](#inicio)
- [Facturas](#facturas)
- [Escribir una factura](#escribir-una-factura)
- [Una factura emitida](#una-factura-emitida)
- [Clientes](#clientes)
- [Presupuestos](#presupuestos)
- [Productos y servicios](#productos-y-servicios)
- [Informes](#informes)
- [Configuración](#configuración)
- [La ayuda](#la-ayuda)
- [En el móvil](#en-el-móvil)

> [!NOTE]
> Son de la **edición de pruebas**, y las dibujan las pruebas automáticas con nombres, números y facturas inventados. Donde dice que algo se ha comunicado a Hacienda, ha contestado la imitación que usan esas pruebas, [no la Agencia Tributaria](ESTADO.md#3-falta-la-comprobación-fiscal).

## El primer día

| Bienvenida | Tus datos |
| :---: | :---: |
| <img src="img/bienvenida.webp" width="420" alt="Bienvenida, con dos opciones: empezar de cero o recuperar los datos de una copia"> | <img src="img/tus-datos.webp" width="420" alt="Formulario con los datos de quien factura y, al lado, cómo queda la factura"> |
| **Cómo tributas** | **Numeración** |
| <img src="img/tributas.webp" width="420" alt="Preguntas sobre la actividad, la retención y el régimen de IVA"> | <img src="img/numeracion.webp" width="420" alt="El programa pregunta si ya hay facturas de este año y dice cuál será la próxima"> |

Un asistente de cinco pasos pregunta lo que hace falta con palabras corrientes, y se puede dejar para otro día. A «Cómo tributas» se puede contestar «No lo sé»: queda apuntado para el asesor. Después vienen el certificado para Hacienda y las copias de seguridad.

Quien acaba de cambiar de ordenador empieza por **Recuperar mis datos de una copia**.

## Inicio

<img src="img/inicio.webp" width="860" alt="Inicio: avisos de lo pendiente, lo facturado, lo cobrado y lo que falta por cobrar, la facturación por meses y las últimas facturas">

Arriba, lo que pide atención, con su botón. Debajo, lo facturado, lo cobrado y lo que falta por cobrar: cada cifra se pulsa y lleva a su lista. El estado de Hacienda se ve siempre abajo a la izquierda.

## Facturas

<img src="img/facturas.webp" width="860" alt="Lista de facturas, con filtros por estado y dos columnas: el cobro y Hacienda">

El cobro y Hacienda van en columnas distintas, porque una cosa no depende de la otra. Cada estado lleva icono y palabra, nunca solo un color. Lo pendiente y lo vencido sale siempre, sea del año que sea.

## Escribir una factura

<img src="img/editor.webp" width="860" alt="Editor de una factura, con el cliente, las líneas, la forma de pago y los totales">

Primero se elige el cliente. Al hacerlo, el IVA, la retención, la forma de pago y el vencimiento ya vienen puestos: solo falta el trabajo, la cantidad y el precio. Se guarda sola como borrador.

<img src="img/vista-previa.webp" width="860" alt="Vista previa de la factura, con lo comprobado y lo que pasará al emitirla">

Antes de emitir se ve tal como quedará, con lo que se ha comprobado y lo que va a pasar.

| Un cliente nuevo | Cuando falta algo |
| :---: | :---: |
| <img src="img/cliente-nuevo.webp" width="420" alt="Panel para dar de alta un cliente sin salir de la factura"> | <img src="img/no-se-puede-emitir.webp" width="420" alt="Vista previa con el botón de emitir apagado y la lista de lo que falta"> |

Un cliente nuevo se apunta sin salir de la factura, y su NIF se comprueba al escribirlo. Si falta algo, el botón de emitir está apagado, dice por qué y lleva al sitio donde se arregla.

## Una factura emitida

<img src="img/detalle.webp" width="860" alt="Factura emitida, con su documento, su cobro y su historial">

El documento, lo cobrado y todo lo que ha pasado con ella, en orden. Desde aquí se cobra, se envía, se imprime y se corrige.

| Registrar un cobro | Corregirla |
| :---: | :---: |
| <img src="img/cobro.webp" width="420" alt="Registrar un cobro parcial: el programa dice cuánto quedará pendiente"> | <img src="img/corregir.webp" width="420" alt="Corregir una factura: el programa pregunta qué ha pasado"> |
| **Enviarla** | **Hacienda pide revisarla** |
| <img src="img/correo.webp" width="420" alt="Enviar la factura por correo, con el aviso de que falta la aceptación del cliente"> | <img src="img/por-revisar.webp" width="420" alt="Aviso de que Hacienda no encuentra al cliente, con las dos salidas posibles"> |

Para corregir no hay que saber qué es una rectificativa: se dice qué ha pasado, y el programa hace lo que manda la ley en cada caso.

## Clientes

<img src="img/clientes.webp" width="860" alt="Lista de clientes, con lo facturado y lo pendiente de cada uno">

| Quién me debe dinero | La ficha de un cliente |
| :---: | :---: |
| <img src="img/me-deben.webp" width="420" alt="Solo los clientes que deben dinero, con cuánto y desde cuándo"> | <img src="img/ficha.webp" width="420" alt="Ficha de un cliente, con sus cifras y sus facturas"> |

Un cliente con facturas no se borra: se archiva.

## Presupuestos

| La lista | Un presupuesto entregado |
| :---: | :---: |
| <img src="img/presupuestos.webp" width="420" alt="Lista de presupuestos, con el botón Hacer factura en el aceptado"> | <img src="img/presupuesto.webp" width="420" alt="Presupuesto entregado, a la espera de la respuesta del cliente"> |

Se escriben igual que una factura. Cuando el cliente dice que sí, **Hacer factura** lo copia todo.

## Productos y servicios

<img src="img/productos.webp" width="860" alt="Lista de productos y servicios, con su precio y su IVA">

Lo que se repite, para no escribirlo cada vez. Cambiar un precio no toca lo ya hecho.

## Informes

<img src="img/informes.webp" width="860" alt="Informe de ventas por meses de un trimestre, con los botones para exportarlo">

Ventas, por cliente, IVA, retenciones, cobrado y pendiente. Todo sale a Excel, y el libro de facturas, en el formato de la Agencia Tributaria.

## Configuración

| Todo en una lista | Hacienda |
| :---: | :---: |
| <img src="img/configuracion.webp" width="420" alt="Los diez apartados de la configuración, con lo que hay puesto en cada uno"> | <img src="img/hacienda.webp" width="420" alt="Estado de la comunicación con Hacienda y certificado elegido"> |

Cada apartado dice lo que hay puesto sin tener que abrirlo.

## La ayuda

<img src="img/ayuda.webp" width="860" alt="La ayuda, en un panel a la derecha de la pantalla">

**F1** abre la de la pantalla en la que estés, sin salir de ella.

## En el móvil

La app de Android consulta y apunta cobros; no hace facturas. Sus pantallas están en [su documentación](../movil/docs/PANTALLAS.md).

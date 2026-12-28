# Historial de versiones

Las del programa de escritorio. Cada una lleva tres números, como **1.0.2**: principal, novedades y arreglos. La app del móvil, el Enlace y el servidor llevan [los suyos](docs/ESTADO.md#1-terminado-técnicamente).

Ninguna está validada para facturar de verdad ([qué falta](docs/DEVELOPMENT_PLAN.md#4-puerta-de-producción)), y **no se publican instaladores**.

## 1.0.2 · 25 de diciembre de 2026

Corrige lo que encontró una segunda revisión del código. Es la versión congelada, en el punto `52d056d`.

Después de recuperar una copia:

- Manda lo que consta en Hacienda, y cada factura se compara por su huella.
- Una anulación o una corrección que estaba por enviar ya no se da por enviada.
- Una factura enviada, arreglada o anulada después de la copia queda como la tiene Hacienda.
- Dice qué números faltan porque Hacienda rechazó la factura, y deja escribirlas. Antes desaparecían sin avisar.
- Pregunta también por la numeración del año nuevo.

Facturas:

- Un abono puede devolver los suplidos, y nunca más de los que llevaba la factura.
- El recargo de equivalencia solo se admite con quien permite la ley.

## 1.0.1 · 25 de diciembre de 2026

Corrige lo que encontró una revisión legal:

- Sin un certificado instalado y en vigor, la edición real no emite, ni anula, ni vuelve a comunicar. Sin internet sí se puede seguir facturando.
- Una factura rechazada deja de pedirse en cuanto se emite la que la sustituye, y siempre se ve cuántas faltan por comunicar.
- Un precio mal escrito y un IVA que no era se comunican de forma distinta.
- Sin la localidad del cliente no se emite, y si falta el código postal se avisa.
- El libro de facturas pone cada una en el trimestre en que se declara.
- La declaración responsable lleva el código postal y el país.
- Los dos textos del código QR son tan grandes como los datos más grandes de la factura.

## 1.0.0 · 24 de diciembre de 2026

Primera versión completa:

- Facturas con IVA, retención, recargo, descuentos y suplidos. Vista previa, PDF e impresión.
- VERI\*FACTU: registros encadenados, código QR y comunicación con la Agencia Tributaria, probada contra una imitación.
- Correcciones, abonos y anulaciones, preguntando qué ha pasado.
- Presupuestos con revisiones, clientes, productos, cobros, informes y libro de facturas.
- Envío por correo.
- Base de datos y copias cifradas, y recuperación en otro ordenador con una hoja de papel.
- Asistente para el primer día, y ayuda en cada pantalla.
- Instalador para Windows, sin permisos de administrador, y actualización desde el propio programa.

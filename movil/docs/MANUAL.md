# Manual de FactuDesk en el móvil

Para saber quién te debe, apuntar un cobro en el momento y volver a mandar una factura, estés donde estés. **Las facturas se hacen en el ordenador.** Los nombres y números de las imágenes son inventados.

| Inicio | Una factura | Apuntar un cobro |
|---|---|---|
| ![Inicio](img/inicio.png) | ![Una factura](img/factura.png) | ![Apuntar un cobro](img/cobro.png) |

## Probarla sin conectar nada

Abre la app y toca **«Probar con datos de ejemplo»**. Son facturas inventadas de medio año, con sus PDF. Puedes tocarlo todo: no hay nada que estropear. Arriba lo recuerda una banda amarilla.

Los cobros que apuntes los recoge a los pocos segundos un ordenador de mentira, para que veas qué pasa después. **Pruébalo con la factura de Marta Gil Pérez:** ese ordenador «ya tenía» el cobro, y verás cómo pregunta.

Para salir: Ajustes → **«Salir de los datos de ejemplo»**.

## Conectarla con tu ordenador

Antes hay que [ponerlo en marcha](INSTALACION.md#2-ponerla-en-marcha-con-tus-datos) en el ordenador.

1. En el ordenador, escribe `FactuDeskEnlace emparejar`. Sale un código QR.
2. En el móvil, **«Conectar con el ordenador»**, y apunta la cámara al código.
3. Pon la huella, o el PIN. Desde ahora la app se abre así.

El código vale diez minutos y para un solo móvil. **No le hagas una foto ni se lo enseñes a nadie:** mientras vale, da acceso a todas tus facturas.

## Quién te debe

En **Inicio** está lo pendiente, y en rojo lo vencido. Tócalo y sale la lista. En **Clientes** ves lo que debe cada uno; desde su ficha puedes llamarle, escribirle o ver su dirección en el mapa.

Arriba siempre pone **de cuándo son los datos**. Si el ordenador lleva días apagado, la app lo avisa: puede faltar lo último.

## Apuntar un cobro

**Te han pagado todo:** abre la factura, toca **«Cobrada»** y después **«Apuntar cobro»**.

**Te han pagado una parte:** **«Cobro parcial»**, y escribe cuánto. Antes de apuntarlo te dice cuánto quedará. Puedes cambiar el día y la forma de pago.

No importa si no hay cobertura o el ordenador está apagado. Se queda guardado en el móvil, se descuenta de lo pendiente y **llega solo** al ordenador cuando se pueda, aunque cierres la app. En Inicio ves cuántos faltan por llegar.

**¿Te has equivocado?** Abre la factura y toca **«Deshacer»** junto al cobro.

### Cuando el ordenador pregunta

Si algo no le cuadra, no cambia ningún importe: te lo pregunta. En Inicio aparece un aviso, y se contesta con un toque.

| Pregunta | Qué ha pasado |
|---|---|
| ¿Es el mismo cobro? | Ya hay uno igual, apuntado en el ordenador o desde otro móvil. Si es el mismo, se descarta y no se cobra dos veces |
| Es más de lo que se debe | La factura se cobró o se corrigió entretanto |
| La factura se corrigió | Puedes pasar el cobro a la factura nueva |

## Mandar una factura otra vez

En la factura, **«Compartir»**, y elige WhatsApp, el correo o lo que uses. Va **el PDF original**, el mismo que se hizo en el ordenador. Si no consta que ese cliente acepte recibirla en formato electrónico, la app te lo recuerda antes.

Las últimas facturas y las que están sin cobrar se pueden ver sin cobertura. Las más antiguas se descargan al abrirlas.

## Si pierdes el móvil

1. **En el ordenador**, `FactuDeskEnlace desconectar`. El móvil deja de poder entrar y borra los datos en cuanto se conecte.
2. Bórralo a distancia con *SmartThings Find*, de Samsung, o *Encontrar mi dispositivo*, de Google.

Lo que tuviera está cifrado y solo se abre con tu huella o tu PIN. Más en [Seguridad](SEGURIDAD.md#7-si-pierdes-el-móvil).

## Si algo no va

| Qué ves | Qué hacer |
|---|---|
| «Sin conexión» | Nada. Puedes seguir usándola: se pondrá al día sola |
| «El servidor gratuito ha llegado a su límite de hoy» | Nada. Vuelve solo a la hora que dice, y lo que apuntes se guarda y se enviará entonces. No cuesta dinero |
| Un cobro tarda en llegar | Abre la app con conexión. Samsung «duerme» las que se usan poco para ahorrar batería: [sácala de esa lista](INSTALACION.md#1-instalarla-en-el-galaxy-s23) |
| «El ordenador lleva 8 días sin conectarse» | Enciéndelo un rato. Si ya lo está, escribe en él `FactuDeskEnlace estado` |
| «El servidor no reconoce este móvil» | Ajustes → «Volver a conectar», con un código nuevo |
| «Este móvil ya no está conectado» | Se desconectó desde el ordenador. Conéctalo otra vez |
| «Hay un ordenador nuevo en lugar del anterior» | Conéctala con el nuevo. Lo que hubieras apuntado se le envía |
| «Se ha quitado el bloqueo de pantalla» | Ponle otra vez huella o PIN al teléfono, y vuelve a conectarla |
| «El almacén de claves del teléfono no responde» | Vuelve a intentarlo. Si sigue igual, reinicia el teléfono. No se ha perdido nada |

# Pantallas de la app

Parte del [diseño anterior](../../docs/UX_UI_PLAN.md#12-la-app-del-móvil-etapa-4), con las mismas palabras, etiquetas y colores que el escritorio.

## 1. Para qué es

Para resolver de pie, delante de un cliente, lo que hoy obliga a volver a casa: «¿me ha pagado?», «¿cuánto me debe?», «mándame otra vez la factura». Y para apuntar un cobro en el momento.

**Reglas:**

1. **Consulta y cobra. No factura.** No hay botones apagados ni opciones a medias. Quien busque cómo hacer una factura lee «Las facturas se hacen en el ordenador».
2. **Siempre dice de cuándo son los datos:** «Datos del ordenador: hoy, 18:40».
3. **Funciona sin conexión** con lo último que descargó.
4. Se abre con la huella o el PIN del móvil. Con la cara, solo en los que Android da por seguros.
5. Respeta el tamaño de letra, el tema oscuro y TalkBack. Nada que pulsar mide menos de 48 dp ni queda debajo de los botones del teléfono o de la cámara. Con el móvil tumbado, las secciones pasan de abajo a la izquierda, para que quepa la lista. Ninguna situación se distingue solo por el color.

## 2. Recorrido

```mermaid
flowchart LR
    B["Bienvenida"] -->|"Conectar con el ordenador"| Q["Leer el QR"] --> I
    B -->|"Probar con datos de ejemplo"| I["Inicio"]
    I --- F["Facturas"] --- C["Clientes"] --- P["Presupuestos"]
    I --> E["Estadísticas"]
    I --> J["Ajustes"]
    I --> CO["Cobros del móvil"]
    F --> FD["Una factura"] --> PDF["PDF"]
    FD --> CB["Apuntar un cobro"]
    C --> CD["Un cliente"] --> FD
    P --> PD["Un presupuesto"] --> PDF
```

| Pantalla | Qué tiene |
|---|---|
| **Inicio** | Pendiente de cobro y vencido. Facturado este mes y este año, con su gráfico por meses. Lo que necesita atención: cobros por llegar, dudas del ordenador, datos antiguos |
| **Facturas** | Pendientes, vencidas, cobradas y todas, por años. Buscar por número, cliente, NIF o importe. En «Pendientes» el importe es lo que falta por cobrar |
| **Una factura** | Total, cobrado y pendiente. Conceptos, IVA y retención. Sus cobros. Cobrada, cobro parcial, ver y compartir el PDF |
| **Apuntar un cobro** | «Cobrada» son dos toques. «Cobro parcial» pide el importe y dice cuánto quedará. Fecha, forma de pago y nota |
| **Clientes** | Quién debe y cuánto. Buscar. Llamar, escribir o ver su dirección en el mapa |
| **Presupuestos** | Esperando respuesta, aceptados, facturados y rechazados. Su PDF |
| **Estadísticas** | Año contra año, mes a mes, mejores clientes, IVA y retenciones por trimestre, y cuánto se tarda en cobrar |
| **Cobros del móvil** | Los que están por llegar, los apuntados y los que el ordenador no tiene claros, con su pregunta. También los que preguntó a otro móvil |
| **Ajustes** | Conexión, bloqueo, tema, borrar los datos de este móvil, privacidad y licencias |

| Inicio | Estadísticas | Una duda del ordenador |
|---|---|---|
| ![Inicio](img/inicio.png) | ![Estadísticas](img/estadisticas.png) | ![Cobros del móvil](img/cobros-del-movil.png) |

Son capturas de las pruebas, con datos inventados. Las demás, también en oscuro, con la letra al 200 %, en un móvil pequeño y tumbado, salen en `android/app/build/capturas` al probar la app.

## 3. Textos

| Situación | Texto |
|---|---|
| Cobro apuntado | «Apuntado. Llegará al ordenador cuando se encienda», con **Deshacer** |
| Cobros sin recoger | «1 cobro por llegar al ordenador» |
| El ordenador tiene una duda | «Esta factura ya consta cobrada. ¿Es el mismo cobro?» |
| Sin conexión | «Sin conexión. Estos datos son de ayer, 20:30» |
| El servidor gratuito ha gastado lo de hoy | «El servidor gratuito ha llegado a su límite de hoy. Vuelve solo a las 2:00. Lo que apuntes se guarda y se enviará entonces» |
| El ordenador lleva días apagado | «El ordenador lleva 8 días sin conectarse. Puede faltar lo último» |
| Desconectado desde el ordenador | «Este móvil ya no está conectado y se han borrado sus datos». Si algo no había salido, dice cuánto, que se guarda cerrado y que se enviará al volver a conectar |
| No se puede guardar | «No se ha podido guardar. Mira si el teléfono tiene espacio libre e inténtalo otra vez» |
| Datos de ejemplo | Una banda fija: «Datos de ejemplo: nada de esto es real» |
| El cliente no ha aceptado factura electrónica | «No consta que este cliente acepte recibir las facturas en formato electrónico. ¿La compartes de todas formas?» |
| Lo mismo, y es un particular | «Es un particular: la ley exige que acepte expresamente recibir las facturas en formato electrónico, y no consta que lo haya hecho.» Para seguir, «Ha dicho que sí» |
| La factura está anulada | «Esta factura está anulada, y el PDF no lo dice: quien lo reciba puede creer que vale. ¿La compartes de todas formas?» |

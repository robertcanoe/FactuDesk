# Auditoría independiente

Hecha el 24 y el 25 de diciembre de 2026, antes de estrenar nada. La pidió el usuario para todo el conjunto: la app, el Enlace, el servidor de Cloudflare y el protocolo entre ellos.

**Quién la hizo.** Cinco revisores de inteligencia artificial, cada uno con un encargo: el protocolo y el cifrado, el servidor, el Enlace, la sincronización y la app. Trabajaron por separado, sin haber escrito el código, con una copia congelada y la orden de **demostrar cada fallo** haciéndolo ocurrir. Corregido lo que encontraron, **otros dos revisaron los arreglos**. No es una certificación ni la ha hecho una empresa de seguridad.

## Conclusión

- **No hay ningún hallazgo crítico, en ninguna de las dos vueltas.** Un extraño no puede entrar, leer nada ni hacer que cueste dinero. El cifrado aguanta, y en el disco del móvil no hay nada en claro.
- **Los problemas estaban en lo raro:** cortes en mal momento, copias restauradas, móviles y ordenadores que se cambian. En esos casos se podía perder o repetir un cobro, o enseñar un dato viejo, **sin decirlo**.
- **Todo lo que afecta a cobros o a datos está corregido**, y cada arreglo tiene una prueba que falla si se quita. Lo que se ha dejado como estaba, y por qué, [más abajo](#lo-que-se-acepta).

## Lo que se corrigió

### Cobros que se podían perder o repetir

| Qué podía pasar | Ahora |
|---|---|
| Al borrar la nube desaparecían los cobros que el móvil ya hubiera dejado allí | Antes de borrar se recogen y se apuntan |
| Si se cortaba el cambio a un ordenador nuevo, los cobros quedaban cerrados con una clave que ya no existía | El móvil guarda la anterior hasta terminar. Se ha probado cortando en cada punto |
| Al desconectar un móvil con cobros sin enviar, los borraba | Los conserva, cerrados, y salen si se vuelve a conectar |
| Pasar un cobro a la factura corregida lo quitaba de una antes de apuntarlo en la otra | Al revés, entero y con un identificador fijo |
| Un cobro que llegaba estropeado se daba por contestado | No se anota: el móvil lo repite |
| Dos toques muy seguidos podían apuntar dos cobros | Apuntan uno |
| Lo anulado a mano en FactuDesk podía volver al restaurar una copia | Se recuerda que se anuló |
| Un cobro de los datos de prueba podía llegar a los reales | Cada uno dice de qué datos es, y no se mezclan |
| Un apagón justo después de guardar podía dejar el archivo con su nombre provisional | También se asegura el nombre |

### Datos viejos o que no eran

| Qué podía pasar | Ahora |
|---|---|
| Tras restaurar una copia, una factura nueva podía llevar el PDF de otra con el mismo número | Cada PDF se busca por su factura y su momento |
| Una copia antigua borraba del móvil las facturas que faltaban | No se publica hasta que el usuario diga que sí |
| Si el servidor se vaciaba, el móvil no aceptaba los números nuevos y se quedaba con lo viejo | Acepta lo que lleve una fecha posterior |
| Un dato estropeado en el servidor se quedaba así | El ordenador lo comprueba por turnos y lo repara. **Probado en Cloudflare**, dañándolo a propósito |
| Una duda preguntada a un móvil perdido no la podía contestar nadie | Se contesta desde cualquiera |

### Seguridad

| Qué | Ahora |
|---|---|
| Quien robara una credencial de móvil podía llenar la base de datos | Mil operaciones por móvil, contadas dentro de la misma transacción |
| Cualquiera con el ordenador delante podía conectar un móvil | Pide el PIN de FactuDesk, si lo tiene |
| Si se cortaba el cambio de clave, se seguía usando la que se quería dejar | Se termina solo en la orden siguiente |
| El freno contra intentos repetidos frenaba también a quien sí tenía permiso | Solo a quien falla |
| Lo que decía el servidor se enseñaba en la ventana | Solo se cree su código, y el texto es nuestro |
| El teclado podía aprender clientes y notas | La app le pide que no |
| El PDF compartido seguía al alcance de la otra app después de borrar los datos | Se retira al borrarlos |

Hubo además arreglos menores de textos, relojes adelantados, esperas y permisos. Están en los cambios del 24 y el 25 de diciembre.

### En la segunda vuelta, al revisar los arreglos

Nada crítico ni grave. Estaba en cruces poco frecuentes, y también está corregido.

| Qué podía pasar | Ahora |
|---|---|
| Dos toques al contestar una duda, o un «sí» que llega cuando ya se había apuntado a mano, podían apuntar un cobro repetido | Cada respuesta dice a qué pregunta contesta, y solo vale si la factura sigue igual que al preguntar |
| Quitar el bloqueo de pantalla sin cobertura perdía lo que no hubiera salido, y lo decía | Sale solo al volver la red |
| Quien controlara el servidor podía estropear los datos guardados en el móvil y ponerle en su lugar unos de hace días | Lo nuevo se guarda aparte, y ni al volver a abrir la app se acepta algo anterior |
| Al estrenar ordenador con una copia antigua no se avisaba de las facturas que solo quedaban en el móvil | Lo avisa antes de sustituir al anterior |
| Si el servidor dejaba de conocer al ordenador, desde la ventana del Enlace no se podía ni salir ni volver a conectar | Ofrece volver a conectar, y siempre deja desactivarlo |
| Un cobro estropeado en el servidor impedía recoger los demás | Se aparta, y el móvil lo repite |
| Con la pregunta del PIN olvidada en la ventana, la tarea de Windows no hacía nada | Se pregunta antes de reservar el turno |
| «Cobrado este mes» contaba dos veces un cobro apuntado en los dos sitios, hasta la pasada siguiente | Cuenta lo que falta por cobrar, como «Pendiente» |

Uno de los dos cortó el programa en 116 momentos distintos y probó 120 secuencias al azar; el otro, 688 cobros desde cinco hilos a la vez y 4.000 secuencias. **Ningún cobro perdido.**

## Lo que se acepta

| Qué | Por qué |
|---|---|
| El código QR lleva la clave de los datos, y esa clave no caduca | Es lo que permite que el servidor no la conozca. Sola no sirve, y se cambia con «He perdido el móvil» |
| Quien aloja el servidor ve cuántas cosas hay, su tamaño, y que un paquete se llama `facturas-2027` | No dice nada de nadie, y ocultarlo complicaría cada error |
| Otro programa de la misma cuenta de Windows puede leer lo del Enlace | Ya puede leer lo de FactuDesk. Lo protege Windows, no estos programas |
| La app deja hacer capturas de pantalla | Sirven para enseñarle algo a un cliente. Solo se oculta en «Recientes» |
| Unas dos mil facturas al año es el máximo | Muy por encima de lo previsto. Partir los paquetes ahora sería añadir riesgo sin necesidad |
| Un cartel hecho a propósito, con cientos de esquinas de código QR, puede bloquear la cámara de la app | Solo pasa en la pantalla de conectar. Se cierra la app y ya está |
| Si al conectar otro ordenador había un envío atascado más de medio minuto, hay que poner la huella otra vez | Es Android quien pone ese plazo. No se gasta el código |
| Lo que se está escribiendo se le entrega a Android al salir de la app | Para que siga ahí al volver. No llega al disco |

## Cómo se sabe que las pruebas sirven

Una prueba que no falla nunca no prueba nada. Se estropeó el código a propósito, línea a línea, para ver si alguna se enteraba.

| Parte | Pasaban inadvertidos en la auditoría | Estropicios probados después | Pasan inadvertidos ahora |
|---|---|---|---|
| Servidor | 22 de 44 | 49 | 1: quitar un seguro que está puesto dos veces |
| Enlace | 11 de 24 | 55 | Ninguno |
| App | 19 de 32 | 107 | Ninguno |

Las pruebas automáticas que se repiten en cada cambio: 76 del servidor, 133 del Enlace y 161 de la app, además de las que se hacen con todo instalado en Windows y en cuatro versiones de Android.

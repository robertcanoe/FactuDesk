# Protección de datos

Lo que tiene que tener hecho quien factura, con modelos para rellenar. **El responsable de los datos de tus clientes eres tú**, no el programa. Son modelos: que los revise tu asesor ⚠. Lo que va entre `{llaves}` se cambia por tus datos, **en tu ordenador, nunca en este repositorio**.

El porqué de cada cosa está en [LEGAL_REQUIREMENTS §4.12](LEGAL_REQUIREMENTS.md#412-protección-de-datos-rgpd-y-lopdgdd).

## Qué hay que hacer

- [ ] Rellenar el [registro de actividades](#registro-de-actividades-de-tratamiento) y guardarlo. No se envía a nadie: se enseña si lo piden
- [ ] Revisar el texto al pie de tus facturas y presupuestos: Configuración → Mis datos
- [ ] Tener a mano la [información completa](#información-completa-para-quien-la-pida), por si un cliente la pide
- [ ] **Si usas el móvil,** cambiar los dos modelos [como se explica aquí](#si-usas-el-móvil), antes de conectarlo con tus datos de verdad
- [ ] Poner contraseña a tu usuario de Windows, y activar el cifrado del disco si el ordenador puede perderse
- [ ] Saber qué hacer si [te roban el ordenador o un USB](#si-se-pierden-o-se-filtran-datos)

## Registro de actividades de tratamiento

Lo pide el art. 30 del RGPD. Hay una excepción para empresas pequeñas, pero no vale si el tratamiento **no es ocasional**, y facturar no lo es.

> **Responsable:** {nombre y apellidos}, NIF {NIF}. {Dirección}. {Correo} · {Teléfono}
>
> | | Actividad: clientes, presupuestos y facturas |
> |---|---|
> | **Para qué** | Hacer presupuestos y facturas, cobrarlas y cumplir las obligaciones fiscales y contables |
> | **Por qué se puede** | Contrato con el cliente, u oferta que él ha pedido (RGPD art. 6.1.b), y obligación legal de facturar y conservar (art. 6.1.c). Enviar la factura por correo, con su aceptación |
> | **De quién** | Clientes y personas que piden presupuesto. Si son empresas, sus personas de contacto |
> | **Qué datos** | Nombre, NIF, dirección, correo, teléfono, lo facturado, lo cobrado y las notas que se escriban. **Ninguna categoría especial:** no se apuntan datos de salud, ideología ni parecidos, tampoco en las notas |
> | **A quién se comunican** | Agencia Tributaria, por obligación. {Mi asesor.} El banco, si se cobra por recibo |
> | **Quién los trata por encargo** | {Mi proveedor de correo, si envío facturas por él.} {Mi asesor, si lleva la contabilidad.} Nadie más: el programa y las copias están en equipos propios. {Con el móvil, [cambia](#si-usas-el-móvil).} |
> | **Fuera de la Unión Europea** | No. {Revisar el proveedor de correo.} {Con el móvil, [cambia](#si-usas-el-móvil).} |
> | **Cuánto tiempo** | Facturas y registros: el que obliga la ley, al menos 4 años desde que acaba el plazo de la declaración, y 6 desde el último asiento. Un cliente o un presupuesto sin factura: {2 años} desde el último contacto |
> | **Medidas de seguridad** | Base de datos y copias cifradas. Contraseña de Windows {y PIN en el programa}. Copias comprobadas en {dos USB que se turnan, uno fuera del negocio}. Clave de recuperación en papel, en dos sitios. Registro de lo que se hace |
>
> Fecha: {día}. Se revisa cada año, o si cambia algo.

## Información completa para quien la pida

El pie de tus documentos lleva la básica. Si alguien pide más, mándale esto (RGPD art. 13):

> **Quién tiene tus datos:** {nombre y apellidos}, NIF {NIF}, {dirección}, {correo}.
>
> **Para qué y por qué:** para hacerte presupuestos y facturas y cobrarlas, porque lo hemos acordado o me lo has pedido, y para cumplir mis obligaciones con Hacienda.
>
> **A quién se los doy:** a la Agencia Tributaria, porque la ley obliga, {y a mi asesor}. No los vendo ni los uso para publicidad. No salen de la Unión Europea. {Con el móvil, [cambia](#si-usas-el-móvil).}
>
> **Cuánto tiempo:** los de las facturas, mientras la ley obligue a guardarlas. Los demás, hasta que dejen de hacer falta o me pidas que los borre.
>
> **Tus derechos:** puedes pedirme verlos, corregirlos, borrarlos, llevártelos, limitar su uso u oponerte, escribiendo a {correo}. Si aceptaste recibir las facturas por correo, puedes cambiar de opinión cuando quieras. Si crees que no lo hago bien, puedes reclamar en la Agencia Española de Protección de Datos, www.aepd.es.

## Si usas el móvil

Con FactuDesk Mobile, una copia de tus clientes y tus facturas está también en **Cloudflare**, para que la lea tu teléfono. Va cifrada y Cloudflare no puede abrirla ([cómo](../movil/docs/SEGURIDAD.md)), pero guardar datos ya es tratarlos: es tu encargado (RGPD, art. 28), y hay que decirlo (arts. 13 y 30). Cambia esto en los dos modelos:

| Dónde | Qué poner |
|---|---|
| Registro, «Quién los trata por encargo» | En lugar de «Nadie más…»: «Cloudflare, Inc. (101 Townsend Street, San Francisco, Estados Unidos), que guarda la copia que se ve en el móvil, cifrada y sin poder leerla. Contrato: su anexo de tratamiento de datos. Nadie más: el programa y las copias de seguridad están en equipos propios» |
| Registro, «Fuera de la Unión Europea» | En lugar de «No»: «La copia del móvil se guarda y se procesa en la Unión Europea, pero Cloudflare es una empresa de Estados Unidos. Su contrato se apoya en el Marco de Privacidad de Datos entre la UE y Estados Unidos y en las cláusulas tipo de la Comisión Europea» |
| Registro, «Medidas de seguridad» | Añade: «Lo que va al móvil sale del ordenador ya cifrado, y la app se abre con huella o PIN» |
| Información completa, «A quién se los doy» | En lugar de «No salen de la Unión Europea»: «Para verlos en mi móvil, Cloudflare guarda en la Unión Europea una copia cifrada, que no puede leer. Es una empresa de Estados Unidos, y su contrato lleva las garantías que pide la ley europea: el Marco de Privacidad de Datos y las cláusulas tipo de la Comisión. Puedes leerlo en www.cloudflare.com/cloudflare-customer-dpa» |

El [contrato](https://www.cloudflare.com/cloudflare-customer-dpa/) va dentro de las condiciones que se aceptan al crear la cuenta, también en la gratuita. Guarda una copia en PDF junto al registro. ⚠ Que tu asesor revise cómo se cuenta lo de Estados Unidos.

## Si un cliente ejerce sus derechos

Hay que contestar **en un mes** (RGPD art. 12.3), aunque la respuesta sea que no se puede.

| Pide | En el programa | Qué contestar |
|---|---|---|
| Ver o llevarse sus datos | Su ficha → tres puntos → «Guardar todo lo que hay de él…» | Mándale el archivo |
| Corregirlos | «Editar» | Que está hecho. Las facturas ya emitidas no cambian; si una está mal, se rectifica |
| Borrarlos, **sin** facturas | «Quitar este cliente…» | Que se han borrado |
| Borrarlos, **con** facturas | «Ha pedido que borre sus datos…» | Que la ley obliga a conservar las facturas, que lo demás se ha borrado y que lo que queda está bloqueado: solo para Hacienda o un juez |
| No recibir facturas por correo | En su ficha, quita la marca de que lo ha aceptado | Que las recibirá en papel |

En las copias de seguridad de antes siguen sus datos, y la última de cada año se conserva siempre. Están cifradas y no se usan para otra cosa. Si alguna vez restauras una copia anterior a su petición, **vuelve a hacerlo**.

## Si se pierden o se filtran datos

Un USB con copias, el ordenador, o una factura enviada a quien no era.

1. **Apunta** qué ha pasado, cuándo, de quién eran los datos y qué has hecho. Siempre, aunque parezca poco (RGPD art. 33.5).
2. **¿Estaban cifrados?** Las copias y la base de datos lo están. Si no se ha perdido también la hoja de recuperación, nadie puede leerlos y el riesgo es bajo. **Los PDF de la carpeta Facturas no lo están**, salvo que hayas activado el cifrado de Windows.
3. **Si hay riesgo para alguien,** hay que avisar a la Agencia Española de Protección de Datos **en 72 horas** desde que lo sabes, en www.aepd.es. Si el riesgo es alto, también a los afectados.
4. Si se ha visto la hoja de recuperación, haz una nueva: Configuración → Copias de seguridad.

Ante la duda, pregunta a tu asesor ese mismo día.

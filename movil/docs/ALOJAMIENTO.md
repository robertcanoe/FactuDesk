# Dónde vive el servidor

**Decidido por el usuario el 24-12-2026 (D-18): Cloudflare Workers y D1, en el plan gratuito y con una cuenta a su nombre.** Ese mismo día quedó montado y probado, **solo con datos de ejemplo**. Los datos reales esperan a que haya un ordenador con Windows y se pueda validar todo.

Su dirección no se escribe aquí, porque el repositorio es público. No es un secreto, pero así nadie tiene por qué encontrarla.

## 1. Por qué no puede costar dinero

El usuario prefiere que el servicio **se pare** antes que pagar. Lo garantizan, por orden:

| Barrera | Cómo funciona |
|---|---|
| **La cuenta no tiene tarjeta** | Sin forma de pago no se puede contratar nada: Cloudflare la [exige](https://developers.cloudflare.com/billing/get-started/create-billing-profile/) para cualquier compra |
| **El plan gratuito se para solo** | Al llegar a un límite da error hasta las 00:00 UTC. No pasa a otro plan: [el de pago](https://developers.cloudflare.com/workers/platform/pricing/) hay que comprarlo a mano |
| **La configuración es una lista cerrada** | Una prueba automática falla si alguien añade a [`wrangler.jsonc`](../servidor/wrangler.jsonc) cualquier otro servicio, aunque sea sin querer |
| **Publicar comprueba antes la cuenta, y después lo que ha quedado** | Pide un ajuste que Cloudflare solo admite en el plan de pago. Si lo admite, o si R2 está activado, **no sube nada**. Tampoco si ve una suscripción de pago, cuando tiene permiso para mirarlo. Al acabar vuelve a leer la configuración: si hay algo de más, lo dice |
| **La app y el Enlace no insisten** | Al llegar al límite esperan y dicen a qué hora vuelve. Lo apuntado queda guardado |

**Qué no hay que tocar en el panel de Cloudflare:** ni añadir una tarjeta, ni «Workers Paid», ni «Enable» o «Upgrade», ni R2, ni comprar un dominio. Nada de eso hace falta. Si algún día se quisiera, primero se decide.

## 2. Los límites, y lo que se gasta

Leídos en la documentación de Cloudflare el 24-12-2026: [Workers](https://developers.cloudflare.com/workers/platform/limits/), [precios de D1](https://developers.cloudflare.com/d1/platform/pricing/) y [límites de D1](https://developers.cloudflare.com/d1/platform/limits/). Lo gastado está medido, y
[una prueba](../servidor/pruebas/gratis.prueba.ts) lo repite en cada cambio con dos mil facturas en dos años, que es mucho más de lo previsto.

| Límite al día | Plan gratuito | Un día normal | El primero, publicándolo todo | Un día imposible |
|---|---|---|---|---|
| Peticiones | 100.000 | 0,8 % | 3,6 % | 19,2 % |
| Filas leídas | 5.000.000 | 3,3 % | 7,9 % | 10,4 % |
| Filas escritas | 100.000 | 0,2 % | 4,2 % | 11,9 % |

*Un día normal:* el ordenador encendido diez horas y la app abierta una. *Un día imposible:* todo encendido 24 horas, cinco móviles y cambios cada cuarto de hora.

| Otros límites | Plan gratuito | Uso |
|---|---|---|
| Tamaño de la base de datos | 500 MB | 157 MB con dos mil PDF. El Enlace no pasa de la mitad: si no caben todos, deja los más recientes |
| Cálculo por petición | 10 ms, con [algo de margen](https://developers.cloudflare.com/workers/platform/limits/#cpu-time) de vez en cuando | Medido por Cloudflare en el servidor de verdad: 2 ms lo normal, 2,4 al guardar un PDF de 60 KB, 3,6 al listar mil y 7,2 al guardar 500 KB, que es el máximo que se admite. La primera petición después de un rato puede pasar de 10, y nunca ha fallado |

Una factura en PDF ocupa unos 60 KB; con el logotipo más pesado que admite FactuDesk, 335. Las facturas de un año, con mil de cinco líneas, 170: como no pueden pasar de 500, **hay sitio para unas dos mil facturas al año**. Con más, el Enlace lo diría y habría que partirlas.

En la documentación de Cloudflare no se ha encontrado ninguna norma que borre lo que lleva tiempo sin usarse. Se puede dejar montado hasta que haya ordenador.

### Qué pasa al llegar a uno

| Límite | Qué contesta | Qué ve el usuario |
|---|---|---|
| Peticiones de hoy | Cloudflare, con su error 1027, antes de llegar al servidor | «El servidor gratuito ha llegado a su límite de hoy. Vuelve solo a las 1:00». En verano, a las 2:00 |
| Lecturas de hoy | El servidor, con `LIMITE_DIARIO` | Lo mismo |
| Escrituras de hoy | Igual, pero **lo publicado se sigue leyendo** | Lo mismo, al enviar un cobro |
| Espacio | El servidor, con `SIN_SITIO` | Algún PDF no está en el móvil. Las cifras y los cobros, sí |

Un desconocido que encontrara la dirección podría agotar las peticiones de un día llamando cien mil veces. No vería nada ni costaría nada: el servicio volvería a medianoche.

### En España puede dejar de contestar durante el fútbol ⚠

Un juzgado permite a LaLiga pedir a los operadores españoles que bloqueen direcciones de internet mientras hay partidos. Muchas son de Cloudflare, y las comparten miles de páginas que no tienen nada que ver: LaLiga tiene hasta [un buzón para los afectados](https://www.laliga.com/es-GB/noticias/laliga-pone-un-buzon-a-disposicion-de-los-clientes-de-cloudflare-afectados-por-los-bloqueos). Según [la](https://especialistasweb.es/cloudflare-laliga-bloqueos/) [prensa](https://seomanal.es/industria/laliga-bloquea-cloudflare-por-que-cae-tu-web-cuando-hay-futbol-y-que-hacer/), en diciembre de 2026 seguía pasando y está autorizado hasta el final de la temporada, en junio de 2027.

**No se sabe si le tocará a este servidor**, y solo se puede comprobar desde una conexión española. Si le toca, no se pierde nada: la app dice «Sin conexión» y enseña lo último que bajó, los cobros esperan en el móvil y el ordenador lo vuelve a intentar cada cuarto de hora. Vuelve al acabar los partidos, y a veces basta con pasar del wifi a los datos del móvil. Si molestara de verdad, la salida es [alojarlo en otro sitio](#5-las-otras-opciones), y eso lo decide el usuario.

## 3. Los datos

- **Se guardan y se procesan en la Unión Europea.** La base de datos se creó con [esa condición](https://developers.cloudflare.com/d1/configuration/data-location/), que no se puede cambiar después. El programa que contesta corre en el centro de Cloudflare más cercano a quien llama.
- **Llegan cifrados y Cloudflare no los puede leer** ([SEGURIDAD](SEGURIDAD.md)). Se ha mirado en la base de datos de verdad.
- **El contrato de encargado** que exige el RGPD va incluido en las [condiciones](https://www.cloudflare.com/terms/) que se aceptan al crear la cuenta, también en la gratuita: es su [anexo de tratamiento de datos](https://www.cloudflare.com/cloudflare-customer-dpa/), versión 6.4, de 3-4-2026.
- **Lo que se borra sigue siete días** en el [historial](https://developers.cloudflare.com/d1/reference/time-travel/) con el que Cloudflare permite volver atrás. También cifrado.
- Cloudflare dice que las direcciones gratuitas `workers.dev` son para [proyectos personales que no sean críticos](https://developers.cloudflare.com/workers/configuration/routing/workers-dev/). Este no lo es: si faltara, FactuDesk seguiría facturando y la app, enseñando lo último que bajó.

## 4. Cómo está montado y cómo se maneja

Un programa, una base de datos y una dirección. Sin tareas programadas, sin registros de uso y sin direcciones de prueba.

| Para… | Se hace así |
|---|---|
| Publicar una versión nueva | [Con Claude, o sin él](#publicar-una-versión-nueva) |
| Poner la clave de instalación | La crea el Enlace, y [dice dónde pegarla](GUIA.md#3-el-enlace): *Workers & Pages → factudesk-movil → Settings → Variables and Secrets → Edit*. Al menos 32 caracteres al azar. **La que hay puesta no la conoce nadie**, a propósito: hasta que se cambie, ningún ordenador se puede dar de alta |
| Parar el servicio | En el panel: *Workers & Pages → factudesk-movil → Settings → Domains & Routes*, y desactivar `workers.dev`. Se vuelve a activar igual |
| Borrarlo todo | `FactuDeskEnlace borrar-nube` en el ordenador, o borrar la base de datos en el panel |
| Ver lo gastado | En el panel: *Workers & Pages → factudesk-movil → Metrics*, y lo mismo en *D1*. Cloudflare avisa por correo si D1 llega a su límite |
| Quitarle el acceso a Claude | [En dos pasos](#quitarle-el-acceso-a-claude), y el servidor sigue igual |

La cuenta tiene la verificación en dos pasos.

### Quitarle el acceso a Claude

1. Entra en [las autorizaciones de tu perfil](https://dash.cloudflare.com/?to=/profile/access-management/authorization) de Cloudflare.
2. En la fila de Claude, pulsa **Revoke**. Es lo que [indica Cloudflare](https://developers.cloudflare.com/fundamentals/oauth/authorizing-an-application/), y con eso ya no puede entrar. ⚠ Puede salir con otro nombre, como «Cloudflare MCP»: es la única aplicación que has autorizado para este proyecto.

El conector se puede quitar también en [Claude](https://claude.ai/customize/connectors), pero lo que cierra la puerta es el paso 2.

**El servidor no se entera.** El programa, la base de datos y la clave son de tu cuenta: el permiso de Claude solo sirve para manejarlos, y nunca ha servido para la facturación. El programa publicado no lleva ninguna credencial de Cloudflare ni llama a nadie; el Enlace y la app hablan con él, no con Claude. Para verlo, abre en el navegador la dirección del servidor acabada en `/v1/estado`: tiene que contestar `factudesk-movil`.

Lo único que se pierde es que Claude pueda publicar otra versión o mirar qué pasa si algo falla. Para el día del ordenador no hace falta. Si algún día lo necesitas, se conecta otra vez en un minuto.

### Publicar una versión nueva

**Con Claude**, que es como se ha hecho siempre: `npm run -s preparar-despliegue`, en `servidor/`, escribe lo que hay que darle al conector de Cloudflare. Antes de subir nada comprueba que la cuenta sigue siendo gratuita, y conserva los datos, la clave y la dirección.

**Sin Claude**, con la herramienta de Cloudflare y [Node 24](https://nodejs.org). ⚠ Solo se ha probado en seco, sin llegar a publicar:

1. En `movil/servidor/wrangler.jsonc`, cambia los ceros de `database_id` por el identificador de la base de datos. Está en el panel, en *D1 → factudesk-movil*. **No subas ese cambio a GitHub.**
2. En la carpeta `movil/servidor`:

```text
npm ci
npx wrangler login
npx wrangler deploy
npx wrangler logout
```

La clave [se conserva](https://developers.cloudflare.com/workers/wrangler/commands/workers/), y los datos también. Si la base de datos no existiera, antes hay que crearla en la Unión Europea: `npx wrangler d1 create factudesk-movil --jurisdiction eu`.

En los dos casos, la base de datos se pone al día sola la primera vez que alguien llama.

### Qué credenciales existen

Comprobado el 25-12-2026:

| | Dónde está | Para qué |
|---|---|---|
| La [clave de instalación](SEGURIDAD.md#la-clave-de-instalación) | Solo en Cloudflare, como secreto. El panel no la enseña | Dar de alta el ordenador, una vez |
| La credencial del ordenador y la de cada móvil | En ellos, protegida por Windows o por el teléfono. El servidor guarda su huella | Hablar con el servidor |
| La clave de los datos | En ellos. **En Cloudflare, nunca** | Cifrar y descifrar |

No hay ninguna clave de la API de Cloudflare. La que se creó el 24-12-2026 se borró cinco minutos después, y el registro de auditoría de la cuenta no tiene ni una acción hecha con ella.

## 5. Las otras opciones

Se compararon el 23-12-2026. El servidor también funciona en cualquier ordenador con Node 24, así que cambiar de sitio sigue siendo barato: es montar otro, publicar de nuevo y volver a conectar el móvil.

| Alternativa | Coste | Por qué no |
|---|---|---|
| Un servidor alquilado (VPS), con Node | Desde 4,61 € al mes, IVA incluido, y un dominio | Cuesta dinero, y hay que mantener el sistema, los certificados y la seguridad |
| Un mini PC o una Raspberry Pi en casa, con Node | Unos 100–150 € una vez, más la luz ⚠ | Hay que hacerlo accesible desde fuera y mantenerlo. Si falla estando de viaje, no hay arreglo |
| Azure Container Apps | 0 € con el uso previsto, más céntimos de almacenamiento ⚠ | Pide tarjeta y **no tiene tope de gasto automático** |
| Supabase o Firebase | 0 € al principio; sin pausas, desde 25 $ al mes | El móvil hablaría con una base de datos, que es lo que se quiere evitar |

```text
cd movil/servidor
CLAVE_INSTALACION=… DATOS=/ruta/privada/buzon.db PUERTO=8080 TRAS_PROXY=si npm start
```

Con Node no usa ninguna biblioteca. Delante hace falta algo que ponga el HTTPS, como Caddy.

# Cuando algo se pierde, se rompe o se cambia

**Los datos buenos están en el ordenador, en FactuDesk y en sus copias.** El servidor y el móvil llevan copias cifradas para consultar: aunque se perdieran los dos, no faltaría ninguna factura.

Solo hay una cosa que puede estar en un único sitio: **un cobro recién apuntado en el móvil que todavía no ha salido de él.** Por eso, antes de tocar un móvil, mira en Inicio que no ponga «por llegar al ordenador».

| Qué | En el ordenador | En el servidor | En el móvil |
|---|---|---|---|
| Facturas, clientes y cobros | **El original**, y tus copias en USB | Una copia | Una copia |
| Los PDF | **El original** | Los de los dos últimos años y los de lo que se debe | Los de lo que se debe y los últimos |
| Un cobro apuntado en el móvil | Al recogerlo: con el ordenador encendido, antes de un cuarto de hora | Desde que sale del móvil hasta que se recoge | Desde que lo apuntas, durante un año |
| La clave que lo abre todo | Protegida por tu cuenta de Windows | **Nunca** | Protegida por el teléfono |

## 1. El móvil

### Lo has perdido, o te lo han robado

1. **En el ordenador:** *FactuDesk Enlace → 3, «He perdido el móvil»*. Antes de echarlo recoge lo que hubiera enviado. Después cambia la clave y vuelve a publicarlo todo. Desconecta **todos** los móviles.
2. **Bórralo a distancia** con [Samsung Find](https://smartthingsfind.samsung.com) o [Encontrar mi dispositivo](https://www.google.com/android/find).
3. **Conecta el nuevo:** opción **2**.

*¿No tienes el ordenador a mano?* Entra en Cloudflare desde cualquier sitio y [para el servicio](ALOJAMIENTO.md#4-cómo-está-montado-y-cómo-se-maneja). El móvil perdido no podrá bajar nada más.

| ¿Qué pasa con…? | |
|---|---|
| Lo que ya tenía el móvil | Está cifrado, y solo se abre con tu huella o tu PIN. En cuanto se conecte, lo borra él solo |
| Los cobros que habían salido de él | No se pierden |
| Los que no habían salido | Siguen en ese móvil, cerrados. Si aparece y lo vuelves a conectar, se envían. Si no aparece, repasa a quién cobraste ese día |
| Una duda que el ordenador le había preguntado | Sale en el móvil nuevo, con todos sus datos, y se contesta en él |

Si alguien conociera el PIN del teléfono, es una brecha de datos: [qué hacer](../../docs/PROTECCION_DE_DATOS.md#si-se-pierden-o-se-filtran-datos).

### Cambias de móvil

1. **En el viejo**, con conexión: abre la app y espera a que Inicio no diga «por llegar al ordenador».
2. **En el nuevo:** pon PIN y huella, [instala la app](GUIA.md#4-la-app-en-el-galaxy-s23) y conéctala con la opción **2** del Enlace.
3. **En el viejo:** Ajustes → «Borrar los datos de este móvil». Se desconecta solo.

*Smart Switch* y la copia de Google no se llevan los datos de esta app, a propósito. La clave no puede salir del teléfono en el que está.

### Lo restableces de fábrica, o vuelve del servicio técnico

Haz antes el punto 1 de arriba. Después, el teléfono es como uno nuevo: instala la app, en el Enlace elige **3** para quitar la conexión antigua, y **2** para conectarlo.

### Quitas el bloqueo de pantalla

Android destruye en ese momento la clave que protege tus datos. Es lo que tiene que pasar. La app lo explica al abrirla: vuelve a poner PIN y huella, y conéctala otra vez. Si había algún cobro sin enviar no se pierde: va cerrado para el ordenador, y sale solo en cuanto haya conexión. La app lo dice; hasta que deje de decirlo, no la desinstales.

### Desinstalas la app

Se borra todo, **también los cobros que no hubieran salido**. Para actualizar no hay que desinstalar nunca.

## 2. El ordenador

### Se rompe, o lo cambias

1. **No instales todavía el Enlace en el nuevo.** Lo que enseña el móvil puede ser más reciente que tu última copia, y lo borra en cuanto hay otro ordenador en el servidor.
2. Instala FactuDesk y [recupera tu copia](../../docs/RECUPERACION.md#qué-hacer-en-cada-caso) con la hoja de recuperación.
3. **Compara:** ¿la última factura del móvil está en FactuDesk? Si no, la copia es anterior. Apunta en papel las que falten, con su importe y su cliente, o compártelas desde el móvil en PDF.
4. Ahora sí: instala el Enlace y repite los [cuatro pasos](GUIA.md#3-el-enlace). Dirá que ese servidor ya tenía un ordenador, y te recordará que mires el móvil: contesta que sí.
5. Conecta el móvil. **Él solo vuelve a enviar los cobros del último año que apuntaste en él.** Los que ya estaban en la copia no se repiten, y los que faltaban aparecen.

No hace falta copiar nada del Enlace del ordenador viejo. Su carpeta solo se abre con aquella cuenta de Windows.

### Restauras una copia en el mismo ordenador

El Enlace se da cuenta solo:

- **Los cobros del móvil que falten** se vuelven a apuntar. Los que hubieras anulado a mano, no.
- **Si faltan facturas** que el móvil sí tiene, deja de publicar para no borrarlas de él. Al abrir *FactuDesk Enlace* te dice cuáles son y pregunta antes de seguir.

### Se apaga, se reinicia, se queda sin luz o sin internet

Nada que hacer. Al entrar en tu cuenta de Windows sigue por donde iba, y lo que se quedara a medias se repite sin duplicarse. Los cobros esperan en el servidor los días que haga falta.

## 3. El servidor

**Si se borra o se estropea lo publicado, no hagas nada.** El ordenador lo mira cada cuarto de hora: lo que falta lo vuelve a subir en el momento, y por turnos va comprobando que lo demás está como lo dejó. Está probado en el servidor de verdad: vaciado entero, se rehízo en una pasada; y con una lista y un PDF dañados a propósito, los reparó.

| Qué ha pasado | Qué hacer |
|---|---|
| Se ha borrado lo publicado, o la base de datos ha vuelto atrás | Nada. El ordenador publica encima, y el móvil envía otra vez los cobros que no consten |
| Se ha borrado **la base de datos entera** | Cloudflare la [recupera durante siete días](https://developers.cloudflare.com/d1/cli-commands/#d1-undelete). Se lo puedes pedir a Claude |
| Se ha borrado **el programa** | Se publica otra vez como la [primera](ALOJAMIENTO.md#4-cómo-está-montado-y-cómo-se-maneja). La base de datos y los móviles siguen valiendo |
| Quieres empezar de cero | *FactuDesk Enlace → 5*, y después los [cuatro pasos](GUIA.md#3-el-enlace) |

Cloudflare guarda además todo lo que ha pasado en la base de datos durante [siete días](https://developers.cloudflare.com/d1/reference/time-travel/), minuto a minuto, y se puede volver a cualquiera de ellos. Aquí casi nunca hace falta: es más rápido y más fiable que lo suba otra vez el ordenador. **No hay que hacer copias del servidor.**

### La cuenta de Cloudflare

Entras con otra cuenta y con la verificación en dos pasos. Como no tiene tarjeta ni dominio, a Cloudflare le quedan muy pocas formas de comprobar que eres tú. **Si pierdes el segundo paso, lo que te salva son los códigos de recuperación.**

- [ ] Tenerlos: en Cloudflare, *Mi perfil → Autenticación → Verificación en dos pasos → Códigos de recuperación*
- [ ] Guardarlos **fuera del móvil**, con las hojas de recuperación de FactuDesk
- [ ] Cuidar igual la cuenta con la que entras: quien entre en ella entra en Cloudflare

**¿Y si se pierde del todo?** Se abre otra cuenta gratuita, se publica otra vez el servidor, y en el Enlace se escribe la dirección nueva. No se pierde ninguna factura. Los cobros que el ordenador no hubiera recogido los vuelve a enviar el móvil al conectarlo.

**¿Y si entra otro?** No puede leer nada, porque la clave no está ahí. Puede borrar, parar el servicio o poner su propio ordenador en lugar del tuyo; entonces tu móvil diría que hay un ordenador nuevo. **Si lo dice y no has sido tú, no conectes el móvil:** cambia la contraseña y revisa quién tiene acceso.

## 4. Qué pasa con un cobro en cada caso

| Si… | Entonces |
|---|---|
| No hay cobertura, o el servidor no contesta | Se guarda en el móvil, se descuenta de lo pendiente y sale solo al volver la red |
| El móvil se apaga o se queda sin batería | Estaba guardado antes de decir «Apuntado». Sale al encenderlo y poner el PIN, sin abrir la app |
| Se corta mientras viaja | Se repite. No se duplica |
| El ordenador está apagado | Espera en el servidor. Caben mil por móvil; si se llenara, los demás esperan en él |
| El servidor gratuito llega a su límite del día | Espera. La app dice a qué hora vuelve |
| Lo apuntas también en FactuDesk, o desde otro móvil | Pregunta si es el mismo. Hasta que contestes, no cambia nada |
| Es más de lo que se debe, o la factura ya consta cobrada | Pregunta |
| La factura se corrigió entretanto | Ofrece pasarlo a la nueva |
| La factura se anuló | Lo dice, y no se apunta |
| Lo deshaces antes de que llegue | No llega a apuntarse |
| Tocas dos veces seguidas, al cobrar o al contestar una pregunta | Cuenta una |
| Contestas que sí, pero entretanto alguien lo había apuntado en FactuDesk | No se apunta otro: vuelve a preguntar |
| Quitas el bloqueo de pantalla con un cobro sin enviar | Sale solo en cuanto haya conexión |
| El reloj del móvil va adelantado | Si la fecha es de mañana, pregunta |
| Lo apuntaste con los datos de prueba | No pasa nunca a los de verdad. Y al revés, espera hasta que vuelvas a conectar con ellos |

Cada fila tiene su prueba automática, que se repite en cada cambio.

## 5. Qué guardar, y dónde

| | Dónde |
|---|---|
| Las copias de FactuDesk | Dos USB, y uno siempre fuera de casa |
| **Las hojas de recuperación de FactuDesk** | En papel, fuera de casa. Sin ellas, las copias no se abren |
| **Los códigos de recuperación de Cloudflare** | Con las hojas |
| La firma de la app (`FactuDeskMobile-firma.zip`) | Con las hojas, en un USB |
| Los instaladores y el APK | Donde quieras. Se pueden volver a crear |

De lo que hay en el servidor, en el móvil o en la carpeta del Enlace **no hace falta copia**. La lista entera, con lo que habrá que guardar cuando factures de verdad, en [ESTADO](../../docs/ESTADO.md#lo-que-no-está-en-github-y-hay-que-guardar).

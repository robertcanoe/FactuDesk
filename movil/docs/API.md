# La API

El contrato completo, con cada respuesta, está en [`contrato/openapi.yaml`](../contrato/openapi.yaml). Aquí, lo que hay que saber para entenderlo. Quién puede hacer qué, en [SEGURIDAD §2](SEGURIDAD.md#2-papeles-y-permisos).

## 1. Operaciones

| | Ruta | Quién | Qué hace |
|---|---|---|---|
| `GET` | `/v1/estado` | Cualquiera | Dice que está en marcha y qué versión del contrato habla. Nada más |
| `POST` | `/v1/alta` | Clave de instalación | Da de alta el ordenador |
| `POST` | `/v1/emparejamientos` | Ordenador | Deja la huella de un código de un solo uso |
| `POST` | `/v1/dispositivos` | Código | Registra el móvil |
| `GET` | `/v1/dispositivos` | Ordenador | Los aparatos conectados |
| `GET` | `/v1/dispositivos/yo` | Los dos | Si la credencial sigue valiendo |
| `DELETE` | `/v1/dispositivos/{id}` | Ordenador; el móvil, solo el suyo | Lo desconecta |
| `GET` | `/v1/paquetes` | Los dos | Lista de paquetes, con su versión y su suma |
| `GET` | `/v1/paquetes/{nombre}` | Los dos | El sobre cifrado |
| `PUT` | `/v1/paquetes/{nombre}` | Ordenador | Publica una versión **mayor** que la que hay |
| `DELETE` | `/v1/paquetes/{nombre}` | Ordenador | Lo retira |
| `GET` | `/v1/documentos` | Ordenador | Qué PDF hay subidos |
| `GET` | `/v1/documentos/{id}` | Los dos | El PDF cifrado |
| `PUT` | `/v1/documentos/{id}` | Ordenador | Lo sube. Después no se puede cambiar |
| `DELETE` | `/v1/documentos/{id}` | Ordenador | Lo retira |
| `PUT` | `/v1/operaciones/{uid}` | Móvil | Deja un cobro. Repetirlo no crea otro |
| `GET` | `/v1/operaciones?desde=` | Ordenador | Las que han llegado después de una |
| `DELETE` | `/v1/operaciones?hasta=` | Ordenador | Borra las antiguas |
| `DELETE` | `/v1/datos` | Ordenador | Vacía el servidor y desconecta los móviles |

**No hay ninguna operación que emita, numere, corrija o anule una factura.** El servidor ni siquiera sabe que existen.

## 2. Reglas

- **Credencial:** `Authorization: Bearer <id>.<secreto>`. Las dos partes las inventa cada aparato; el servidor solo guarda la huella del secreto.
- **Contenido:** los sobres viajan como bytes (`application/octet-stream`). Lo demás, en JSON.
- **Versiones:** cada paquete lleva la suya en la cabecera `X-Version`. Publicar una igual o menor da `409` y dice cuál hay. Así, un ordenador restaurado de una copia antigua sabe desde qué número seguir.
- **Orden:** las operaciones reciben un número correlativo al llegar. Pedir «desde la 41» nunca se salta ninguna.
- **Nada se guarda en cachés intermedias**, y no se contesta a páginas web de otros sitios.

## 3. Errores

Siempre con la misma forma, y con un `codigo` que los programas entienden:

```json
{ "status": 409, "codigo": "VERSION_ANTIGUA", "title": "Ya hay una versión igual o más nueva.", "version": 17 }
```

| Código | Estado | Qué hace la app o el Enlace |
|---|---|---|
| `SIN_CREDENCIAL`, `CREDENCIAL_NO_VALIDA` | 401 | «El servidor no reconoce este móvil». **No borra nada:** puede ser un fallo del servidor. Se puede volver a conectar |
| `DISPOSITIVO_REVOCADO` | 401 | Lo han desconectado a propósito: borra sus datos, menos los cobros que no hubieran salido |
| `ORDENADOR_SUSTITUIDO` | 401 | Hay otro ordenador en lugar del anterior. Borra lo descargado, pero **conserva los cobros apuntados** para enviárselos al nuevo cuando se vuelva a conectar |
| `SIN_PERMISO` | 403 | No debería pasar: sería un error de programación |
| `NO_EXISTE` | 404 | Un PDF que no se ha subido: «Está en el ordenador» |
| `CODIGO_NO_VALIDO` | 410 | «Este código ya no vale. Pide otro en el ordenador» |
| `VERSION_ANTIGUA`, `CONTENIDO_DISTINTO`, `YA_HAY_ORDENADOR` | 409 | Sigue desde la que hay, o lo dice |
| `DEMASIADO_GRANDE` | 413 | No se publica ese PDF |
| `DEMASIADOS_MOVILES` | 409 | «Ya hay cinco móviles conectados» |
| `METODO_NO_ADMITIDO` | 405 | No debería pasar: sería un error de programación |
| `PETICION_NO_VALIDA` | 400 | No debería pasar: sería un error de programación |
| `DEMASIADAS_PETICIONES` | 429 | Espera lo que diga `Retry-After` |
| `SIN_PREPARAR`, `ERROR_INTERNO` | 503, 500 | Lo intenta más tarde |
| `LIMITE_DIARIO` | 503 | Se ha gastado lo gratuito de hoy. No insiste: espera lo que diga `Retry-After`, y dice a qué hora vuelve. Es hasta las 00:00 UTC; si acaban de dar, cinco minutos, porque Cloudflare puede tardar en ponerlo a cero |
| `SIN_SITIO` | 507 | No caben más PDF. Las listas y los cobros, que ocupan poquísimo, siguen adelante. También si un móvil tiene mil operaciones sin recoger: las demás esperan en él |

Cuando se agotan las peticiones del día no llega a contestar el servidor, sino Cloudflare: 429 con `error_code: 1027`, si se le piden los errores con `Accept: application/problem+json`, o solo con el texto `error code: 1027`. La app y el Enlace entienden las dos formas y las tratan igual que `LIMITE_DIARIO`.

## 4. Límites

| Qué | Máximo |
|---|---|
| Un paquete o un PDF | 500 KB |
| Una operación | 8 KB |
| Operaciones sin recoger de cada móvil | 1.000 |
| Móviles conectados a la vez | 5 |
| Códigos de emparejamiento vivos | 5 |
| Intentos fallidos desde una misma dirección | 20 cada 10 minutos. A quien tiene una credencial que vale no le afecta |

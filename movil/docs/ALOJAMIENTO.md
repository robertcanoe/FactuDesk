# Dónde alojar el servidor

**Decisión pendiente del usuario (D-18). No se ha contratado nada ni se ha creado ninguna cuenta.** La app se puede probar entera sin servidor, con los datos de ejemplo.

Hace falta un servidor porque el móvil tiene que funcionar **con el ordenador apagado**. El uso previsto es muy pequeño: un ordenador, un móvil, menos de 5.000 peticiones al mes y unos 50 MB de PDF al año.

## 1. Alternativas

| Alternativa | Coste | A favor | En contra |
|---|---|---|---|
| **Cloudflare Workers y D1**, plan gratuito | **0 €** | Si se pasa del límite, **da error en lugar de cobrar**. Siempre despierto. Nada que mantener. Permite guardar los datos en la UE. Se puede montar **sin ordenador**, desde el navegador del móvil | Es una empresa de EE. UU.: hace falta su contrato de encargado. Las condiciones del plan gratuito pueden cambiar |
| Un servidor alquilado (VPS), con Node | Desde 4,61 € al mes, IVA incluido, y un dominio | Precio fijo. Control total | Hay que mantener el sistema, los certificados y la seguridad mientras dure |
| Un mini PC o una Raspberry Pi en casa, con Node | Unos 100–150 € una vez, más la luz ⚠ | Los datos no salen de casa | Hay que hacerlo accesible desde fuera y mantenerlo. Si falla estando de viaje, no hay arreglo |
| Azure Container Apps | 0 € con el uso previsto, más céntimos de almacenamiento ⚠ | Una región en España | Pide tarjeta y **no tiene tope de gasto automático**. Tarda unos segundos en despertar. Más piezas que montar |
| Supabase o Firebase | 0 € al principio; sin pausas, desde 25 $ al mes | Cuentas y base de datos listas | El móvil hablaría con una base de datos, que es lo que se quiere evitar. Cuesta irse |

## 2. Recomendación: Cloudflare Workers y D1

El diseño anterior recomendaba Azure por poder escribir la API en C#. Con lo que se sabe hoy pesa más otra cosa: **no puede costar dinero por sorpresa y no hace falta ordenador para montarlo**.

| Límite del plan gratuito | Valor | Uso previsto |
|---|---|---|
| Peticiones al día | 100.000 | Menos de 200 |
| Tiempo de cálculo por petición | 10 ms | El servidor no cifra ni descifra: solo compara huellas |
| Tamaño de la base de datos | 500 MB | Unos 50 MB al año; se publican los PDF de los dos últimos años |
| Tamaño de cada fila | 2 MB | Un PDF ocupa unos 60 KB; una lista anual, unos 100 KB. El servidor no admite más de 1,4 MB |
| Escrituras al día | 100.000 filas | Unas pocas; la primera publicación, unas mil |

Fuentes: [límites](https://github.com/cloudflare/cloudflare-docs/blob/production/src/content/docs/workers/platform/limits.mdx) y [precios](https://developers.cloudflare.com/workers/about/pricing) de Workers, y [datos en la UE con D1](https://developers.cloudflare.com/changelog/post/2025-11-05-d1-jurisdiction/). ⚠ Los límites de D1 están tomados de fuentes que citan su documentación, porque la página oficial no se ha podido leer desde el entorno de desarrollo. **Se
comprueba todo otra vez el día que se decida**, junto con el contrato de encargado y si pide tarjeta.

**Equivocarse sale barato.** El servidor no guarda nada único: cambiar de sitio es montar otro, publicar de nuevo y volver a conectar el móvil.

## 3. Lo que hay que decidir

1. ¿Se aloja en Cloudflare, en un servidor alquilado o en casa?
2. ¿A nombre de quién va la cuenta? Lo natural es que sea del autónomo, que es el responsable de los datos.
3. ¿Se acepta su contrato de encargado del tratamiento?

## 4. Cómo se montará

Cuando esté decidido. Ninguno de estos pasos se ha hecho.

**En Cloudflare**, desde un navegador:

1. Crear la cuenta y activar la verificación en dos pasos.
2. Crear la base de datos D1 **con jurisdicción de la UE**. Solo se puede elegir al crearla.
3. Conectar el repositorio, con `movil/servidor` como carpeta, y publicar.
4. Escribir la clave de instalación como secreto (`CLAVE_INSTALACION`): al menos 32 caracteres al azar. No va nunca en el repositorio.
5. Abrir `https://…/v1/estado` y comprobar que contesta.

**En un servidor con Node**, propio o alquilado:

```text
cd movil/servidor
CLAVE_INSTALACION=… DATOS=/ruta/privada/buzon.db PUERTO=8080 TRAS_PROXY=si npm start
```

Necesita Node 24 o posterior, y nada más: el servidor no usa ninguna biblioteca. Delante hace falta algo que ponga el HTTPS, como Caddy.

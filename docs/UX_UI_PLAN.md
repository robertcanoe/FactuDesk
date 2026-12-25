# Plan de interfaz y experiencia de uso

Pantallas, navegación, textos y flujos del programa de escritorio y, al final ([§12](#12-la-app-del-móvil-etapa-4)), de la futura app del móvil. Los bocetos muestran **qué hay y en qué orden**, no el aspecto final: el programa terminado se ve en las imágenes del [manual](MANUAL.md). Los datos son inventados.

La versión 1.0 sigue este plan. Donde al hacerlo se encontró algo mejor, está cambiado aquí.

## 1. Para quién es

Una persona que trabaja por su cuenta, factura entre pocas veces al mes y varias al día, y **no quiere aprender facturación ni informática**. Usa el programa
un rato, a menudo al final de la jornada, y vuelve días después. No recordará atajos ni pasos raros.

De ahí salen las reglas:

1. **Una pantalla, una tarea.** Se ve lo necesario; lo demás está en «Más opciones».
2. **El programa propone, la persona confirma.** Cliente habitual, IVA, retención, vencimiento y forma de pago vienen puestos.
3. **Habla como una persona.** «Te deben», no «saldo deudor». Las claves de la AEAT no aparecen nunca.
4. **Nada se pierde.** El borrador se guarda solo cada pocos segundos. Aun así hay un botón «Guardar borrador», porque la gente lo busca y le da tranquilidad.
5. **Avisa antes, no después.** Un NIF mal escrito se señala al escribirlo, no cuando Hacienda lo rechaza.
6. **Lo irreversible se explica.** En el día a día solo hay una acción así, emitir, y se confirma con todo a la vista.
7. **Los problemas de red no paran el trabajo.** Se informa sin alarmar.

## 2. Navegación

Barra lateral fija con siete secciones, siempre en el mismo orden. **«+ Nueva factura»** está visible en Inicio, Facturas y la ficha de cada cliente, y en
cualquier sitio con `Ctrl+N`.

```mermaid
flowchart LR
    I[Inicio] --> E[Editor de factura]
    F[Facturas] --> D[Detalle de factura]
    F --> E
    C[Clientes] --> FC[Ficha del cliente]
    FC --> E
    P[Presupuestos] --> DP[Detalle del presupuesto]
    DP -->|Hacer factura| E
    E --> V[Vista previa] -->|Emitir| D
    D --> CO[Registrar cobro]
    D --> EN[Enviar por correo]
    D --> CR[Corregir]
    S[Productos y servicios]
    N[Informes]
    G[Configuración] --> CP[Copias de seguridad]
```

Al pie de la barra, una línea de estado: «Hacienda al día», «2 por comunicar», «Sin conexión», «1 por revisar», «Sin certificado» o «Hacienda no lo admite», cuando ha contestado que no y esperar no lo arregla. **Mientras quede algo por comunicar se lee cuánto:** si el aviso dice otra cosa, va debajo, «2 por comunicar». Pulsarla lleva al detalle.

**Clics para lo habitual:**

| Tarea | Clics |
|---|---|
| Empezar una factura | 1 |
| Elegir un cliente reciente | 1 |
| Emitirla, una vez rellena | 2 (vista previa, emitir) |
| Enviarla por correo tras emitir | 2 (enviar, confirmar) |
| Registrar un cobro completo desde Facturas | 2 (menú de la fila, registrar) |
| Repetir una factura anterior | 2 (menú de la fila, «Hacer otra igual») |
| Ver quién debe dinero | 1 (tarjeta «Pendiente de cobro») |

## 3. Sistema visual

Minimalista, con mucho espacio, un solo color de acento y el estado de cada cosa siempre con **icono y palabra**, nunca solo con color.

### Colores

Contraste calculado con la fórmula de WCAG 2. El mínimo exigido es 4,5:1 para texto y 3:1 para bordes de controles.

| Uso | Texto | Fondo | Contraste |
|---|---|---|---|
| Texto principal | `#1B2430` | `#FFFFFF` | 15,7:1 |
| Texto principal sobre el fondo general | `#1B2430` | `#F5F7F9` | 14,6:1 |
| Texto secundario | `#55606E` | `#FFFFFF` | 6,4:1 |
| Botón principal | `#FFFFFF` | `#1F5FA6` | 6,5:1 |
| Borde de campos | `#7B8794` | `#FFFFFF` | 3,7:1 |
| Correcto: cobrada, comunicada | `#1C6E40` | `#E6F4EC` | 5,5:1 |
| Información: pendiente, parcial | `#1A528F` | `#E7F0FA` | 6,9:1 |
| Atención: revisar, a devolver | `#7A4F00` | `#FFF3D6` | 6,5:1 |
| Error: vencida, rechazada | `#A4231B` | `#FCEBE9` | 6,4:1 |
| Neutro: borrador, anulada | `#4B5563` | `#ECEFF3` | 6,6:1 |

Los colores se definen como variables de tema. El tema oscuro queda para después de la versión 1; una combinación ya comprobada es texto `#E6EAF0` sobre `#1E252E` (12,8:1).

### Tipografía, espacios y tamaños

- **Inter** (licencia libre), 14 px de base; 13 px como mínimo. Títulos 22 px, cifras de Inicio 26 px.
- Importes **alineados a la derecha con cifras de ancho fijo**, formato español: `1.234,56 €`.
- Espaciado en múltiplos de 4 px. Filas de tabla de 40 px. Botones y campos de 36 px de alto como mínimo.
- Pensada para 1.180 × 680 px o más: cabe en un portátil de 1366 × 768. Si la pantalla es más pequeña, se abre a pantalla completa. Debe funcionar al 125, 150 y 200 % de escala de Windows. Si a esa
  escala la pantalla útil es menor que el mínimo (1920 × 1080 al 200 %, por ejemplo), la ventana se adapta y el contenido se desplaza: nada queda fuera de alcance.
- Iconos de trazo de una sola familia (Lucide o Fluent, ambas libres), siempre con texto, salvo el menú `⋮`.

### Etiquetas de estado

| En pantalla | Cuándo | Qué es en la base de datos |
|---|---|---|
| ✎ Borrador | Sin emitir | `factura.estado = BORRADOR` |
| ○ Pendiente | Emitida, sin cobros, en plazo | `v_factura_cobro` |
| ◐ Parcial | Cobrada en parte | `v_factura_cobro` |
| ▲ Vencida | Pasó el vencimiento y falta dinero | `v_factura_cobro` y la fecha de hoy |
| ✓ Cobrada | Pendiente = 0 | `v_factura_cobro` |
| ↺ A devolver | Abono que hay que pagar al cliente | `v_factura_cobro` |
| ⊘ Anulada | Con registro de anulación | `factura.estado = ANULADA` |

El encargo pedía además «Emitida». **No se muestra como etiqueta** porque toda factura que no es borrador está emitida; decirlo no ayuda. El dato existe y se ve en el detalle.

Hacienda va en columna aparte, porque es independiente del cobro: ✓ Comunicada · ◷ En espera · ▲ Revisar · ✕ Rechazada.

## 4. Vocabulario

| Término técnico | En pantalla |
|---|---|
| Fecha de operación / devengo | «¿Cuándo se hizo el trabajo?» |
| Base imponible | «Base» o «sin IVA» |
| Factura rectificativa | «Corregir factura» (el documento sí dice «Factura rectificativa») |
| Registro de facturación, envío | «Comunicar a Hacienda» |
| Inversión del sujeto pasivo | «El IVA lo declara el cliente» |
| Destinatario obligado a retener | «Este cliente me retiene IRPF» |
| Serie | «Numeración» |
| Expedir | «Emitir»: guardarla para siempre, con su número, y comunicarla |
| SMTP | «Correo»; el nombre técnico solo aparece en ajustes avanzados |
| Instancia, excepción, *timeout* | No aparecen |

Se tutea. Frases cortas. Sin signos de exclamación ni culpas: «No hemos podido conectar», no «Error de conexión».

## 5. Pantallas

En los bocetos, `…` al final de una fila es el menú `⋮`, y los paréntesis marcan lo elegido.

### 5.1 Asistente inicial

Siete pasos, con «Atrás» siempre disponible. Se puede cerrar y seguir otro día.

1. **Bienvenida.** «Empezar de cero» o **«Recuperar mis datos de una copia»**. Quien acaba de cambiar de ordenador necesita la segunda, y la necesita ya.
2. **Tus datos.** Nombre, NIF, dirección, teléfono, correo, logotipo e IBAN. Vista en vivo de cómo queda la factura.
   - ¿Atiendes a tus clientes en un local abierto al público? → *Si no, los presupuestos y facturas llevarán al pie la información sobre hojas de quejas que exige Andalucía. El programa pone el texto.*
   - Texto de protección de datos: viene propuesto y se puede cambiar.
3. **Cómo tributas.** Preguntas, no claves:
   - Dónde tributas no se pregunta: lo dice la provincia de tu dirección. *Si fuera País Vasco, Navarra, Canarias, Ceuta o Melilla, el programa explica que no está preparado y no continúa.*
   - ¿Tu actividad es profesional (diseño, asesoría, formación…) o empresarial (comercio, obras, talleres…)?
   - ¿Tus clientes te retienen IRPF? ¿En qué año empezaste? → 15 %, 7 %, 1 % o ninguna. El 1 de enero en que deja de corresponder el 7 %, el programa avisa y propone el 15 %.
   - ¿Tu asesor te ha dicho que estás en un régimen especial de IVA? → *Lo normal es que no. Si es uno que el programa no cubre, lo dice y no deja emitir.*
   - ¿Qué IVA usas casi siempre? ¿Trabajas exento?
   - «No lo sé» es una respuesta válida: deja una nota para el asesor y propone lo más habitual.
4. **Numeración.** «¿Ya has hecho facturas este año?» Si es así, pide el último número y propone el formato. Muestra el resultado: «Tu próxima factura será la F-2027-0015».
5. **Hacienda.** Explica en tres líneas qué es VERI\*FACTU. Lista los certificados del equipo **por nombre y caducidad**, y hace una prueba. Si no hay ninguno, enlaza a cómo obtenerlo y permite
   seguir: se podrán hacer borradores, **no emitir**.
6. **Copias de seguridad.** Elegir destino e **imprimir dos hojas de recuperación**, una para casa y otra para fuera, con comprobación de dos grupos de la clave.
7. **Listo.** «Crear mi primera factura».

### 5.2 Inicio

```text
┌───────────────────────┬────────────────────────────────────────────────────────────────────────────────────────┐
│ Ana Ejemplo           │ Inicio                                        [ Buscar…  Ctrl+B ]  [ + Nueva factura ] │
│                       │                                                                                        │
│ ▌Inicio               │ ⚠ Tu última copia de seguridad es de hace 9 días                 [ Hacer copia ahora ] │
│  Facturas             │                                                                                        │
│  Clientes             │ Facturado 2027      Junio               Pendiente de cobro   Cobrado 2027              │
│  Presupuestos         │ 18.420,00 €         400,00 €            3.145,20 €           16.938,40 €               │
│  Productos y servicios│ 14 facturas         1 factura           4 facturas · 1 venc. 10 facturas               │
│  Informes             │ Facturado: importes sin IVA. Pendiente y cobrado: lo que paga el cliente.              │
│  Configuración        │                                                                                        │
│                       │ Facturación por meses                   Últimas facturas                               │
│                       │               ▅                         F-2027-0014 Reformas Sur    484,00 € Vencida   │
│                       │         ▃     █                         F-2027-0013 Bar La Plaza    121,00 € Cobrada   │
│                       │   ▂     █  ▄  █                         F-2027-0012 Marta Gil       302,50 € Pendiente │
│                       │   █  ▅  █  █  █  ▁                      F-2027-0011 Hotel Mar     1.210,00 € Parcial   │
│ Hacienda ✓            │   E  F  M  A  M  J  J  A  S  O  N  D    Ver todas →                                    │
└───────────────────────┴────────────────────────────────────────────────────────────────────────────────────────┘
```

- Los avisos aparecen solo si hay algo que hacer. Máximo dos; el resto, en «Ver más avisos». Si quedó una factura a medias: «Tienes 1 factura sin terminar · **Continuar**».
- Las tarjetas se pulsan. «Facturado» lleva a Informes; «Pendiente» y «Cobrado», a las facturas ya filtradas.
- El gráfico compara los meses del año. Al pasar el ratón o el foco, muestra la cifra. Tiene alternativa en texto.
- No hay más indicadores. Lo que no cabe aquí está en Informes.

### 5.3 Facturas

```text
┌───────────────────────┬────────────────────────────────────────────────────────────────────────────────────────┐
│ Ana Ejemplo           │ Facturas                                              [ Buscar… ]  [ + Nueva factura ] │
│                       │                                                                                        │
│  Inicio               │ ( Todas )  Pendientes 3   Vencidas 1   Cobradas   Borradores 2        Año [ 2027 ▾ ]   │
│ ▌Facturas             │                                                                                        │
│  Clientes             │ Número       Fecha       Cliente               Total    Cobro        Hacienda          │
│  Presupuestos         │ ────────────────────────────────────────────────────────────────────────────────────── │
│  Productos y servicios│ F-2027-0014  03/06/2027  Reformas Sur SL      484,00 €  ▲ Vencida    ✓ Comunicada  …   │
│  Informes             │ F-2027-0013  28/05/2027  Bar La Plaza         121,00 €  ✓ Cobrada    ✓ Comunicada  …   │
│  Configuración        │ R-2027-0002  21/05/2027  Hotel Mar SA         −96,80 €  ↺ A devolver ✓ Comunicada  …   │
│                       │ F-2027-0012  20/05/2027  Marta Gil Pérez      302,50 €  ○ Pendiente  ◷ En espera   …   │
│                       │ F-2027-0011  12/05/2027  Hotel Mar SA       1.210,00 €  ◐ Parcial    ✓ Comunicada  …   │
│                       │ F-2027-0010  02/05/2027  Taller Ruiz          242,00 €  ⊘ Anulada    ✓ Comunicada  …   │
│                       │ ────────────────────────────────────────────────────────────────────────────────────── │
│ Hacienda ✓            │ 6 facturas                                             Total 2.020,70 €   [ Exportar ] │
└───────────────────────┴────────────────────────────────────────────────────────────────────────────────────────┘
```

- La búsqueda es única: número, cliente, NIF, concepto o importe. Resultados mientras se escribe. En Inicio hay otra caja, que busca en todos los años.
- **El año solo filtra «Todas» y «Cobradas».** Lo pendiente y lo vencido sale siempre, sea del año que sea: en enero es cuando más falta hace. Si se busca algo, o el año nuevo está vacío, dice cuántas hay en otros años y lleva allí.
- Se ordena pulsando la cabecera, también por importe. Los filtros se recuerdan al volver de un detalle.
- «Más filtros»: entre fechas e importes. Por cliente se busca en la misma caja, o se abre su ficha.
- Menú `⋮`: abrir o guardar el PDF, imprimir, enviar, registrar cobro, **hacer otra igual**, corregir, generar duplicado.
- La fila entera abre el detalle, también sus etiquetas.
- **«A devolver»** aparece solo si a algún cliente le sobra dinero, con cuántas son. Inicio lo recuerda también, hasta que se apunta la devolución.
- Hay dos vistas más: «Borradores» y «Descartadas». Un borrador descartado se conserva y se puede recuperar.
- El total no incluye las anuladas.

### 5.4 Editor de factura

**Primero, el cliente.** Es lo único que se ve al empezar:

```text
┌───────────────────────┬────────────────────────────────────────────────────────────────────────────────────────┐
│ Ana Ejemplo           │ Nueva factura                                                             [ Cancelar ] │
│                       │                                                                                        │
│  Inicio               │ ¿Para quién es la factura?                                                             │
│ ▌Facturas             │                                                                                        │
│  Clientes             │ [ Escribe el nombre o el NIF…                      ]               [ + Cliente nuevo ] │
│  Presupuestos         │                                                                                        │
│  Productos y servicios│ Tus últimos clientes                                                                   │
│  Informes             │ ────────────────────────────────────────────────────────────────────────────────────── │
│  Configuración        │ Reformas Sur SL          Última factura el 03/06/2027      484,00 €                    │
│                       │ Bar La Plaza             Última factura el 28/05/2027      121,00 €                    │
│                       │ Marta Gil Pérez          Última factura el 20/05/2027      302,50 €                    │
│ Hacienda ✓            │ Hotel Mar SA             Última factura el 12/05/2027    1.210,00 €                    │
└───────────────────────┴────────────────────────────────────────────────────────────────────────────────────────┘
```

Los últimos clientes están a un clic, sin escribir nada. «+ Cliente nuevo» abre un panel lateral con lo mínimo, sin salir de la factura. Desde la ficha de un cliente, «+ Factura» se salta este paso.

**Después, el trabajo.** Al elegir el cliente aparece la factura con IVA, retención, forma de pago y vencimiento ya puestos. Solo falta el concepto, la cantidad y el precio:

```text
┌───────────────────────┬────────────────────────────────────────────────────────────────────────────────────────┐
│ Ana Ejemplo           │ Nueva factura          Guardado 10:24  [ Guardar borrador ]  [ Vista previa y emitir ] │
│                       │                                                                                        │
│  Inicio               │ Cliente   [ Cliente Ficticio SL                        ▾ ]   B12345674 · Empresa       │
│ ▌Facturas             │ ¿Cuándo se hizo el trabajo?   (•) Hoy   ( ) Otro día [            ]                    │
│  Clientes             │                                                                                        │
│  Presupuestos         │ Concepto                      Cantidad     Precio    Dto.    IVA        Importe        │
│  Productos y servicios│ ────────────────────────────────────────────────────────────────────────────────────── │
│  Informes             │ Diseño web                    12,5 h      48,00 €    10 %    21 % ▾    540,00 €  …     │
│  Configuración        │ Mantenimiento mensual            1        89,95 €            21 % ▾     89,95 €  …     │
│                       │ Manual impreso                   3        14,95 €             4 % ▾     44,85 €  …     │
│                       │ [ + Añadir línea ]   [ Elegir de mis productos y servicios ]                           │
│                       │                                                                                        │
│                       │ Forma de pago [ Transferencia  ▾ ]         Base                       674,80 €         │
│                       │ Vence         [ 14/02/2027 ] 30 días       IVA 21 % de 629,95 €       132,29 €         │
│                       │ Observaciones [                    ]       IVA 4 % de 44,85 €           1,79 €         │
│                       │                                            Total factura              808,88 €         │
│                       │ ▸ Más opciones                             Retención IRPF 15 %       −101,22 €         │
│ Hacienda ✓            │                                            Total a pagar              707,66 €         │
└───────────────────────┴────────────────────────────────────────────────────────────────────────────────────────┘
```

**Fecha.** No se pide la de emisión: es siempre hoy, por ley. Quien busque cómo cambiarla encuentra junto al campo: «La fecha de la factura será la del día en que la emitas. Si el trabajo fue antes, indícalo aquí».

**Líneas.**

- Al escribir en «Concepto» se sugieren los productos y servicios guardados. Elegir uno rellena todo; se puede cambiar cualquier dato.
- Se escribe con el teclado sin tocar el ratón: `Tab` avanza y `Intro` en la última celda crea otra línea.
- Los importes aceptan coma o punto, y operaciones sencillas: `3*14,95`. Las fechas, como las escribe cada uno: `15/1/2027`, `15-1-27`, `15 de enero`, `ayer`. **Lo que no se entiende se señala y no cuenta**: nunca se usa en silencio lo que hubiera antes.
- El menú de la línea permite duplicar, mover, borrar, añadir descripción larga, **escribir el precio con IVA incluido** y guardar como producto o servicio.
- La columna «Dto.» aparece solo si se usa.
- Una línea puede ser negativa, por ejemplo para descontar un anticipo ya facturado. El total no: para eso está «Corregir factura».

**Totales.** Siempre visibles, y se actualizan al momento. «Total factura» y «Total a pagar» se distinguen solo si hay retención.

**Guardar borrador** cierra la factura y la deja en «Borradores», sin número, para seguir otro día. **Vista previa y emitir** es el paso siguiente si está terminada.

**Más opciones:** numeración distinta de la habitual, retención, suplidos, casos especiales de IVA y nota interna.

**Casos especiales de IVA**, en lenguaje común: «Exento de IVA (formación, sanidad…)», «El IVA lo declara el cliente», «Servicio a empresa de otro país de la UE»… Están en «Ver todos los casos de IVA». Si un cliente lleva siempre otro IVA, se pone en su ficha y sus facturas ya vienen con él. A una empresa de otro país se le propone el
suyo, con una explicación.

### 5.5 Vista previa y emisión

```text
┌───────────────────────┬────────────────────────────────────────────────────────────────────────────────────────┐
│ Ana Ejemplo           │ Vista previa                                                     [ ← Seguir editando ] │
│                       │                                                                                        │
│  Inicio               │ ┌───────────────────────────────────┐   Antes de emitir                                │
│ ▌Facturas             │ │ LOGO     ┌──────────┐    FACTURA  │   ✓ El NIF del cliente es correcto               │
│  Clientes             │ │          │ aquí irá │    ····     │   ✓ Los importes cuadran                         │
│  Presupuestos         │ │          │  el QR   │             │   ✓ Certificado válido                           │
│  Productos y servicios│ │          └──────────┘             │                                                  │
│  Informes             │ │                                   │   Al emitirla:                                   │
│  Configuración        │ │ Ana Ejemplo      Cliente Ficticio │   · Tendrá el número F-2027-0001                 │
│                       │ │ ····             ····             │     y la fecha de hoy, 15/01/2027                │
│                       │ │                                   │   · Se comunicará a Hacienda                     │
│                       │ │ B O R R A D O R                   │   · Ya no se podrá modificar                     │
│                       │ │                                   │                                                  │
│                       │ │ ········       ···  ···  ······   │   Si luego hay un error, el programa             │
│                       │ │                                   │   te ayudará a corregirlo.                       │
│                       │ │               Total    808,88 €   │                                                  │
│ Hacienda ✓            │ └───────────────────────────────────┘             [ Emitir factura ]                   │
└───────────────────────┴────────────────────────────────────────────────────────────────────────────────────────┘
```

- La vista previa no lleva número ni QR: esos datos solo existen al emitir. Se marca como borrador.
- Es la única confirmación importante. Resume las consecuencias y no pide «¿Está seguro?».
- Si algo impide emitir, el botón está desactivado y **dice por qué**, con un enlace que lleva al campo: «Falta el NIF del cliente».
- Los avisos que no impiden (plazo de más de 60 días, trabajo del mes anterior fuera de plazo) aparecen en ámbar.

Después de emitir, la factura ya está guardada para siempre. Solo queda darle una copia al cliente:

```text
┌─ Factura emitida ──────────────────────────────────────────────────────┐
│                                                                        │
│  ✓ Emitida y guardada: F-2027-0001 · Cliente Ficticio SL · 808,88 €    │
│                                                                        │
│  También tienes el PDF en tu carpeta Facturas\2027.                    │
│  Hacienda: comunicando…                                                │
│                                                                        │
│  [ Imprimir ]   [ Enviar por correo ]   [ Abrir PDF ]        [ Cerrar ]│
│                                                                        │
└────────────────────────────────────────────────────────────────────────┘
```

### 5.6 Detalle de una factura

```text
┌───────────────────────┬────────────────────────────────────────────────────────────────────────────────────────┐
│ Ana Ejemplo           │ ‹ F-2027-0014                     [ Registrar cobro ]  [ Enviar ]  [ Imprimir ]  [ … ] │
│                       │                                                                                        │
│  Inicio               │ Reformas Sur SL        Emitida 03/06/2027       ▲ Vencida hace 12 días                 │
│ ▌Facturas             │                                                                                        │
│  Clientes             │ ┌──────────────────────────┐   Cobro                                                   │
│  Presupuestos         │ │                          │   Total a pagar            484,00 €                       │
│  Productos y servicios│ │                          │   Cobrado                    0,00 €                       │
│  Informes             │ │      PDF original        │   Pendiente                484,00 €                       │
│  Configuración        │ │                          │                                                           │
│                       │ │                          │   Historial                                               │
│                       │ │                          │   03/06 10:20  Emitida                                    │
│                       │ │                          │   03/06 10:21  Comunicada a Hacienda ✓                    │
│                       │ │                          │   03/06 10:25  Enviada a admin@reformas.example           │
│ Hacienda ✓            │ └──────────────────────────┘   Nota interna [ Llamar el lunes            ]             │
└───────────────────────┴────────────────────────────────────────────────────────────────────────────────────────┘
```

El historial mezcla emisión, comunicación, envíos, cobros y correcciones, en orden. Las facturas corregidas y sus rectificativas se enlazan entre sí.

### 5.7 Registrar un cobro

```text
┌─ Registrar cobro · F-2027-0014 ────────────────────────────────────────┐
│                                                                        │
│  Pendiente: 484,00 €                                                   │
│                                                                        │
│  Importe   [ 484,00 € ]     Fecha [ 15/06/2027 ]                       │
│  Cómo      ( Transferencia )  Efectivo   Tarjeta   Otra                │
│  Nota      [                                        ]                  │
│                                                                        │
│  Quedará cobrada del todo.                                             │
│                                      [ Cancelar ]   [ Registrar ]      │
│                                                                        │
└────────────────────────────────────────────────────────────────────────┘
```

- Viene relleno con todo lo pendiente y la fecha de hoy. Para un cobro parcial basta cambiar el importe: «Quedarán pendientes 184,00 €».
- Efectivo en una operación de 1.000 € o más: aviso de la limitación legal.
- Un cobro equivocado se anula desde el historial, con motivo. No se borra.

### 5.8 Corregir una factura

```text
┌─ Corregir F-2027-0014 · ¿Qué ha pasado? ───────────────────────────────┐
│                                                                        │
│  ( ) El cliente devuelve algo, le hago un descuento o se cancela       │
│  ( ) Puse mal el precio, la cantidad u otro dato                       │
│  ( ) Puse un IVA que no era                                            │
│  (•) El nombre, el NIF o la dirección del cliente están mal            │
│  ( ) Esta factura no debió existir y el cliente no la tiene            │
│  ( ) No me paga o está en concurso de acreedores                       │
│                                                                        │
│  Haremos una factura rectificativa, R-2027-0003, que sustituye a esta. │
│  La original se conserva. El cliente debe recibir la nueva.            │
│                                                                        │
│                                      [ Cancelar ]   [ Continuar ]      │
│                                                                        │
└────────────────────────────────────────────────────────────────────────┘
```

El programa decide el procedimiento legal ([tabla completa](LEGAL_REQUIREMENTS.md#7-cómo-corregir-una-factura-emitida)) y abre el editor con los datos ya puestos. La opción de anular solo se admite si no hay cobros ni se ha
enviado al cliente; si no, explica por qué hay que rectificar. La última opción no tramita nada: explica los requisitos y recomienda hablar con el asesor.

**Una factura del programa anterior.** Quien quiere corregirla la busca por su número. Como no está, la lista vacía ofrece «Es de mi programa anterior y la quiero corregir»: se copia en el mismo editor, con su número, su fecha y si ya se cobró. No se comunica a Hacienda. Solo se admite si es de antes de la primera factura hecha aquí.

### 5.9 Clientes

```text
┌───────────────────────┬────────────────────────────────────────────────────────────────────────────────────────┐
│ Ana Ejemplo           │ ‹ Reformas Sur SL                         [ Editar ]  [ + Factura ]  [ + Presupuesto ] │
│                       │                                                                                        │
│  Inicio               │ B00000000 · Empresa · admin@reformas.example · 600 000 000                             │
│  Facturas             │                                                                                        │
│ ▌Clientes             │ Facturado 2027         Facturado en total     Pendiente                                │
│  Presupuestos         │ 1.300,00 €             2.840,00 €             484,00 € · 1 vencida                     │
│  Productos y servicios│                                                                                        │
│  Informes             │ ( Facturas )   Presupuestos   Datos                                                    │
│  Configuración        │                                                                                        │
│                       │ F-2027-0014  03/06/2027      484,00 €  ▲ Vencida                                       │
│                       │ F-2027-0009  18/04/2027    1.089,00 €  ✓ Cobrada                                       │
│ Hacienda ✓            │ F-2026-0041  02/11/2026    1.863,40 €  ✓ Cobrada                                       │
└───────────────────────┴────────────────────────────────────────────────────────────────────────────────────────┘
```

La lista muestra nombre, NIF, facturado y pendiente. **«Me deben dinero»** deja solo a los clientes con facturas pendientes, con cuánto y desde cuándo, y ordena de mayor a menor.

El formulario pide primero **«¿Qué es tu cliente?»**: empresa o autónomo, particular, comunidad de propietarios o asociación, o Administración. De ahí se deduce lo demás. El NIF se valida al escribirlo y, con conexión, se comprueba si Hacienda lo conoce. Un cliente con facturas no se elimina: se archiva, o se bloquea si pide la supresión de sus datos.

### 5.10 Presupuestos

```text
┌───────────────────────┬────────────────────────────────────────────────────────────────────────────────────────┐
│ Ana Ejemplo           │ Presupuestos                                      [ Buscar… ]  [ + Nuevo presupuesto ] │
│                       │                                                                                        │
│  Inicio               │ ( Todos )  Esperando respuesta 2   Aceptados 1   Facturados   Rechazados               │
│  Facturas             │                                                                                        │
│  Clientes             │ Número       Fecha       Cliente              Total     Situación                      │
│ ▌Presupuestos         │ ────────────────────────────────────────────────────────────────────────────────────── │
│  Productos y servicios│ P-2027-0008  10/06/2027  Marta Gil Pérez     605,00 €  ◷ Esperando, vence en 5 días    │
│  Informes             │ P-2027-0007  01/06/2027  Hotel Mar SA      2.420,00 €  ✓ Aceptado  [ Hacer factura ]   │
│  Configuración        │ P-2027-0006  20/05/2027  Bar La Plaza        121,00 €  → F-2027-0013                   │
│                       │                                                                                        │
│ Hacienda ✓            │                                                                                        │
└───────────────────────┴────────────────────────────────────────────────────────────────────────────────────────┘
```

El editor es el mismo que el de facturas, con «Válido hasta» en lugar de vencimiento. Al aceptarse aparece «Hacer factura», que abre un borrador con todo copiado y revisa si ha cambiado el IVA. Cada documento enlaza con el otro. Modificar un
presupuesto ya entregado crea una revisión y conserva la anterior.

### 5.11 Productos y servicios

Lista con nombre, precio sin IVA, IVA y unidad. Se crea desde aquí o desde una línea de factura. Los más usados salen primero en las sugerencias. Cambiar un precio **no** afecta a facturas ni presupuestos ya hechos, y así se indica.

### 5.12 Informes

```text
┌───────────────────────┬────────────────────────────────────────────────────────────────────────────────────────┐
│ Ana Ejemplo           │ Informes                                             Periodo [ 1.er trimestre 2027 ▾ ] │
│                       │                                                                                        │
│  Inicio               │ Ventas   Por cliente   ( IVA )   Retenciones   Cobrado   Pendiente                     │
│  Facturas             │                                                                                        │
│  Clientes             │ IVA repercutido, 1.er trimestre de 2027                                                │
│  Presupuestos         │                                                                                        │
│  Productos y servicios│ Tipo            Base           Cuota                                                   │
│ ▌Informes             │ 21 %        5.210,00 €      1.094,10 €                                                 │
│  Configuración        │ 10 %          300,00 €         30,00 €                                                 │
│                       │ Exento        150,00 €              —                                                  │
│                       │ Total       5.660,00 €      1.124,10 €                                                 │
│                       │                                                                                        │
│                       │ [ Exportar a Excel ]  [ CSV ]  [ Libro de facturas para Hacienda o tu asesor ]         │
│                       │                                                                                        │
│ Hacienda ✓            │ Solo incluye tus ventas. Faltan tus gastos para calcular el modelo 303.                │
└───────────────────────┴────────────────────────────────────────────────────────────────────────────────────────┘
```

Cada informe dice qué incluye y qué no. El periodo ofrece mes, trimestre y año; el año completo es necesario para quien elija el nuevo régimen de IVA de declaración anual.

### 5.13 Configuración

```text
┌───────────────────────┬────────────────────────────────────────────────────────────────────────────────────────┐
│ Ana Ejemplo           │ Configuración                                                                          │
│                       │                                                                                        │
│  Inicio               │ Mis datos              Nombre, NIF, dirección, logotipo, IBAN y texto al pie           │
│  Facturas             │ Impuestos              Cómo tributas, IVA y retención habituales                       │
│  Clientes             │ Numeración             Series y siguiente número                                       │
│  Presupuestos         │ Formas de pago         Transferencia, efectivo…                                        │
│  Productos y servicios│ Hacienda               Certificado ✓ caduca el 12/03/2029 · Todo comunicado            │
│  Informes             │ Correo                 Sin configurar                                                  │
│ ▌Configuración        │ Copias de seguridad    ⚠ Última hace 9 días · USB «COPIAS»                             │
│                       │ Seguridad              PIN activado · Se bloquea a los 15 minutos                      │
│                       │ Historial              Qué se ha hecho y cuándo                                        │
│ Hacienda ✓            │ Ayuda y versión        Versión 1.0.0 · Declaración responsable                         │
└───────────────────────┴────────────────────────────────────────────────────────────────────────────────────────┘
```

Cada línea enseña su situación, no solo su nombre. Al cambiar «Mis datos» se avisa: «Se usarán en las próximas facturas. Las ya emitidas no cambian». En «Impuestos» se elige qué tipos de IVA se usan y cuál es el habitual; no se pueden inventar, porque Hacienda rechaza los que no existen. En «Mis datos» está también el texto al pie de presupuestos y facturas. En «Ayuda y versión», «Instalar una versión nueva…». La numeración de una serie usada no se puede editar: se explica y se ofrece crear otra.

### 5.14 Enviar por correo

```text
┌─ Enviar F-2027-0014 por correo ────────────────────────────────────────┐
│                                                                        │
│  Para      [ admin@reformas.example                            ]       │
│  Asunto    [ Factura F-2027-0014                               ]       │
│  Mensaje   [ Hola:                                             ]       │
│            [ Te adjunto la factura F-2027-0014, de 484,00 €.   ]       │
│            [ Un saludo,                                        ]       │
│            [ Ana Ejemplo                                       ]       │
│  Adjunto   F-2027-0014 Reformas Sur.pdf (62 KB)                        │
│                                                                        │
│  ▸ Abrir en mi programa de correo      [ Cancelar ]   [ Enviar ]       │
│                                                                        │
└────────────────────────────────────────────────────────────────────────┘
```

- La primera vez, si no está configurado, ofrece hacerlo o abrir el programa de correo habitual.
- Al configurar se elige el proveedor (Gmail, Outlook, mi propio dominio…) y se dan los pasos concretos. Si es Outlook.com o Hotmail, se explica que no admite contraseña y se propone la otra vía.
- Los textos son plantillas editables, con número, importe y nombre automáticos.
- La primera vez con cada cliente se pregunta si ha aceptado recibir facturas por correo, y se guarda la fecha. Si es un **particular**, se explica que la ley exige que lo acepte expresamente, que puede echarse atrás y que siempre puede pedirla en papel. Hay un texto listo para pedírselo.

### 5.15 Copias y recuperación

- Muestra la última copia verificada, los destinos y «Hacer copia ahora», que también permite guardarla en otro sitio, como un USB.
- **Cada cuánto:** al cerrar el programa (lo recomendado), cada día o cada semana. No se puede desactivar. Si pasan siete días sin una copia fuera del ordenador, o falta la hoja de recuperación, Inicio lo dice hasta que se resuelve. Las que se quedan aquí porque el USB no estaba no cuentan, y salen solas cuando se conecta.
- **Solo discos propios.** Si se elige una carpeta sincronizada: «Esta carpeta se sube a OneDrive. Tus copias y los datos de tus clientes se quedan contigo: elige un USB o una carpeta de este ordenador».
- **Dos copias que se turnan.** Al configurarlas se propone: «Ten dos USB y guarda siempre uno fuera de casa. Guarda también fuera, en otro sitio, una de las dos hojas de recuperación: sin ella, la copia no se puede abrir».
- **Restaurar** exige elegir la copia, ver su resumen y confirmar escribiendo «RESTAURAR». Antes guarda lo actual.
- Después, un asistente busca en Hacienda las facturas posteriores a la copia y las muestra: «Hemos encontrado 3 facturas que no estaban en la copia». Termina con una pregunta: «La última es la F-2027-0017, del 12/05/2027. ¿Cuál fue la última que hiciste?». Si falta un número en medio, lo dice antes: «Falta la F-2027-0015: Hacienda no la tiene, seguramente porque la rechazó»,
  con un botón para escribirla. De una rectificativa pregunta qué factura corrige. Se puede seguir sin la que falte, pero avisa de lo que supone.

### 5.16 Bloqueo

Pantalla con el nombre del negocio y el campo de PIN. «He olvidado mi PIN» pide la clave de recuperación. Los borradores a medias se conservan al bloquearse.

## 6. Flujos principales

### La factura de cada día

Abrir → seleccionar cliente → crear factura → guardar → imprimir o enviar. **Objetivo: menos de un minuto.**

| Paso | Qué ve la persona | Qué hace |
|---|---|---|
| 1. Abrir | Inicio, con «+ Nueva factura» arriba | Doble clic en el icono. Y el PIN, si lo activó |
| 2. Seleccionar cliente | «¿Para quién es la factura?» y sus últimos clientes | Pulsa «+ Nueva factura» y elige |
| 3. Crear la factura | Una línea vacía. Lo demás ya viene puesto | Elige un servicio guardado, o escribe concepto, cantidad y precio |
| 4. Guardar | La vista previa y qué pasará al emitirla | «Vista previa y emitir» → «Emitir factura». Queda en el programa y en la carpeta Facturas |
| 5. Imprimir o enviar | «Emitida y guardada», con los dos botones | «Imprimir», o «Enviar por correo» → «Enviar» |

Con teclado: `Ctrl+N`, tres letras del cliente, `Intro`, el servicio, `Ctrl+Intro`, `Intro`.

**«Guardar» tiene dos sentidos, y se ven distintos.** A medias: «Guardar borrador», que se puede cambiar o descartar. Terminada: «Emitir factura», que es definitiva. La ley obliga a esa diferencia; el programa la explica en una frase, justo antes de emitir.

### Sin conexión

```mermaid
flowchart LR
    A[Emitir] --> B[Factura válida,<br/>con número, QR y PDF]
    B --> C["Barra lateral:<br/>«1 por comunicar»"]
    C --> D{¿Vuelve<br/>la conexión?}
    D -->|Sí| E[Se comunica sola] --> F["«Hacienda ✓»"]
    D -->|No| G[Reintento cada hora.<br/>Se puede seguir facturando]
    G --> D
```

El aviso solo sube a Inicio, en ámbar, si pasan 24 horas. El usuario no tiene que hacer nada, y se le dice.

### Presupuesto que acaba en factura

Nuevo presupuesto → entregar (PDF o correo) → «Aceptado» → «Hacer factura» → revisar → emitir. El presupuesto pasa a «Facturado» **al emitir**, no al crear el borrador.

## 7. Mensajes de problemas

Todos responden a tres preguntas: qué ha pasado, qué supone y qué puedo hacer.

```text
┌─ Hacienda no encuentra a tu cliente · F-2027-0012 ─────────────────────┐
│                                                                        │
│  El NIF 12345678Z de Marta Gil Pérez no figura en su censo.            │
│                                                                        │
│  La factura es tuya y está guardada, pero falta arreglar este dato.    │
│  Pregunta a tu cliente si el NIF está bien escrito.                    │
│                                                                        │
│  ▸ Detalle técnico (código 2001)                                       │
│       [ Ahora no ]   [ El NIF es correcto ]   [ Corregir factura ]     │
│                                                                        │
└────────────────────────────────────────────────────────────────────────┘
```

«El NIF es correcto» vuelve a comunicar la factura indicando que el cliente aún no figura en el censo ([cómo](LEGAL_REQUIREMENTS.md#67-subsanar-y-anular-combinaciones-válidas)).
«Corregir factura» hace una rectificativa con el NIF bueno.

| Situación | Texto | Acción |
|---|---|---|
| Sin conexión | «No hemos podido hablar con Hacienda. Puedes seguir facturando: lo comunicaremos en cuanto se pueda.» | — |
| Certificado a punto de caducar | «Tu certificado caduca en 12 días. Sin él no podrás facturar.» | Cómo renovarlo |
| Certificado caducado, o que no está en el ordenador | «Tu certificado caducó el 12/03/2029. Sin él no puedes facturar.» En la edición de pruebas sí se puede, y dice que no se comunican | Elegir otro |
| Dirección del cliente a medias | «A la dirección de Estudio Norte SL le falta la localidad.» | Abrir su ficha |
| NIF mal escrito | «Este NIF no es correcto. Revisa la letra.» | — |
| Copia fallida | «No hemos podido guardar la copia: el USB «COPIAS» no está conectado. Tus datos siguen bien en este ordenador.» | Reintentar, elegir otro |
| Correo rechazado | «Gmail no acepta la contraseña. Necesitas una “contraseña de aplicación”.» | Ver cómo |
| Hora del equipo incorrecta | «La última vez que hablamos con Hacienda, el reloj de tu ordenador iba 2 horas adelantado.» | Se avisa antes de emitir. La hora se corrige en Windows |
| Base de datos dañada | «Hemos detectado un problema en tus datos y no vamos a tocarlos. Tu última copia correcta es de ayer, 20:30.» | Restaurar, guardar informe |

## 8. Pantallas vacías

Nunca una tabla en blanco. Una frase y un botón: «Aún no tienes facturas. **Crear la primera**» · «Nadie te debe dinero ahora mismo» · «Guarda aquí lo que facturas a menudo y no tendrás que volver a escribirlo».

## 9. Teclado y accesibilidad

| Atajo | Acción | Atajo | Acción |
|---|---|---|---|
| `Ctrl+N` | Nueva factura | `Ctrl+P` | Imprimir |
| `Ctrl+B` | Buscar | `Esc` | Cerrar panel o volver |
| `Ctrl+Intro` | Vista previa | `F1` | Ayuda de esta pantalla |

- **Todo** se puede hacer sin ratón, con foco siempre visible y orden lógico.
- Nombres accesibles en campos, botones e iconos.
- Ninguna información depende solo del color. Sin límites de tiempo, salvo el bloqueo.
- Un mensaje de error se queda hasta que se arregla lo que dice, aunque el programa guarde solo o reciba novedades. Los avisos de que algo ha ido bien se van solos, con tiempo para leerlos.
- Respeta la escala de pantalla de Windows. **No** sigue la opción «Tamaño del texto» de Accesibilidad: para verlo más grande hay que subir la escala. Apenas hay animaciones, y ninguna de más de 150 ms.
- Una prueba comprueba que todo lo que se pulsa tiene nombre, que el teclado llega a todo y que los colores se distinguen. **Falta** probarlo con el Narrador de Windows y una persona que lo use.

## 10. La factura impresa

A4 vertical, un solo color de acento, legible en blanco y negro.

1. **Cabecera:** logotipo a la izquierda; **QR de 35 mm centrado**, con «QR tributario:» encima y «VERI\*FACTU» debajo; a la derecha, «Factura», número y fechas.
2. Emisor y cliente, en dos columnas.
3. Conceptos: descripción, cantidad, precio, descuento, IVA e importe. La cabecera se repite en cada página.
4. Desglose de IVA por tipo, total factura, retención y **total a pagar** destacado.
5. Menciones legales, forma de pago, IBAN en grupos de cuatro, vencimiento y observaciones.
6. **Texto al pie**, de 8 puntos como mínimo, porque la norma lo pide «perfectamente legible»: hojas de quejas, si no hay local, y protección de datos.
7. Página X de Y.

La posición del QR la fija la AEAT: al principio y antes del contenido. Un logotipo muy alto se reduce para no desplazarlo.

## 11. Cómo se comprueba

**Aún no se ha hecho.** Es lo que falta para saber si de verdad es fácil. Con **al menos tres personas** del perfil real, sin explicaciones previas:

| Tarea | Éxito |
|---|---|
| Configurar el programa y emitir la primera factura | Sin ayuda, en menos de 15 minutos |
| Factura a un cliente existente | Menos de 1 minuto a la segunda vez |
| Decir quién debe dinero y cuánto | Menos de 10 segundos |
| Registrar un cobro parcial | Sin ayuda |
| Corregir una factura con el NIF equivocado | Sin ayuda y sin intentar borrarla |
| Explicar qué pasa si se queda sin internet | Responde que puede seguir facturando |

Si una tarea falla en dos de tres personas, se cambia la pantalla, no la ayuda.

## 12. La app del móvil (etapa 4)

**No forma parte de la versión 1.** Se dibuja ahora para comprobar que el diseño aguanta, y se revisará al empezar la etapa.

### 12.1 Para qué es

Para resolver de pie, delante de un cliente, lo que hoy obliga a volver a casa: «¿me ha pagado?», «¿cuánto me debe?», «mándame otra vez la factura». Y para apuntar un cobro en el momento.

1. **Cuatro secciones:** Inicio, Facturas, Clientes y Presupuestos. Las mismas palabras, etiquetas y colores que en el ordenador.
2. **Consulta y cobra. No factura.** No hay botones apagados ni opciones a medias: quien busque cómo hacer una factura lee «Las facturas se hacen en el ordenador».
3. **Siempre dice de cuándo son los datos:** «Datos del ordenador: hoy, 18:40».
4. **Funciona sin conexión** con lo último que descargó.
5. Se abre con la huella, la cara o el PIN del móvil. Respeta el tamaño de letra del sistema y funciona con TalkBack. Nada que pulsar mide menos de 48 dp.

### 12.2 Inicio y facturas

```text
┌────────────────────────────────────┐     ┌────────────────────────────────────┐
│ Ana Ejemplo                      ↻ │     │ Facturas                [ Buscar ] │
│ Datos del ordenador: hoy, 18:40    │     │                                    │
│                                    │     │ (Pendientes) Vencidas  Todas  2027 │
│ Pendiente de cobro                 │     │ ────────────────────────────────── │
│ 3.145,20 €                         │     │ Reformas Sur SL           484,00 € │
│ 4 facturas · 1 vencida           › │     │ F-2027-0014 · 03/06      ▲ Vencida │
│                                    │     │ ────────────────────────────────── │
│ Junio            Año 2027          │     │ Marta Gil Pérez           302,50 € │
│ 400,00 €         18.420,00 €       │     │ F-2027-0012 · 20/05    ○ Pendiente │
│ Facturado, sin IVA                 │     │ ────────────────────────────────── │
│                                    │     │ Hotel Mar SA              605,00 € │
│             ▅                      │     │ F-2027-0011 · 12/05      ◐ Parcial │
│       ▃     █                      │     │ ────────────────────────────────── │
│ ▂     █  ▄  █                      │     │ Taller Ruiz             1.753,70 € │
│ █  ▅  █  █  █  ▁                   │     │ F-2027-0008 · 17/04    ○ Pendiente │
│ E  F  M  A  M  J  J  A  S  O  N  D │     │ 4 facturas              3.145,20 € │
│ ────────────────────────────────── │     │ ────────────────────────────────── │
│ ▌Inicio Facturas Clientes Presup.  │     │  Inicio▌Facturas Clientes Presup.  │
└────────────────────────────────────┘     └────────────────────────────────────┘
```

- «Pendiente de cobro» lleva a la lista ya filtrada. En la lista, el importe es **lo que falta por cobrar**.
- Un cliente enseña su teléfono, lo facturado, lo que debe y sus facturas. Un presupuesto, su situación y su PDF.
- El total del mes y el del año son los del ordenador. El móvil no calcula ninguno.

### 12.3 Una factura y su PDF

```text
┌────────────────────────────────────┐     ┌────────────────────────────────────┐
│ ‹ F-2027-0014                      │     │ ✕ Cobro parcial · F-2027-0014      │
│                                    │     │                                    │
│ Reformas Sur SL                    │     │ Pendiente                 484,00 € │
│ 484,00 €                 ▲ Vencida │     │                                    │
│ Emitida el 03/06/2027              │     │ ¿Cuánto te han pagado?             │
│                                    │     │ [ 300,00 €                       ] │
│ Total a pagar             484,00 € │     │ ¿Cuándo?                           │
│ Cobrado                     0,00 € │     │ [ Hoy, 15/06/2027              ▾ ] │
│ Pendiente                 484,00 € │     │ ¿Cómo?                             │
│                                    │     │ [ Transferencia                ▾ ] │
│ [       Cobrada: 484,00 €        ] │     │                                    │
│ [         Cobro parcial          ] │     │ Quedarán pendientes 184,00 €       │
│                                    │     │                                    │
│ [    Ver PDF    ] [  Compartir   ] │     │ [         Apuntar cobro          ] │
└────────────────────────────────────┘     └────────────────────────────────────┘
```

**Ver PDF** y **Compartir** usan el archivo original, el mismo que se guardó al emitir. Compartir abre el menú de Android: WhatsApp, correo o lo que se use. Si no consta que el cliente acepte facturas en formato electrónico, la app lo dice antes. No sabe si el mensaje llegó a salir, así que no lo anota como enviado.

### 12.4 Apuntar un cobro

- **«Cobrada»** pone todo lo pendiente, con la fecha de hoy y la forma de pago de la factura. Se confirma y ya está: dos toques.
- **«Cobro parcial»** pide el importe y dice cuánto quedará.
- Al terminar: «Apuntado. Llegará al ordenador cuando se encienda», con **Deshacer**.
- En efectivo, si la operación llega a 1.000 €, el mismo aviso que en el ordenador.

| Situación | Texto en el móvil |
|---|---|
| Hay cobros sin recoger | «1 cobro por llegar al ordenador» |
| El ordenador no lo tiene claro | «El ordenador tiene una duda con este cobro. Resuélvela allí.» |
| Sin conexión | «Sin conexión. Estos datos son de ayer, 20:30.» |
| El ordenador lleva días apagado | «El ordenador lleva 8 días sin conectarse. Puede faltar lo último.» |
| Se desconectó desde el ordenador | «Este móvil ya no está conectado y se han borrado sus datos.» |

### 12.5 En el ordenador

Aparece en la etapa 3, como una línea más de Configuración: **Móvil · Sin conectar**. Mientras no se use, nada cambia en el programa.

```text
┌─ Conectar tu móvil ────────────────────────────────────────────────────┐
│                                                                        │
│  1. Abre la app de FactuDesk en el móvil.                              │
│  2. Pulsa «Conectar con el ordenador» y apunta a este código:          │
│                                                                        │
│        ┌──────────────┐                                                │
│        │              │    Vale 10 minutos y una sola vez.             │
│        │  código QR   │    No lo enseñes ni lo fotografíes:            │
│        │              │    da acceso a tus facturas.                   │
│        └──────────────┘                                                │
│                                                                        │
│  Se guardará en la nube una copia cifrada de tus facturas y clientes.  │
│  Solo pueden leerla este ordenador y tu móvil.                         │
│                                                                        │
│                                                         [ Cancelar ]   │
│                                                                        │
└────────────────────────────────────────────────────────────────────────┘
```

Después, la línea dice «Samsung de Ana · última vez hoy, 18:40», y al abrirla se puede **desconectar ese móvil** o **borrar todo de la nube**. Al restaurar una copia en otro ordenador, pide conectar el móvil de nuevo.

Los cobros del móvil entran solos. Si uno no encaja, Inicio avisa y se pregunta en una frase:

```text
┌─ Cobros del móvil · 1 por revisar ─────────────────────────────────────┐
│                                                                        │
│  484,00 € de la F-2027-0014 · Reformas Sur SL                          │
│  Lo apuntaste en el móvil hoy, a las 13:05.                            │
│                                                                        │
│  Esta factura ya consta cobrada: lo apuntaste aquí ayer.               │
│  ¿Es el mismo cobro?                                                   │
│                                                                        │
│         [ Sí, es el mismo ]   [ No, me han pagado dos veces ]          │
│                                                                        │
└────────────────────────────────────────────────────────────────────────┘
```

Según el caso cambia el texto: «Es más de lo que debía», «Esta factura se anuló» o «La fecha es posterior a hoy». Mientras no se conteste, ningún importe cambia ([regla](ARCHITECTURE.md#165-conflictos-y-duplicados)).

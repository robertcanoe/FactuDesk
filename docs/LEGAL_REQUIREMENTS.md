# Requisitos legales y fiscales

Normativa española que condiciona el programa de facturación, con lo que exige, a quién y desde cuándo, y lo que supone
para el diseño.

**Caso analizado:** un autónomo, persona física, con domicilio fiscal en **Córdoba**, que **desarrolla él mismo el programa** y lo usa solo para su propia actividad. No lo vende, no lo cede y no lo reparte. Qué le obliga y qué no, y qué cambia
con una app en el móvil, en [§5](#5-este-caso-córdoba-y-uso-propio).

- **Fecha de consulta de todas las fuentes: 23 de diciembre de 2026.** Los textos se han leído en el BOE (versiones
  consolidadas) y en la sede y el portal de desarrolladores de la Agencia Tributaria (AEAT). Lista completa en
  [§13](#13-fuentes).
- **Esto no es asesoramiento fiscal.** Antes de emitir facturas reales, un asesor fiscal debe revisar los
  puntos marcados con ⚠ y las [dudas abiertas](#12-dudas-abiertas-y-puntos-sin-verificar).
- Los plazos de VERI\*FACTU han cambiado tres veces (abril de 2025, diciembre de 2025 y noviembre de 2026). **Volver a
  comprobarlos antes de cada versión.**

Cada requisito lleva una etiqueta:

| Etiqueta | Significado |
|---|---|
| **[O]** Obligación legal | La impone una norma. Incumplirla es sancionable |
| **[T]** Requisito técnico | Cómo hay que hacerlo para cumplir una obligación (esquema, algoritmo, formato) |
| **[R]** Recomendable | No es obligatorio, pero evita errores o sanciones, o lo aconseja la AEAT |
| **[Op]** Opcional | Aporta comodidad; se puede dejar fuera sin riesgo |

---

## 1. Conclusiones

1. **El programa es un «sistema informático de facturación» (SIF)** en el sentido del RD 1007/2023: admite datos de
   facturas, los conserva y los procesa. Debe cumplir ese reglamento completo.
2. **La modalidad recomendada para el autónomo es VERI\*FACTU**: cada factura se comunica a la AEAT al emitirla. Exige
   menos que la alternativa (no pide firma electrónica de los registros, ni registro de eventos, ni responder a
   requerimientos de registros) y es la que la propia AEAT considera más sencilla. El programa se construirá como
   **«solo VERI\*FACTU»**.
3. **El autónomo debe usar un programa adaptado antes del 6 de octubre de 2028.** Comprobado tras la convalidación del RDL 43/2026 ([§2](#2-calendario)).
4. **Que el programa sea para uso propio no quita esas obligaciones.** El reglamento se fija en quién factura, no en de dónde sale el
   programa. Lo que no se aplica es lo propio de quien fabrica o vende para otros, con su plazo ya vencido (29 de julio de 2025), **mientras el programa no se
   ponga a disposición de nadie más**.
5. **El productor es el propio autónomo, y firma él la declaración responsable de cada versión.** Desarrolla el programa, es su titular y es quien lo usa. La AEAT resuelve
   expresamente este caso ([detalle](#quién-es-el-productor-y-firma-la-declaración)).
6. **VERI\*FACTU funciona sin conexión.** Si no hay internet se sigue facturando; los registros quedan en cola, se
   reintenta el envío al menos cada hora y se avisa de cuántos faltan. No contradice el requisito de trabajar sin red.
7. **La fecha de expedición no se elige.** Debe coincidir con el momento en que se genera el registro. Lo que el usuario
   indica es la **fecha de la operación**.
8. **Un PDF no es la factura electrónica obligatoria.** Desde el **6 de octubre de 2028**, las facturas entre empresas y
   profesionales establecidos en España deberán **emitirse y recibirse** en formato estructurado, por una plataforma privada o por la
   solución pública de la AEAT. Enviarlas por correo electrónico en PDF **no servirá** para esos clientes. Seguirá
   sirviendo para particulares y clientes extranjeros. **Comunicar los estados y los pagos** es aparte: para una persona física, desde el
   **6 de octubre de 2029**.
9. **Una factura emitida no se borra ni se modifica nunca.** Se corrige con una factura rectificativa (casi siempre), con
   un registro de anulación (solo si la factura no debió existir) o con una subsanación (errores internos del registro).
10. **Córdoba es territorio común:** se aplica la normativa estatal completa y la gestiona la AEAT. Andalucía no tiene normas propias de
    facturación, pero sí una de **consumo** que afecta al texto de presupuestos y facturas ([§4.15](#415-clientes-particulares-y-normativa-andaluza)).
11. **Una app de móvil que consulta, apunta cobros y comparte el PDF original no forma parte del sistema de facturación** y no necesita declaración. Si emitiera, cambiara o generara facturas, sí
    ([detalle](#el-móvil-y-la-nube)). Por eso solo factura el ordenador.
12. **La versión 1 no guarda nada en la nube:** ni datos, ni PDF, ni copias. Cuando exista la API (etapa 3) hará falta un contrato con quien la aloje, aunque los datos vayan cifrados
    ([§4.12](#412-protección-de-datos-rgpd-y-lopdgdd)).

---

## 2. Calendario

| Fecha | Qué ocurre | Afecta a | Norma |
|---|---|---|---|
| 11-10-2021 | Obligación general de que los programas de facturación garanticen integridad, conservación, trazabilidad e inalterabilidad, con su régimen sancionador | Productores y usuarios | LGT 29.2.j) y 201 bis (Ley 11/2021) |
| 29-10-2024 | En vigor las especificaciones técnicas | Productores | Orden HAC/1177/2024 |
| 23-04-2025 | La AEAT abre en producción la recepción de registros VERI\*FACTU | Todos (voluntario) | FAQ de desarrolladores, apdo. 1 |
| **29-07-2025** | Los productores y comercializadores solo pueden ofrecer programas **plenamente adaptados** | Quien fabrica o vende programas a otros. **No a este proyecto**: el programa no se pone a disposición de nadie | RD 1007/2023, DF 4.ª |
| 20-04-2026 | En vigor el reglamento de factura electrónica B2B | — | RD 238/2026 |
| 06-10-2026 | En vigor la orden de la solución pública; empiezan a contar los plazos | — | Orden HAC/1028/2026 |
| 26-11-2026 | Nuevo aplazamiento de VERI\*FACTU y nuevo régimen de IVA de declaración anual | Autónomos | RDL 43/2026 |
| 22-12-2026 | El Congreso convalida el RDL 43/2026: los plazos quedan como están | Todos | Constitución, art. 86.2 |
| 01-01-2027 | Empieza el régimen especial de IVA de declaración anual (voluntario) | Autónomos con ≤ 85.000 € de volumen de operaciones | RDL 43/2026, art. 3 |
| 20-05-2027 | Alta en Hoj@, si trabaja para particulares | El autónomo, no el programa | Orden de la Junta de Andalucía de 24-4-2026 |
| 06-10-2027 | Factura electrónica B2B obligatoria para quien facture más de 8 M€. Durante 12 meses deben acompañarla de un PDF | Grandes proveedores del autónomo | RD 238/2026, DF 4.ª y DT 2.ª |
| **06-10-2028** | **Antes de este día, el autónomo debe usar un programa adaptado a VERI\*FACTU** | **Usuarios** | RD 1007/2023, DF 4.ª (redacción del RDL 43/2026) |
| **06-10-2028** | **Factura electrónica B2B obligatoria para el resto: emitirlas y recibirlas** | **El autónomo, con clientes y proveedores empresa** | RD 238/2026, art. 6.1 y DF 4.ª.1.b) |
| **06-10-2029** | **Comunicar los estados y los pagos** de las facturas electrónicas recibidas. Un año más tarde, por ser persona física y no pasar de 8 M€. Hasta entonces es voluntario | El autónomo, como cliente de sus proveedores | RD 238/2026, arts. 10 y 12, y DT 3.ª |

**De dónde sale el 6 de octubre de 2028.** La orden de la solución pública entró en vigor el 6-10-2026. El RD 238/2026 da 24 meses desde ese día a quien no pasa de 8 millones, y el RD 1007/2023 remite a ese mismo plazo. La AEAT lo resume así:
«los obligados tributarios deberán tener adaptados sus SIF **antes del 6 de octubre de 2028**». Comprobado el 23-12-2026 en los tres textos del BOE y en las dos páginas de la AEAT.

**Y el 6 de octubre de 2029.** Ese aplazamiento de 24 meses alcanza a emitir y a recibir. Para informar de los estados, la disposición transitoria 3.ª da **doce meses más**, y solo a las personas físicas y a las entidades en atribución de rentas que no pasen de 8 millones. Una **sociedad** del
mismo tamaño lo hace desde 2028. La AEAT lo dice igual en su calendario: «a los 24 meses (6 de octubre de 2028)» y «a los 36 meses (6 de octubre de 2029)». Comprobado el 23-12-2026 en el texto del BOE y en la página de la AEAT.

**El RDL 43/2026**, que fijó ese plazo, está en vigor desde el 26-11-2026 y **lo convalidó la Diputación Permanente del Congreso el 22-12-2026**. Figuraba en el [orden del día oficial](https://www.congreso.es/backoffice_doc/atp/orden_dia/DP_013_122026.pdf), y el
resultado lo publican [dos](https://www.eldiariodemadrid.es/politica/congreso-prorroga-impuesto-banca-medidas-fiscales-autonomos-verifactu-2028/20261222161817150113.html) [medios](https://aqui.madrid/diputacion-permanente-cinco-decretos-diciembre-2026). El acuerdo
debe salir también en el BOE (Reglamento del Congreso, art. 151): a 23-12-2026 **aún no se había publicado**. Es un trámite que no cambia ningún plazo; queda anotado en [TODO.md](TODO.md#comprobaciones-pendientes).

---

## 3. Qué modalidad corresponde al autónomo

```mermaid
flowchart TD
    A["¿Dónde tributa por IRPF?"] -->|País Vasco| B["TicketBAI / Batuz.<br/>Este diseño NO sirve tal cual"]
    A -->|Navarra| C["Normativa foral propia.<br/>Este diseño NO sirve tal cual"]
    A -->|"Territorio común, Canarias,<br/>Ceuta o Melilla"| D["¿Está en el SII?"]
    D -->|"Sí (poco habitual)"| E["El RD 1007/2023<br/>no se le aplica"]
    D -->|No| F["¿Usa un programa<br/>para facturar?"]
    F -->|"No: a mano, o Word/Excel sin<br/>generar libros registro"| G["El RD 1007/2023<br/>no se le aplica"]
    F -->|Sí| H["Debe usar un SIF adaptado<br/>antes del 6-10-2028"]
    H --> I["VERI*FACTU<br/>(recomendada)"]
    H --> J["NO VERI*FACTU"]
```

**Este caso:** Córdoba → territorio común → no está en el SII → usa un programa → **VERI\*FACTU**.

### Comparación de las dos modalidades

| Exigencia | VERI\*FACTU | NO VERI\*FACTU |
|---|---|---|
| Generar un registro por factura, con huella y encadenado | Sí | Sí |
| Código QR en la factura | Sí, con la leyenda «VERI\*FACTU» | Sí, sin leyenda |
| Enviar los registros a la AEAT | **Al emitir** | Solo si la AEAT los requiere |
| Firma electrónica XAdES de cada registro | **No** | Sí, con certificado cualificado |
| Registro de eventos encadenado y firmado, con resumen cada 6 horas | **No** | Sí |
| Comprobar bajo demanda huellas, firmas y cadena, con alarmas | **No** | Sí |
| Conservar y exportar los registros durante todo el plazo legal | No exigido (los tiene la AEAT) | Sí |
| Garantizar la hora con error máximo de un minuto | **No** | Sí |
| Funciona sin conexión | Sí, con cola de envío | Sí |
| Certificado electrónico instalado | Sí, para enviar | Sí, para firmar |

Base: Orden HAC/1177/2024, art. 3 (exime a VERI\*FACTU de los arts. 6.b–f, 7.f, 7.h, 7.i, 7.j, 8 y 9) y RD 1007/2023, art. 16.

**Decisión:** programa «solo VERI\*FACTU» (`TipoUsoPosibleSoloVerifactu = S`). La norma lo permite expresamente; lo que
prohíbe es un programa que *solo* sea NO VERI\*FACTU. Hacer un programa «dual» obligaría a construir todo lo de la columna derecha sin
beneficio para este usuario.

Consecuencias que el usuario debe conocer:

- Una vez que sea obligatorio, empezar con VERI\*FACTU obliga a mantenerlo al menos hasta el 31 de diciembre de ese año.
  Hasta el 6-10-2028 es un «periodo de pruebas» y se puede dejar (FAQ de la AEAT revisada el 27-11-2026).
- No hay que comunicarlo en el modelo 036. Se opta por el hecho de empezar a enviar.
- La AEAT ve cada factura en cuanto se emite. No exime de llevar el libro registro ni de presentar los modelos.

---

## 4. Qué exige cada norma

### 4.1 Ley General Tributaria, arts. 29.2.j) y 201 bis (Ley 11/2021)

- **[O]** Productores, comercializadores y usuarios deben garantizar la integridad, conservación, accesibilidad,
  legibilidad, trazabilidad e inalterabilidad de los registros.
- **Sanciones:**
  - Fabricar o vender un programa que no cumple: **150.000 €** por ejercicio con ventas y por tipo de programa.
  - Vender un programa sin la certificación exigida: **1.000 €** por programa comercializado.
  - **Tener** un programa no certificado cuando debía estarlo, o alterado: **50.000 €** por ejercicio.
- **Efecto en el diseño:** no puede haber ninguna función, opción oculta ni modo de soporte que permita borrar una
  factura emitida, cambiarla, no registrarla o llevar una doble contabilidad.

### 4.2 RD 1007/2023, reglamento de sistemas informáticos de facturación (RRSIF)

| Art. | Requisito | Tipo |
|---|---|---|
| 8.1 | Capacidad de enviar los registros a la AEAT de forma continuada, automática e instantánea | [O] |
| 8.2.a | Un registro generado no se altera. Las correcciones se hacen con registros posteriores | [O] |
| 8.2.b | Registros encadenados y fechados | [O] |
| 9 | Registro de alta **a la vez o inmediatamente antes** de expedir la factura | [O] |
| 10 | Contenido del registro de alta. Importes en euros | [O] |
| 11 | Registro de anulación cuando la factura se emitió por error | [O] |
| 12 | Huella («hash») en todos los registros | [O] |
| 13 | Declaración responsable del productor, visible en el programa y en **cada versión** | [O] |
| 16.2 | Se presume que un sistema VERI\*FACTU cumple el art. 8 por diseño | — |
| 7.a | Si trata datos personales, debe cumplir el RGPD y la LOPDGDD | [O] |

### 4.3 Orden HAC/1177/2024

Desarrollada en [§6](#6-especificación-verifactu-para-implementar). Puntos propios:

- **[O] Art. 2:** si un programa sirve a varios contribuyentes, cada uno lleva su propia cadena. La versión 1 admite **un
  solo emisor** (`TipoUsoPosibleMultiOT = N`).
- **[O] Art. 16.4:** reintentar el envío **al menos una vez cada hora**, avisar de la incidencia y mostrar **cuántos
  registros faltan** mientras quede alguno.
- **[O] Arts. 20 y 21:** QR de 30×30 a 40×40 mm, norma ISO/IEC 18004, corrección de errores M.

### 4.4 RD 1619/2012, reglamento de facturación (ROF)

| Art. | Requisito | Efecto en el programa |
|---|---|---|
| 6.1 | Contenido obligatorio de la factura | Lista de control en [§8](#8-contenido-obligatorio-de-la-factura) |
| 6.1.a | Numeración **correlativa dentro de cada serie** | El número se asigna al emitir, nunca antes, y no se puede editar |
| 6.1.a | **Serie específica obligatoria** para rectificativas | Serie «R» creada de fábrica |
| 6.1.d.3.º | El NIF del cliente es obligatorio en operaciones interiores | No se puede emitir una factura completa sin NIF |
| 7.1.a | Si en el año se emiten completas y simplificadas, van en series separadas | Serie «S», si se activan |
| 4 | Factura simplificada: hasta 400 € IVA incluido, o hasta 3.000 € en las actividades que enumera la norma (venta al por menor, servicios a domicilio del consumidor, hostelería, peluquería…) | Fuera de la versión 1 salvo que el usuario la necesite |
| 9.2 | La factura electrónica (también un PDF enviado por correo) requiere consentimiento del cliente | La ficha guarda **cuándo** aceptó el cliente. Con particulares hay reglas más estrictas: [§4.15](#415-clientes-particulares-y-normativa-andaluza) |
| 11 | Plazo: en el momento de la operación. Si el cliente es empresa o profesional, **antes del día 16 del mes siguiente** al devengo | Aviso cuando la fecha de operación quede fuera de plazo |
| 13 | Recapitulativas: varias operaciones del mismo mes natural | [Op] Posible con el editor normal |
| 14 | Solo hay **un original**. Las copias por pérdida llevan la palabra «duplicado» | Reimprimir o reenviar usa el mismo archivo; existe además «Generar duplicado» |
| 15 | Facturas rectificativas | [§7](#7-cómo-corregir-una-factura-emitida) |
| 16.4 | Las ventas con recargo de equivalencia van en factura separada | No se mezclan líneas con y sin recargo |
| 18 | Plazo de envío al cliente: al expedirla o, si es empresa, antes del día 16 del mes siguiente | — |
| 19–23 | Conservación con el contenido original, legible y accesible | [§4.10](#410-plazos-de-conservación) |

### 4.5 Factura electrónica entre empresas (Ley 18/2022, RD 238/2026 y Orden HAC/1028/2026)

Para un autónomo **persona física** que no pasa de 8 millones hay **dos fechas**:

| Obligación | Desde | Norma | ¿La cubrirá este programa? |
|---|---|---|---|
| **Emitir** las facturas a empresarios y profesionales establecidos en España | **6-10-2028** | Art. 6.1 y DF 4.ª.1.b) | Sí, en la **fase 15** |
| **Recibir** las de sus proveedores | **6-10-2028** | Las mismas. Si no se acuerda con el proveedor una plataforma privada, se entiende que se elige la solución pública (art. 6.1) | No: no lleva gastos. Se ven en la solución pública |
| **Comunicar los estados y los pagos** de las que recibe: si la acepta o la rechaza, cuándo la ha pagado entera, y las fechas | **6-10-2029**. Antes es voluntario | Arts. 10 y 12, y **DT 3.ª** | No, por lo mismo. Se puede hacer en el formulario gratuito de la AEAT |

- El plazo para comunicar cada estado es de 4 días naturales, sin contar sábados, domingos ni festivos nacionales (arts. 10.3 y 12.3).
- **Quien emite no está obligado a comunicar el cobro.** Puede hacerlo si quiere (art. 12.4).
- **Los clientes que sean sociedades** sí deben comunicar desde 2028 si aceptan y cuándo pagan las facturas de este autónomo: la DT 3.ª no las incluye.
- Quedan fuera los particulares, los clientes extranjeros y las facturas simplificadas sin datos del cliente.
- **[T]** Mensaje estructurado según el modelo europeo **EN 16931**, en sintaxis UBL, CII, EDIFACT o Facturae.
- **[O]** Solo hay **dos vías**: una plataforma privada que cumpla los requisitos, o la **solución pública de facturación electrónica (SPFE)** de la
  AEAT, gratuita. La AEAT dice expresamente que **no valen** el correo electrónico ni las conexiones directas entre
  programas.
- **[T]** La SPFE usa **UBL 2.5** sobre **EN 16931:2026-1** y ofrece servicios web con certificado electrónico. No admite
  archivos adjuntos embebidos.
- **Este programa no puede ser «plataforma privada»**: exige ISO/IEC 27001, protocolos AS2 o AS4 e interconexión con
  cualquier otra plataforma. El camino es **conectarse directamente a la SPFE** con el certificado del autónomo.
- **Se complementa con VERI\*FACTU, no lo sustituye.** La factura estructurada debe salir de un programa adaptado y llevar la URL del QR como
  campo.

**Efecto en el diseño:** la versión 1 no la implementa, pero guarda desde el principio los datos que exigirá (unidad de medida codificada,
código de forma de pago, categoría de IVA, motivo de exención, tipo de cliente). Así no habrá que
pedirlos de nuevo en 2028. Es la **fase 15** del plan, con fecha límite.

### 4.6 RDL 43/2026: régimen especial de IVA de declaración anual

- **[Op]** Voluntario desde el 1-1-2027 para personas físicas con volumen de operaciones ≤ 85.000 € el año anterior. Para
  2027 la opción se ejerce en **marzo de 2027**.
- **No cambia el contenido de las facturas** ni añade ninguna mención: se repercute el IVA igual. Solo cambia el periodo de
  liquidación.
- Es incompatible con el criterio de caja. Quien cambie desde él debe rectificar las facturas emitidas desde el 1-1-2027 para quitar
  la mención «régimen especial del criterio de caja».
- El mismo decreto cambia desde 2027 los pagos fraccionados del IRPF (modelo 130). **No** cambia las retenciones de las facturas.
- **Efecto en el diseño:** el informe de IVA debe poder agrupar por **trimestre y por año completo**.

### 4.7 IVA

- **Tipos vigentes:** 21 % general, 10 % reducido y 4 % superreducido (LIVA arts. 90 y 91). El 0 % existe para casos
  concretos, como donativos a entidades sin fines lucrativos.
- **[O]** Se aplica el tipo **vigente en el momento del devengo** (art. 90.Dos), no el de la fecha del presupuesto.
- **Recargo de equivalencia:** 5,2 %, 1,4 % y 0,5 %, que acompañan al 21 %, 10 % y 4 %; y 1,75 % para tabaco (art. 161).
  **[O]** Solo se cobra a comerciantes minoristas que sean personas físicas o entidades en atribución de rentas, como una comunidad de bienes; nunca a una sociedad mercantil (arts. 148 y 156). El programa no deja ponérselo a
  un particular, a una Administración, a quien no tenga NIF español ni a una sociedad (NIF con A, B, C o D).
- **[R]** Los tipos se guardan en una tabla **con fechas de vigencia**, no en el código: entre 2022 y 2024 hubo tipos
  temporales del 0, 2, 5 y 7,5 %.
- **[O]** Hay menciones obligatorias según el caso (inversión del sujeto pasivo, exención, criterio de caja…). El
  programa las añade solo; el usuario no tiene que conocerlas.
- **Empresas de otros países.** Un servicio a un empresario establecido fuera no lleva IVA español: se entiende hecho allí (LIVA art. 69.Uno.1.º), salvo las reglas especiales del art. 70. Una venta de bienes a otro país de la UE está exenta si el cliente tiene NIF-IVA **y se declara en el modelo 349** (art. 25), y fuera de la UE, si se exporta (art. 21). Quien presta esos servicios o vende
  esos bienes dentro de la UE tiene que estar en el **registro de operadores intracomunitarios** (RD 1065/2007, art. 3.3) y declararlos en el **modelo 349** (RD 1624/1992, art. 79). El programa propone el caso en la ficha del cliente y lo recuerda. No comprueba el registro ni hace el modelo.
- **Particulares de otros países:** la regla general es el IVA de aquí (LIVA art. 69.Uno.2.º), y es lo que propone el programa. Hay excepciones para algunos servicios a quien vive fuera de la UE (art. 69.Dos): hay que preguntar al asesor.

### 4.8 Retención de IRPF

| Caso | Tipo | Base legal |
|---|---|---|
| Actividad **profesional** | **15 %** | RIRPF art. 95.1 |
| Profesional en el **año de inicio y los dos siguientes** (sin actividad profesional en el año anterior al inicio) | **7 %** | RIRPF art. 95.1 |
| Actividades artísticas con ingresos bajos, mediadores de seguros con auxiliares y delegados de loterías | 7 % | RIRPF art. 95.1 |
| Determinadas actividades **en módulos** (albañilería, fontanería, pintura, transporte, carpintería…) | **1 %** | RIRPF art. 95.6 |
| Agrícolas y ganaderas | 2 % (1 % en engorde de porcino y avicultura) | RIRPF art. 95.4 |
| Resto de actividades empresariales | Sin retención | — |

- **[O]** Solo retiene quien está **obligado a retener**: personas jurídicas, comunidades de propietarios y otros empresarios o profesionales
  en el ejercicio de su actividad (RIRPF art. 76). **Un particular no retiene.**
- **[O]** Quien aplique el 7 % por inicio de actividad debe **comunicárselo al cliente**, que tiene que conservar esa comunicación firmada. La
  ayuda incluirá un modelo.
- **Efecto en el diseño:** la retención se propone sola según el tipo de cliente y la configuración fiscal del emisor. En la
  ficha de un particular viene desactivada; en la de una comunidad de propietarios, activada. El programa guarda el año de inicio y avisa cuando
  deja de corresponder el 7 %.
- **[T]** La retención **no forma parte del total de la factura** que se comunica a la AEAT ni del importe del QR. La
  factura muestra dos cifras distintas: **«Total factura»** y **«Total a pagar»**. La AEAT recomienda etiquetarlas así.
- Los **suplidos** tampoco suman en el total de la factura. Una factura no puede contener solo suplidos. Si se devuelve todo, el abono los lleva en negativo: no cambia lo que se comunica, pero sí lo que hay que devolver.

### 4.9 Libros registro

- **[O]** El autónomo debe llevar el libro registro de facturas expedidas (RIVA art. 63) y el de ventas e ingresos (RIRPF
  art. 68). VERI\*FACTU **no** exime de ello.
- **[R]** La AEAT publica un **formato XLSX normalizado** (`LSI.xlsx`, actualizado el 1-1-2026) que sirve para atender
  requerimientos y para **importar los datos en los modelos 303 y 130 y en Renta Web**. El programa exportará la hoja
  `EXPEDIDAS_INGRESOS` en ese formato: ahorra trabajo real al autónomo o a su asesor.
- **[O]** Cada factura se anota en el trimestre **en que se declara**: el de la operación, aunque se expida en el siguiente (RIVA arts. 63.3 y 69.1). Una de enero por un trabajo de diciembre va en el libro del año anterior. Las rectificativas, en el que se expiden ([duda 3](#12-dudas-abiertas-y-puntos-sin-verificar)).
- **De una sustitución, las dos caras.** El formato pide comunicar «la errónea con importes negativos y la rectificativa». La negativa lleva la fecha de la rectificativa: con la suya, si es de otro trimestre, el [validador](EXPERIMENTS.md#e7--el-libro-de-facturas-en-el-validador-de-la-aeat) no admite el archivo.
- El programa **no** lleva gastos, facturas recibidas ni bienes de inversión. Debe decirlo con claridad en Informes.

### 4.10 Plazos de conservación

| Qué | Plazo | Base |
|---|---|---|
| Facturas y registros | Mínimo **4 años** desde el fin del plazo de declaración; puede superar los **10 años** según la operación | ROF art. 19, LGT arts. 66, 66 bis y 70; FAQ de la AEAT |
| Documentación del negocio | **6 años** desde el último asiento | Código de Comercio, art. 30 |
| Justificantes de pagos que no pueden hacerse en efectivo | 5 años | Ley 7/2012, art. 7 |

**Decisión:** el programa **nunca borra automáticamente** facturas, registros ni PDF, y no ofrece hacerlo. Un autónomo
genera un volumen pequeño y el riesgo de borrar algo exigible es mayor que el coste de guardarlo.

**Dónde se conservan.** En el ordenador del autónomo, en España, con copias en discos propios. En la versión 1 nada sale de ahí. Si algún día los originales se guardaran **fuera de España**, habría que
comunicarlo **antes** a la AEAT y garantizarle el acceso en línea (ROF art. 22.2); y si los guardara un tercero de fuera de la Unión Europea, también (ROF art. 19.4).

### 4.11 Plazos de pago y pagos en efectivo

- **Plazo de pago** (Ley 3/2004, art. 4): 30 días naturales si no se pacta otro, y **como máximo 60** si se pacta. Se aplica
  entre empresas. **[R]** Proponer 30 días y avisar al superar 60 con un cliente empresa.
- **Efectivo** (Ley 7/2012, art. 7): prohibido pagar en efectivo operaciones **de 1.000 € o más** si interviene un
  empresario o profesional. El límite es de 10.000 € si paga un particular sin domicilio fiscal en España. Se suman los pagos fraccionados. Multa del
  25 % de lo pagado, a ambas partes. **[R]** Avisar al registrar un cobro en efectivo de una factura que alcance ese importe.

### 4.12 Protección de datos (RGPD y LOPDGDD)

El **responsable del tratamiento es el autónomo**. Como también desarrolla el programa, nadie más ve los datos de sus clientes.

| Requisito | Tipo | Cómo ayuda el programa |
|---|---|---|
| Seguridad adecuada al riesgo (RGPD art. 32) | [O] | Cifrado de la base de datos y de las copias, bloqueo con contraseña, credenciales protegidas |
| Conservar solo lo necesario y durante el plazo legal | [O] | Clientes sin facturas: se pueden eliminar. Clientes con facturas: se **bloquean** (LOPDGDD art. 32) y sus facturas se conservan |
| Informar al cliente de quién trata sus datos, para qué y qué derechos tiene (RGPD art. 13; LOPDGDD art. 11) | [O] | Texto al pie de presupuestos y facturas con la información básica. Hay un [modelo de la completa](PROTECCION_DE_DATOS.md#información-completa-para-quien-la-pida). En la etapa 3 deberá citar a quien aloje la API (art. 13.1.e) |
| Atender el derecho de acceso | [O] | Exportar todos los datos de un cliente |
| **Contrato con quien trate los datos por encargo** (RGPD art. 28) | [O] | **En la versión 1 no hace falta para los datos, los PDF ni las copias**, porque no salen de equipos propios. Si se envían facturas por correo, afecta al proveedor de correo que ya use el negocio. Será obligatorio con quien aloje la API de la etapa 3, aunque los datos vayan cifrados: guardarlos ya es tratarlos, según las Directrices 07/2020 del Comité Europeo de Protección de Datos |
| Datos dentro de la Unión Europea, o con garantías si salen (arts. 44 a 46) | [O] | Para la etapa 3: se elige una región de la UE |
| Registro de actividades de tratamiento (art. 30) | [O] ⚠ | La exención para menos de 250 empleados no se aplica si el tratamiento «no es ocasional». Hay un [modelo para rellenar](PROTECCION_DE_DATOS.md#registro-de-actividades-de-tratamiento) |
| Notificar brechas en 72 h (art. 33) | [O] | Fuera del programa: [qué hacer](PROTECCION_DE_DATOS.md#si-se-pierden-o-se-filtran-datos). Si lo que se filtra está cifrado y la clave no, no hay que avisar a cada cliente (art. 34.3.a) |
| Sin telemetría ni envío de datos al productor | [R] | Decisión de diseño |

Texto propuesto para el pie, con la información básica que pide el art. 11.2 de la LOPDGDD ⚠:

> Responsable de tus datos: {nombre}. Los usamos para gestionar presupuestos y facturas y cumplir las obligaciones fiscales. Puedes ejercer tus derechos de acceso, rectificación, supresión y otros, y pedir más
> información, en {correo}.

Base jurídica habitual: ejecución del contrato y cumplimiento de obligaciones legales. No hace falta consentimiento para
facturar. **Sí** hace falta que el cliente acepte la factura en formato electrónico (ROF art. 9.2).

### 4.13 Territorios con normativa propia

| Territorio | Situación | Efecto |
|---|---|---|
| Canarias | El RD 1007/2023 **se aplica**, con IGIC en lugar de IVA | El modelo de datos lo admite; la versión 1 no lo ofrece |
| Ceuta y Melilla | Se aplica, con IPSI | Igual que Canarias |
| País Vasco | **TicketBAI / Batuz**, según el territorio histórico | **Fuera de alcance.** Habría que sustituir el módulo fiscal |
| Navarra | No se aplica el RD 1007/2023. Se ha anunciado un proyecto propio, sin norma localizada (fuente secundaria) | Fuera de alcance |

### 4.14 Facturas a la Administración pública

La Ley 25/2013 (art. 4) obliga a la factura electrónica a sociedades y otras entidades, **no a las personas físicas**. **[Op]** Un autónomo puede usarla
voluntariamente en FACe, con formato Facturae. Fuera de la versión 1.

### 4.15 Clientes particulares y normativa andaluza

Solo afecta si el autónomo trabaja para **personas consumidoras**: particulares, y también comunidades de propietarios y asociaciones. Falta
saberlo (D-04 y D-06). El programa queda preparado en cualquier caso.

**En toda España** (Ley de Consumidores, RDLeg 1/2007):

- **[O]** El consumidor tiene **derecho a la factura en papel, gratis** (art. 63.3). Para mandársela por correo electrónico hace falta su aceptación
  **expresa**. Al pedírsela hay que decirle cómo la recibirá, que puede echarse atrás y cómo hacerlo.
- **[O]** El precio que se le ofrece es el **final, con impuestos** (art. 20.1.c). El presupuesto muestra siempre el total con IVA.

**En Andalucía** (Decreto 82/2022 y Orden de 24 de abril de 2026, sobre hojas de quejas y reclamaciones):

| Obligación | Base | ¿Afecta al programa? |
|---|---|---|
| **[O]** Si no hay un local donde se atienda, **presupuestos y facturas** deben decir, de forma perfectamente legible, que hay hojas de quejas y reclamaciones, en papel y electrónicas, a disposición de quien las pida | Decreto, art. 7.3 | **Sí:** texto al pie |
| **[O]** Si hay local, un cartel visible en él | Decreto, art. 7.1 | No |
| **[O]** Tener las hojas en papel, y llevarlas encima si se trabaja a domicilio | Decreto, arts. 4.1 y 5.1 | No |
| **[O]** Darse de alta en **Hoj@**, el sistema electrónico de la Junta, hasta el **20 de mayo de 2027** | Decreto, art. 4.2; Orden, disposición adicional 3.ª.2 | No |

**Efecto en el diseño:** el asistente pregunta si se atiende en un local y, si no, propone este texto al pie, que se puede cambiar:

> Hay hojas de quejas y reclamaciones, en papel y en formato electrónico, a disposición de quien las solicite. Más información: www.consumoresponde.es · 900 21 50 80

La Orden ofrece además un cartel para estos documentos (Anexo IV), que es optativo. No se usa porque lleva otro código QR, y junto al de Hacienda solo confundiría. El texto se imprime en todos los presupuestos y
facturas: a una empresa no le molesta, y así no hay olvidos.

---

## 5. Este caso: Córdoba y uso propio

La pregunta útil no es «¿se vende?», sino «¿quién hace qué?». Unas obligaciones son de quien factura, otras de quien produce el programa y otras, solo de quien lo pone en manos de terceros.

### Qué se aplica y qué no

| Obligación | De quién es | ¿Aquí? | Por qué |
|---|---|---|---|
| Usar un programa que cumpla el RD 1007/2023 desde el 6-10-2028 | Quien factura | **Sí** | Art. 3.1.b): a los contribuyentes del IRPF con actividad económica que usen un sistema informático de facturación. No distingue si es comprado o propio. Art. 1.3: rige en toda España, salvo los territorios forales |
| No **tener** un programa sin certificar o alterado: 50.000 € por ejercicio | Quien factura | **Sí**, cuando sea exigible | LGT 201 bis.2 y 4 |
| Dejar que la AEAT acceda a los registros, con las claves necesarias | Quien factura | **Sí** | RD 1007/2023, art. 14.1 |
| Facturación, IVA, IRPF, libros registro, conservación, efectivo y protección de datos | Quien factura | **Sí**, igual que con cualquier programa | [§4](#4-qué-exige-cada-norma) |
| Factura electrónica con otras empresas: emitirla y recibirla desde el 6-10-2028, y comunicar estados y pagos desde el 6-10-2029 | Quien factura | **Sí** | [§4.5](#45-factura-electrónica-entre-empresas-ley-182022-rd-2382026-y-orden-hac10282026) |
| Integridad, conservación, trazabilidad e inalterabilidad de los registros | Quien factura y quien produce | **Sí** | LGT 29.2.j) y RD 1007/2023, art. 8. Cómo se cumple: [§6](#6-especificación-verifactu-para-implementar) |
| Declaración responsable en cada versión, visible en el programa | Quien produce | **Sí** | Art. 13.1 y 13.2. La AEAT, sobre el «desarrollo propio y sólo para uso propio»: «Cada sistema en operación debe disponer de una Certificación». Y añade: «Si el software hubiera sido desarrollado por la propia empresa, será esta la que deba certificarlo» |
| Guardar las declaraciones de **todas** las versiones y enseñarlas si las piden | Quien produce | **Sí** | Art. 13.3 |
| Dar a la AEAT la información que pida sobre el programa | Quien produce | **Sí** | Art. 14.3 |
| Tener el programa adaptado desde el 29-7-2025 | Quien lo ofrece a otros | **No** | DF 4.ª y art. 3.2: productos que se «ofrecen» y sistemas «puestos a disposición» de otros contribuyentes. Aquí no hay otros |
| Multa de 150.000 € por fabricar un programa que no cumple | Quien lo fabrica y lo vende | **No**, sin ventas | LGT 201 bis.4: «por cada ejercicio económico en el que se hayan producido ventas» |
| Multa de 1.000 € por programa sin certificar | Quien lo vende | **No** | LGT 201 bis.4: por cada programa «comercializado» |
| Entregar la declaración antes de la compra, y comprobar que lo que se vende está certificado | Quien lo vende | **No** | Art. 13.2 y [preguntas de la AEAT](https://sede.agenciatributaria.gob.es/Sede/iva/sistemas-informaticos-facturacion-verifactu/preguntas-frecuentes/certificacion-sistemas-informaticos-declaracion-responsable.html) |
| Publicar las declaraciones en internet | Consejo de la AEAT a los productores | **No** | No es obligatorio, y aquí no hay clientes del programa |
| Reglamento europeo de ciberresiliencia, exigible desde el 11-12-2027 | Quien comercializa productos con software | **No** | [Reglamento (UE) 2024/2847](https://www.boe.es/doue/2024/2847/L00001-00081.pdf), arts. 2.1 y 3.22: suministro «en el curso de una actividad comercial» |

### Papeles

**Confirmado por el usuario el 23-12-2026:** él desarrolla el programa, es su titular y lo usa para su propia actividad (D-14). Reúne todos los papeles y, por tanto, todas las obligaciones marcadas con «Sí».

| Papel | Qué significa | Qué le toca |
|---|---|---|
| **Desarrollador** | Quien escribe el programa | El reglamento no usa esta palabra: cuenta como productor |
| **Productor** | Quien responde de que el programa cumple | Firmar la declaración de cada versión, guardarlas todas y dar a la AEAT la información que pida |
| **Titular del programa** | El dueño de los derechos de autor | Nada: no necesita darse permiso de uso (Ley de Propiedad Intelectual, art. 97.1) |
| **Titular del negocio** | El «obligado tributario»: quien factura | Usar un programa adaptado, facturar bien, conservar las facturas y dar acceso a la AEAT |
| **Usuario** | Quien maneja el programa | Lo mismo: actúa en nombre propio |
| **Responsable de los datos** | Quien decide para qué se usan los datos de los clientes | RGPD ([§4.12](#412-protección-de-datos-rgpd-y-lopdgdd)) |

### Quién es el «productor» y firma la declaración

**El propio autónomo.** La AEAT contesta a este caso, el del «desarrollo propio y sólo para uso propio (no se comercializa)»: «Si el software hubiera sido desarrollado por la propia empresa, será esta la que deba certificarlo». En un
autónomo, la empresa es él mismo.

Qué supone:

- **Firma como «persona productora»**, con su nombre y apellidos, su NIF y su dirección postal. Es la fórmula que indica la AEAT en su [ejemplo](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/IVA/VERI-FACTU/EjemplosDeclaracionResponsable.pdf) cuando el productor es una persona física ([§9](#9-declaración-responsable)).
- **En cada registro, productor y emisor coinciden.** Ninguna validación de la AEAT lo impide (documento de validaciones 1.2.2, apdo. 3.1.5).
- **No hay comercializador, cliente ni entrega a terceros.** Por eso no se aplican las filas marcadas con «No», ni hacen falta licencia de uso ni contratos entre quien desarrolla y quien usa.
- **La multa que le puede alcanzar por el programa es la de tenerlo** sin certificar o alterado: 50.000 € por ejercicio. La de fabricarlo se calcula sobre años «con ventas», y aquí no las hay ⚠. Nunca se imponen las dos a la misma persona (LGT 201 bis.2).
- **Solo se factura con versiones cerradas**, con su número y su declaración. Una compilación de desarrollo no abre los datos reales: sería facturar con un programa sin certificar.
- **Se desarrolla con datos ficticios.** Tener a mano los datos de los clientes es el riesgo de reunir los dos papeles. No se copian al proyecto ni se pasan a servicios externos, tampoco a la IA con la que se programa.
- **Nadie más revisa lo que firma.** De ahí la [puerta de producción](DEVELOPMENT_PLAN.md#4-puerta-de-producción), las pruebas con la AEAT y la revisión de un asesor.
- **Programar con una IA no cambia nada de esto:** la declaración la suscribe una persona con NIF y dirección (Orden HAC/1177/2024, art. 15.1.h, i y j).

### El móvil y la nube

Para las etapas 3 y 4 del [plan](DEVELOPMENT_PLAN.md#2-etapas-orden-y-dependencias). Condiciona el diseño desde ahora.

| Pregunta | Respuesta | Base |
|---|---|---|
| ¿La app del móvil es parte del sistema de facturación? | **No:** solo consulta, apunta cobros y comparte el PDF original. No emite facturas ni genera registros, y no necesita declaración | [Preguntas de desarrolladores de la AEAT](https://sede.agenciatributaria.gob.es/static_files/AEAT_Desarrolladores/EEDD/IVA/VERI-FACTU/FAQs-Desarrolladores.pdf), apdo. 4: no hay que certificar los componentes que «no afecten a la generación del RF, a su encadenamiento, a la impresión de facturas, a la generación del QR, al envío a sede electrónica…» |
| ¿Y el Enlace, el programa que une el ordenador con el móvil? | Se entiende que **tampoco** ⚠. Lee, y apunta cobros, que no forman parte del registro de facturación. No lleva el módulo fiscal y no cambia FactuDesk, que sigue siendo la misma versión | El mismo apartado. Es la [duda 13](#12-dudas-abiertas-y-puntos-sin-verificar) |
| ¿Y si emitiera facturas? | Pasaría a ser un componente de facturación: declaración, registro y QR al momento y conexión garantizada con el resto. **No se hará** | El mismo apartado |
| ¿Puede el móvil fabricar el PDF? | **No.** Comparte el archivo que hizo el ordenador, idéntico | La «impresión de facturas» y la «generación del QR» sí hay que certificarlas. Y solo hay un original (ROF art. 14.1) |
| ¿Se vuelve a firmar la declaración al añadir la sincronización? | Si va dentro de FactuDesk, **sí**, como en cualquier versión nueva. Hoy va aparte y FactuDesk no cambia | Art. 13.2 |
| ¿Se conservarán las facturas en la nube? | No: los originales siguen en el ordenador. La API guarda una copia de consulta, que se puede borrar y volver a crear | [§4.10](#410-plazos-de-conservación) ⚠ |
| ¿Se pueden guardar ahí datos de clientes? | Sí: con contrato de encargado, en la UE y cifrados | RGPD arts. 28, 32 y 44 |
| ¿Compartir el PDF por WhatsApp o correo es entregar la factura? | Es entregarla en formato electrónico: el cliente tiene que haberlo aceptado y, si es un particular, expresamente. La app lo pregunta antes, y también avisa si la factura está anulada | ROF art. 9.2; [§4.15](#415-clientes-particulares-y-normativa-andaluza) |

### Un repositorio público no es un programa ofrecido, pero hay que dejarlo claro

El código se puede leer. Para que nadie lo tome por un programa listo para facturar, y para seguir siendo «uso propio»:

- El README avisa de que está en desarrollo, que es de uso propio y que no se ofrece a terceros.
- No lleva licencia: se puede leer, no reutilizar.
- **No se publican instaladores.** El autónomo los copia a su propio ordenador ([cómo](ARCHITECTURE.md#14-instalación-firma-y-actualizaciones)).

Si algún día el programa se cediera o vendiera, **aunque fuera gratis**, o lo desarrollara otra persona, este apartado dejaría de valer: habría un productor frente a terceros, con su plazo ya vencido y sus sanciones. Habría que revisarlo **antes**.

**Decisión:** el programa no se usará para emitir facturas reales hasta que la parte VERI\*FACTU esté completa y probada, aunque la ley diera
margen hasta 2028. Hasta entonces solo permite borradores marcados como «sin validez fiscal».

---

## 6. Especificación VERI\*FACTU para implementar

Resumen suficiente para programar. Ante cualquier diferencia manda el documento oficial, con la versión indicada:

| Documento de la AEAT | Versión leída |
|---|---|
| Diseños de registro | 1.0 |
| Validaciones y errores | 1.2.2 (08-04-2026) |
| Descripción de los servicios web | 1.0.3 |
| Huella o hash de los registros | 0.1.2 (27-08-2024) |
| Código QR y URL de cotejo | 0.5.0 (10-12-2025) |
| Preguntas frecuentes de desarrolladores | 1.4 (14-12-2026) |
| Esquemas `SuministroInformacion.xsd`, `SuministroLR.xsd`, `RespuestaSuministro.xsd`, `ConsultaLR.xsd`, `RespuestaConsultaLR.xsd` y `SistemaFacturacion.wsdl` | `tikeV1.0` |

Los XSD incluyen valores que **no están en la orden publicada en el BOE** (clave de régimen `21`, exenciones `E7` y `E8`, para
IGIC). Usar siempre los esquemas vigentes.

### 6.1 Campos del registro de alta

XML en UTF-8. Orden de elementos según el XSD.

| Campo | Valor en este programa | Obligatorio |
|---|---|---|
| `IDVersion` | `1.0` | Sí |
| `IDFactura/IDEmisorFactura` | NIF del autónomo (9 caracteres) | Sí |
| `IDFactura/NumSerieFactura` | Serie y número, 1–60 caracteres ASCII 32–126, **sin** `"` `'` `<` `>` `=` | Sí |
| `IDFactura/FechaExpedicionFactura` | `dd-MM-yyyy`. No futura, ni anterior al 28-10-2024 | Sí |
| `NombreRazonEmisor` | Máx. 120 | Sí |
| `Subsanacion`, `RechazoPrevio` | Solo en subsanaciones ([§6.7](#67-subsanar-y-anular-combinaciones-válidas)) | No |
| `TipoFactura` | `F1`, `F2`, `F3`, `R1`–`R5` | Sí |
| `TipoRectificativa` | `S` (sustitución) o `I` (diferencias) | Solo en `R1`–`R5` |
| `FacturasRectificadas` | Facturas que se corrigen | Recomendable en `R1`–`R5` |
| `ImporteRectificacion` | Base y cuota **rectificadas** (las originales) | Solo si `TipoRectificativa = S` |
| `FechaOperacion` | Solo si es distinta de la de expedición. En rectificativas, la de la operación original | Según caso |
| `DescripcionOperacion` | Máx. 500 | Sí |
| `Destinatarios/IDDestinatario` | Nombre y NIF, o `IDOtro` (país, tipo y número) si es extranjero | Sí en `F1`, `F3`, `R1`–`R4`; **prohibido** en `F2`, `R5` |
| `Desglose/DetalleDesglose` | De 1 a 12 líneas: `Impuesto`, `ClaveRegimen`, `CalificacionOperacion` **u** `OperacionExenta`, `TipoImpositivo`, `BaseImponibleOimporteNoSujeto`, `CuotaRepercutida` y, si procede, recargo | Sí |
| `CuotaTotal` | Suma de cuotas de IVA y de recargo | Sí |
| `ImporteTotal` | Bases + cuotas + recargos. **Sin** retención ni suplidos | Sí |
| `Encadenamiento` | `PrimerRegistro = S`, o `RegistroAnterior` (NIF, número, fecha y huella del registro anterior) | Sí |
| `SistemaInformatico` | Ver tabla siguiente | Sí |
| `FechaHoraHusoGenRegistro` | ISO 8601 con huso: `2027-01-15T10:20:30+01:00` | Sí |
| `TipoHuella` | `01` (SHA-256) | Sí |
| `Huella` | 64 caracteres hexadecimales en mayúsculas | Sí |

Bloque `SistemaInformatico`:

| Campo | Valor | Origen |
|---|---|---|
| `NombreRazon`, `NIF` | Del **productor**: aquí, los del propio autónomo, iguales a los del emisor | Se leen al compilar |
| `NombreSistemaInformatico` | Máx. 30 | Configuración de compilación |
| `IdSistemaInformatico` | 2 caracteres, `A`–`Z` (sin Ñ) o `0`–`9`. Único entre los productos del productor | Configuración de compilación |
| `Version` | Máx. 50 | Compilación |
| `NumeroInstalacion` | Máx. 100. **Irrepetible**: si se reinstala, aunque sea en el mismo equipo, debe cambiar. Una actualización no lo cambia | Se genera al instalar, reinstalar o restaurar |
| `TipoUsoPosibleSoloVerifactu` | `S` | Fijo |
| `TipoUsoPosibleMultiOT`, `IndicadorMultiplesOT` | `N`, `N` | Fijo |

Clave de régimen (`ClaveRegimen`), según el IVA **del autónomo** y la operación:

| Clave | Cuándo | ¿En la versión 1? |
|---|---|---|
| `01` | Régimen general, incluidas las ventas con recargo a un minorista | Sí |
| `02` | Exportación | Sí |
| `08` | Operaciones sujetas a IGIC o IPSI | Sí |
| `20` | El autónomo está en régimen simplificado (módulos) | Sí. Se dice en el asistente |
| `07` | Criterio de caja | Si D-04 lo pide: cambian la clave, la mención y **el informe de IVA**, que pasa a depender de los cobros |
| `11` | Alquiler de locales de negocio | No |
| `03`, `04`, `05`, `09`, `18`, `19`… | Bienes usados, oro, agencias de viajes, minorista en recargo de equivalencia, agricultura… | No |

Si el autónomo está en un régimen no cubierto, el asistente inicial lo dice y no permite emitir. Sobre el recargo: la AEAT indica `01` para la factura
electrónica (FAQ 10.12), que usa la misma lista; queda confirmarlo en el entorno de pruebas de VERI\*FACTU.

### 6.2 Huella

1. Tomar los valores **tal como aparecen en el XML**, sin espacios al principio ni al final.
2. Concatenarlos como `campo=valor&campo=valor…`, en este orden. Un campo sin valor queda como `campo=`.
3. Codificar en UTF-8, aplicar SHA-256 y escribir en hexadecimal **en mayúsculas**.

| Registro | Campos, en orden |
|---|---|
| Alta | `IDEmisorFactura`, `NumSerieFactura`, `FechaExpedicionFactura`, `TipoFactura`, `CuotaTotal`, `ImporteTotal`, `Huella` (la anterior), `FechaHoraHusoGenRegistro` |
| Anulación | `IDEmisorFacturaAnulada`, `NumSerieFacturaAnulada`, `FechaExpedicionFacturaAnulada`, `Huella` (la anterior), `FechaHoraHusoGenRegistro` |

**Vectores de prueba oficiales.** Los tres se han reproducido con un script al redactar este documento. Deben ser las
primeras pruebas automáticas del módulo:

```text
1) IDEmisorFactura=89890001K&NumSerieFactura=12345678/G33&FechaExpedicionFactura=01-01-2024&TipoFactura=F1&CuotaTotal=12.35&ImporteTotal=123.45&Huella=&FechaHoraHusoGenRegistro=2024-01-01T19:20:30+01:00
   → 3C464DAF61ACB827C65FDA19F352A4E3BDC2C640E9E9FC4CC058073F38F12F60

2) IDEmisorFactura=89890001K&NumSerieFactura=12345679/G34&FechaExpedicionFactura=01-01-2024&TipoFactura=F1&CuotaTotal=12.35&ImporteTotal=123.45&Huella=3C464DAF61ACB827C65FDA19F352A4E3BDC2C640E9E9FC4CC058073F38F12F60&FechaHoraHusoGenRegistro=2024-01-01T19:20:35+01:00
   → F7B94CFD8924EDFF273501B01EE5153E4CE8F259766F88CF6ACB8935802A2B97

3) IDEmisorFacturaAnulada=89890001K&NumSerieFacturaAnulada=12345679/G34&FechaExpedicionFacturaAnulada=01-01-2024&Huella=F7B94CFD8924EDFF273501B01EE5153E4CE8F259766F88CF6ACB8935802A2B97&FechaHoraHusoGenRegistro=2024-01-01T19:20:40+01:00
   → 177547C0D57AC74748561D054A9CEC14B4C4EA23D1BEFD6F2E69E3A388F90C68
```

### 6.3 Encadenamiento

- **Una sola cadena** por instalación del programa, con altas y anulaciones mezcladas **en orden de generación**, sin
  importar la serie ni el año.
- Cada registro incluye NIF, número, fecha y huella del **registro generado justo antes**.
- El primero de cada instalación lleva `PrimerRegistro = S`. Marcarlo otra vez en la misma instalación produce «aceptado con errores».
- Antes de generar un registro, comprobar que el último enlaza con el penúltimo y que su hora no supera en más de un
  minuto a la actual. No es obligatorio en VERI\*FACTU, pero es barato y detecta problemas: **[R]**.
- **Un error de encadenamiento nunca impide facturar.** Se avisa, se registra y se continúa.

### 6.4 Código QR

| Aspecto | Exigencia |
|---|---|
| URL de producción | `https://www2.agenciatributaria.gob.es/wlpl/TIKE-CONT/ValidarQR?nif=…&numserie=…&fecha=DD-MM-AAAA&importe=…` |
| URL de pruebas | `https://prewww2.aeat.es/wlpl/TIKE-CONT/ValidarQR?…` |
| Parámetros | Los cuatro, con codificación de URL en UTF-8. `importe` con punto decimal, igual a `ImporteTotal` |
| Tamaño | Entre 30×30 y 40×40 mm. Se usará **35 mm** |
| Corrección de errores | Nivel **M** |
| Margen blanco | 2 mm como mínimo; 6 mm recomendados |
| Posición | Al principio de la factura, **antes del contenido**, arriba y preferiblemente centrado (si no, hacia la izquierda). Solo en la primera página |
| Texto encima | `QR tributario:` |
| Texto debajo | `VERI*FACTU` o «Factura verificable en la sede electrónica de la AEAT» |
| Letra de ambos textos | Igual o mayor que la del resto de datos de la factura |

El parámetro `formato=json` sirve para consultas de programas y **nunca** debe ir en el QR impreso.

### 6.5 Envío

- **SOAP 1.1**, *document/literal*, sobre HTTPS con **certificado electrónico cualificado** del autónomo.
- Puntos de acceso, del WSDL oficial:

  | Entorno | Certificado personal o de representante | Certificado de sello |
  |---|---|---|
  | Producción | `https://www1.agenciatributaria.gob.es/wlpl/TIKE-CONT/ws/SistemaFacturacion/VerifactuSOAP` | `https://www10.agenciatributaria.gob.es/…` (misma ruta) |
  | Pruebas | `https://prewww1.aeat.es/wlpl/TIKE-CONT/ws/SistemaFacturacion/VerifactuSOAP` | `https://prewww10.aeat.es/…` (misma ruta) |

- Operaciones: `RegFactuSistemaFacturacion` (envío) y `ConsultaFactuSistemaFacturacion` (consulta, hasta 10.000 registros por página).
- **La consulta obliga a indicar año y mes, y son los de la fecha de operación**, no los de expedición. Una factura de enero por un trabajo de
  noviembre está en noviembre. Para buscar por fecha de expedición hay que recorrer los meses y añadir el filtro `RangoFechaExpedicion`.
- **Control de flujo:** entre envíos se espera `t` segundos, **60 al principio**. Cada respuesta trae el nuevo valor en
  `TiempoEsperaEnvio`. Se puede enviar antes si se acumulan 1.000 registros, el máximo por mensaje.
- **Incidencias:** si no se pudo enviar en su momento, la cabecera lleva `Incidencia = S`. Se respeta el orden de generación. No hay
  plazo máximo.
- **Si no llega respuesta**, se reenvía hasta obtenerla. Si el registro ya constaba, la AEAT contesta «duplicado» (error 3000) e
  informa de su estado: se compara y se da por enviado.

### 6.6 Respuestas

| `EstadoRegistro` | Significado | Qué hace el programa |
|---|---|---|
| `Correcto` | Aceptado | Marca la factura como comunicada |
| `AceptadoConErrores` | Registrado, pero con un defecto que hay que subsanar (por ejemplo, el cliente no figura en el censo) | Avisa y propone la solución |
| `Incorrecto` | **Rechazado**: no consta en la AEAT | Aviso destacado y asistente de corrección |

Si falla la estructura del mensaje o la cabecera, llega un `SOAPFault` y se rechaza todo el envío: es un fallo del programa o de la
configuración, no de la factura.

**Una factura con un problema deja de estar «por revisar» cuando se emite la que la sustituye.** Desde entonces cuenta la nueva. La AEAT da el error por solucionado al recibir bien la rectificativa
([aclaraciones a desarrolladores](https://sede.agenciatributaria.gob.es/static_files/AEAT_Desarrolladores/EEDD/IVA/VERI-FACTU/FAQs-Desarrolladores.pdf), apdo. 16). Un abono no lo soluciona: no corrige el dato equivocado.

**[O]** Cuántos registros faltan por remitir se ve **siempre**, mientras quede alguno, haya o no otro aviso (Orden, art. 16.4).

### 6.7 Subsanar y anular: combinaciones válidas

| Situación | Registro nuevo | Campos |
|---|---|---|
| El alta inicial fue **rechazada** | Alta | `Subsanacion = S`, `RechazoPrevio = X` |
| El alta fue **aceptada** (con o sin errores) y hay que corregir un dato interno | Alta | `Subsanacion = S` |
| El NIF del cliente **es correcto** pero no está en el censo, y es una **persona física** | Alta | Los de una de las dos filas anteriores, y el cliente en `IDOtro` con `CodigoPais = ES` e `IDType = 07` («no censado») ⚠ |
| Lo mismo, pero el cliente es una **entidad** (una empresa recién creada, por ejemplo) | Alta | La AEAT no admite «no censado» para entidades (error 1131). Se espera a que figure y se vuelve a comunicar, con los campos de una de las dos primeras filas |
| Una subsanación fue rechazada y el registro original sí consta | Alta | `Subsanacion = S`, `RechazoPrevio = S` |
| Anular una factura que consta en la AEAT | Anulación | — |
| Repetir una anulación que fue rechazada | Anulación | `RechazoPrevio = S` |
| Anular una factura que no consta en la AEAT | Anulación | `SinRegistroPrevio = S` |

Cada registro nuevo se encadena al final de la cadena, como cualquier otro.

⚠ La documentación no deja claro si un NIF correcto que no está en el censo se rechaza (1109, 1110) o se acepta con errores (2001): se comprueba en la fase 6. La
salida es la misma. Si lo que está mal es el NIF, el error está en la factura: no se subsana, se hace una rectificativa ([§7](#7-cómo-corregir-una-factura-emitida)).

### 6.8 Validaciones que el programa hace antes de emitir

Evitan casi todos los rechazos:

- NIF, NIE o CIF con dígito de control correcto; NIF-IVA con la estructura de su país.
- Solo los tipos de IVA que la AEAT admite hoy: 21, 10, 4 y 0 % (el 7,5, el 5 y el 2 % solo valen para fechas de 2022 a 2024). Y el recargo que
  corresponde a cada tipo.
- Con inversión del sujeto pasivo: tipo 0 y cuota 0, informados.
- Operación exenta: **sin** tipo ni cuota. Operación no sujeta: **sin** tipo, cuota ni recargo.
- Con `ClaveRegimen = 01` no se admiten las exenciones `E2` ni `E3` (exportación y asimiladas): la clave debe ser `02`.
- Entrega intracomunitaria (`E5`): el cliente se identifica con `IDOtro` (NIF-IVA), no con NIF español.
- `FechaOperacion` no futura.
- `CuotaTotal` e `ImporteTotal` cuadran con el desglose (la AEAT tolera ±10 €; **el programa exige exactitud al céntimo**).
- Validar el XML contra el XSD antes de guardarlo.
- **[R]** Comprobar que el NIF del cliente está en el censo de la AEAT ([§6.10](#610-comprobar-el-nif-de-un-cliente)). Evita los errores 1109, 1110 y 2001.

### 6.9 Certificado electrónico

- Debe ser cualificado y pertenecer al autónomo, a un apoderado o a un colaborador social (error 4112 en otro caso).
- **[O]** **Sin un certificado válido e instalado no se emite, ni se anula, ni se vuelve a comunicar.** Lo piden los arts. 4.b y 5 de la Orden, y la AEAT lo aclara a los desarrolladores: sin él, el programa «no puede estar operativo y ser usado» (apdos. 2 y 10). Quedarse sin internet es distinto, y no impide facturar. La edición de pruebas sí deja, para poder practicar.
- El certificado de persona física de la FNMT sirve. El DNI electrónico también es cualificado, pero no es práctico: exige lector y PIN en
  cada envío.
- Se usa desde el almacén de certificados de Windows, sin exportar la clave. **[R]** Avisar un mes antes de que
  caduque.

### 6.10 Comprobar el NIF de un cliente

Servicio web de la AEAT «Calidad de datos identificativos», `VNifV2`. Usa el mismo certificado (de persona física o de representante) y es solo una
consulta.

| Aspecto | Valor |
|---|---|
| Dirección | `https://www1.agenciatributaria.gob.es/wlpl/BURT-JDIT/ws/VNifV2SOAP`. No hay entorno de pruebas en su WSDL |
| Petición | `Nif` y `Nombre`. En personas físicas el nombre es **obligatorio** y va como «apellidos y nombre»; en entidades es opcional |
| Respuesta | «Identificado» · «No identificado» · «No identificado-similar» (solo personas físicas: el nombre se parece y devuelve el correcto) · «Identificado-Baja» · «Identificado-Revocado» (solo entidades) |
| Uso | Al guardar un cliente y antes de su primera factura. Sin conexión, no se espera: se avisa de que falta comprobarlo |

⚠ Comprobar en la fase 6 si acepta el nombre delante de los apellidos. Si no, la ficha de una persona física deberá pedirlos por separado.

---

## 7. Cómo corregir una factura emitida

El programa no pregunta «¿R1 o R4?». Pregunta qué ha pasado y elige:

| Qué dice el usuario | Procedimiento | Clave | Modalidad |
|---|---|---|---|
| «El cliente devuelve algo, le hago un descuento o cancelamos el trabajo» | Factura rectificativa | `R1` | Por diferencias, en negativo |
| «Puse mal el precio, la cantidad u otro dato» | Factura rectificativa | `R4` | Por sustitución |
| «Puse un IVA que no era» | Factura rectificativa | `R1` | Por sustitución |
| «El nombre, el NIF o la dirección del cliente están mal» | Factura rectificativa | `R4` | Por sustitución |
| «El cliente ha entrado en concurso» | Rectificativa con requisitos y plazos | `R2` | **No automatizado en v1**: remite al asesor |
| «No me paga y quiero recuperar el IVA» | Rectificativa con requisitos y plazos (6 meses o 1 año, reclamación acreditada, comunicación a la AEAT) | `R3` | **No automatizado en v1**: remite al asesor |
| «Esta factura no debió existir y el cliente no la tiene» | Registro de anulación | — | — |
| «Hacienda ha rechazado el registro por un dato interno» | Subsanación | — | [§6.7](#67-subsanar-y-anular-combinaciones-válidas) |

Reglas:

- **[O]** La rectificativa va en su propia serie, con numeración correlativa, e identifica la factura corregida.
- **[O]** Plazo: en cuanto se conoce el error, con un máximo de **4 años** desde el devengo o desde que ocurrió la causa (devolución, descuento,
  impago…).
- **[O]** Si se cobró **IVA de menos** por error a quien no es empresa ni profesional (un particular, una comunidad de propietarios), **no se le puede repercutir
  después** lo que faltó, salvo que haya subido el tipo legal (LIVA art. 89.Tres.1.º). El programa no tramita esa corrección: lo explica y remite al asesor.
- **[O]** Si la operación fue real, **no se puede anular**: hay que rectificar. La anulación es para facturas que no
  responden a ninguna operación. La AEAT insiste en que debe ser «muy poco frecuente».
- **[O]** El número de una factura anulada **no se reutiliza**. La factura sigue apareciendo en los listados, marcada como
  anulada.
- La AEAT asigna `R1` al «error fundado en derecho» y a las causas del art. 80 (Uno, Dos y Seis) de la LIVA, y `R4` al «resto de causas». Un precio o una cantidad mal escritos no son un error de derecho: van con
  `R4`. Un tipo de IVA que no correspondía sí lo es: `R1`. ⚠ Sus validaciones no miran este dato, así que nadie avisaría de un error. **Confirmar la frontera con el asesor.**

---

## 8. Contenido obligatorio de la factura

Lista de control para la plantilla PDF. Todo es del ROF art. 6.1, salvo los dos últimos puntos:

- [ ] Número y serie
- [ ] Fecha de expedición
- [ ] Nombre completo o razón social **del emisor y del cliente**
- [ ] NIF del emisor y del cliente
- [ ] Domicilio del emisor y del cliente. El del cliente, con su localidad: sin ella no se emite. Si falta el código postal, se avisa
- [ ] Descripción de cada operación, con **precio unitario sin IVA**, cantidad y descuentos
- [ ] Base imponible, separada por tipo de IVA y por operaciones exentas o con inversión del sujeto pasivo
- [ ] Tipo de IVA
- [ ] Cuota de IVA **por separado**
- [ ] Fecha de la operación o del pago anticipado, si es distinta de la de expedición
- [ ] Menciones especiales, si proceden: motivo de exención, «inversión del sujeto pasivo», «régimen especial del criterio de caja»…
- [ ] En rectificativas: factura que se corrige e importe de la rectificación
- [ ] QR con «QR tributario:» encima y «VERI\*FACTU» debajo
- [ ] Texto al pie: hojas de quejas, si no hay local ([§4.15](#415-clientes-particulares-y-normativa-andaluza)), y protección de datos ([§4.12](#412-protección-de-datos-rgpd-y-lopdgdd))

Añadidos no obligatorios que se incluirán: logotipo, total factura y total a pagar por separado, retención, vencimiento, forma de
pago, IBAN, teléfono, correo y observaciones.

---

## 9. Declaración responsable

- **[O]** Obligatoria en **cada versión**, también si el programa es de uso propio. Es una autocertificación: no hay registro previo ni
  auditoría externa, y no necesita firma electrónica.
- **[O]** Debe estar visible dentro del programa. El autónomo, como productor, conserva las de **todas** las versiones. No hay a quién entregarla: el usuario es él.
- **[O]** Hace falta desde la primera versión con la que se facture de verdad, aunque sea antes de octubre de 2028: la AEAT la pide para «cada sistema en operación».
- **[O]** Empieza con el título «DECLARACIÓN RESPONSABLE DEL SISTEMA INFORMÁTICO DE FACTURACIÓN» e incluye, **en este orden** y con el texto de
  cada apartado delante: nombre del sistema, código (2 caracteres), versión, componentes y descripción, si es solo VERI\*FACTU, si admite varios contribuyentes,
  tipos de firma, nombre del productor, NIF, dirección postal, manifestación de cumplimiento, y fecha y lugar (Orden HAC/1177/2024, art. 15).
- **La firma el autónomo** ([por qué](#quién-es-el-productor-y-firma-la-declaración)). La AEAT publica un ejemplo muy parecido: programa de escritorio, solo VERI\*FACTU. Para una persona física indica que el apartado 1.h) se titule «Nombre y apellidos de la persona productora», y que los
  siguientes digan «persona productora» en lugar de «entidad productora».
- Debe poder verse desde cualquier aparato con el que se **facture o administre** el programa. El móvil no hace ninguna de las dos cosas.

**Es un acto con responsabilidad legal de una persona concreta.** El programa muestra el texto, pero los datos y la decisión de
suscribirla son del productor. Una compilación de publicación **debe fallar** si faltan esos datos. No se rellenarán con valores
inventados. Como el repositorio es público, el nombre, el NIF y la dirección se leen al compilar de un archivo que está **fuera** de él.

---

## 10. Matriz de requisitos

Situación en la versión 1.0, a 23-12-2026. **«Hecho»** quiere decir programado y con pruebas automáticas que pasan en Windows y Linux. **No quiere decir que la AEAT lo haya aceptado:** lo que depende de ella se ha probado contra una imitación que valida cada
mensaje con sus esquemas oficiales, y falta repetirlo con el servicio real ([experimento E1](EXPERIMENTS.md#e1--hablar-con-la-aeat-de-verdad)).

| ID | Requisito | Tipo | Situación | Qué falta |
|---|---|---|---|---|
| L-01 | Numeración correlativa por serie, sin huecos ni repeticiones | [O] | Hecho. Lo impide también la base de datos | |
| L-02 | Serie propia para rectificativas | [O] | Hecho | |
| L-03 | Contenido completo de la factura | [O] | Hecho. Sin ello no deja emitir | |
| L-04 | Registro de alta simultáneo a la emisión, en la misma transacción | [O] | Hecho: factura, registro y PDF, o nada | |
| L-05 | Huella SHA-256 y encadenamiento | [O] | Hecho. Coincide con los tres ejemplos oficiales | Que lo acepte la AEAT |
| L-06 | QR con tamaño, posición y textos exigidos | [O] | Hecho. 35 mm en el PDF y al imprimir con Windows, y se lee | Medirlo en papel, y cotejarlo en la AEAT |
| L-07 | Envío automático a la AEAT con control de flujo | [O] | Hecho contra la imitación | **La AEAT real** |
| L-08 | Cola sin conexión, reintento cada hora como máximo y aviso con el número de pendientes, siempre a la vista | [O] | Hecho. Incluye respuestas que se pierden | La AEAT real |
| L-09 | Factura emitida inmutable, también en la base de datos | [O] | Hecho, con disparadores y huella del contenido | |
| L-10 | Rectificativas, anulaciones y subsanaciones | [O] | Hecho contra la imitación | La AEAT real, y las dudas 2 y 3 |
| L-11 | Declaración responsable visible y por versión | [O] | Hecho: a la vista en el programa, en PDF y papel. Sin datos completos no se puede compilar la edición real | **Tus datos y tu firma** |
| L-12 | Número de instalación nuevo al reinstalar o restaurar | [O] | Hecho y comprobado con el instalador | Duda 4 |
| L-13 | Conservación del PDF original emitido | [O] | Hecho | |
| L-14 | Datos del emisor y del cliente congelados en cada factura | [O] | Hecho | |
| L-15 | Seguridad de los datos personales | [O] | Hecho para la versión 1: cifrado, copias, PIN, registro sin datos personales | Dudas 5 |
| L-16 | Tipos de IVA con fecha de vigencia | [T] | Hecho | |
| L-17 | Total factura distinto de total a pagar | [T] | Hecho | |
| L-18 | Exportar el libro de facturas expedidas en el formato de la AEAT | [R] | Hecho. **El validador público de la AEAT dio por correctos** varios libros con datos inventados, para IVA y Renta, también con facturas y correcciones que cambian de trimestre y de año | |
| L-19 | Validar el NIF contra el censo de la AEAT | [R] | Hecho contra la imitación. Si no se puede preguntar, no estorba | La AEAT real, y la duda 7 |
| L-20 | Conservar los borradores descartados y las versiones enviadas de los presupuestos | [R] ⚠ | Hecho | |
| L-21 | Registro de auditoría de operaciones | [R] | Hecho | |
| L-22 | Aviso de pagos en efectivo de 1.000 € o más | [R] | Hecho | |
| L-23 | Aviso de plazos de pago de más de 60 días | [R] | Hecho | |
| L-24 | Emitir facturas electrónicas B2B por la SPFE. Recibirlas, y comunicar estados y pagos, queda fuera del programa ([§4.5](#45-factura-electrónica-entre-empresas-ley-182022-rd-2382026-y-orden-hac10282026)) | [O] desde 6-10-2028 | **No está.** Fase 15 | Hacerla antes de esa fecha |
| L-25 | Facturas simplificadas | [Op] | No están | D-05 |
| L-26 | Facturae para la Administración | [Op] | No está. A la Administración se le factura fuera del programa | |
| L-27 | Factura en papel para particulares, y en formato electrónico solo con su aceptación expresa | [O] | Hecho: sin ella no deja enviarla | |
| L-28 | Información sobre hojas de quejas en presupuestos y facturas, si no hay local | [O] | Hecho | |
| L-29 | Información básica de protección de datos al cliente | [O] | Hecho | Que revises el texto (duda 5) |
| L-30 | Contrato de encargado y datos en la UE cuando los guarda un tercero | [O] | El escritorio no guarda nada fuera. Para el móvil, hecho: [datos en la UE y contrato de Cloudflare](../movil/docs/ALOJAMIENTO.md#3-los-datos) | Si se usa, [cambiar los dos modelos](PROTECCION_DE_DATOS.md#si-usas-el-móvil) |
| L-31 | Ni la API ni el móvil emiten, cambian o fabrican facturas, registros, PDF o QR | [T] | Hecho y [comprobado](../movil/docs/ARQUITECTURA.md#2-compatibilidad-con-factudesk-10) | La duda 13 |

> **Pasar las pruebas técnicas no certifica nada.** La Agencia Tributaria no homologa programas: quien responde es el productor, con su declaración. Qué falta antes de facturar está en la [puerta de producción](DEVELOPMENT_PLAN.md#4-puerta-de-producción).

Sobre L-20: la AEAT interpreta que proformas y prefacturas también deben conservarse, por el efecto directo del art. 29.2.j) de la LGT. Por
prudencia, un borrador se «descarta» y queda guardado, no se destruye.

Sobre L-21: el registro de eventos **legal** solo se exige en NO VERI\*FACTU. El de este programa es voluntario y **no debe
presentarse como el registro de eventos del reglamento**.

---

## 11. Lo que no se debe hacer

- Poner la leyenda «VERI\*FACTU» o el QR en una factura que no se comunica de verdad.
- Ofrecer un «modo sin VERI\*FACTU», ni siquiera temporal o para pruebas, en un programa declarado como adaptado. La AEAT exige que no
  se pueda alternar.
- **Emitir facturas de prueba en producción.** Para la AEAT son facturas reales y habría que anularlas. Para practicar están los borradores; para probar
  el programa, el entorno de pruebas.
- Asignar número a un borrador, o permitir cambiar el siguiente número de una serie ya usada.
- Presentar un PDF como «factura electrónica» en el sentido de la Ley 18/2022.
- Incluir una declaración responsable con datos de relleno.
- Afirmar en la publicidad que el programa está «homologado» o «certificado por Hacienda»: esa certificación no existe.

---

## 12. Dudas abiertas y puntos sin verificar

La última columna dice si hay que resolverla **antes de la primera factura real**. Las tareas para hacerlo están en [TODO.md](TODO.md#comprobaciones-pendientes).

| N.º | Duda | Quién la resuelve | ¿Antes de facturar? |
|---|---|---|---|
| 1 | ¿Actividad profesional o empresarial? ¿Directa o módulos? ¿Algún régimen especial de IVA? ¿Está en el SII? ¿Hay normas propias del sector? (D-04) | Usuario y asesor | **Sí** |
| 2 | La frontera entre `R1` y `R4`. Aquí, `R4` para un precio o una cantidad mal escritos, y `R1` para un IVA equivocado | Asesor o consulta a la AEAT | **Sí** |
| 3 | En qué trimestre de IVA se declara una rectificativa: aquí, en el que se expide | Asesor | **Sí** |
| 4 | Cadena al restaurar una copia, y facturas cuyo registro se perdió antes de enviarse, o que la AEAT rechazó. Las FAQ exigen número de instalación nuevo al reinstalar, pero no describen la restauración. Lo propuesto es una **interpretación prudente** ([qué se hace](ARCHITECTURE.md#124-restaurar)) | Consulta a la AEAT | **Sí**: puede hacer falta el primer día |
| 5 | Texto al pie y registro de actividades de tratamiento ([§4.12](#412-protección-de-datos-rgpd-y-lopdgdd)) | Asesor | **Sí** |
| 6 | ¿Un NIF correcto que no está en el censo se rechaza o se acepta con errores? | Entorno de pruebas, fase 6 | **Sí** |
| 7 | ¿La comprobación de NIF acepta el nombre delante de los apellidos? | Fase 6 | **Sí** |
| 8 | ¿Admite el servicio de la AEAT el QR de una rectificativa, con importe negativo? | Entorno de pruebas, fase 5 | **Sí** |
| 9 | Clave de régimen `01` en ventas con recargo de equivalencia | Entorno de pruebas, fase 6 | Solo si vende a minoristas |
| 11 | Alcance exacto de la conservación de presupuestos y borradores | Asesor | No: por prudencia, se conservan |
| 12 | Recurso de inconstitucionalidad 1586-2026 contra una disposición del RDL 15/2025. Los plazos vigentes vienen ya del RDL 43/2026 | Comprobar; efecto probable, nulo | No |
| 13 | Que la app del móvil, y el Enlace que apunta sus cobros en la base de datos de FactuDesk, quedan fuera del sistema de facturación, tal como se describe en [§5](#el-móvil-y-la-nube) | Asesor o consulta a la AEAT | No, pero **sí antes de usar el móvil con datos reales** |
| 14 | Especificaciones técnicas de la SPFE. Están en el portal de pruebas (`preportal.aeat.es`), que no se ha podido leer | Fase 15 | No |
| 15 | Si un programa de escritorio puede enviar facturas a la SPFE directamente. La FAQ 8.11 habla de «interconexión directa», pero falta la especificación | Fase 15 | No |

**Resueltas el 23-12-2026:** quién firma la declaración, el propio autónomo ([§5](#quién-es-el-productor-y-firma-la-declaración)); las copias en la nube, que no habrá en la versión 1; y la convalidación del RDL 43/2026 ([§2](#2-calendario)).

**Resuelta el 25-12-2026, la 10:** no se puede seguir emitiendo con el certificado caducado y enviar después. Lo dice la propia AEAT ([§6.9](#69-certificado-electrónico)).

---

## 13. Fuentes

Consultadas el 23-12-2026.

**BOE**

- [Ley 58/2003, General Tributaria](https://www.boe.es/buscar/act.php?id=BOE-A-2003-23186) — arts. 29.2.j), 66, 66 bis, 70 y 201 bis
- [Ley 11/2021](https://www.boe.es/buscar/act.php?id=BOE-A-2021-11473), contra el fraude fiscal
- [RD 1007/2023](https://www.boe.es/buscar/act.php?id=BOE-A-2023-24840), texto consolidado a 25-11-2026
- [RD 254/2025](https://www.boe.es/buscar/doc.php?id=BOE-A-2025-6600), [RDL 15/2025](https://www.boe.es/boe/dias/2025/12/03/pdfs/BOE-A-2025-24446.pdf) y
  [RDL 43/2026](https://www.boe.es/buscar/act.php?id=BOE-A-2026-24701), que modifican los plazos
- [Orden HAC/1177/2024](https://www.boe.es/buscar/act.php?id=BOE-A-2024-22138), especificaciones técnicas
- [RD 1619/2012](https://www.boe.es/buscar/act.php?id=BOE-A-2012-14696), texto consolidado a 31-03-2026
- [Ley 18/2022](https://www.boe.es/buscar/act.php?id=BOE-A-2022-15818), [Ley 56/2007](https://www.boe.es/buscar/act.php?id=BOE-A-2007-22440) (art. 2 bis),
  [RD 238/2026](https://www.boe.es/buscar/act.php?id=BOE-A-2026-7295) y [Orden HAC/1028/2026](https://www.boe.es/buscar/act.php?id=BOE-A-2026-20587)
- [Ley 37/1992, del IVA](https://www.boe.es/buscar/act.php?id=BOE-A-1992-28740) — arts. 21, 25, 69, 70, 75, 80, 84, 90, 91 y 161 · [RD 1624/1992](https://www.boe.es/buscar/act.php?id=BOE-A-1992-28925) — arts. 63, 69 y 79 · [RD 1065/2007](https://www.boe.es/buscar/act.php?id=BOE-A-2007-15984) — art. 3.3
- [RD 439/2007, reglamento del IRPF](https://www.boe.es/buscar/act.php?id=BOE-A-2007-6820) — arts. 68, 75, 76 y 95 · [Orden HAC/773/2019](https://www.boe.es/buscar/act.php?id=BOE-A-2019-10487)
- [Código de Comercio](https://www.boe.es/buscar/act.php?id=BOE-A-1885-6627), art. 30 · [Ley 3/2004](https://www.boe.es/buscar/act.php?id=BOE-A-2004-21830), art. 4 ·
  [Ley 7/2012](https://www.boe.es/buscar/act.php?id=BOE-A-2012-13416), art. 7 · [Ley 25/2013](https://www.boe.es/buscar/act.php?id=BOE-A-2013-13722), art. 4
- [Reglamento (UE) 2016/679](https://www.boe.es/doue/2016/119/L00001-00088.pdf), arts. 13, 28, 30, 32 a 34 y 44 a 46 · [LO 3/2018](https://www.boe.es/buscar/act.php?id=BOE-A-2018-16673), arts. 11 y 32
- Comité Europeo de Protección de Datos: [Directrices 07/2020](https://www.edpb.europa.eu/system/files/documents/2023-10/EDPB_guidelines_202007_controllerprocessor_final_en.pdf) sobre responsable y encargado, ejemplo del alojamiento de datos cifrados (conocido por buscador)
- [Ley General para la Defensa de los Consumidores y Usuarios](https://www.boe.es/buscar/act.php?id=BOE-A-2007-20555) (RDLeg 1/2007), arts. 20 y 63
- [Ley de Propiedad Intelectual](https://www.boe.es/buscar/act.php?id=BOE-A-1996-8930) (RDLeg 1/1996), arts. 95 a 100
- [Reglamento (UE) 2024/2847](https://www.boe.es/doue/2024/2847/L00001-00081.pdf), de ciberresiliencia, arts. 2, 3 y 71

**Junta de Andalucía**

- [Decreto 82/2022](https://www.juntadeandalucia.es/boja/2022/95/42), hojas de quejas y reclamaciones — arts. 1, 4, 5 y 7
- [Orden de 24 de abril de 2026](https://www.juntadeandalucia.es/boja/2026/82/BOJA26-082-00021-5609-01_00336846.pdf) (BOJA núm. 82, de 30-04-2026), sistema Hoj@ y carteles

**Agencia Tributaria**

- [Sistemas informáticos de facturación y VERI\*FACTU](https://sede.agenciatributaria.gob.es/Sede/iva/sistemas-informaticos-facturacion-verifactu.html) ·
  [Nota sobre la ampliación del plazo](https://sede.agenciatributaria.gob.es/Sede/iva/sistemas-informaticos-facturacion-verifactu/nota-informativa-ampliacion-plazo-adaptacion-facturacion.html) ·
  [Preguntas frecuentes](https://sede.agenciatributaria.gob.es/Sede/iva/sistemas-informaticos-facturacion-verifactu/preguntas-frecuentes.html) ·
  [Preguntas sobre la declaración responsable y el uso propio](https://sede.agenciatributaria.gob.es/Sede/iva/sistemas-informaticos-facturacion-verifactu/preguntas-frecuentes/certificacion-sistemas-informaticos-declaracion-responsable.html)
- [Portal de desarrolladores, documentación VERI\*FACTU](https://www.agenciatributaria.es/AEAT.desarrolladores/Desarrolladores/_menu_/Documentacion/Sistemas_Informaticos_de_Facturacion_y_Sistemas_VERI_FACTU/Sistemas_Informaticos_de_Facturacion_y_Sistemas_VERI_FACTU.html)
  · [FAQ de desarrolladores v1.4](https://sede.agenciatributaria.gob.es/static_files/AEAT_Desarrolladores/EEDD/IVA/VERI-FACTU/FAQs-Desarrolladores.pdf)
  · [Huella](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/IVA/VERI-FACTU/Veri-Factu_especificaciones_huella_hash_registros.pdf)
  · [QR](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/IVA/VERI-FACTU/DetalleEspecificacTecnCodigoQRfactura.pdf)
  · [Validaciones y errores](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/IVA/VERI-FACTU/Validaciones_Errores_Veri-Factu.pdf)
  · [Servicios web](https://sede.agenciatributaria.gob.es/static_files/AEAT_Desarrolladores/EEDD/IVA/VERI-FACTU/Veri-Factu_Descripcion_SWeb.pdf)
  · [Ejemplo de declaración responsable](https://www.agenciatributaria.es/static_files/AEAT_Desarrolladores/EEDD/IVA/VERI-FACTU/EjemplosDeclaracionResponsable.pdf)
- [Aplicación gratuita VERI\*FACTU de la AEAT](https://sede.agenciatributaria.gob.es/Sede/ayuda/consultas-informaticas/presentacion-declaraciones-ayuda-tecnica/aplicacion-gratuita-verifactu-aeat.html)
- Comprobación de NIF: [manual técnico de `VNifV2`](https://sede.agenciatributaria.gob.es/static_files/Sede/Biblioteca/Manual/Tecnicos/WS/030_036_037/Manual_Tecnico_WS_Masivo_Calidad_Datos_Identificativos.pdf)
  y su [WSDL](https://www2.agenciatributaria.gob.es/static_files/common/internet/dep/aplicaciones/es/aeat/burt/jdit/ws/VNifV2.wsdl)
- [Factura electrónica, calendario de implantación](https://sede.agenciatributaria.gob.es/Sede/iva/factura-electronica/calendario-implantacion.html) ·
  [Preguntas frecuentes](https://sede.agenciatributaria.gob.es/Sede/iva/factura-electronica/preguntas-frecuentes.html)
- [Libros registro en formato electrónico](https://sede.agenciatributaria.gob.es/Sede/iva/facturacion-registro/libros-registro-iva/libro-registro-soporte-electronico.html)

**Congreso de los Diputados** (conocido por buscador)

- [Orden del día de la Diputación Permanente, 22-12-2026](https://www.congreso.es/backoffice_doc/atp/orden_dia/DP_013_122026.pdf) · [Reglamento, arts. 151 a 153](https://www.congreso.es/es/cem/tit6)

**Fuentes secundarias** (solo para lo indicado): prensa sobre el resultado de esa votación
([El Diario de Madrid](https://www.eldiariodemadrid.es/politica/congreso-prorroga-impuesto-banca-medidas-fiscales-autonomos-verifactu-2028/20261222161817150113.html), [Aquí Madrid](https://aqui.madrid/diputacion-permanente-cinco-decretos-diciembre-2026)) y
guías privadas sobre [TicketBAI y Navarra](https://guiafiscal.es/iva/ticketbai-pais-vasco-2026/).

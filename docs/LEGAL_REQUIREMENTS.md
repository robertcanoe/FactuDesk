# Requisitos legales y fiscales

Normativa española que condiciona el programa de facturación, con lo que exige, a quién y desde cuándo, y lo que supone
para el diseño.

**Caso analizado:** un autónomo, persona física, con domicilio fiscal en **Córdoba**, que usa el programa **solo para sí mismo**. Qué le obliga y qué no, en [§5](#5-este-caso-córdoba-y-uso-propio).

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
3. **El autónomo tiene de plazo hasta el 6 de octubre de 2028** para usar un programa adaptado.
4. **Que el programa sea para uso propio no quita esas obligaciones.** El reglamento se fija en quién factura, no en de dónde sale el
   programa. Lo que no se aplica es el régimen de quien fabrica para otros, con su plazo ya vencido (29 de julio de 2025), **mientras el programa no se
   ponga a disposición de nadie más**.
5. **También un programa hecho para uso propio necesita declaración responsable** de quien lo produce, en cada versión. La AEAT lo
   dice expresamente.
6. **VERI\*FACTU funciona sin conexión.** Si no hay internet se sigue facturando; los registros quedan en cola, se
   reintenta el envío al menos cada hora y se avisa de cuántos faltan. No contradice el requisito de trabajar sin red.
7. **La fecha de expedición no se elige.** Debe coincidir con el momento en que se genera el registro. Lo que el usuario
   indica es la **fecha de la operación**.
8. **Un PDF no es la factura electrónica obligatoria.** Desde el **6 de octubre de 2028**, las facturas a empresas y
   profesionales establecidos en España deberán emitirse en formato estructurado y viajar por una plataforma privada o por la
   solución pública de la AEAT. Enviarlas por correo electrónico en PDF **no servirá** para esos clientes. Seguirá
   sirviendo para particulares y clientes extranjeros.
9. **Una factura emitida no se borra ni se modifica nunca.** Se corrige con una factura rectificativa (casi siempre), con
   un registro de anulación (solo si la factura no debió existir) o con una subsanación (errores internos del registro).
10. **Córdoba es territorio común:** se aplica la normativa estatal completa y la gestiona la AEAT. Andalucía no tiene normas propias de
    facturación, pero sí una de **consumo** que afecta al texto de presupuestos y facturas ([§4.15](#415-clientes-particulares-y-normativa-andaluza)).

---

## 2. Calendario

| Fecha | Qué ocurre | Afecta a | Norma |
|---|---|---|---|
| 11-10-2021 | Obligación general de que los programas de facturación garanticen integridad, conservación, trazabilidad e inalterabilidad, con su régimen sancionador | Productores y usuarios | LGT 29.2.j) y 201 bis (Ley 11/2021) |
| 29-10-2024 | En vigor las especificaciones técnicas | Productores | Orden HAC/1177/2024 |
| 23-04-2025 | La AEAT abre en producción la recepción de registros VERI\*FACTU | Todos (voluntario) | FAQ de desarrolladores, apdo. 1 |
| **29-07-2025** | Los productores y comercializadores solo pueden ofrecer programas **plenamente adaptados** | Quien fabrica o vende programas a otros. **No a este proyecto**, mientras sea de uso propio | RD 1007/2023, DF 4.ª |
| 20-04-2026 | En vigor el reglamento de factura electrónica B2B | — | RD 238/2026 |
| 06-10-2026 | En vigor la orden de la solución pública; empiezan a contar los plazos | — | Orden HAC/1028/2026 |
| 26-11-2026 | Nuevo aplazamiento de VERI\*FACTU y nuevo régimen de IVA de declaración anual | Autónomos | RDL 43/2026 |
| 01-01-2027 | Empieza el régimen especial de IVA de declaración anual (voluntario) | Autónomos con ≤ 85.000 € de volumen de operaciones | RDL 43/2026, art. 3 |
| 20-05-2027 | Alta en Hoj@, si trabaja para particulares | El autónomo, no el programa | Orden de la Junta de Andalucía de 24-4-2026 |
| 06-10-2027 | Factura electrónica B2B obligatoria para quien facture más de 8 M€. Durante 12 meses deben acompañarla de un PDF | Grandes proveedores del autónomo | RD 238/2026, DF 4.ª y DT 2.ª |
| **06-10-2028** | **El autónomo debe usar un programa adaptado a VERI\*FACTU** | **Usuarios** | RD 1007/2023, DF 4.ª (redacción del RDL 43/2026) |
| **06-10-2028** | **Factura electrónica B2B obligatoria para el resto** | **El autónomo, con clientes empresa** | RD 238/2026, DF 4.ª.1.b) |
| 06-10-2029 | Las personas físicas deben comunicar el pago o rechazo de las facturas electrónicas **recibidas** | El autónomo como cliente | RD 238/2026, DT 3.ª |

Sobre el RDL 43/2026: según la prensa, la Diputación Permanente del Congreso lo convalidó el 22-12-2026 (36 votos a favor y 6 en
contra). **A 23-12-2026 el acuerdo aún no aparecía en el BOE**; hay que comprobarlo.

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

- **[O] Desde el 6-10-2028** para este autónomo, en operaciones con empresarios o profesionales establecidos en España.
  Quedan fuera los particulares, los clientes extranjeros y las facturas simplificadas sin datos del cliente.
- **[T]** Mensaje estructurado según el modelo europeo **EN 16931**, en sintaxis UBL, CII, EDIFACT o Facturae.
- **[O]** Solo hay **dos vías**: una plataforma privada que cumpla los requisitos, o la **solución pública de facturación electrónica (SPFE)** de la
  AEAT, gratuita. La AEAT dice expresamente que **no valen** el correo electrónico ni las conexiones directas entre
  programas.
- **[T]** La SPFE usa **UBL 2.5** sobre **EN 16931:2026-1** y ofrece servicios web con certificado electrónico. No admite
  archivos adjuntos embebidos.
- **Este programa no puede ser «plataforma privada»**: exige ISO/IEC 27001, protocolos AS2 o AS4 e interconexión con
  cualquier otra plataforma. El camino es **conectarse directamente a la SPFE** con el certificado del autónomo.
- **[O] Desde el 6-10-2029**, las personas físicas deben comunicar el pago o rechazo de las facturas electrónicas que
  **reciban**, en 4 días naturales sin contar sábados, domingos ni festivos nacionales. Afecta a facturas de proveedores, que
  este programa no gestiona; se puede hacer en el formulario gratuito de la AEAT.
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
- **[R]** Los tipos se guardan en una tabla **con fechas de vigencia**, no en el código: entre 2022 y 2024 hubo tipos
  temporales del 0, 2, 5 y 7,5 %.
- **[O]** Hay menciones obligatorias según el caso (inversión del sujeto pasivo, exención, criterio de caja…). El
  programa las añade solo; el usuario no tiene que conocerlas.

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
- Los **suplidos** tampoco suman en el total de la factura. Una factura no puede contener solo suplidos.

### 4.9 Libros registro

- **[O]** El autónomo debe llevar el libro registro de facturas expedidas (RIVA art. 63) y el de ventas e ingresos (RIRPF
  art. 68). VERI\*FACTU **no** exime de ello.
- **[R]** La AEAT publica un **formato XLSX normalizado** (`LSI.xlsx`, actualizado el 1-1-2026) que sirve para atender
  requerimientos y para **importar los datos en los modelos 303 y 130 y en Renta Web**. El programa exportará la hoja
  `EXPEDIDAS_INGRESOS` en ese formato: ahorra trabajo real al autónomo o a su asesor.
- El programa **no** lleva gastos, facturas recibidas ni bienes de inversión. Debe decirlo con claridad en Informes.

### 4.10 Plazos de conservación

| Qué | Plazo | Base |
|---|---|---|
| Facturas y registros | Mínimo **4 años** desde el fin del plazo de declaración; puede superar los **10 años** según la operación | ROF art. 19, LGT arts. 66, 66 bis y 70; FAQ de la AEAT |
| Documentación del negocio | **6 años** desde el último asiento | Código de Comercio, art. 30 |
| Justificantes de pagos que no pueden hacerse en efectivo | 5 años | Ley 7/2012, art. 7 |

**Decisión:** el programa **nunca borra automáticamente** facturas, registros ni PDF, y no ofrece hacerlo. Un autónomo
genera un volumen pequeño y el riesgo de borrar algo exigible es mayor que el coste de guardarlo.

### 4.11 Plazos de pago y pagos en efectivo

- **Plazo de pago** (Ley 3/2004, art. 4): 30 días naturales si no se pacta otro, y **como máximo 60** si se pacta. Se aplica
  entre empresas. **[R]** Proponer 30 días y avisar al superar 60 con un cliente empresa.
- **Efectivo** (Ley 7/2012, art. 7): prohibido pagar en efectivo operaciones **de 1.000 € o más** si interviene un
  empresario o profesional. El límite es de 10.000 € si paga un particular sin domicilio fiscal en España. Se suman los pagos fraccionados. Multa del
  25 % de lo pagado, a ambas partes. **[R]** Avisar al registrar un cobro en efectivo de una factura que alcance ese importe.

### 4.12 Protección de datos (RGPD y LOPDGDD)

El **responsable del tratamiento es el autónomo**. El productor del programa no trata datos mientras no los reciba, por ejemplo al dar
soporte con una copia de la base de datos.

| Requisito | Tipo | Cómo ayuda el programa |
|---|---|---|
| Seguridad adecuada al riesgo (RGPD art. 32) | [O] | Cifrado de la base de datos y de las copias, bloqueo con contraseña, credenciales protegidas |
| Conservar solo lo necesario y durante el plazo legal | [O] | Clientes sin facturas: se pueden eliminar. Clientes con facturas: se **bloquean** (LOPDGDD art. 32) y sus facturas se conservan |
| Informar al cliente de quién trata sus datos, para qué y qué derechos tiene (RGPD art. 13; LOPDGDD art. 11) | [O] | Texto al pie de presupuestos y facturas con la información básica. La ayuda incluye un modelo |
| Atender el derecho de acceso | [O] | Exportar todos los datos de un cliente |
| Registro de actividades de tratamiento (art. 30) | [O] ⚠ | La exención para menos de 250 empleados no se aplica si el tratamiento «no es ocasional». Se incluirá una plantilla en la ayuda |
| Notificar brechas en 72 h (art. 33) | [O] | Fuera del programa; se explica en la ayuda |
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

| Obligación | ¿Se aplica? | Por qué |
|---|---|---|
| Usar un programa que cumpla el RD 1007/2023 desde el 6-10-2028 | **Sí** | Art. 3.1.b): a los contribuyentes del IRPF con actividad económica que usen un sistema informático de facturación. No distingue si es comprado o propio. Art. 1.3: rige en toda España, salvo los territorios forales |
| Declaración responsable en cada versión | **Sí** | Art. 13.1. [FAQ de la AEAT](https://sede.agenciatributaria.gob.es/Sede/iva/sistemas-informaticos-facturacion-verifactu/preguntas-frecuentes/certificacion-sistemas-informaticos-declaracion-responsable.html) sobre el «desarrollo propio y sólo para uso propio»: «Cada sistema en operación debe disponer de una Certificación» |
| Plazo de los fabricantes, vencido el 29-7-2025 | **No** | DF 4.ª y art. 3.2: afecta a los sistemas «puestos a disposición» de otros obligados tributarios |
| Sanción de 150.000 € por fabricar y vender | **No**, sin ventas | LGT 201 bis.4: «por cada ejercicio económico en el que se hayan producido ventas» |
| Sanción de 50.000 € por ejercicio, por **tener** un programa sin certificar o alterado | **Sí**, cuando sea exigible | LGT 201 bis.2 y 4 |
| Facturación, IVA, IRPF, libros registro, conservación, efectivo y protección de datos | **Sí**, igual que con cualquier programa | [§4](#4-qué-exige-cada-norma) |
| Factura electrónica con clientes empresa desde el 6-10-2028 | **Sí** | [§4.5](#45-factura-electrónica-entre-empresas-ley-182022-rd-2382026-y-orden-hac10282026) |
| Permitir que la AEAT acceda a los registros, con las claves necesarias | **Sí** | RD 1007/2023, art. 14.1 |

### Quién es el «productor» y firma la declaración

La AEAT lo aclara al hablar de las ampliaciones de un programa, y el criterio sirve igual aquí:

- Si lo hace **el propio usuario con sus medios**, o alguien que trabaja para él y depende de él, el productor es **el usuario**: el autónomo.
- Si lo hace **otra persona y se lo entrega como un producto**, el productor es **esa persona**, con las obligaciones de productor.

Si quien desarrolla el programa y quien factura no son la misma persona, hay que decidir en cuál de los dos casos están, y conviene que lo confirme el asesor ⚠. Es la decisión **D-14**. No impide empezar,
pero los datos del productor hacen falta en la fase 6.

### Un repositorio público no es un programa ofrecido, pero hay que dejarlo claro

El código se puede leer. Para que nadie lo tome por un programa listo para facturar, y para seguir siendo «uso propio»:

- El README avisa de que está en desarrollo, que es de uso propio y que no se ofrece a terceros.
- No lleva licencia: se puede leer, no reutilizar.
- **No se publican instaladores.** Se entregan a mano ([cómo](ARCHITECTURE.md#14-instalación-firma-y-actualizaciones)).

Si algún día se cede o se vende a alguien, cambia todo lo de la tabla: declaración de productor, plazo ya vencido y sanciones de fabricante. Habría que revisarlo **antes**.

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
| `NombreRazon`, `NIF` | Del **productor** del programa, no del autónomo | Configuración de compilación |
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
| `20` | El autónomo está en régimen simplificado (módulos) | Si D-04 lo pide: solo cambia la clave |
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

### 6.7 Subsanar y anular: combinaciones válidas

| Situación | Registro nuevo | Campos |
|---|---|---|
| El alta inicial fue **rechazada** | Alta | `Subsanacion = S`, `RechazoPrevio = X` |
| El alta fue **aceptada** (con o sin errores) y hay que corregir un dato interno | Alta | `Subsanacion = S` |
| El NIF del cliente **es correcto** pero no está en el censo (una empresa recién creada, por ejemplo) | Alta | Los de una de las dos filas anteriores, y el cliente en `IDOtro` con `CodigoPais = ES` e `IDType = 07` («no censado») ⚠ |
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
- El certificado de persona física de la FNMT sirve. El DNI electrónico también es cualificado, pero no es práctico: exige lector y PIN en
  cada envío.
- Se usa desde el almacén de certificados de Windows, sin exportar la clave. **[R]** Avisar 60, 30 y 7 días antes de que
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
| «Puse mal el precio, la cantidad o el IVA» | Factura rectificativa | `R1` ⚠ | Por sustitución |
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
- ⚠ La AEAT asigna `R1` al «error fundado en derecho» y a las causas del art. 80 (Uno, Dos y Seis) de la LIVA, y `R4` al resto y a los datos no
  monetarios erróneos. Un error aritmético podría encajar en `R4`. **Confirmar el criterio con el asesor.**

---

## 8. Contenido obligatorio de la factura

Lista de control para la plantilla PDF. Todo es del ROF art. 6.1, salvo los dos últimos puntos:

- [ ] Número y serie
- [ ] Fecha de expedición
- [ ] Nombre completo o razón social **del emisor y del cliente**
- [ ] NIF del emisor y del cliente
- [ ] Domicilio del emisor y del cliente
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
- **[O]** Debe estar visible dentro del programa y entregarse al usuario. El productor conserva las de todas las versiones.
- **[O]** Empieza con el título «DECLARACIÓN RESPONSABLE DEL SISTEMA INFORMÁTICO DE FACTURACIÓN» e incluye, **en este orden** y con el texto de
  cada apartado delante: nombre del sistema, código (2 caracteres), versión, componentes y descripción, si es solo VERI\*FACTU, si admite varios contribuyentes,
  tipos de firma, nombre del productor, NIF, dirección postal, manifestación de cumplimiento, y fecha y lugar (Orden HAC/1177/2024, art. 15).
- La AEAT publica un ejemplo para un caso muy parecido: programa de escritorio, solo VERI\*FACTU, productor español.
- **Quién la firma** en este proyecto: [§5](#quién-es-el-productor-y-firma-la-declaración) y decisión D-14.

**Es un acto con responsabilidad legal de una persona concreta.** El programa muestra el texto, pero los datos y la decisión de
suscribirla son del productor. Una compilación de publicación **debe fallar** si faltan esos datos. No se rellenarán con valores
inventados.

---

## 10. Matriz de requisitos

Las fases son las de [DEVELOPMENT_PLAN.md](DEVELOPMENT_PLAN.md).

| ID | Requisito | Tipo | Fase |
|---|---|---|---|
| L-01 | Numeración correlativa por serie, sin huecos ni repeticiones | [O] | 5 |
| L-02 | Serie propia para rectificativas | [O] | 2, 8 |
| L-03 | Contenido completo de la factura | [O] | 4, 5 |
| L-04 | Registro de alta simultáneo a la emisión, en la misma transacción | [O] | 5 |
| L-05 | Huella SHA-256 y encadenamiento | [O] | 5 |
| L-06 | QR con tamaño, posición y textos exigidos | [O] | 5 |
| L-07 | Envío automático a la AEAT con control de flujo | [O] | 6 |
| L-08 | Cola sin conexión, reintento cada hora como máximo y aviso con el número de pendientes | [O] | 6 |
| L-09 | Factura emitida inmutable, también en la base de datos | [O] | 1, 5 |
| L-10 | Rectificativas, anulaciones y subsanaciones | [O] | 8 |
| L-11 | Declaración responsable visible y por versión | [O] | 6, 13 |
| L-12 | Número de instalación nuevo al reinstalar o restaurar | [O] | 7, 13 |
| L-13 | Conservación del PDF original emitido | [O] | 5 |
| L-14 | Datos del emisor y del cliente congelados en cada factura | [O] | 5 |
| L-15 | Seguridad de los datos personales | [O] | 1, 7, 13 |
| L-16 | Tipos de IVA con fecha de vigencia | [T] | 1 |
| L-17 | Total factura distinto de total a pagar | [T] | 1, 5 |
| L-18 | Exportar el libro de facturas expedidas en el formato de la AEAT | [R] | 12 |
| L-19 | Validar el NIF contra el censo de la AEAT | [R] | 6 |
| L-20 | Conservar los borradores descartados y las versiones enviadas de los presupuestos | [R] ⚠ | 4, 11 |
| L-21 | Registro de auditoría de operaciones | [R] | 1 |
| L-22 | Aviso de pagos en efectivo de 1.000 € o más | [R] | 9 |
| L-23 | Aviso de plazos de pago de más de 60 días | [R] | 4 |
| L-24 | Factura electrónica B2B por la SPFE | [O] desde 6-10-2028 | 15 |
| L-25 | Facturas simplificadas | [Op] | Según D-05 |
| L-26 | Facturae para la Administración | [Op] | Posterior |
| L-27 | Factura en papel para particulares, y por correo solo con su aceptación expresa | [O] | 3, 10 |
| L-28 | Información sobre hojas de quejas en presupuestos y facturas, si no hay local | [O] | 2, 5, 11 |
| L-29 | Información básica de protección de datos al cliente | [O] | 2, 5, 11 |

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

| N.º | Duda | Quién la resuelve |
|---|---|---|
| 1 | ¿Quién figura como productor y firma la declaración? (D-14) | Usuario y asesor |
| 2 | ¿Actividad profesional o empresarial? ¿Directa o módulos? ¿Algún régimen especial de IVA? ¿Hay normas propias del sector? (D-04) | Usuario y asesor |
| 3 | Clave `R1` o `R4` para errores de precio o cantidad | Asesor o consulta a la AEAT |
| 4 | Tratamiento de la cadena al restaurar una copia, y de las facturas cuyo registro se perdió antes de enviarse. Las FAQ exigen número de instalación nuevo al reinstalar, pero no describen la restauración. La solución propuesta es una **interpretación prudente** | Consulta a la AEAT |
| 5 | Alcance exacto de la conservación de presupuestos y borradores | Asesor |
| 6 | Publicación en el BOE de la convalidación del RDL 43/2026 | Comprobar en boe.es |
| 7 | Recurso de inconstitucionalidad 1586-2026 contra una disposición del RDL 15/2025: estado actual. Los plazos vigentes vienen ya del RDL 43/2026 | Comprobar; efecto probable nulo |
| 8 | Especificaciones técnicas de la SPFE. Están en el portal de pruebas (`preportal.aeat.es`), que no se ha podido leer | Fase 15 |
| 9 | Si un programa de escritorio puede enviar facturas a la SPFE directamente. La FAQ 8.11 habla de «interconexión directa», pero falta la especificación | Fase 15 |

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
- [Ley 37/1992, del IVA](https://www.boe.es/buscar/act.php?id=BOE-A-1992-28740) — arts. 75, 80, 90, 91 y 161 · [RD 1624/1992](https://www.boe.es/buscar/act.php?id=BOE-A-1992-28925) — arts. 63 y 69
- [RD 439/2007, reglamento del IRPF](https://www.boe.es/buscar/act.php?id=BOE-A-2007-6820) — arts. 68, 75, 76 y 95 · [Orden HAC/773/2019](https://www.boe.es/buscar/act.php?id=BOE-A-2019-10487)
- [Código de Comercio](https://www.boe.es/buscar/act.php?id=BOE-A-1885-6627), art. 30 · [Ley 3/2004](https://www.boe.es/buscar/act.php?id=BOE-A-2004-21830), art. 4 ·
  [Ley 7/2012](https://www.boe.es/buscar/act.php?id=BOE-A-2012-13416), art. 7 · [Ley 25/2013](https://www.boe.es/buscar/act.php?id=BOE-A-2013-13722), art. 4
- [Reglamento (UE) 2016/679](https://www.boe.es/doue/2016/119/L00001-00088.pdf), arts. 13, 30, 32 y 33 · [LO 3/2018](https://www.boe.es/buscar/act.php?id=BOE-A-2018-16673), arts. 11 y 32
- [Ley General para la Defensa de los Consumidores y Usuarios](https://www.boe.es/buscar/act.php?id=BOE-A-2007-20555) (RDLeg 1/2007), arts. 20 y 63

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

**Fuentes secundarias** (solo para lo indicado): prensa sobre la convalidación del RDL 43/2026
([El Diario de Madrid](https://www.eldiariodemadrid.es/politica/congreso-prorroga-impuesto-banca-medidas-fiscales-autonomos-verifactu-2028/20261222161817150113.html)) y
guías privadas sobre [TicketBAI y Navarra](https://guiafiscal.es/iva/ticketbai-pais-vasco-2026/).

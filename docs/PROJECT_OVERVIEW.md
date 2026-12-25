# FactuDesk — Visión general

**Estado: la versión 1.0 está programada y probada. Todavía no sirve para facturar de verdad:** falta comprobarla contra la Agencia Tributaria con un certificado real, la revisión de un asesor y la declaración responsable firmada ([qué falta](DEVELOPMENT_PLAN.md#4-puerta-de-producción)). La app para el móvil y lo que la une con el programa también están hechas y van aparte, en [`movil/`](../movil/README.md). Cómo está cada cosa, en [ESTADO](ESTADO.md).
Fecha: 25 de diciembre de 2026.

## 1. Qué es

Un programa de escritorio para Windows con el que **un autónomo de Córdoba, para su propio uso**, hace sus facturas y presupuestos, los imprime o envía, y sabe quién le debe dinero. Es una
alternativa a Eurowin mucho más sencilla y agradable, pensada para alguien sin conocimientos de informática ni de contabilidad. **Lo desarrolla el mismo autónomo que lo usará.**

**El uso de cada día:** abrir → seleccionar cliente → crear factura → guardar → imprimir o enviar. En menos de un minuto y sin dudas ([paso a paso](UX_UI_PLAN.md#6-flujos-principales)).

**Aparte, una app para su móvil Samsung**, como complemento: ver facturas, clientes y presupuestos, saber quién debe dinero, apuntar un cobro y compartir el PDF. No sustituye al programa ni hace facturas.

**No es** un ERP ni un programa de contabilidad: no lleva gastos, almacén, nóminas ni presenta impuestos. Tampoco es un producto: no se vende, no se alquila y no se reparte.

**Hacienda ya ofrece una [aplicación gratuita](https://sede.agenciatributaria.gob.es/Sede/ayuda/consultas-informaticas/presentacion-declaraciones-ayuda-tecnica/aplicacion-gratuita-verifactu-aeat.html)**
para facturar con VERI\*FACTU, sin límite de facturas y con clientes, productos y PDF. Conviene saberlo antes de empezar. Este proyecto tiene sentido por lo que la ayuda de esa
aplicación no menciona o excluye: trabajar sin conexión, presupuestos, control de cobros, envío por correo, informes, copias propias y un lenguaje sin claves fiscales. Además, la de
Hacienda sirve de **salida de emergencia**: si un día este programa falla, se puede facturar allí con otra serie.

## 2. En una página

| Tema | Conclusión | Detalle |
|---|---|---|
| **Ley** | El programa debe cumplir el reglamento de sistemas de facturación. Se hará en la modalidad **VERI\*FACTU**: cada factura se comunica sola a la Agencia Tributaria | [LEGAL_REQUIREMENTS](LEGAL_REQUIREMENTS.md) |
| **Uso propio** | **No quita** las obligaciones: hace falta un programa adaptado y una declaración responsable en cada versión. **La firma el propio autónomo, que es el productor.** Sí quita lo que es solo de quien vende programas | [§5](LEGAL_REQUIREMENTS.md#5-este-caso-córdoba-y-uso-propio) |
| **Plazos** | Programa adaptado **antes del 6-10-2028**, confirmado tras la convalidación del RDL 43/2026. Se puede empezar antes | [Calendario](LEGAL_REQUIREMENTS.md#2-calendario) |
| **Andalucía** | Ninguna norma propia de facturación. Sí una de consumo: sin local abierto al público, presupuestos y facturas informan de las hojas de quejas | [§4.15](LEGAL_REQUIREMENTS.md#415-clientes-particulares-y-normativa-andaluza) |
| **Factura electrónica** | Un PDF no lo es. Entre empresas habrá que **emitirlas y recibirlas** en un formato estructurado, por la vía oficial, **desde el 6-10-2028**. Comunicar estados y pagos, por ser persona física, **desde el 6-10-2029** | [§4.5](LEGAL_REQUIREMENTS.md#45-factura-electrónica-entre-empresas-ley-182022-rd-2382026-y-orden-hac10282026) |
| **Tecnología** | C# con .NET 10, interfaz Avalonia y base de datos SQLite local cifrada. Funciona sin internet. **Nada en la nube, sin servidores ni costes recurrentes** | [ARCHITECTURE](ARCHITECTURE.md) |
| **Datos** | Una factura emitida no se puede borrar ni cambiar: lo impide la propia base de datos | [DATABASE_DESIGN](DATABASE_DESIGN.md) |
| **Interfaz** | Siete secciones, lenguaje corriente, y el programa propone todo lo que puede deducir | [UX_UI_PLAN](UX_UI_PLAN.md) |
| **Móvil** | Consulta y cobra; solo el ordenador factura. Se hablan a través de una API que guarda los datos cifrados y funciona con el ordenador apagado. Está hecho y va aparte, en [`movil/`](../movil/README.md): **el programa de escritorio no lleva nada de esto**, salvo reglas que no cuestan nada | [ARCHITECTURE §16](ARCHITECTURE.md#16-preparado-para-el-futuro) |
| **Plan** | Cuatro etapas: escritorio, consolidación, API y Android. Hechas, salvo lo que solo puede comprobar el usuario. No se emiten facturas reales hasta superar una lista de control | [DEVELOPMENT_PLAN](DEVELOPMENT_PLAN.md#2-etapas-orden-y-dependencias) |

## 3. Alcance de la versión 1

**Incluye:** facturas completas, presupuestos, clientes, productos y servicios, cobros, correcciones, VERI\*FACTU, PDF e impresión, correo, copias de seguridad, informes, exportación y bloqueo con PIN.

**No incluye, a propósito:**

| Fuera de la versión 1 | Motivo |
|---|---|
| Factura electrónica estructurada | No es obligatoria hasta el 6 de octubre de 2028 y faltan especificaciones. Tiene fase propia, la 15, y fecha límite |
| Tiques (facturas simplificadas) | No se pedían. Se incorporan si hacen falta (D-05) |
| País Vasco y Navarra | Otra normativa, que aquí no se aplica |
| Canarias, Ceuta y Melilla | No hacen falta: el domicilio fiscal está en Córdoba |
| Regímenes especiales de IVA (criterio de caja, bienes usados, agencias de viajes, agricultura…) y alquiler de locales | Cambian claves, menciones o el propio cálculo. Se añade el que haga falta (D-04) |
| Servidores, almacenamiento en la nube y suscripciones | Decisión del usuario (D-16). Las copias van a discos propios. El encargo inicial proponía también OneDrive; ya no |
| App de Android, API y sincronización | Etapas 3 y 4. Queda [preparado](ARCHITECTURE.md#163-qué-cumple-ya-la-versión-1) lo que no cuesta nada |
| Varios usuarios, varios ordenadores, bancos, recurrentes, recordatorios | El encargo los deja para después |
| Recuperar el IVA de impagados o de clientes en concurso | Tiene requisitos y plazos que necesitan un asesor. El programa los explica |

## 4. Análisis de lo pedido

**Imprescindible:** sin ello no se puede usar legalmente o con seguridad. **Necesario:** forma parte de la versión 1. **Aplazable:** aporta, pero puede esperar.

| Apartado del encargo | Valoración | Dónde se diseña | Fase | Comentario |
|---|---|---|---|---|
| 2 · Plataforma | Imprescindible | [Arquitectura §3, §4 y §14](ARCHITECTURE.md#3-alternativas-estudiadas) | 0, 13 | |
| 3 · Panel principal | Necesario | [Interfaz §5.2](UX_UI_PLAN.md#52-inicio) | 12 | Cuatro cifras, un gráfico y las últimas facturas |
| 4 · Clientes | Imprescindible | [Interfaz §5.9](UX_UI_PLAN.md#59-clientes) · [Datos §4.2](DATABASE_DESIGN.md#42-fichas) | 3 | El NIF correcto evita casi todos los rechazos de la AEAT |
| 5 · Facturas | Imprescindible | [Interfaz §5.4](UX_UI_PLAN.md#54-editor-de-factura) · [Cálculo](ARCHITECTURE.md#8-reglas-de-cálculo) | 4, 5 | |
| 6 · Cobros | Necesario | [Interfaz §5.7](UX_UI_PLAN.md#57-registrar-un-cobro) · [Datos §8.2](DATABASE_DESIGN.md#82-cobros-cuando-hay-rectificativas) | 9 | «Pendiente», «parcial» y «vencida» se calculan, no se guardan |
| 7 · Historial e integridad | Imprescindible | [Interfaz §5.3](UX_UI_PLAN.md#53-facturas) · [Disparadores](DATABASE_DESIGN.md#5-disparadores) | 1, 5, 8 | Reenviar y reimprimir usan siempre el PDF original |
| 8 · PDF e impresión | Imprescindible | [Arquitectura §10](ARCHITECTURE.md#10-pdf-e-impresión) · [Interfaz §10](UX_UI_PLAN.md#10-la-factura-impresa) | 4, 5 | Se añade el QR obligatorio |
| 9 · Correo | Necesario | [Arquitectura §11](ARCHITECTURE.md#11-correo-electrónico) · [Interfaz §5.14](UX_UI_PLAN.md#514-enviar-por-correo) | 10 | Con límites según el proveedor: contradicción 8 |
| 10 · Presupuestos | Necesario | [Interfaz §5.10](UX_UI_PLAN.md#510-presupuestos) · [Datos §4.3](DATABASE_DESIGN.md#43-presupuestos) | 11 | |
| 11 · Productos y servicios | Necesario | [Interfaz §5.11](UX_UI_PLAN.md#511-productos-y-servicios) | 3 | |
| 12 · Copias | **Imprescindible** | [Arquitectura §12](ARCHITECTURE.md#12-copias-de-seguridad) · [Interfaz §5.15](UX_UI_PLAN.md#515-copias-y-recuperación) | 7 | Se amplía: verificación, clave de recuperación y conciliación con la AEAT |
| 13 · Configuración | Imprescindible | [Interfaz §5.1 y §5.13](UX_UI_PLAN.md#513-configuración) | 2 | Se añade el texto legal al pie |
| 14 · Informes | Necesario | [Interfaz §5.12](UX_UI_PLAN.md#512-informes) | 12 | Se añade el libro registro en el formato de la AEAT |
| 15 · Seguridad | Imprescindible | [Arquitectura §13](ARCHITECTURE.md#13-seguridad) | 1, 13 | El cifrado no puede poner en riesgo la recuperación: contradicción 7 |
| 16 · Legal | **Imprescindible** | [Requisitos legales](LEGAL_REQUIREMENTS.md) | 5, 6, 8 | Condiciona el orden de todo el proyecto |
| 17 · Interfaz | Imprescindible | [Plan de interfaz](UX_UI_PLAN.md) | 2 y siguientes | Menú recomendado, sin cambios |
| 18 · Futuro | Aplazable | [Arquitectura §16](ARCHITECTURE.md#16-preparado-para-el-futuro) | 15 a 20 | La factura electrónica tiene fecha. La app de Android, etapa propia |

**Ampliación del 23 de diciembre de 2026** (uso propio, API y Android):

| Punto | Dónde está |
|---|---|
| Finalidad y alcance | §1 y §3 de este documento |
| Revisión legal y papeles de desarrollador, productor, titular y usuario | [Requisitos legales §5](LEGAL_REQUIREMENTS.md#5-este-caso-córdoba-y-uso-propio) |
| App de Android | [Arquitectura §16.2 y §16.8](ARCHITECTURE.md#162-el-móvil-quién-hace-qué) · [Interfaz §12](UX_UI_PLAN.md#12-la-app-del-móvil-etapa-4) |
| Separar la lógica de la interfaz | [Arquitectura §16.3](ARCHITECTURE.md#163-qué-cumple-ya-la-versión-1) |
| API, sincronización, conflictos y seguridad | [Arquitectura §16.4 a §16.6](ARCHITECTURE.md#164-la-api) · [Datos §10](DATABASE_DESIGN.md#10-ampliación-prevista-para-el-móvil) · [Casos §5](TEST_CASES.md#5-cobros-desde-el-móvil) |
| Acceso fuera de casa: alternativas y costes | [Arquitectura §16.7](ARCHITECTURE.md#167-dónde-vivirá-la-api-alternativas-y-costes) |
| Revisión de las tecnologías | [Arquitectura §3.3](ARCHITECTURE.md#33-sigue-valiendo-todo-con-una-app-de-android-a-la-vista) |
| Planificación en cuatro etapas | [Plan §2](DEVELOPMENT_PLAN.md#2-etapas-orden-y-dependencias) |
| Preguntas pendientes | §7 de este documento |

## 5. Contradicciones detectadas y cómo se resuelven

| N.º | Se pide… | …pero | Solución |
|---|---|---|---|
| 1 | Funcionar sin internet | VERI\*FACTU envía cada factura al momento | La factura es válida al emitirla. El envío espera en cola y la norma lo admite |
| 2 | Elegir la **fecha de emisión** | Debe coincidir con el instante en que se genera el registro | Es siempre hoy. Lo que se indica es cuándo se hizo el trabajo |
| 3 | **Configurar la numeración** | Debe ser correlativa y no repetirse | Solo se configura **antes** de usar una serie. Después, se crea otra |
| 4 | Una lista única de **estados** | Mezcla el documento, el cobro y el vencimiento: una factura puede estar emitida, cobrada en parte y vencida a la vez | Tres datos independientes y una sola etiqueta visible. Se añade «Anulada» |
| 5 | Que no se borre nada emitido | La gente se equivoca | Asistente «¿Qué ha pasado?» que elige la corrección legal |
| 6 | «Crear facturas a partir de otras anteriores» | Copiar una factura podría copiar su identidad | Copia el contenido; número, fechas y cobros son nuevos |
| 7 | **Cifrar** los datos | Si la clave se pierde con el ordenador, se pierden años de facturas | Clave de recuperación impresa, comprobada en el asistente inicial, y exportación en formato abierto |
| 8 | Enviar por **SMTP con la cuenta propia** | Outlook.com y Hotmail no lo permiten con contraseña desde 2024 | SMTP donde se puede, y «abrir en mi programa de correo» en los demás |
| 9 | Enviar la factura en PDF por correo | Desde octubre de 2028 no valdrá para clientes empresa | Sigue valiendo para particulares y extranjeros. Fase 15 para el resto |
| 10 | **Restaurar** una copia | Faltarían las facturas posteriores: se repetirían números | Tras restaurar, se recuperan de la AEAT y se pregunta por la última antes de permitir facturar |
| 11 | Reimprimir y reenviar libremente | Solo puede haber un original | Se reutiliza el mismo archivo. Aparte existe «Generar duplicado», con esa palabra |
| 12 | **Actualizaciones sencillas** | Cada versión necesita su declaración responsable, y Windows desconfía de los programas sin firmar | Pocas versiones, desde una carpeta, con firma propia. Comprobado en Windows; falta el ordenador del autónomo |
| 13 | Proteger la base de datos | Hacienda puede exigir acceso | Exportación de todos los datos fiscales en formato abierto |
| 14 | Convertir el presupuesto en factura «sin volver a introducir los datos» | El IVA aplicable es el del día en que se hace el trabajo | Se copia todo y se avisa si el tipo ha cambiado |
| 15 | «Facturación total del año» | No dice si es con IVA o sin IVA, ni si cuenta lo no cobrado | Facturado: sin IVA. Pendiente y cobrado: lo que paga el cliente. Se explica en la propia pantalla |
| 16 | «Guardar» la factura | Puede ser dejarla a medias o hacerla definitiva, y legalmente no es lo mismo | Dos botones distintos: «Guardar borrador» y «Emitir factura» |
| 17 | Uso propio, con el código en un repositorio **público** | Ofrecer un programa de facturación a otros tiene sus propias obligaciones | Se puede leer, pero no se ofrece: aviso en el README, sin licencia y sin instaladores |
| 18 | Versión 1 sin nube | OneDrive puede llevarse «Documentos» sin que se note, y con ellos los PDF | Ni datos, ni PDF, ni copias van ahí. El programa detecta las carpetas sincronizadas y no las acepta |
| 19 | Que el móvil funcione con el ordenador apagado | La versión 1 no puede llevar servidores ni costes | Etapas separadas. La versión 1 queda completa sin ellas |
| 20 | Gestionar cambios desde los dos aparatos | Dos aparatos que facturan son dos numeraciones y dos cadenas ante Hacienda | Solo los cobros se apuntan en los dos sitios. Todo lo demás se cambia en el ordenador |
| 21 | Consultar los datos desde fuera | La base de datos no puede quedar expuesta | El ordenador publica una copia cifrada. Nadie se conecta a él |
| 22 | Compartir la factura desde el móvil | Generar o imprimir facturas es función del programa declarado | El móvil comparte el PDF original; no lo fabrica |
| 23 | Quien desarrolla es también quien factura y quien firma la declaración | Nadie más revisa su trabajo, y tiene a mano los datos reales | Puerta de producción, asesor externo, pruebas con la AEAT, desarrollo con datos ficticios y facturación solo con versiones cerradas |
| 24 | Copias exclusivamente locales | Un robo o un incendio puede llevarse el ordenador y la copia | Dos USB que se turnan, uno fuera de casa, y una segunda hoja con la clave en otro sitio. La AEAT conserva lo esencial de cada factura |

## 6. Lo que faltaba en el encargo

No estaba pedido y hace falta:

1. **Certificado electrónico** del autónomo. Sin él no se puede emitir.
2. **Declaración responsable** en cada versión, suscrita por una persona concreta, aunque el programa sea para uso propio.
3. **Código QR y leyenda VERI\*FACTU** en cada factura.
4. **Asistente inicial** que traduce la situación fiscal a preguntas normales.
5. **Hoja de recuperación** impresa.
6. **Conciliación con la AEAT** después de restaurar.
7. **Libro registro en formato de la AEAT**: sirve para pasar los datos a los modelos de IVA e IRPF sin teclearlos.
8. **Continuar la numeración** del programa anterior, y poder corregir sus facturas desde este. El histórico entero no se importa.
9. **Aviso de pagos en efectivo** de 1.000 € o más, que están prohibidos y se sancionan.
10. **Texto al pie** de presupuestos y facturas: hojas de quejas de Andalucía y protección de datos.
11. **Aceptación del cliente** para recibir facturas por correo. Un particular tiene derecho a la factura en papel.
12. **Que nada acabe en la nube sin querer.** Windows puede guardar «Documentos» en OneDrive: los PDF y las copias van a otro sitio, y el programa lo comprueba.
13. **Un identificador propio en cada cobro**, para que una doble pulsación o un reenvío no lo dupliquen.

## 7. Decisiones

### Tomadas por el usuario el 23 de diciembre de 2026

| ID | Decisión |
|---|---|
| **D-01** | Domicilio fiscal en **Córdoba**: territorio común, normativa estatal completa |
| **D-02** | **Uso exclusivamente propio** de un solo autónomo. No se vende, licencia, distribuye ni ofrece como servicio |
| **D-03** | Aplicación de escritorio para Windows, en **C# y .NET 10**, con **Avalonia** y **SQLite cifrada** |
| **D-11** | Sin tienda ni certificado de firma comprado. El programa se instala a mano, desde un USB o una carpeta local. Solo cambiaría si el ordenador del autónomo bloquea programas sin firmar (D-10) |
| **D-12** | Se llama **FactuDesk**. Repositorio **público**, sin licencia: se puede leer, no reutilizar |
| **D-14** | **La misma persona desarrolla el programa, es su titular, lo usa y factura con él.** Es el productor y firma la declaración responsable ([qué supone](LEGAL_REQUIREMENTS.md#quién-es-el-productor-y-firma-la-declaración)) |
| **D-15** | App de Android **únicamente complementaria**, para su Samsung, con **Kotlin y Jetpack Compose**. No emite facturas ni genera registros de facturación. Después de la versión 1.0 |
| **D-16** | La versión 1 es **exclusivamente local**: SQLite cifrada y copias de seguridad en discos propios. **Sin servidores, almacenamiento en la nube ni costes recurrentes.** La app nunca accederá a la base de datos, solo a una API |
| **D-17** | Cuatro etapas: escritorio, consolidación, API y Android. Las del móvil son independientes y no retrasan la primera versión |

### Tomadas por el usuario el 24 de diciembre de 2026

| ID | Decisión |
|---|---|
| **D-18** | La API se aloja en **Cloudflare Workers, plan gratuito**, en una cuenta suya. **Gasto máximo: cero.** Si se llega a un límite, el servicio se para ([cómo se garantiza](../movil/docs/ALOJAMIENTO.md)) |
| **D-19** | El móvil es un **Samsung Galaxy S23**. La app se [instala con el archivo](../movil/docs/INSTALACION.md) mientras Google lo permita: en 2027 habrá que volver a mirarlo |

### Pendientes

Ninguna ha impedido programar la versión 1.0, que se ha hecho con la propuesta de cada fila. La última columna dice para qué hace falta ya la respuesta.

| ID | Pregunta | Propuesta | Hace falta para |
|---|---|---|---|
| D-10 | El ordenador para facturar: ¿es Windows 11? ¿Es el mismo en el que programa? ¿Tiene **activado** el «Control inteligente de aplicaciones»? ¿Hay impresora? ¿Cuántas facturas al año? | Windows 11, un equipo, menos de 1.000 | Instalarlo |
| D-07 | ¿Tiene certificado electrónico, y está instalado en ese ordenador? | Obtener el de la FNMT | **Probar con la AEAT**, y facturar |
| D-04 | ¿A qué se dedica, y en qué epígrafe del IAE está de alta? ¿Módulos o estimación directa? ¿Régimen especial de IVA? ¿Está en el SII, por ejemplo por pedir la devolución mensual del IVA? ¿En qué año empezó? ¿Atiende en un local abierto al público? | Profesional, estimación directa, IVA general, sin SII y sin local | Fase 2 |
| D-06 | ¿Clientes: empresas, particulares, comunidades, Administración, extranjeros? | Todos, salvo la Administración: esa factura va fuera del programa | Nada más, si es así |
| D-09 | ¿Con qué factura ahora? ¿Ese programa ya comunica las facturas a Hacienda? ¿Hay que traer clientes o facturas antiguas? ¿Fecha de cambio? | Se importan los clientes desde Excel o CSV. Las facturas antiguas, solo las que haya que corregir, una a una. Cambiar un 1 de enero | Empezar a usarlo |
| D-05 | ¿Necesita hacer tiques a clientes que no dan su NIF? | No | Si hace falta, hay que programarlo |
| D-13 | ¿Qué asesor fiscal revisará la parte legal? | Imprescindible antes de la primera factura real | La puerta de producción |
| D-08 | ¿Qué correo usa? | Gmail o dominio propio. Con Outlook.com, a través de su programa de correo | Configurarlo |

## 8. Riesgos principales

| Riesgo | Por qué importa | Respuesta |
|---|---|---|
| **Facturar de verdad con el programa a medias** | Facturas mal hechas, y multa de 50.000 € por ejercicio cuando la norma sea exigible | Ninguna factura real antes de la [puerta de producción](DEVELOPMENT_PLAN.md#4-puerta-de-producción) |
| **Windows no deja ejecutarlo** por no estar firmado | Todo el trabajo, bloqueado al final | **Sigue abierto.** Hay que probar el instalador en el ordenador del autónomo antes de nada más ([cómo](INSTALACION.md#instalar)) |
| **La normativa vuelve a cambiar** | Tres cambios de plazo en veinte meses | Módulo fiscal separado; revisar en cada versión |
| **Restaurar mal una copia** | Facturas con números repetidos | Conciliación obligatoria y límites en la base de datos |
| **Perder la clave de recuperación** | Copias ilegibles | Comprobación al crearla, reimpresión y exportación abierta |
| **Que el usuario no haga copias** | Años de facturas perdidos | Automáticas, verificadas y con aviso persistente |
| **La interfaz no resulta tan fácil como parece** | Es la razón de ser del proyecto | **Sigue abierto.** Las pruebas automáticas pulsan y escriben, pero no se confunden. Falta que lo usen tres personas |
| **Todo depende de una persona** | El programa debe durar años | Documentación, pruebas y formatos abiertos |
| **El móvil complica o retrasa la versión 1** | Es lo que más tienta a adelantar trabajo | Etapas separadas, y prohibido construir nada «por si acaso» |
| **Perder a la vez el ordenador y la copia** | Todas las copias son locales | Dos USB que se turnan, uno fuera de casa, y la clave de recuperación también |
| **Datos de clientes en la nube** (etapa 3) | Es responsabilidad del autónomo, no del proveedor | Cifrado que el proveedor no puede abrir, región de la UE y contrato |

Lista completa en [ARCHITECTURE.md §18](ARCHITECTURE.md#18-riesgos-técnicos).

## 9. Documentación

Orden de lectura para quien vaya a implementar:

1. Este documento.
2. [LEGAL_REQUIREMENTS.md](LEGAL_REQUIREMENTS.md): qué obliga la ley y la especificación VERI\*FACTU.
3. [ARCHITECTURE.md](ARCHITECTURE.md): tecnología, módulos, seguridad y copias.
4. [DATABASE_DESIGN.md](DATABASE_DESIGN.md): SQL completo y probado.
5. [UX_UI_PLAN.md](UX_UI_PLAN.md): pantallas, textos y flujos.
6. [DEVELOPMENT_PLAN.md](DEVELOPMENT_PLAN.md): fases y criterios de aceptación.
7. [TEST_CASES.md](TEST_CASES.md): casos con resultados exactos, para las pruebas.
8. [TODO.md](TODO.md): tareas y puntos abiertos.
9. [EXPERIMENTS.md](EXPERIMENTS.md): qué se ha comprobado de verdad, y qué no.

Para quien lo usa: [MANUAL.md](MANUAL.md), [RECUPERACION.md](RECUPERACION.md), [INSTALACION.md](INSTALACION.md) y [PROTECCION_DE_DATOS.md](PROTECCION_DE_DATOS.md).

En la raíz del repositorio están [README.md](../README.md), que presenta el proyecto, y [CLAUDE.md](../CLAUDE.md), con las reglas de trabajo para quien programe, sea persona o IA.

**Qué se ha comprobado y qué no.** La normativa se ha leído en el BOE y la AEAT. Todo lo demás tiene pruebas automáticas que pasan en Windows y Linux, incluido el programa instalado: cálculo, base de datos, registros con las huellas oficiales, PDF y QR, impresión por Windows, copias, restauración en otro equipo, interfaz e instalador. El
validador público de la AEAT ha dado por bueno el libro de facturas. **No** se ha probado nada contra los servicios de la AEAT, ni en papel, ni en el ordenador ni en el móvil del autónomo, ni con personas. La app y su servidor tienen sus propias pruebas ([qué se ha comprobado](../movil/docs/PLAN.md)). Las dudas legales están [enumeradas](LEGAL_REQUIREMENTS.md#12-dudas-abiertas-y-puntos-sin-verificar).

## 10. Glosario

| Término | Significado |
|---|---|
| **AEAT** | Agencia Estatal de Administración Tributaria, «Hacienda» |
| **API** | La puerta por la que dos programas se hablan. Aquí, el buzón entre el ordenador y el móvil |
| **Base imponible** | Importe sin IVA |
| **Cifrado de extremo a extremo** | Solo pueden leerlo los dos extremos, el ordenador y el móvil. Quien lo guarda en medio, no |
| **Devengo** | Momento en que se debe el IVA: normalmente, cuando se hace el trabajo |
| **EN 16931 / UBL** | Modelo europeo de factura electrónica, y uno de sus formatos |
| **Encadenamiento** | Cada registro incluye la huella del anterior, y así se nota si falta o cambia uno |
| **Encargado del tratamiento** | Quien guarda o maneja datos personales por cuenta de otro, como una nube. Hace falta un contrato |
| **Hojas de quejas** | Las reclamaciones de consumo de la Junta de Andalucía |
| **Huella (*hash*)** | Resumen de 64 caracteres que cambia si cambia cualquier dato |
| **Productor** | Quien responde de que el programa cumple la ley, y firma la declaración. Aquí, el propio autónomo |
| **Rectificativa** | Factura que corrige a otra |
| **Registro de facturación** | Resumen de la factura, en XML, que se comunica a la AEAT |
| **Retención de IRPF** | Parte que el cliente empresa no paga al autónomo, sino a Hacienda en su nombre |
| **SIF** | Sistema informático de facturación: este programa |
| **SPFE** | Solución pública de facturación electrónica, de la AEAT |
| **Suplido** | Gasto pagado en nombre del cliente, que se le repercute sin IVA |
| **VERI\*FACTU** | Modalidad en la que las facturas se comunican a la AEAT al emitirlas |

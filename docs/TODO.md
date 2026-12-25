# Tareas y puntos abiertos

Actualizado el 25-12-2026. **El resumen de qué está terminado, qué falta ver en el ordenador y qué falta con Hacienda está en [ESTADO](ESTADO.md).**

Marcas: `[ ]` pendiente · `[x]` hecho **y comprobado** · `[~]` hecho, falta comprobar lo que se dice.

## Ahora

**La versión 1.0.2 está congelada desde el 25-12-2026** (punto `52d056d`): ni funciones, ni cambios en el código, ni en el instalador, ni en la versión.

Es la 1.0.0 del 24-12-2026 (`7c36bab`) con los fallos que encontraron dos revisiones. El usuario pidió corregirlos, y cada uno tiene una prueba que falla si se quita el arreglo.

**En la 1.0.1, los de una revisión legal:**

- [x] Sin un certificado instalado y en vigor, la edición real no emite, ni anula, ni vuelve a comunicar ([por qué](LEGAL_REQUIREMENTS.md#69-certificado-electrónico))
- [x] Una factura rechazada que ya se ha sustituido por otra deja de pedirse, y cuántas faltan por comunicar se ve siempre ([§6.6](LEGAL_REQUIREMENTS.md#66-respuestas))
- [x] Un precio o una cantidad mal escritos se comunican con `R4`; un IVA que no era, con `R1` ([§7](LEGAL_REQUIREMENTS.md#7-cómo-corregir-una-factura-emitida))
- [x] Sin la localidad del cliente no se emite, y si falta el código postal se avisa
- [x] El libro pone cada factura en el trimestre en que se declara. El validador de la AEAT lo acepta también al cambiar de trimestre y de año ([E7](EXPERIMENTS.md#e7--el-libro-de-facturas-en-el-validador-de-la-aeat))
- [x] La declaración responsable lleva el código postal y el país. Sin ellos, la edición real no se compila ([cómo rellenarla](INSTALACION.md#tus-datos-de-productor))
- [x] Los modelos de protección de datos dicen qué cambia con el móvil ([qué poner](PROTECCION_DE_DATOS.md#si-usas-el-móvil))
- [x] Los dos textos del QR, tan grandes como los datos más grandes de la factura

**En la 1.0.2, los que señaló otra IA al leer el código, y los que salieron al comprobarlos.** Casi todos están en [lo que pasa después de restaurar una copia](ARCHITECTURE.md#124-restaurar), que ahora recorre también una prueba de [averías al azar](EXPERIMENTS.md#las-pruebas-automáticas):

- [x] Un abono puede devolver los suplidos, y nunca más de los que llevaba la factura
- [x] El recargo de equivalencia solo se le puede poner a quien la ley permite ([§4.7](LEGAL_REQUIREMENTS.md#47-iva))
- [x] Una anulación o una corrección que en la copia estaba por enviar ya no se da por enviada
- [x] Una factura que se envió, se arregló o se anuló después de la copia queda como la tiene Hacienda, también si es de antes del día de la copia
- [x] Una factura que Hacienda aceptó, y que en la copia consta rechazada, ya no se queda atascada
- [x] Otra factura distinta con el mismo número no se da por buena
- [x] Se dice qué números faltan porque Hacienda rechazó la factura, y se pueden escribir. Antes desaparecían sin avisar
- [x] Una rectificativa recuperada ajusta lo que se debe, y siempre queda enlazada con la que corrige. Si esa falta, espera a que se escriba
- [x] Una rectificativa que solo tiene el cliente se copia y se comunica como lo que es, no como una factura más
- [x] Se pregunta también por la numeración del año nuevo, aunque la copia sea de diciembre
- [x] El estado de una factura se entiende como lo escribe el esquema de la AEAT y como lo escribe su manual, que no coinciden

**Pendiente: la validación en el ordenador del usuario.** Todavía no dispone de uno con Windows. Cuando lo tenga, hará él mismo las pruebas de instalación, funcionamiento y validación. Nada de lo que sigue está comprobado, y va en este orden:

**Primero, en su ordenador,** con datos inventados y sin certificado

- [ ] Probarla en un entorno aislado ([paso a paso](PRUEBA_AISLADA.md))
- [ ] Instalar la edición de pruebas en el ordenador donde se va a facturar ([cómo](INSTALACION.md#instalar)). Si Windows no la deja abrir, hay que resolverlo antes de nada
- [ ] Usarla unos días, y que la prueben otras dos personas
- [ ] Imprimir una factura y medir el QR: entre 30 y 40 mm. Leerlo con el móvil
- [ ] Restaurar una copia en otro ordenador

**Después, lo fiscal,** que ninguna prueba técnica puede dar por bueno

- [ ] Conseguir el certificado digital, si no se tiene, y hacer el [experimento E1](EXPERIMENTS.md#e1--hablar-con-la-aeat-de-verdad): el programa hablando con el entorno de pruebas de la AEAT
- [ ] Reunirse con un asesor con [estas dudas](LEGAL_REQUIREMENTS.md#12-dudas-abiertas-y-puntos-sin-verificar)
- [ ] Con todo lo anterior, la [puerta de producción](DEVELOPMENT_PLAN.md#4-puerta-de-producción)

La app de Android se desarrolla aparte, en [`movil/`](../movil/README.md), desde el 24-12-2026, con [su propio plan](../movil/docs/PLAN.md). No cambia nada de lo anterior.

## Decisiones

Detalle en [PROJECT_OVERVIEW.md §7](PROJECT_OVERVIEW.md#7-decisiones).

- [x] **D-01** Domicilio fiscal: Córdoba
- [x] **D-02** Uso propio, sin distribución
- [x] **D-03** C#, .NET 10, Avalonia y SQLite cifrada, para Windows
- [x] **D-11** Sin firma comprada; se instala a mano
- [x] **D-12** FactuDesk, repositorio público, sin licencia
- [x] **D-14** La misma persona desarrolla, es titular, usa y factura: es el productor y firma la declaración
- [x] **D-15** App de Android solo complementaria: ni emite facturas ni genera registros. Kotlin y Jetpack Compose, después de la 1.0
- [x] **D-16** Versión 1 exclusivamente local: SQLite cifrada y copias en discos propios. Sin servidores, nube ni costes recurrentes
- [x] **D-17** Cuatro etapas; las del móvil, independientes
- [ ] D-10 Ordenador, control inteligente de aplicaciones, impresora y volumen → instalarlo
- [ ] D-07 Certificado electrónico → probar con la AEAT
- [ ] D-04 Actividad y epígrafe del IAE, régimen fiscal, SII, año de inicio y si hay local → se contesta en el asistente. Si es un régimen no cubierto, el programa no sirve
- [ ] D-06 Tipos de cliente → están todos, salvo facturar a la Administración
- [ ] D-09 Programa actual, histórico y fecha de cambio → fase 14
- [ ] D-05 ¿Tiques? → no se han hecho
- [ ] D-13 Asesor fiscal → puerta de producción
- [ ] D-08 Proveedor de correo → configurarlo
- [x] D-18 Servicio de la API, gasto máximo y titular de la cuenta: [Cloudflare Workers, plan gratuito](../movil/docs/ALOJAMIENTO.md), a nombre del usuario y sin gasto (24-12-2026)
- [x] D-19 Modelo del Samsung, versión de Android y cómo se instala: Galaxy S23, [con el archivo](../movil/docs/INSTALACION.md) mientras Google lo permita

## Comprobaciones pendientes

Las dudas legales están explicadas, con quién las resuelve, en [LEGAL_REQUIREMENTS.md §12](LEGAL_REQUIREMENTS.md#12-dudas-abiertas-y-puntos-sin-verificar). Aquí, qué hay que hacer:

**Antes de la primera factura real**

- [ ] Reunión con el asesor (D-13): dudas 1 a 3 y 5
- [ ] Consulta a la AEAT: duda 4, la cadena al restaurar una copia
- [ ] En el entorno de pruebas de la AEAT: dudas 6 a 9

**Sin prisa**

- [ ] Ver publicado en el BOE el acuerdo de convalidación del RDL 43/2026, votado el 22-12-2026. No cambia los plazos
- [ ] Dudas 11 y 12, en la misma consulta o reunión
- [ ] Duda 13, el encaje legal de la app y del Enlace → antes de usar el móvil con datos reales
- [ ] Dudas 14 y 15, especificaciones de la SPFE → fase 15
- [ ] Requisitos de Google y Microsoft para OAuth 2.0 en correo → antes de abordarlo
- [x] Precios, regiones y condiciones de los servicios para la API: [Cloudflare](../movil/docs/ALOJAMIENTO.md)

## Fase 0 · Preparación y pruebas técnicas

- [x] F0-01 Estructura de la solución, versiones fijadas, archivo de bloqueo y reglas de estilo
- [x] F0-02 Integración continua en Linux y Windows, con auditoría de vulnerabilidades y licencias
- [x] F0-03 XSD y WSDL de la AEAT, con fecha y suma de comprobación. De los PDF, solo el enlace y la suma
- [ ] F0-04 Experimento E1: conexión con la AEAT. **Falta un certificado real.** Con uno de mentira, instalado en Windows y sin poder exportarse, la conexión funciona
- [x] F0-05 Experimento E2: cifrado, copia en caliente y apertura en otro equipo
- [~] F0-06 Experimento E3: QR impreso y leído. Hecho en PDF e imprimiendo con Windows; falta en papel
- [x] F0-07 Experimento E4: editor de líneas con teclado
- [~] F0-08 Experimento E5: instalar, actualizar desde una carpeta y **arrancar en el ordenador del autónomo**. Falta esto último
- [x] F0-09 Experimento E6: arranque y memoria
- [x] F0-10 `docs/EXPERIMENTS.md` con los resultados y confirmación de A-03, A-04, A-07 y A-10
- [x] F0-11 Completar en `CLAUDE.md` las órdenes para compilar y probar

## Fase 1 · Dominio y base de datos

- [x] F1-01 Dinero, porcentajes y redondeo
- [x] F1-02 Cálculo de factura, con los casos C-01 a C-16
- [x] F1-03 NIF, NIE, CIF y NIF-IVA
- [x] F1-04 Migraciones y `001_inicial.sql`
- [x] F1-05 Las 84 comprobaciones como pruebas automáticas, menos las 5 del móvil
- [x] F1-06 Clave de la base de datos, protección de Windows y clave de recuperación
- [x] F1-07 Auditoría encadenada
- [x] F1-08 Reloj sustituible
- [x] F1-09 Prueba que vigila las capas: ni SQL en la interfaz, ni dependencias en el dominio

## Fase 2 · Aplicación base, asistente y ajustes

- [x] F2-01 Tema, tipografía y componentes comunes
- [x] F2-02 Navegación, avisos e instancia única
- [x] F2-03 Mis datos, logotipo y texto al pie
- [x] F2-04 Impuestos: preguntas, deducción de valores y fin del 7 %
- [x] F2-05 Numeración y series del año nuevo
- [x] F2-06 Formas de pago
- [x] F2-07 Asistente inicial
- [x] F2-08 Accesibilidad y escalado

## Fase 3 · Clientes y productos

- [x] F3-01 Clientes: ficha, validación, duplicados y aceptación del correo
- [x] F3-02 Búsqueda sin tildes
- [x] F3-03 Archivar, bloquear y exportar datos de un cliente
- [x] F3-04 Productos y servicios
- [x] F3-05 Importar clientes (según D-09)

## Fase 4 · Borradores y vista previa

- [x] F4-01 Elegir cliente, y editor con fecha, líneas y totales
- [x] F4-02 Guardado automático, «Guardar borrador» y recuperación
- [x] F4-03 Catálogo, precio con IVA incluido y operaciones
- [x] F4-04 Casos especiales de IVA y más opciones
- [x] F4-05 Plantilla PDF y marca de borrador. Hoy es la `A4-2`
- [x] F4-06 Vista previa
- [x] F4-07 Duplicar y descartar
- [ ] F4-08 Primera prueba con dos personas

## Fase 5 · Emisión con registro fiscal

- [x] F5-01 Huella, con los tres vectores oficiales
- [x] F5-02 Registro de alta y validación contra el XSD
- [x] F5-03 Encadenamiento
- [x] F5-04 URL y código QR
- [x] F5-05 `EmitirFactura` en una transacción
- [~] F5-06 PDF definitivo, copia en una carpeta local que ninguna nube sincronice, y duplicado. En Windows reconoce una carpeta registrada igual que las de OneDrive; falta verlo con OneDrive instalado
- [x] F5-07 Impresión a escala 100 %
- [x] F5-08 Lista de facturas y búsqueda
- [x] F5-09 Detalle e historial
- [x] F5-10 Pruebas de cierre brusco y de 1.000 emisiones

## Fase 6 · Comunicación con la AEAT

- [x] F6-01 Elegir, probar y vigilar el certificado
- [~] F6-02 Cliente SOAP. Falta la AEAT real
- [~] F6-03 Cola, control de flujo, reintentos e incidencia. Falta la AEAT real
- [~] F6-04 Respuestas y mensajes comprensibles. Falta la AEAT real
- [~] F6-05 Consulta de registros. Falta la AEAT real
- [~] F6-06 Comprobar el NIF contra el censo. Falta la AEAT real
- [x] F6-07 Servidor simulado para pruebas
- [ ] F6-08 **Prueba real en el entorno de la AEAT, con evidencias**
- [x] F6-09 Pantalla de declaración responsable
- [x] F6-10 Valorar la tarea programada para pendientes con el programa cerrado: no se hace, complica y sorprende

## Fase 7 · Copias y restauración

- [x] F7-01 Instantánea, verificación y empaquetado
- [x] F7-02 Destinos, programación y conservación escalonada
- [x] F7-03 Hoja de recuperación, en dos ejemplares
- [x] F7-04 Restauración y número de instalación nuevo
- [~] F7-05 Conciliación con la AEAT, recorriendo 48 meses de fecha de operación, de lo nuevo y de lo que cambió después de la copia. Falta la AEAT real
- [x] F7-06 Facturas perdidas antes de enviarse, o rechazadas
- [x] F7-07 Exportación en formato abierto
- [~] F7-08 **Simulacro en dos equipos**. Hecho con otra carpeta y otro usuario; falta con dos ordenadores
- [x] F7-09 No aceptar destinos de copia sincronizados con una nube, y recordar la segunda copia fuera de casa

## Fase 8 · Correcciones

- [x] F8-01 Asistente «¿Qué ha pasado?»
- [~] F8-02 Rectificativa por diferencias. Falta la AEAT real
- [~] F8-03 Rectificativa por sustitución. Falta la AEAT real
- [~] F8-04 Anulación. Falta la AEAT real
- [~] F8-05 Subsanación. Falta la AEAT real
- [x] F8-06 Compensaciones automáticas
- [~] F8-07 Rectificar facturas del programa anterior: se traen de una en una. Falta la AEAT real

## Fase 9 · Cobros

- [x] F9-01 Registrar, anular y devolver, sin que una doble pulsación duplique
- [x] F9-02 Situación y vencidas
- [x] F9-03 Pendiente por cliente
- [x] F9-04 Aviso de efectivo

## Fase 10 · Correo

- [x] F10-01 Secretos protegidos por Windows
- [x] F10-02 Configuración guiada y prueba
- [~] F10-03 Envío, historial y casos dudosos. Falta con una cuenta de verdad
- [x] F10-04 Aceptación del cliente, y texto para pedírsela a un particular
- [x] F10-05 Abrir en el programa de correo del usuario

## Fase 11 · Presupuestos

- [x] F11-01 Editor, numeración y PDF
- [x] F11-02 Entrega, revisiones y decisión
- [x] F11-03 Conversión en factura

## Fase 12 · Inicio, informes y exportación

- [x] F12-01 Inicio
- [x] F12-02 Informes, con el juego de datos completo
- [x] F12-03 Excel y CSV
- [x] F12-04 Libro de facturas expedidas (`EXPEDIDAS_INGRESOS`)
- [ ] F12-05 Importación de prueba en el Pre303: hay que entrar con certificado. El validador público de la AEAT sí acepta el libro

## Fase 13 · Pruebas completas, seguridad e instalador

- [x] F13-01 PIN, bloqueo y recuperación
- [x] F13-02 Instalador, y número de instalación nuevo al reinstalar
- [x] F13-03 Actualización desde carpeta o archivo, con firma propia
- [x] F13-04 Guion para publicar una versión
- [x] F13-05 Ayuda y plantilla de protección de datos
- [x] F13-06 Informe para soporte sin datos personales
- [x] F13-07 Revisión de seguridad
- [~] F13-08 Repaso completo con el programa instalado: casos, juego de datos y flujos. El programa instalado se comprueba solo y emite con el teclado; el resto se prueba sin instalar
- [~] F13-09 Repetir el simulacro de restauración con el instalador definitivo. Hecho en el mismo equipo; falta en otro
- [~] F13-10 Corregir lo encontrado, y lista de fallos menores aceptada por el usuario: [abajo](#limitaciones-conocidas)

## Puerta de producción

- [ ] Todas las condiciones de [DEVELOPMENT_PLAN.md §4](DEVELOPMENT_PLAN.md#4-puerta-de-producción)

## Fase 14 · Piloto y versión 1.0

- [ ] F14-01 Importar el histórico (según D-09)
- [ ] F14-02 Pruebas con tres personas
- [ ] F14-03 Un trimestre de uso real
- [ ] F14-04 Versión 1.0

## Fase 15 · Factura electrónica entre empresas

- [ ] F15-01 Leer las especificaciones de la SPFE y confirmar que admite la conexión directa
- [ ] F15-02 Generar UBL según EN 16931 y validarlo
- [ ] F15-03 Enviar y consultar el estado
- [ ] F15-04 Distinguir a quién se envía electrónica y a quién PDF
- [ ] F15-05 Prueba en el entorno de la SPFE, con evidencias

## Fases 16 a 20 · El móvil

**Hechas de otra forma, y no se marcan aquí.** Se escribieron cuando la 1.0 aún se podía cambiar. Las sustituye el [plan del móvil](../movil/docs/PLAN.md), con sus propias casillas. Quedan como antecedente.

### Fase 16 · Diseño de la API y elección del servicio

- [ ] F16-01 Volver a comparar servicios, con precios, región y contrato de ese mes
- [ ] F16-02 Contrato OpenAPI, permisos y amenazas en `docs/API.md`
- [ ] F16-03 Experimento E7: tiempo de respuesta, coste real y alerta de gasto
- [ ] F16-04 Experimento E8: cifrado entre .NET y Android
- [ ] F16-05 Aprobación del servicio y del gasto por el usuario

### Fase 17 · API

- [ ] F17-01 Emparejar, credenciales y revocar
- [ ] F17-02 Publicar y leer, con número de versión
- [ ] F17-03 Dejar, recoger y contestar cobros, sin duplicar
- [ ] F17-04 PDF
- [ ] F17-05 Límites, registros sin datos personales y borrar todo
- [ ] F17-06 Guiones para crear, actualizar y borrar el servicio
- [ ] F17-07 Revisión de seguridad

### Fase 18 · Sincronización en el ordenador

- [ ] F18-01 Migración `NNN_movil.sql`
- [ ] F18-02 Preparar, cifrar y publicar lo que cambia
- [ ] F18-03 Recoger y aplicar cobros, con los casos M-01 a M-14
- [ ] F18-04 Pantallas: conectar, mi móvil y cobros por revisar
- [ ] F18-05 Restaurar una copia: recuperar los cobros del móvil, seguir la numeración de versiones y cambiar la clave si es otro equipo
- [ ] F18-06 Móvil simulado, y pruebas con cortes, repeticiones y desorden
- [ ] F18-07 Declaración responsable de la versión nueva

### Fase 19 · App de Android: consultar

- [ ] F19-01 Proyecto, versiones fijadas e integración continua
- [ ] F19-02 Emparejar, claves y apertura con huella o PIN
- [ ] F19-03 Descargar, guardar cifrado y ver sin conexión
- [ ] F19-04 Inicio, facturas, clientes y presupuestos
- [ ] F19-05 Ver y compartir el PDF original, con el aviso de aceptación
- [ ] F19-06 Accesibilidad y prueba en el Samsung

### Fase 20 · App de Android: cobros e instalación

- [ ] F20-01 Cobrada, cobro parcial, deshacer y aviso de efectivo
- [ ] F20-02 Envío sin conexión y estados del cobro
- [ ] F20-03 Los casos M-01 a M-14 con los dos aparatos reales
- [ ] F20-04 Instalar y actualizar por la vía elegida
- [ ] F20-05 Un mes de uso real

## Limitaciones conocidas

Ninguna afecta a los importes, la numeración, los registros ni las copias de lo que se emite.

- Con Outlook.com, Hotmail y Microsoft 365 no se envía desde el programa: se abre el correo habitual y el PDF se arrastra
- Una factura recuperada de Hacienda no trae sus líneas ni sus suplidos, porque Hacienda no los guarda: si llevaba alguno, lo pendiente de cobro sale de menos. El PDF se le puede añadir a mano
- Una factura recuperada no se puede volver a comunicar tal cual. Si Hacienda le puso un aviso, se dice al recuperarla, y se arregla con «Corregir»
- Si se empieza a mitad de año, los informes y el libro de ese año solo llevan lo hecho con FactuDesk. Lo anterior no se importa: hay que darle al asesor las dos listas
- No sigue la opción «Tamaño del texto» de Windows, solo la escala de pantalla
- Volver a ejecutar el instalador cuenta como reinstalar, y empieza otra cadena de registros. Actualizar desde dentro, no
- Windows avisa al instalar, porque el programa no lleva una firma comprada
- Los PDF de la carpeta Facturas no van cifrados: están para abrirlos

## Con fecha

- [ ] **20 de mayo de 2027:** alta del autónomo en Hoj@, si trabaja para particulares (fuera de este programa)
- [ ] **Durante 2027:** Google extiende a todo el mundo el registro de las apps instaladas fuera de su tienda. Afecta a la etapa 4
- [ ] **Principios de 2028:** empezar la fase 15, factura electrónica. Pasa por delante de las etapas 3 y 4
- [ ] **6 de octubre de 2028:** obligatorios VERI\*FACTU y la factura electrónica entre empresas, tanto **emitirla** (fase 15) como **recibirla** (fuera de este programa)
- [ ] **Antes de noviembre de 2028:** cambiar de versión de .NET (la 10 deja de tener soporte el 14-11-2028)
- [ ] **6 de octubre de 2029:** obligatorio para una persona física comunicar los **estados y pagos** de las facturas electrónicas recibidas (fuera de este programa)

## Ideas

Se apuntan aquí en lugar de hacerlas. Ninguna está aprobada.

- OAuth 2.0 para Outlook.com y Microsoft 365
- Tema oscuro
- Factura en otros idiomas
- Modo consulta para una inspección
- Recordatorios de pago
- Avisos en el móvil cuando vence una factura
- Letra más grande desde Configuración
- Una tarea de Windows que comunique lo pendiente con el programa cerrado

# Tareas y puntos abiertos

Actualizado el 23-12-2026. **No empezar ninguna tarea de desarrollo hasta que el usuario lo indique.**

Marcas: `[ ]` pendiente · `[x]` hecho **y comprobado** · `[~]` hecho, falta comprobar (decir qué).

## Ahora

- [x] Documentación escrita, revisada y subida al repositorio
- [x] Revisión del uso propio, y diseño previsto de la API, la sincronización y la app de Android
- [x] Confirmado quién es el productor; versión 1 exclusivamente local; plazos comprobados tras la convalidación
- [ ] **El usuario autoriza empezar la etapa 1, por la fase 0**

Las fases se agrupan en [cuatro etapas](DEVELOPMENT_PLAN.md#2-etapas-orden-y-dependencias): 1, escritorio (0 a 12) · 2, consolidación (13 y 14) · 3, API y sincronización (16 a 18) · 4, Android (19 y 20). La 15 va aparte, por fecha legal.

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
- [ ] D-10 Ordenador, control inteligente de aplicaciones, impresora y volumen → terminar la fase 0
- [ ] D-07 Certificado electrónico → terminar la fase 0
- [ ] D-04 Actividad y epígrafe del IAE, régimen fiscal, SII, año de inicio y si hay local → fase 2
- [ ] D-06 Tipos de cliente → fase 3
- [ ] D-09 Programa actual, histórico y fecha de cambio → fases 3 y 14
- [ ] D-05 ¿Tiques? → fase 5
- [ ] D-13 Asesor fiscal → fase 8 y puerta de producción
- [ ] D-08 Proveedor de correo → fase 10
- [ ] D-18 Servicio de la API, gasto máximo y titular de la cuenta → fase 16
- [ ] D-19 Modelo del Samsung, versión de Android y cómo se instala → fase 19

## Comprobaciones pendientes

Las dudas legales están explicadas, con quién las resuelve, en [LEGAL_REQUIREMENTS.md §12](LEGAL_REQUIREMENTS.md#12-dudas-abiertas-y-puntos-sin-verificar). Aquí, qué hay que hacer:

**Antes de la primera factura real**

- [ ] Reunión con el asesor (D-13): dudas 1 a 3 y 5
- [ ] Consulta a la AEAT: duda 4, la cadena al restaurar una copia
- [ ] En el entorno de pruebas: duda 8 en la fase 5, y dudas 6, 7 y 9 en la 6

**Sin prisa**

- [ ] Ver publicado en el BOE el acuerdo de convalidación del RDL 43/2026, votado el 22-12-2026. No cambia los plazos
- [ ] Dudas 10 a 12, en la misma consulta o reunión
- [ ] Duda 13, el encaje legal de la app del móvil → antes de la etapa 4
- [ ] Dudas 14 y 15, especificaciones de la SPFE → fase 15
- [ ] Requisitos de Google y Microsoft para OAuth 2.0 en correo → antes de abordarlo
- [ ] Precios, regiones y condiciones de los servicios para la API → fase 16

## Fase 0 · Preparación y pruebas técnicas

- [ ] F0-01 Estructura de la solución, versiones fijadas, archivo de bloqueo y reglas de estilo
- [ ] F0-02 Integración continua en Linux y Windows, con auditoría de vulnerabilidades y licencias
- [ ] F0-03 Descargar XSD, WSDL y PDF de la AEAT con fecha y suma de comprobación
- [ ] F0-04 Experimento E1: conexión con certificado no exportable
- [ ] F0-05 Experimento E2: cifrado, copia en caliente y apertura en otro equipo
- [ ] F0-06 Experimento E3: QR impreso y leído
- [ ] F0-07 Experimento E4: editor de líneas con teclado
- [ ] F0-08 Experimento E5: instalar, actualizar desde una carpeta y **arrancar en el ordenador del autónomo**
- [ ] F0-09 Experimento E6: arranque y memoria
- [ ] F0-10 `docs/EXPERIMENTS.md` con los resultados y confirmación de A-03, A-04, A-07 y A-10
- [ ] F0-11 Completar en `CLAUDE.md` las órdenes para compilar y probar

## Fase 1 · Dominio y base de datos

- [ ] F1-01 Dinero, porcentajes y redondeo
- [ ] F1-02 Cálculo de factura, con los casos C-01 a C-16
- [ ] F1-03 NIF, NIE, CIF y NIF-IVA
- [ ] F1-04 Migraciones y `001_inicial.sql`
- [ ] F1-05 Las 84 comprobaciones como pruebas automáticas
- [ ] F1-06 Clave de la base de datos, protección de Windows y clave de recuperación
- [ ] F1-07 Auditoría encadenada
- [ ] F1-08 Reloj sustituible
- [ ] F1-09 Prueba que vigila las capas: ni SQL en la interfaz, ni dependencias en el dominio

## Fase 2 · Aplicación base, asistente y ajustes

- [ ] F2-01 Tema, tipografía y componentes comunes
- [ ] F2-02 Navegación, avisos e instancia única
- [ ] F2-03 Mis datos, logotipo y texto al pie
- [ ] F2-04 Impuestos: preguntas, deducción de valores y fin del 7 %
- [ ] F2-05 Numeración y series del año nuevo
- [ ] F2-06 Formas de pago
- [ ] F2-07 Asistente inicial
- [ ] F2-08 Accesibilidad y escalado

## Fase 3 · Clientes y productos

- [ ] F3-01 Clientes: ficha, validación, duplicados y aceptación del correo
- [ ] F3-02 Búsqueda sin tildes
- [ ] F3-03 Archivar, bloquear y exportar datos de un cliente
- [ ] F3-04 Productos y servicios
- [ ] F3-05 Importar clientes (según D-09)

## Fase 4 · Borradores y vista previa

- [ ] F4-01 Elegir cliente, y editor con fecha, líneas y totales
- [ ] F4-02 Guardado automático, «Guardar borrador» y recuperación
- [ ] F4-03 Catálogo, precio con IVA incluido y operaciones
- [ ] F4-04 Casos especiales de IVA y más opciones
- [ ] F4-05 Plantilla PDF `A4-1` y marca de borrador
- [ ] F4-06 Vista previa
- [ ] F4-07 Duplicar y descartar
- [ ] F4-08 Primera prueba con dos personas

## Fase 5 · Emisión con registro fiscal

- [ ] F5-01 Huella, con los tres vectores oficiales
- [ ] F5-02 Registro de alta y validación contra el XSD
- [ ] F5-03 Encadenamiento
- [ ] F5-04 URL y código QR
- [ ] F5-05 `EmitirFactura` en una transacción
- [ ] F5-06 PDF definitivo, copia en una carpeta local que ninguna nube sincronice, y duplicado
- [ ] F5-07 Impresión a escala 100 %
- [ ] F5-08 Lista de facturas y búsqueda
- [ ] F5-09 Detalle e historial
- [ ] F5-10 Pruebas de cierre brusco y de 1.000 emisiones

## Fase 6 · Comunicación con la AEAT

- [ ] F6-01 Elegir, probar y vigilar el certificado
- [ ] F6-02 Cliente SOAP
- [ ] F6-03 Cola, control de flujo, reintentos e incidencia
- [ ] F6-04 Respuestas y mensajes comprensibles
- [ ] F6-05 Consulta de registros
- [ ] F6-06 Comprobar el NIF contra el censo
- [ ] F6-07 Servidor simulado para pruebas
- [ ] F6-08 **Prueba real en el entorno de la AEAT, con evidencias**
- [ ] F6-09 Pantalla de declaración responsable
- [ ] F6-10 Valorar la tarea programada para pendientes con el programa cerrado

## Fase 7 · Copias y restauración

- [ ] F7-01 Instantánea, verificación y empaquetado
- [ ] F7-02 Destinos, programación y conservación escalonada
- [ ] F7-03 Hoja de recuperación, en dos ejemplares
- [ ] F7-04 Restauración y número de instalación nuevo
- [ ] F7-05 Conciliación con la AEAT, recorriendo 48 meses de fecha de operación
- [ ] F7-06 Facturas perdidas antes de enviarse
- [ ] F7-07 Exportación en formato abierto
- [ ] F7-08 **Simulacro en dos equipos**
- [ ] F7-09 No aceptar destinos de copia sincronizados con una nube, y recordar la segunda copia fuera de casa

## Fase 8 · Correcciones

- [ ] F8-01 Asistente «¿Qué ha pasado?»
- [ ] F8-02 Rectificativa por diferencias
- [ ] F8-03 Rectificativa por sustitución
- [ ] F8-04 Anulación
- [ ] F8-05 Subsanación
- [ ] F8-06 Compensaciones automáticas
- [ ] F8-07 Rectificar facturas del programa anterior

## Fase 9 · Cobros

- [ ] F9-01 Registrar, anular y devolver, sin que una doble pulsación duplique
- [ ] F9-02 Situación y vencidas
- [ ] F9-03 Pendiente por cliente
- [ ] F9-04 Aviso de efectivo

## Fase 10 · Correo

- [ ] F10-01 Secretos protegidos por Windows
- [ ] F10-02 Configuración guiada y prueba
- [ ] F10-03 Envío, historial y casos dudosos
- [ ] F10-04 Aceptación del cliente, y texto para pedírsela a un particular
- [ ] F10-05 Abrir en el programa de correo del usuario

## Fase 11 · Presupuestos

- [ ] F11-01 Editor, numeración y PDF
- [ ] F11-02 Entrega, revisiones y decisión
- [ ] F11-03 Conversión en factura

## Fase 12 · Inicio, informes y exportación

- [ ] F12-01 Inicio
- [ ] F12-02 Informes, con el juego de datos completo
- [ ] F12-03 Excel y CSV
- [ ] F12-04 Libro de facturas expedidas (`EXPEDIDAS_INGRESOS`)
- [ ] F12-05 Importación de prueba en el Pre303

## Fase 13 · Pruebas completas, seguridad e instalador

- [ ] F13-01 PIN, bloqueo y recuperación
- [ ] F13-02 Instalador, y número de instalación nuevo al reinstalar
- [ ] F13-03 Actualización desde carpeta o archivo, con firma propia
- [ ] F13-04 Guion para publicar una versión
- [ ] F13-05 Ayuda y plantilla de protección de datos
- [ ] F13-06 Informe para soporte sin datos personales
- [ ] F13-07 Revisión de seguridad
- [ ] F13-08 Repaso completo con el programa instalado: casos, juego de datos y flujos
- [ ] F13-09 Repetir el simulacro de restauración con el instalador definitivo
- [ ] F13-10 Corregir lo encontrado, y lista de fallos menores aceptada por el usuario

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

## Fase 16 · Diseño de la API y elección del servicio

- [ ] F16-01 Volver a comparar servicios, con precios, región y contrato de ese mes
- [ ] F16-02 Contrato OpenAPI, permisos y amenazas en `docs/API.md`
- [ ] F16-03 Experimento E7: tiempo de respuesta, coste real y alerta de gasto
- [ ] F16-04 Experimento E8: cifrado entre .NET y Android
- [ ] F16-05 Aprobación del servicio y del gasto por el usuario

## Fase 17 · API

- [ ] F17-01 Emparejar, credenciales y revocar
- [ ] F17-02 Publicar y leer, con número de versión
- [ ] F17-03 Dejar, recoger y contestar cobros, sin duplicar
- [ ] F17-04 PDF
- [ ] F17-05 Límites, registros sin datos personales y borrar todo
- [ ] F17-06 Guiones para crear, actualizar y borrar el servicio
- [ ] F17-07 Revisión de seguridad

## Fase 18 · Sincronización en el ordenador

- [ ] F18-01 Migración `NNN_movil.sql`
- [ ] F18-02 Preparar, cifrar y publicar lo que cambia
- [ ] F18-03 Recoger y aplicar cobros, con los casos M-01 a M-14
- [ ] F18-04 Pantallas: conectar, mi móvil y cobros por revisar
- [ ] F18-05 Restaurar una copia: recuperar los cobros del móvil, seguir la numeración de versiones y cambiar la clave si es otro equipo
- [ ] F18-06 Móvil simulado, y pruebas con cortes, repeticiones y desorden
- [ ] F18-07 Declaración responsable de la versión nueva

## Fase 19 · App de Android: consultar

- [ ] F19-01 Proyecto, versiones fijadas e integración continua
- [ ] F19-02 Emparejar, claves y apertura con huella o PIN
- [ ] F19-03 Descargar, guardar cifrado y ver sin conexión
- [ ] F19-04 Inicio, facturas, clientes y presupuestos
- [ ] F19-05 Ver y compartir el PDF original, con el aviso de aceptación
- [ ] F19-06 Accesibilidad y prueba en el Samsung

## Fase 20 · App de Android: cobros e instalación

- [ ] F20-01 Cobrada, cobro parcial, deshacer y aviso de efectivo
- [ ] F20-02 Envío sin conexión y estados del cobro
- [ ] F20-03 Los casos M-01 a M-14 con los dos aparatos reales
- [ ] F20-04 Instalar y actualizar por la vía elegida
- [ ] F20-05 Un mes de uso real

## Con fecha

- [ ] **20 de mayo de 2027:** alta del autónomo en Hoj@, si trabaja para particulares (fuera de este programa)
- [ ] **Durante 2027:** Google extiende a todo el mundo el registro de las apps instaladas fuera de su tienda. Afecta a la etapa 4
- [ ] **Principios de 2028:** empezar la fase 15, factura electrónica. Pasa por delante de las etapas 3 y 4
- [ ] **6 de octubre de 2028:** obligatorios VERI\*FACTU y la factura electrónica con clientes empresa
- [ ] **Antes de noviembre de 2028:** cambiar de versión de .NET (la 10 deja de tener soporte el 14-11-2028)
- [ ] **6 de octubre de 2029:** comunicar el pago de las facturas electrónicas recibidas (fuera de este programa)

## Ideas

Se apuntan aquí en lugar de hacerlas. Ninguna está aprobada.

- OAuth 2.0 para Outlook.com y Microsoft 365
- Tema oscuro
- Factura en otros idiomas
- Modo consulta para una inspección
- Recordatorios de pago
- Avisos en el móvil cuando vence una factura
- Que la versión real solo emita con el NIF del productor: refuerza el uso propio aunque el código sea público

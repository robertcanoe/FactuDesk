# Tareas y puntos abiertos

Actualizado el 23-12-2026. **No empezar ninguna tarea de desarrollo hasta que el usuario lo indique.**

Marcas: `[ ]` pendiente · `[x]` hecho **y comprobado** · `[~]` hecho, falta comprobar (decir qué).

## Ahora

- [x] Documentación escrita, revisada y subida al repositorio
- [ ] **El usuario la revisa y aprueba el inicio de la fase 0**

## Decisiones

Detalle en [PROJECT_OVERVIEW.md §7](PROJECT_OVERVIEW.md#7-decisiones).

- [x] **D-01** Domicilio fiscal: Córdoba
- [x] **D-02** Uso propio, sin distribución
- [x] **D-03** C#, .NET 10, Avalonia y SQLite cifrada, para Windows
- [x] **D-11** Sin firma comprada; el instalador se entrega a mano
- [x] **D-12** FactuDesk, repositorio público, sin licencia
- [ ] D-10 Ordenador, control inteligente de aplicaciones, impresora y volumen → terminar la fase 0
- [ ] D-07 Certificado electrónico → terminar la fase 0
- [ ] D-04 Actividad, régimen fiscal, año de inicio y si hay local → fase 2
- [ ] D-06 Tipos de cliente → fase 3
- [ ] D-09 Programa actual, histórico y fecha de cambio → fases 3 y 14
- [ ] D-05 ¿Tiques? → fase 5
- [ ] D-14 Quién firma la declaración responsable → fase 6
- [ ] D-13 Asesor fiscal → fase 8 y puerta de producción
- [ ] D-08 Proveedor de correo → fase 10

## Comprobaciones pendientes

No se ha podido verificar o requiere a un tercero:

- [ ] Convalidación del RDL 43/2026 publicada en el BOE (la prensa la sitúa el 22-12-2026)
- [ ] Criterio `R1` o `R4` para errores de precio o cantidad → asesor
- [ ] Qué fecha asigna una rectificativa al trimestre de IVA → asesor
- [ ] Conservación exigible de borradores y presupuestos → asesor
- [ ] Cadena nueva al restaurar una copia → consulta a la AEAT
- [ ] Clave de régimen `01` en ventas con recargo de equivalencia, como en la factura electrónica → entorno de pruebas
- [ ] NIF correcto que no está en el censo: ¿se rechaza o se acepta con errores? → entorno de pruebas, fase 6
- [ ] Comprobación de NIF: ¿acepta el nombre delante de los apellidos? → fase 6
- [ ] Un certificado caducado permite seguir emitiendo con envío aplazado → consulta a la AEAT
- [ ] El QR de una rectificativa lleva importe negativo: ¿lo admite el servicio de la AEAT? → fase 5
- [ ] ¿Quién figura como productor si el autónomo no es quien programa? (D-14) → asesor
- [ ] ¿Hay normas propias de su sector? (D-04) → al saber la actividad
- [ ] Requisitos de Google y Microsoft para OAuth 2.0 en correo → antes de abordarlo
- [ ] Especificaciones de la SPFE en `preportal.aeat.es` → fase 15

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
- [ ] F1-05 Las 78 comprobaciones como pruebas automáticas
- [ ] F1-06 Clave de la base de datos, protección de Windows y clave de recuperación
- [ ] F1-07 Auditoría encadenada
- [ ] F1-08 Reloj sustituible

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
- [ ] F5-06 PDF definitivo, copia en Documentos y duplicado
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
- [ ] F7-03 Hoja de recuperación
- [ ] F7-04 Restauración y número de instalación nuevo
- [ ] F7-05 Conciliación con la AEAT, recorriendo 48 meses de fecha de operación
- [ ] F7-06 Facturas perdidas antes de enviarse
- [ ] F7-07 Exportación en formato abierto
- [ ] F7-08 **Simulacro en dos equipos**

## Fase 8 · Correcciones

- [ ] F8-01 Asistente «¿Qué ha pasado?»
- [ ] F8-02 Rectificativa por diferencias
- [ ] F8-03 Rectificativa por sustitución
- [ ] F8-04 Anulación
- [ ] F8-05 Subsanación
- [ ] F8-06 Compensaciones automáticas
- [ ] F8-07 Rectificar facturas del programa anterior

## Fase 9 · Cobros

- [ ] F9-01 Registrar, anular y devolver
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

## Fase 13 · Seguridad, instalación y actualizaciones

- [ ] F13-01 PIN, bloqueo y recuperación
- [ ] F13-02 Instalador, y número de instalación nuevo al reinstalar
- [ ] F13-03 Actualización desde carpeta o archivo, con firma propia
- [ ] F13-04 Guion para publicar una versión
- [ ] F13-05 Ayuda y plantilla de protección de datos
- [ ] F13-06 Informe para soporte sin datos personales
- [ ] F13-07 Revisión de seguridad

## Puerta de producción

- [ ] Las nueve condiciones de [DEVELOPMENT_PLAN.md §4](DEVELOPMENT_PLAN.md#4-puerta-de-producción)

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

## Con fecha

- [ ] **20 de mayo de 2027:** alta del autónomo en Hoj@, si trabaja para particulares (fuera de este programa)
- [ ] **Principios de 2028:** empezar la fase 15, factura electrónica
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

# Plan de desarrollo

Quince fases hasta la versión 1.0 (de la 0 a la 14) y una posterior con fecha legal. Cada una deja algo que se puede probar. Las tareas concretas están en
[TODO.md](TODO.md).

**Nada de esto está empezado.** El plan espera la aprobación del usuario y sus respuestas a las [decisiones pendientes](PROJECT_OVERVIEW.md#7-decisiones-pendientes).

## 1. Reglas para quien implemente

1. **Una fase cada vez, en orden.** No se pasa a la siguiente si falta un criterio de aceptación. Si uno no se puede comprobar (por ejemplo, porque falta un certificado), se
   dice y se deja abierto: **no se marca como hecho**.
2. **Leer antes** [LEGAL_REQUIREMENTS.md](LEGAL_REQUIREMENTS.md) y volver a comprobar los plazos y las versiones de los documentos de la AEAT. Si han cambiado, primero se actualiza la
   documentación.
3. **Nada de cumplimiento aparente.** Hasta la [puerta de producción](#4-puerta-de-producción), el programa no emite facturas reales, no pone la leyenda VERI\*FACTU y
   no incluye una declaración responsable.
4. **Pruebas junto al código.** En cálculo, numeración, registros y copias, la prueba se escribe **antes**.
5. **Sin dependencias nuevas** sin justificar por qué, su licencia y qué alternativa se descartó.
6. **Sin funciones no pedidas.** Las buenas ideas van a la sección «Ideas» de `TODO.md`.
7. **El repositorio es público.** El README avisa de que el programa está en desarrollo y no sirve para facturar, y no se publica ningún instalador antes de la puerta de producción.
   Ofrecer un programa sin adaptar está sancionado.
8. **Datos ficticios** en pruebas, ejemplos y capturas. Nunca NIF, certificados ni facturas reales en el repositorio.
9. Si la documentación y la realidad se contradicen, se corrige la documentación en el mismo cambio.

**Terminado significa:** criterios cumplidos y comprobados, pruebas en verde en Linux y Windows, sin avisos del compilador, textos en español revisados, documentación al día y una
captura de cada pantalla nueva.

## 2. Orden y dependencias

```mermaid
flowchart TD
    F0["0 · Preparación y<br/>pruebas técnicas"] --> F1["1 · Dominio y<br/>base de datos"]
    F1 --> F2["2 · Aplicación base,<br/>asistente y ajustes"]
    F2 --> F3["3 · Clientes y<br/>productos"]
    F3 --> F4["4 · Borradores y<br/>vista previa"]
    F4 --> F5["5 · Emisión con<br/>registro fiscal"]
    F5 --> F6["6 · Comunicación<br/>con la AEAT"]
    F6 --> F7["7 · Copias y<br/>restauración"]
    F6 --> F8["8 · Correcciones"]
    F5 --> F9["9 · Cobros"]
    F8 --> F9
    F5 --> F10["10 · Correo"]
    F4 --> F11["11 · Presupuestos"]
    F9 --> F12["12 · Inicio, informes<br/>y exportación"]
    F7 --> F13["13 · Seguridad, instalación<br/>y actualizaciones"]
    F10 --> F13
    F11 --> F13
    F12 --> F13
    F13 --> P{{"Puerta de<br/>producción"}}
    P --> F14["14 · Piloto y 1.0"]
    F14 --> F15["15 · Factura electrónica<br/>antes del 6-10-2028"]
```

**Por qué este orden.** Lo arriesgado va primero: si la fase 0 descubre que algo no funciona, se cambia de tecnología sin haber perdido nada. La parte fiscal va antes que lo vistoso porque
condiciona las tablas y el flujo de emisión. Las copias van antes que los informes porque sin ellas no se puede usar con datos reales.

| Hito | Tras la fase | Qué demuestra |
|---|---|---|
| H1 | 4 | Se crea un borrador y se ve en PDF. Primera opinión real sobre la interfaz |
| H2 | 6 | El entorno de pruebas de la AEAT acepta una factura |
| H3 | 7 | Se destruye el equipo y se recupera todo en otro |
| H4 | 14 | Versión 1.0 |

## 3. Fases

El tamaño es relativo (S, M, L, XL). No se dan plazos: dependen de quién lo haga y con cuánta dedicación.

---

### Fase 0 · Preparación y pruebas técnicas — M

**Objetivo.** Repositorio listo y dudas técnicas resueltas con experimentos desechables, no con suposiciones.

**Módulos.** Estructura de la solución, `global.json`, `Directory.Packages.props`, `.editorconfig`, integración continua, `recursos/aeat/`. Los experimentos van en `experimentos/` y se borran al terminar.

**Funcionalidades.** Ninguna para el usuario. Seis experimentos:

| N.º | Pregunta | Se acepta si… |
|---|---|---|
| E1 | ¿Conecta .NET con el entorno de pruebas de la AEAT usando un certificado del almacén de Windows con clave **no exportable**? | La AEAT responde a un envío, aunque sea con error de contenido |
| E2 | ¿Se cifra SQLite, se copia en caliente con la API de copia y se abre en **otro** equipo solo con la clave de recuperación? | `integrity_check` correcto y todas las filas iguales |
| E3 | ¿Sale el QR a 35 mm al imprimir, y lo lee un móvil? | Medido con regla en dos impresoras; el servicio de pruebas lo interpreta |
| E4 | ¿Es cómodo el editor de líneas en Avalonia, solo con teclado? | Diez líneas sin tocar el ratón, y capturas generadas en Linux |
| E5 | ¿Instala y actualiza Velopack sin permisos de administrador ni tocar los datos? | De 0.0.1 a 0.0.2 conservando la base de datos. La marca de instalación sobrevive a la actualización y no a la desinstalación |
| E6 | ¿Cabe todo en los objetivos de arranque y memoria? | Menos de 3 s y menos de 250 MB |

**Dependencias.** Decisiones D-01, D-02, D-03 y D-12. Un certificado electrónico real y un Windows 11 para E1, E3 y E5.

**Aceptación.** Informe breve de cada experimento con su resultado real. Decisión de interfaz confirmada o cambiada a WPF. La integración continua compila y prueba en Linux y Windows. Las especificaciones de la AEAT descargadas llevan fecha y suma de
comprobación.

**Pruebas.** Los propios experimentos.

---

### Fase 1 · Dominio y base de datos — L

**Objetivo.** El núcleo que no puede fallar, sin pantallas.

**Módulos.** `Dominio/Dinero`, `Dominio/Calculo`, `Dominio/Identificadores`, `Infraestructura/BaseDatos`, `Infraestructura/Migraciones/001_inicial.sql`, `Infraestructura/Auditoria`, `Infraestructura/Claves`.

**Funcionalidades.** Importes y redondeo. Cálculo completo de una factura. Validación de NIF, NIE, CIF y NIF-IVA. Migraciones. Apertura cifrada. Auditoría encadenada. Generación y uso de la clave de
recuperación.

**Dependencias.** Fase 0.

**Aceptación.**

- El ejemplo y los casos límite de [ARCHITECTURE.md §8](ARCHITECTURE.md#8-reglas-de-cálculo) dan exactamente esos céntimos.
- Las 78 comprobaciones de [DATABASE_DESIGN.md §9](DATABASE_DESIGN.md#9-comprobaciones-realizadas) son pruebas automáticas en verde, **con la base cifrada**.
- Un archivo cifrado no se abre sin clave y se abre en otro equipo con la clave de recuperación.
- Alterar una fila de `auditoria` por fuera se detecta.

**Pruebas.** Unitarias; de propiedades (con importes al azar, los totales siempre cuadran); migración desde vacío; proceso muerto a mitad de escritura.

---

### Fase 2 · Aplicación base, asistente y ajustes — L

**Objetivo.** Una aplicación que se abre, se configura y se entiende.

**Módulos.** `Escritorio/Arranque`, `Escritorio/Tema`, `Escritorio/Navegacion`, `Escritorio/Asistente`, `Escritorio/Configuracion`, `Aplicacion/Emisor`, `Aplicacion/Series`.

**Funcionalidades.** Barra lateral, tema, instancia única y avisos. Asistente inicial, salvo los pasos de Hacienda y copias, que se completan en las fases 6 y 7. Mis datos, logotipo, impuestos, numeración y formas de pago. Creación automática de las series del
año nuevo.

**Dependencias.** Fase 1.

**Aceptación.**

- Cerrar el asistente a mitad y volver continúa donde estaba.
- Indicar un territorio o un régimen de IVA no cubierto detiene el asistente con una explicación.
- Con inicio de actividad en 2026, el 1-1-2029 (reloj simulado) la retención propuesta pasa del 7 % al 15 %, y se avisa.
- Cambiar «Mis datos» crea una versión nueva y conserva la anterior.
- El 1 de enero (con el reloj simulado) aparecen las series del año sin intervención.
- Todo se maneja con teclado y se ve bien al 100, 150 y 200 %.

**Pruebas.** Interfaz sin pantalla con capturas; reloj simulado; revisión con el Narrador.

---

### Fase 3 · Clientes y productos — M

**Objetivo.** Fichas que después ahorran trabajo al facturar.

**Módulos.** `Aplicacion/Clientes`, `Aplicacion/Articulos`, sus repositorios y vistas.

**Funcionalidades.** Crear, editar, buscar, archivar y bloquear clientes. Validación del NIF al escribir y aviso de duplicados. Productos y servicios. Exportar los datos de un cliente. Importar clientes desde CSV o Excel (si D-09 lo requiere).

**Dependencias.** Fase 2.

**Aceptación.**

- Busca «garcia» y encuentra «García»; busca por parte del NIF.
- Con 5.000 clientes, los resultados salen en menos de 0,2 s.
- Un particular se crea sin retención; una empresa, según la configuración fiscal.
- Cambiar un precio no altera documentos anteriores.

**Pruebas.** Unitarias de búsqueda y NIF, interfaz, rendimiento con datos generados.

---

### Fase 4 · Borradores y vista previa — L

**Objetivo.** La pantalla más importante: escribir una factura rápido y sin dudas.

**Módulos.** `Aplicacion/Facturas/Borradores`, `Escritorio/Facturas/Editor`, `Infraestructura/Pdf`, `Escritorio/VistaPrevia`.

**Funcionalidades.** Editor completo, guardado automático, líneas desde el catálogo, precio con IVA incluido, descuentos, retención, casos especiales de IVA. Duplicar una factura anterior. Descartar y recuperar. PDF de borrador con marca de agua. Avisos de plazo de pago y de expedición.

**Dependencias.** Fase 3.

**Aceptación.**

- Cerrar el programa a mitad de una factura no pierde nada escrito hace más de dos segundos.
- Diez líneas con teclado, sin ratón.
- Pantalla y PDF muestran siempre los mismos importes.
- Un precio de 100,00 € con IVA incluido avisa de que el total será 99,99 €.
- El borrador no lleva número ni QR y dice «sin validez fiscal».
- Duplicar copia el contenido, **no** el número, las fechas ni los cobros.
- **Dos personas ajenas al proyecto** rellenan una factura sin ayuda. Se corrige lo que falle antes de seguir.

**Pruebas.** Interfaz, contenido del PDF, cierre brusco, primera prueba con usuarios.

---

### Fase 5 · Emisión con registro fiscal — XL

**Objetivo.** Convertir un borrador en una factura definitiva, inalterable y con su registro encadenado. Aún sin enviarlo.

**Módulos.** `Aplicacion/Facturas/EmitirFactura`, `Fiscal.Verifactu/{Registros,Huella,Cadena,Qr,Esquemas}`, `Infraestructura/Impresion`, `Escritorio/Facturas/{Emision,Detalle,Lista}`.

**Funcionalidades.** Emisión en una transacción. Numeración. Registro de alta en XML, huella y encadenamiento. QR y leyenda. PDF definitivo guardado y copiado en Documentos. Impresión. Listado con búsqueda, filtros y orden. Detalle con historial. Duplicado.

**Dependencias.** Fase 4.

**Aceptación.**

- Los **tres vectores de huella de la AEAT** coinciden.
- Todos los XML generados son válidos contra los XSD vigentes. Se prueban IVA único y múltiple, exención, inversión del sujeto pasivo, UE, exportación, recargo y retención.
- 1.000 emisiones seguidas: numeración sin huecos y cadena correcta.
- **Matar el proceso en cualquier punto** deja todo como antes o la factura completa. Nunca a medias.
- El QR del PDF se lee y contiene la URL correcta. Mide 35 mm ± 1 mm, arriba, con sus dos textos.
- El PDF contiene todo lo de la [lista de control legal](LEGAL_REQUIREMENTS.md#8-contenido-obligatorio-de-la-factura).
- `v_incoherencia` está vacía.
- La compilación de pruebas usa la URL de pruebas y muestra su banda.

**Pruebas.** Fiscales, resistencia, lectura del QR, impresión real en papel, rendimiento con 10.000 facturas.

---

### Fase 6 · Comunicación con la AEAT — XL

**Objetivo.** Que el envío funcione solo y que los fallos se entiendan.

**Módulos.** `Fiscal.Verifactu/{ClienteAeat,Remision,Respuestas,Certificados,Declaracion}`, `Escritorio/Hacienda`, paso de Hacienda del asistente.

**Funcionalidades.** Elección y prueba del certificado, avisos de caducidad. Envío automático con control de flujo, cola, reintentos e incidencia. Interpretación de respuestas. Consulta. Comprobación del NIF contra el censo. Estado en la barra lateral. Pantalla de declaración responsable, vacía hasta la puerta de producción.

**Dependencias.** Fase 5. Certificado real y acceso al entorno de pruebas.

**Aceptación.**

- **Una factura real de prueba queda aceptada** en el entorno de pruebas y se localiza escaneando su QR. Se guarda la evidencia.
- También se prueban allí: con errores, rechazada, duplicada, anulación, subsanación y venta con recargo.
- Sin red se emiten cinco facturas; al volver, se envían en orden y con `Incidencia = S`.
- Se respeta el tiempo de espera que indica la AEAT.
- Nunca pasa más de una hora entre reintentos, y siempre se ve cuántas faltan.
- Un certificado caducado no impide emitir, y se avisa.
- Un cliente con NIF correcto pero ausente del censo queda comunicado, con la [subsanación prevista](LEGAL_REQUIREMENTS.md#67-subsanar-y-anular-combinaciones-válidas).
- Ningún envío bloquea la pantalla.

**Pruebas.** Servidor simulado con todas las respuestas; entorno de pruebas real, **manual y documentado**; cortes de red.

---

### Fase 7 · Copias y restauración — L

**Objetivo.** Que romper el ordenador no sea una tragedia.

**Módulos.** `Infraestructura/Copias`, `Aplicacion/Copias/{HacerCopia,Restaurar,Conciliar}`, `Escritorio/Copias`, paso de copias del asistente.

**Funcionalidades.** Copia automática y manual, varios destinos, verificación, conservación escalonada, avisos. Hoja de recuperación. Restauración con conciliación y número de instalación nuevo. Exportación en formato abierto.

**Dependencias.** Fase 6, porque la conciliación consulta a la AEAT.

**Aceptación.**

- **Simulacro completo:** emitir 20 facturas, copiar, emitir 3 más (una de ellas por un trabajo de dos meses antes, y otra rectificativa de una venta del año anterior), borrar todo y restaurar **en otro equipo** solo con la copia y la
  hoja. Aparecen las 23, la siguiente lleva el número correcto y la AEAT de pruebas acepta la cadena nueva.
- Una factura emitida sin conexión y perdida antes de enviarse se detecta y se recupera con su PDF.
- Sin conexión, no permite emitir hasta confirmar los últimos números.
- Una copia alterada en un solo byte se rechaza.
- USB retirado a mitad, disco lleno y carpeta de red caída: aviso claro y ninguna copia anterior dañada.
- Las copias antiguas se borran según la norma, y nunca la última verificada ni archivos ajenos.

**Pruebas.** Automáticas de cada fallo y el simulacro, manual, en dos equipos.

---

### Fase 8 · Correcciones — L

**Objetivo.** Corregir bien sin saber de facturación.

**Módulos.** `Aplicacion/Correcciones`, `Escritorio/Corregir`, ampliación del módulo fiscal.

**Funcionalidades.** Asistente «¿Qué ha pasado?». Rectificativas por diferencias y por sustitución. Anulación. Subsanación tras rechazo. Compensaciones automáticas. Rectificar facturas del programa anterior.

**Dependencias.** Fase 6.

**Aceptación.**

- Cada fila de la [tabla de correcciones](LEGAL_REQUIREMENTS.md#7-cómo-corregir-una-factura-emitida) genera el documento y el registro previstos, aceptados por la AEAT de pruebas.
- Se cumplen los importes de la [tabla de compensaciones](DATABASE_DESIGN.md#82-cobros-cuando-hay-rectificativas).
- No se puede anular una factura cobrada o enviada: se explica y se ofrece rectificar.
- No se puede rectificar por más de lo facturado.
- El asesor ha confirmado el criterio `R1`/`R4`.

**Pruebas.** Fiscales con todos los casos, interfaz, entorno de la AEAT.

---

### Fase 9 · Cobros — M

**Objetivo.** Saber quién debe dinero, de un vistazo.

**Módulos.** `Aplicacion/Cobros`, `Escritorio/Cobros`, filtros de la lista y la ficha de cliente.

**Funcionalidades.** Registrar, anular y devolver. Cobros parciales. Vencidas. Pendiente por cliente. Aviso de efectivo.

**Dependencias.** Fases 5 y 8.

**Aceptación.** Registrar un cobro completo cuesta dos clics desde la lista. «Vencida» cambia sola al pasar el día. La suma de pendientes por cliente coincide con el total general. No se cobra más de lo pendiente sin confirmarlo. Un cobro anulado deja rastro.

**Pruebas.** Unitarias con reloj simulado, interfaz.

---

### Fase 10 · Correo — M

**Objetivo.** Enviar la factura sin salir del programa, o con el correo de siempre.

**Módulos.** `Infraestructura/Correo`, `Infraestructura/Secretos`, `Escritorio/Correo`.

**Funcionalidades.** Configuración guiada por proveedor con prueba. Envío con PDF y plantilla. Historial. Vía alternativa con el programa de correo del usuario.

**Dependencias.** Fase 5. Decisión D-08.

**Aceptación.**

- La contraseña no aparece en la base de datos, las copias ni los registros de error (se comprueba buscándola).
- Se niega a enviar sin TLS o con un certificado no válido.
- Un corte tras enviar el mensaje no provoca un segundo envío automático.
- El adjunto es idéntico, byte a byte, al PDF original.
- Sin configurar nada en el programa, la vía alternativa abre el correo habitual del usuario con el mensaje preparado y enseña el PDF para adjuntarlo.

**Pruebas.** Servidor SMTP local, y una cuenta real por cada proveedor que se anuncie como compatible.

---

### Fase 11 · Presupuestos — M

**Objetivo.** Del presupuesto a la factura sin volver a escribir.

**Módulos.** `Aplicacion/Presupuestos`, `Escritorio/Presupuestos`, plantilla PDF.

**Funcionalidades.** Crear, entregar, revisar, aceptar, rechazar, caducar, convertir, enviar e imprimir.

**Dependencias.** Fase 4. El envío por correo, de la 10.

**Aceptación.** El PDF dice «Presupuesto», no lleva QR y no puede confundirse con una factura. Cada revisión entregada se conserva. Al convertir se aplica el IVA vigente ese día y se avisa si ha cambiado. No se factura dos veces. Los enlaces funcionan en ambos sentidos.

**Pruebas.** Unitarias, interfaz, contenido del PDF.

---

### Fase 12 · Inicio, informes y exportación — M

**Objetivo.** Respuestas claras para el autónomo y datos útiles para su asesor.

**Módulos.** `Aplicacion/Informes`, `Infraestructura/Excel`, `Escritorio/{Inicio,Informes}`.

**Funcionalidades.** Inicio completo. Informes de ventas, clientes, IVA, retenciones y cobros, por mes, trimestre y año. Excel y CSV. Libro de facturas expedidas en el formato de la AEAT.

**Dependencias.** Fase 9.

**Aceptación.**

- Con un juego de datos calculado a mano, cada cifra coincide al céntimo, incluidas rectificativas, anuladas y sustituidas.
- El libro exportado **se importa sin errores** en el servicio de la AEAT (Pre303), comprobado con un caso real de prueba.
- El CSV se abre bien en Excel en español: separador, tildes y decimales.
- Cada informe dice qué incluye y qué no.

**Pruebas.** Unitarias con datos de referencia, importación manual en la AEAT, revisión del asesor.

---

### Fase 13 · Seguridad, instalación y actualizaciones — L

**Objetivo.** Un programa que se puede entregar.

**Módulos.** `Escritorio/Bloqueo`, `Infraestructura/Actualizaciones`, empaquetado, ayuda, `Fiscal.Verifactu/Declaracion`.

**Funcionalidades.** PIN o contraseña, bloqueo automático y recuperación. Instalador. Actualizaciones con copia previa. Firma, según D-11. Ayuda integrada. Informe para soporte. Plantilla del registro de tratamiento de datos.

**Dependencias.** Fases 7, 10, 11 y 12.

**Aceptación.**

- Instala en un Windows 11 limpio y sin permisos de administrador.
- Desinstalar no borra datos, y reinstalar los encuentra, con un número de instalación nuevo. Actualizar conserva el número.
- Actualizar desde la versión anterior conserva todo; si la migración falla, se vuelve a la copia.
- Se rechaza una actualización manipulada o firmada por otro.
- Una compilación de publicación **falla** si faltan los datos del productor.
- El informe para soporte no contiene datos personales.
- Revisión de seguridad hecha, sin problemas graves abiertos.

**Pruebas.** Máquinas virtuales limpias, actualización encadenada de tres versiones, revisión manual de [ARCHITECTURE.md §13](ARCHITECTURE.md#13-seguridad).

---

### Fase 14 · Piloto y versión 1.0 — M

**Objetivo.** Comprobar con la realidad.

**Funcionalidades.** Ninguna nueva. Importación del histórico, si D-09 lo pide.

**Dependencias.** Puerta de producción superada.

**Aceptación.** Pruebas de [UX_UI_PLAN.md §11](UX_UI_PLAN.md#11-cómo-se-comprueba) con tres personas. Un trimestre de uso real, contrastado con el asesor al presentar los impuestos. Ningún fallo abierto que afecte a importes, numeración, registros o copias. Un simulacro de restauración hecho por el propio
usuario.

---

### Fase 15 · Factura electrónica entre empresas — XL

**Objetivo.** Cumplir la obligación que empieza el **6 de octubre de 2028**. Conviene **empezarla a principios de 2028**, y no antes de que la AEAT cierre las especificaciones.

**Módulos.** `Fiscal.FacturaElectronica/{Ubl,Spfe}`, ampliación de la emisión y del detalle.

**Funcionalidades.** Generar la factura en UBL según EN 16931, con los datos que falten (categorías de IVA y tipo de retención). Enviarla a la solución pública con el certificado. Consultar si el cliente la acepta y la paga. Distinguir a quién se le manda electrónica y a quién PDF.

**Dependencias.** Fase 14. Especificaciones de la SPFE y confirmación de que un programa de escritorio puede conectarse directamente.

**Aceptación.** Se definirá entonces. Como mínimo: aceptación en el entorno de pruebas de la SPFE, y que ninguna factura a una empresa española salga solo en PDF desde esa fecha.

**Plan B:** si la conexión directa no fuera posible, exportar la factura para subirla al formulario gratuito de la AEAT, o integrarse con una plataforma privada.

## 4. Puerta de producción

Antes de emitir **la primera factura real**, todas:

- [ ] Fases 0 a 13 terminadas
- [ ] Plazos y especificaciones de la AEAT comprobados de nuevo ese mismo mes
- [ ] Evidencias de la aceptación en el entorno de pruebas de la AEAT
- [ ] Un asesor fiscal ha revisado `LEGAL_REQUIREMENTS.md`, el PDF de una factura y una rectificativa
- [ ] Declaración responsable completa, con los datos reales del productor, **suscrita por esa persona**
- [ ] Simulacro de restauración superado en otro equipo
- [ ] Certificado del autónomo instalado y probado en producción
- [ ] Copia automática funcionando en un disco distinto, y hoja de recuperación impresa y guardada
- [ ] Numeración inicial acordada: última factura del programa anterior y fecha de cambio

Hasta entonces, el autónomo sigue facturando con su programa actual. No es buena idea cambiar de programa a mitad de trimestre.

## 5. Mantenimiento después de la 1.0

| Cuándo | Qué |
|---|---|
| Cada versión | Nueva declaración responsable; revisar plazos y documentos de la AEAT; probar la actualización desde las dos anteriores |
| Cada mes | Vulnerabilidades en dependencias; [página de la AEAT](https://sede.agenciatributaria.gob.es/Sede/iva/sistemas-informaticos-facturacion-verifactu.html) y FAQ de desarrolladores |
| Cada diciembre | Tipos de IVA y retención del año siguiente; formato del libro registro |
| Antes de noviembre de 2028 | Pasar a la siguiente versión LTS de .NET |

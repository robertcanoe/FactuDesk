# FactuDesk — Visión general

**Estado: análisis y diseño terminados. No hay código.** Pendiente de la aprobación del usuario y de sus respuestas a las [decisiones pendientes](#7-decisiones-pendientes).
Fecha: 23 de diciembre de 2026.

## 1. Qué es

Un programa de escritorio para Windows con el que un autónomo en España hace sus facturas y presupuestos, los imprime o envía, y sabe quién le debe dinero. Pretende ser una
alternativa a Eurowin mucho más sencilla y agradable, para alguien sin conocimientos de informática ni de contabilidad.

**No es** un ERP ni un programa de contabilidad: no lleva gastos, almacén, nóminas ni presenta impuestos.

**Medida del éxito:** abrir el programa, elegir un cliente, hacer la factura, enviarla y encontrarla después, en menos de un minuto y sin dudas.

**Hacienda ya ofrece una [aplicación gratuita](https://sede.agenciatributaria.gob.es/Sede/ayuda/consultas-informaticas/presentacion-declaraciones-ayuda-tecnica/aplicacion-gratuita-verifactu-aeat.html)**
para facturar con VERI\*FACTU, sin límite de facturas y con clientes, productos y PDF. Conviene saberlo antes de empezar. Este proyecto tiene sentido por lo que la ayuda de esa
aplicación no menciona o excluye: trabajar sin conexión, presupuestos, control de cobros, envío por correo, informes, copias propias y un lenguaje sin claves fiscales. Además, la de
Hacienda sirve de **salida de emergencia**: si un día este programa falla, se puede facturar allí con otra serie.

## 2. En una página

| Tema | Conclusión | Detalle |
|---|---|---|
| **Ley** | El programa debe cumplir el reglamento de sistemas de facturación. Se hará en la modalidad **VERI\*FACTU**: cada factura se comunica sola a la Agencia Tributaria | [LEGAL_REQUIREMENTS](LEGAL_REQUIREMENTS.md) |
| **Plazos** | El autónomo tiene hasta el **6-10-2028**. Quien **distribuye** el programa, no: desde el **29-7-2025** solo puede ofrecerlo ya adaptado | [Calendario](LEGAL_REQUIREMENTS.md#2-calendario) |
| **Factura electrónica** | Un PDF no lo es. Desde el 6-10-2028, a clientes empresa habrá que enviarles un formato estructurado por la vía oficial | [§4.5](LEGAL_REQUIREMENTS.md#45-factura-electrónica-entre-empresas-ley-182022-rd-2382026-y-orden-hac10282026) |
| **Tecnología** | C# con .NET 10, interfaz Avalonia y base de datos SQLite local cifrada. Funciona sin internet | [ARCHITECTURE](ARCHITECTURE.md) |
| **Datos** | Una factura emitida no se puede borrar ni cambiar: lo impide la propia base de datos. Diseño **ejecutado y probado** | [DATABASE_DESIGN](DATABASE_DESIGN.md) |
| **Interfaz** | Siete secciones, lenguaje corriente, y el programa propone todo lo que puede deducir | [UX_UI_PLAN](UX_UI_PLAN.md) |
| **Plan** | 15 fases hasta la 1.0. Lo arriesgado, primero. No se emiten facturas reales hasta superar una lista de control | [DEVELOPMENT_PLAN](DEVELOPMENT_PLAN.md) |

## 3. Alcance de la versión 1

**Incluye:** facturas completas, presupuestos, clientes, productos y servicios, cobros, correcciones, VERI\*FACTU, PDF e impresión, correo, copias de seguridad, informes, exportación y bloqueo con PIN.

**No incluye, a propósito:**

| Fuera de la versión 1 | Motivo |
|---|---|
| Factura electrónica estructurada | No es obligatoria hasta octubre de 2028 y faltan especificaciones. Tiene fase propia, la 15, y fecha límite |
| Tiques (facturas simplificadas) | No se pedían. Se incorporan si hacen falta (D-05) |
| País Vasco y Navarra | Otra normativa: sería otro módulo fiscal |
| Canarias, Ceuta y Melilla | El modelo lo admite; faltan los tipos y las pruebas |
| Regímenes especiales de IVA (criterio de caja, bienes usados, agencias de viajes, agricultura…) y alquiler de locales | Cambian claves, menciones o el propio cálculo. Se añade el que haga falta (D-04) |
| Varios usuarios, varios equipos, móvil, bancos, recurrentes, recordatorios | El encargo los deja para después. Queda [preparado](ARCHITECTURE.md#16-preparado-para-el-futuro) lo que no cuesta nada |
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
| 13 · Configuración | Imprescindible | [Interfaz §5.1 y §5.13](UX_UI_PLAN.md#513-configuración) | 2 | |
| 14 · Informes | Necesario | [Interfaz §5.12](UX_UI_PLAN.md#512-informes) | 12 | Se añade el libro registro en el formato de la AEAT |
| 15 · Seguridad | Imprescindible | [Arquitectura §13](ARCHITECTURE.md#13-seguridad) | 1, 13 | El cifrado no puede poner en riesgo la recuperación: contradicción 7 |
| 16 · Legal | **Imprescindible** | [Requisitos legales](LEGAL_REQUIREMENTS.md) | 5, 6, 8 | Condiciona el orden de todo el proyecto |
| 17 · Interfaz | Imprescindible | [Plan de interfaz](UX_UI_PLAN.md) | 2 y siguientes | Menú recomendado, sin cambios |
| 18 · Futuro | Aplazable | [Arquitectura §16](ARCHITECTURE.md#16-preparado-para-el-futuro) | 15 | Salvo la factura electrónica, que tiene fecha |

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
| 12 | **Actualizaciones sencillas** | Cada versión necesita su declaración responsable | Pocas versiones y bien agrupadas |
| 13 | Proteger la base de datos | Hacienda puede exigir acceso | Exportación de todos los datos fiscales en formato abierto |
| 14 | Convertir el presupuesto en factura «sin volver a introducir los datos» | El IVA aplicable es el del día en que se hace el trabajo | Se copia todo y se avisa si el tipo ha cambiado |
| 15 | «Facturación total del año» | No dice si es con IVA o sin IVA, ni si cuenta lo no cobrado | Facturado: sin IVA. Pendiente y cobrado: lo que paga el cliente. Se explica en la propia pantalla |
| 16 | Copias en red o en OneDrive | Si la base de datos **trabaja** desde ahí, se puede corromper | Los datos viven en el equipo. A la red y a OneDrive solo van copias terminadas y PDF |

## 6. Lo que faltaba en el encargo

No estaba pedido y hace falta:

1. **Certificado electrónico** del autónomo. Sin él no se puede emitir.
2. **Declaración responsable** en cada versión, suscrita por una persona concreta, aunque el programa sea para uso propio.
3. **Código QR y leyenda VERI\*FACTU** en cada factura.
4. **Asistente inicial** que traduce la situación fiscal a preguntas normales.
5. **Hoja de recuperación** impresa.
6. **Conciliación con la AEAT** después de restaurar.
7. **Libro registro en formato de la AEAT**: sirve para pasar los datos a los modelos de IVA e IRPF sin teclearlos.
8. **Continuar la numeración** del programa anterior y, si se quiere, importar el histórico.
9. **Aviso de pagos en efectivo** de 1.000 € o más, que están prohibidos y se sancionan.

## 7. Decisiones pendientes

Las cuatro primeras **bloquean el comienzo**. Para las demás hay una propuesta que se aplicará si no se dice otra cosa.

| ID | Pregunta | Propuesta | Bloquea |
|---|---|---|---|
| **D-01** | ¿En qué provincia tiene el autónomo su domicilio fiscal? | Territorio común | **Todo.** En País Vasco o Navarra, el diseño cambia |
| **D-02** | ¿Es solo para uso propio, o se dará o venderá a otras personas? | — (hay que saberlo) | **Responsabilidad legal**, firma y licencias |
| **D-03** | ¿Avalonia o WPF para la interfaz? | **Avalonia**: se puede probar en cualquier entorno. WPF si todo el desarrollo va a hacerse en Windows | Fase 0 |
| **D-12** | Repositorio creado: **FactuDesk**, **público** (decidido el 23-12-2026). Falta: licencia y datos del productor | Sin licencia pública, de momento: se puede leer, pero no reutilizar | Fase 0 |
| D-04 | Actividad: ¿profesional o empresarial? ¿Módulos? ¿Régimen especial de IVA? ¿En qué año empezó? | Profesional, estimación directa, IVA general | Fase 2 |
| D-05 | ¿Necesita hacer tiques a clientes que no dan su NIF? | No | Fase 5 |
| D-06 | ¿Clientes: empresas, particulares, Administración, extranjeros? | Empresas y particulares de España | Fases 3 y 4 |
| D-07 | ¿Tiene certificado electrónico instalado en su ordenador? | Obtener el de la FNMT | Fases 0 y 6 |
| D-08 | ¿Qué correo usa? | Gmail o dominio propio | Fase 10 |
| D-09 | ¿Con qué factura ahora? ¿Hay que traer clientes o facturas antiguas? ¿Fecha de cambio? | Importar solo clientes; cambiar un 1 de enero | Fases 3 y 14 |
| D-10 | ¿Windows 11? ¿Un solo ordenador? ¿Cuántas facturas al año? | Windows 11, un equipo, menos de 1.000 | Fase 0 |
| D-11 | Si se distribuye: ¿Microsoft Store o certificado propio (150–300 $/año)? | Decidir en la fase 13. Sin firma si es para uso propio | Fase 13 |
| D-13 | ¿Qué asesor fiscal revisará la parte legal? | Imprescindible antes de la primera factura real | Puerta de producción |

## 8. Riesgos principales

| Riesgo | Por qué importa | Respuesta |
|---|---|---|
| **Distribuir un programa no adaptado** | Multa de 150.000 € por ejercicio | No se entrega nada antes de la [puerta de producción](DEVELOPMENT_PLAN.md#4-puerta-de-producción) |
| **La normativa vuelve a cambiar** | Tres cambios de plazo en veinte meses | Módulo fiscal separado; revisar en cada versión |
| **Restaurar mal una copia** | Facturas con números repetidos | Conciliación obligatoria y límites en la base de datos |
| **Perder la clave de recuperación** | Copias ilegibles | Comprobación al crearla, reimpresión y exportación abierta |
| **Que el usuario no haga copias** | Años de facturas perdidos | Automáticas, verificadas y con aviso persistente |
| **La interfaz no resulta tan fácil como parece** | Es la razón de ser del proyecto | Pruebas con personas reales en las fases 4 y 14 |
| **Todo depende de una persona** | El programa debe durar años | Documentación, pruebas y formatos abiertos |

Lista completa en [ARCHITECTURE.md §18](ARCHITECTURE.md#18-riesgos-técnicos).

## 9. Documentación

Orden de lectura para quien vaya a implementar:

1. Este documento.
2. [LEGAL_REQUIREMENTS.md](LEGAL_REQUIREMENTS.md): qué obliga la ley y la especificación VERI\*FACTU.
3. [ARCHITECTURE.md](ARCHITECTURE.md): tecnología, módulos, seguridad y copias.
4. [DATABASE_DESIGN.md](DATABASE_DESIGN.md): SQL completo y probado.
5. [UX_UI_PLAN.md](UX_UI_PLAN.md): pantallas, textos y flujos.
6. [DEVELOPMENT_PLAN.md](DEVELOPMENT_PLAN.md): fases y criterios de aceptación.
7. [TODO.md](TODO.md): tareas y puntos abiertos.

**Qué se ha comprobado y qué no.** La normativa se ha leído en el BOE y la AEAT. Se han ejecutado el SQL, los cálculos, las huellas oficiales y la validación de un registro contra el esquema de la AEAT. **No** se ha probado nada contra los
servidores de la AEAT, ni la interfaz, ni la impresión, ni el cifrado: eso es la fase 0. Las dudas legales están [enumeradas](LEGAL_REQUIREMENTS.md#12-dudas-abiertas-y-puntos-sin-verificar).

## 10. Glosario

| Término | Significado |
|---|---|
| **AEAT** | Agencia Estatal de Administración Tributaria, «Hacienda» |
| **Base imponible** | Importe sin IVA |
| **Devengo** | Momento en que se debe el IVA: normalmente, cuando se hace el trabajo |
| **EN 16931 / UBL** | Modelo europeo de factura electrónica, y uno de sus formatos |
| **Encadenamiento** | Cada registro incluye la huella del anterior, y así se nota si falta o cambia uno |
| **Huella (*hash*)** | Resumen de 64 caracteres que cambia si cambia cualquier dato |
| **Rectificativa** | Factura que corrige a otra |
| **Registro de facturación** | Resumen de la factura, en XML, que se comunica a la AEAT |
| **Retención de IRPF** | Parte que el cliente empresa no paga al autónomo, sino a Hacienda en su nombre |
| **SIF** | Sistema informático de facturación: este programa |
| **SPFE** | Solución pública de facturación electrónica, de la AEAT |
| **Suplido** | Gasto pagado en nombre del cliente, que se le repercute sin IVA |
| **VERI\*FACTU** | Modalidad en la que las facturas se comunican a la AEAT al emitirlas |

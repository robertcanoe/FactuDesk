# Plan de desarrollo

**Cuatro etapas**, divididas en fases que dejan algo que se puede probar. Las etapas 1 y 2 llevan a la versión 1.0, exclusivamente local: sin servidores, nube ni costes recurrentes. La 3 y la 4, la API y la app de Android, son
**independientes**: van después y no condicionan a las primeras. Las tareas sueltas, con su casilla, están en [TODO.md](TODO.md).

**Las etapas 1 y 2 están hechas**, salvo lo que solo puede comprobar el usuario. Falta la [puerta de producción](#4-puerta-de-producción) y la fase 14. La versión 1.0.2 está congelada desde el 25-12-2026. Las etapas 3 y 4 también están hechas, en `movil/` y sin cambiar el escritorio, con [su propio plan](../movil/docs/PLAN.md): lo que aquí se dice de las fases 16 a 20 queda como antecedente.

## 1. Cómo se trabaja

### El ciclo de cada fase

1. **Visto bueno** del usuario para empezarla.
2. **Leer** lo que dice «Leer antes» y comprobar que están tomadas las [decisiones](PROJECT_OVERVIEW.md#7-decisiones) que necesita.
3. **Escribir las pruebas** de los criterios de aceptación, y después el código.
4. **Comprobar** cada criterio, uno a uno. Si alguno no se puede comprobar (falta un certificado, por ejemplo), se dice y se queda abierto: **no se marca como hecho**.
5. **Actualizar** la documentación y `TODO.md` en el mismo cambio.
6. **Parar y enseñar** qué hay, con capturas, el resultado de las pruebas y lo que falta. La siguiente fase no empieza sin otro visto bueno.

### Reglas

1. **Una fase cada vez, en orden.** Y ninguna etapa empieza sin el visto bueno del usuario.
2. **Nada provisional.** No se entrega algo «para que funcione de momento» y rehacerlo después. Si una pieza no está lista, esa opción no aparece en pantalla.
3. **Nada de cumplimiento aparente.** Hasta la [puerta de producción](#4-puerta-de-producción), el programa no emite facturas reales, no pone la leyenda VERI\*FACTU y
   no incluye una declaración responsable.
4. **Comprobar la ley al empezar:** plazos y versiones de los documentos de la AEAT. Si han cambiado, primero se actualiza [LEGAL_REQUIREMENTS.md](LEGAL_REQUIREMENTS.md).
5. **Sin dependencias nuevas** sin justificar por qué, su licencia y qué alternativa se descartó.
6. **Sin funciones no pedidas.** Las buenas ideas van a la sección «Ideas» de `TODO.md`. **Tampoco nada del móvil «por si acaso»**: en las etapas 1 y 2 solo se cumplen las [seis reglas](ARCHITECTURE.md#163-qué-cumple-ya-la-versión-1) que lo hacen posible.
7. **El repositorio es público.** El README avisa de que está en desarrollo y de que es de uso propio. No se publican instaladores ([por qué](LEGAL_REQUIREMENTS.md#5-este-caso-córdoba-y-uso-propio)).
8. **Datos ficticios** en pruebas, ejemplos y capturas. Nunca NIF, certificados, contraseñas ni facturas reales, tampoco dentro de una captura, de una respuesta de la AEAT o de una consulta a una IA.
9. Si la documentación y la realidad se contradicen, se corrige la documentación en el mismo cambio.

**Terminado significa:** criterios cumplidos y comprobados, pruebas en verde en Linux y Windows, sin avisos del compilador, textos en español revisados, documentación al día y una
captura de cada pantalla nueva.

### Dónde se prueba cada cosa

| Lugar | Qué se prueba allí | Fases |
|---|---|---|
| Linux | Cálculo, base de datos, registros, PDF e interfaz sin pantalla, con capturas. La API | Todas |
| Windows en la integración continua | Lo mismo, más instalación y protección de claves | De la 0 a la 15, y la 18 |
| **Un ordenador real con Windows 11** | Certificado, impresora, instalación, bloqueo de programas sin firma y correo | 0, 5, 6, 7, 10, 13 y 14 |
| **Entorno de pruebas de la AEAT**, con un certificado real | Envío, corrección y consulta | 0, 6, 7 y 8 |
| **El servicio elegido en la nube** | Coste, tiempos, permisos y borrado | 16, 17 y 18 |
| **El móvil Samsung del autónomo** | Cifrado, huella, instalación y uso sin conexión | 16, 19 y 20 |

## 2. Etapas, orden y dependencias

Las cuatro grandes fases del encargo se llaman aquí **etapas**, para no confundirlas con los pasos numerados del 0 al 20, que son las **fases**.

| Etapa | Qué se consigue | Fases | Coste mensual |
|---|---|---|---|
| **1 · Aplicación de escritorio** | Clientes, productos y servicios (3), facturas y PDF (4 y 5), impresión y registro fiscal (5), comunicación con Hacienda (6), copias (7), correcciones (8), cobros (9), correo (10), presupuestos (11) e informes (12) | 0 a 12 | 0 € |
| **2 · Consolidación** | Pruebas completas, corrección de errores, seguridad, restauración e instalador (13); validación real y **versión 1.0** (14) | 13, [puerta de producción](#4-puerta-de-producción) y 14 | 0 € |
| **3 · API y sincronización** | Diseño y elección del servicio (16), API con autenticación y permisos (17), sincronización y conflictos en el ordenador (18) | 16 a 18 | [Según el servicio](ARCHITECTURE.md#167-dónde-vivirá-la-api-alternativas-y-costes) (D-18) |
| **4 · Aplicación Android** | Consulta rápida y PDF (19), cobros e instalación en el Samsung (20) | 19 y 20 | 0 €. Quizá 25 $ una sola vez, para instalarla (D-19) |
| Aparte: **obligación con fecha** | Factura electrónica entre empresas | 15 | 0 € |

- **La versión 1.0 no espera a las etapas 3 y 4.** Se pueden retrasar, o no hacerse nunca, y el programa queda completo.
- **La fase 15 no pertenece a ninguna etapa:** la manda el calendario legal. Desde enero de 2028 pasa por delante de cualquier otra.

```mermaid
flowchart TD
    subgraph E1["ETAPA 1 · Aplicación de escritorio"]
        direction TB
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
    end
    subgraph E2["ETAPA 2 · Consolidación"]
        F13["13 · Pruebas completas,<br/>seguridad e instalador"] --> P{{"Puerta de<br/>producción"}}
        P --> F14["14 · Piloto y<br/>versión 1.0"]
    end
    E1 --> E2
    E2 --> F15["15 · Factura electrónica<br/>antes del 6-10-2028"]
    subgraph E3["ETAPA 3 · API y sincronización"]
        F16["16 · Diseño de la API<br/>y elección del servicio"] --> F17["17 · API"]
        F17 --> F18["18 · Sincronización<br/>en el ordenador"]
    end
    E2 --> E3
    subgraph E4["ETAPA 4 · Aplicación Android"]
        F19["19 · Consultar"] --> F20["20 · Cobros e<br/>instalación"]
    end
    E3 --> E4
```

**Por qué este orden.** Lo arriesgado va primero: si la fase 0 descubre que algo no funciona, se cambia de tecnología sin haber perdido nada. La parte fiscal va antes que lo vistoso porque
condiciona las tablas y el flujo de emisión. Las copias van antes que los informes porque sin ellas no se puede usar con datos reales.

| Hito | Tras la fase | Qué demuestra |
|---|---|---|
| H1 | 4 | Se elige un cliente, se crea un borrador y se ve en PDF. Primera opinión real sobre la interfaz |
| H2 | 6 | El entorno de pruebas de la AEAT acepta una factura |
| H3 | 7 | Se destruye el equipo y se recupera todo en otro |
| H4 | 14 | Versión 1.0 |
| H5 | 18 | Un móvil simulado consulta y cobra con el ordenador apagado, y todo cuadra al encenderlo |
| H6 | 20 | La app, en el Samsung y en uso |

### Situación a 25-12-2026

«Hecha» quiere decir que cumple sus criterios de aceptación con pruebas que se repiten en cada cambio, en Windows y Linux. La última columna dice qué criterio **no** se ha podido comprobar, y por qué.

| Fase | Situación | Qué falta |
|---|---|---|
| 0 · Pruebas técnicas | Hecha, menos el experimento E1 | Hablar con la AEAT: hace falta un certificado. Medir el QR en papel. Arrancar en el ordenador del autónomo. [Resultados](EXPERIMENTS.md) |
| 1 · Dominio y base de datos | Hecha | |
| 2 · Aplicación base, asistente y ajustes | Hecha | |
| 3 · Clientes y productos | Hecha | |
| 4 · Borradores y vista previa | Hecha | Que dos personas ajenas al proyecto rellenen una factura sin ayuda |
| 5 · Emisión con registro fiscal | Hecha | Comprobar en un Windows con OneDrive instalado que se rechazan sus carpetas. Se ha probado en Windows con una carpeta registrada de la misma forma, sin OneDrive |
| 6 · Comunicación con la AEAT | Programada y probada contra una **imitación** | **La AEAT de verdad:** ni una factura aceptada, ni el QR cotejado. Es lo más importante que queda |
| 7 · Copias y restauración | Hecha | Repetir el simulacro con dos ordenadores de verdad y la AEAT |
| 8 · Correcciones | Programada y probada contra la imitación | La AEAT de verdad, y que el asesor confirme `R1` o `R4` |
| 9 · Cobros | Hecha | |
| 10 · Correo | Hecha, contra un servidor de prueba con cifrado | Una cuenta de Gmail y otra de un dominio propio |
| 11 · Presupuestos | Hecha | |
| 12 · Inicio, informes y exportación | Hecha. El validador de la AEAT acepta el libro | Importarlo en el Pre303: hay que entrar con certificado |
| 13 · Pruebas completas, seguridad e instalador | Hecha en los Windows de la integración continua, también con una cuenta sin permisos de administrador | El ordenador del autónomo |
| 14 · Piloto y versión 1.0 | Sin empezar | Es de quien lo usa: tres personas, y un trimestre de facturas reales |
| 15 · Factura electrónica | Sin empezar | Obligatoria entre empresas desde el 6-10-2028 |
| 16 a 20 · API y app | Hechas en `movil/`, con otro plan | Falta verlas en el ordenador y en el móvil del usuario ([ESTADO](ESTADO.md)) |

---

## 3. Fases

El tamaño es relativo (S, M, L, XL). No se dan plazos: dependen de quién lo haga y con cuánta dedicación.

Los requisitos `L-xx` son los de la [matriz legal](LEGAL_REQUIREMENTS.md#10-matriz-de-requisitos), y los casos `C-xx`, los de [TEST_CASES.md](TEST_CASES.md). En «Archivos», las rutas parten de `src/FactuDesk.`
salvo que empiecen por otra carpeta. Las listas orientan: si al programar aparece una división mejor, se usa y se corrige aquí.

---

### Fase 0 · Preparación y pruebas técnicas — M

**Objetivo.** Repositorio listo y dudas técnicas resueltas con experimentos desechables, no con suposiciones.

**Leer antes.** [ARCHITECTURE.md](ARCHITECTURE.md) §3, §4, §6 y §14.

**Archivos.**

```text
FactuDesk.slnx                         Solución
global.json                            Versión exacta del SDK de .NET 10
Directory.Build.props                  Nulos comprobados, avisos como errores, analizadores
Directory.Packages.props               Versiones de todos los paquetes, en un solo sitio, con archivo de bloqueo
.editorconfig · .gitattributes · .gitignore
.github/workflows/ci.yml               Compilar, probar, formato y auditoría, en Linux y Windows
src/FactuDesk.{Dominio,Aplicacion,Fiscal.Verifactu,Infraestructura,Escritorio}/
tests/FactuDesk.{Dominio,Aplicacion,Fiscal,Infraestructura,Escritorio}.Pruebas/
recursos/aeat/                         XSD y WSDL oficiales, y FUENTES.md con dirección, fecha y SHA-256, también de los PDF
experimentos/E1 … E6/                  Desechables: se borran al cerrar la fase
docs/EXPERIMENTS.md                    Resultado real de cada experimento
```

**Funcionalidades.** Ninguna para el usuario. Seis experimentos:

| N.º | Pregunta | Cómo | Se acepta si… | Dónde |
|---|---|---|---|---|
| E1 | ¿Conecta .NET con el entorno de pruebas de la AEAT usando un certificado del almacén de Windows con clave **no exportable**? | Programa de consola que envía el [registro de ejemplo](ARCHITECTURE.md#registro-de-alta-de-ejemplo) con el certificado elegido | La AEAT responde, aunque sea con error de contenido | PC con certificado |
| E2 | ¿Se cifra SQLite, se copia en caliente con la API de copia y se abre en **otro** equipo solo con la clave de recuperación? | Crear la base del diseño, cifrarla, copiarla mientras otro hilo escribe y abrirla en otra máquina | `integrity_check` correcto, todas las filas iguales, y sin clave no se abre | Linux y Windows |
| E3 | ¿Sale el QR a 35 mm al imprimir, y lo lee un móvil? | Imprimir un PDF de prueba al 100 % en dos impresoras | Medido con regla: 35 ± 1 mm. El servicio de pruebas lo interpreta | PC con impresora |
| E4 | ¿Es cómodo el editor de líneas en Avalonia, solo con teclado? | Prototipo de la tabla de líneas con sugerencias | Diez líneas sin tocar el ratón, y capturas generadas en Linux | Linux |
| E5 | ¿Instala y actualiza Velopack sin permisos de administrador ni tocar los datos? ¿**Deja Windows ejecutar un programa sin firmar**? | Versiones 0.0.1 y 0.0.2 desde una carpeta. En el ordenador del autónomo, mirar el control inteligente de aplicaciones | Conserva los datos. La marca de instalación sobrevive a la actualización y no a la desinstalación. El programa arranca en el ordenador real | Windows y PC real |
| E6 | ¿Cabe todo en los objetivos de arranque y memoria? | Ventana vacía con todas las bibliotecas cargadas | Menos de 3 s y menos de 250 MB | Windows |

**Dependencias.** Para empezar, solo la aprobación. Para **terminar**, D-07 (certificado) y D-10 (ordenador con Windows 11 e impresora). E2, E4, E6 y la preparación no los necesitan.

**Aceptación.**

- `docs/EXPERIMENTS.md` recoge cada experimento con su resultado real, también si sale mal.
- Avalonia, el cifrado y la instalación quedan confirmados, o cambiados con su motivo.
- La integración continua compila y prueba en Linux y Windows, y falla ante un aviso, un formato incorrecto o una vulnerabilidad conocida.
- Las especificaciones de la AEAT descargadas llevan fecha y suma de comprobación.
- `experimentos/` ya no está en el repositorio.

**Pruebas.** Los propios experimentos.

---

### Fase 1 · Dominio y base de datos — L

**Objetivo.** El núcleo que no puede fallar, sin pantallas.

**Leer antes.** [DATABASE_DESIGN.md](DATABASE_DESIGN.md) entero, [ARCHITECTURE.md §8](ARCHITECTURE.md#8-reglas-de-cálculo) y [§12.3](ARCHITECTURE.md#123-la-clave-de-recuperación), y [TEST_CASES.md](TEST_CASES.md) §1 y §3.

**Requisitos legales.** L-09, L-15, L-16, L-17, L-21.

**Archivos.**

```text
Dominio/Dinero/                        Importe.cs, Porcentaje.cs, Redondeo.cs
Dominio/Calculo/                       CalculadoraFactura.cs, LineaCalculo.cs, ResultadoCalculo.cs
Dominio/Identificadores/               Nif.cs, NifIva.cs
Dominio/Tiempo/                        IReloj.cs
Aplicacion/Contratos/                  IUnidadDeTrabajo.cs, IProteccionSecretos.cs
Infraestructura/BaseDatos/             ConexionBaseDatos.cs, UnidadDeTrabajo.cs, Migrador.cs
Infraestructura/Migraciones/           001_inicial.sql, copiado de DATABASE_DESIGN.md
Infraestructura/Claves/                ClaveBaseDatos.cs, ClaveRecuperacion.cs, ProteccionWindows.cs
Infraestructura/Auditoria/             RegistroAuditoria.cs
```

**Funcionalidades.** Importes y redondeo. Cálculo completo de una factura. Validación de NIF, NIE, CIF y NIF-IVA. Migraciones. Apertura cifrada. Auditoría encadenada. Generación y uso de la clave de
recuperación.

**Dependencias.** Fase 0.

**Aceptación.**

- Los casos C-01 a C-16 dan exactamente esos céntimos, y la tabla de NIF, ese resultado.
- Las 84 comprobaciones de [DATABASE_DESIGN.md §9](DATABASE_DESIGN.md#9-comprobaciones-realizadas), salvo las 5 de la ampliación para el móvil, son pruebas automáticas en verde, **con la base cifrada**.
- Un archivo cifrado no se abre sin clave y se abre en otro equipo con la clave de recuperación.
- Alterar una fila de `auditoria` por fuera se detecta.
- El programa se niega a abrir una base más nueva que él o con una migración modificada.
- Una prueba falla si la interfaz usa SQL o si el dominio depende de otra biblioteca del proyecto.

**Pruebas.** Unitarias; de propiedades (con importes al azar, los totales siempre cuadran); migración desde vacío; proceso muerto a mitad de escritura.

---

### Fase 2 · Aplicación base, asistente y ajustes — L

**Objetivo.** Una aplicación que se abre, se configura y se entiende.

**Leer antes.** [UX_UI_PLAN.md](UX_UI_PLAN.md) §1 a §4, §5.1 y §5.13. [LEGAL_REQUIREMENTS.md](LEGAL_REQUIREMENTS.md) §4.7, §4.8 y §4.15.

**Requisitos legales.** L-02, L-28, L-29.

**Archivos.**

```text
Escritorio/Arranque/                   Program.cs, App.axaml, Composicion.cs, InstanciaUnica.cs
Escritorio/Tema/                       Colores.axaml, Tipografia.axaml, Controles.axaml
Escritorio/Comun/                      Aviso, EtiquetaEstado, CampoImporte, CampoFecha, CampoNif, PanelLateral, EstadoVacio
Escritorio/Navegacion/                 VentanaPrincipal.axaml, BarraLateral.axaml, Navegador.cs
Escritorio/Asistente/                  Asistente, un archivo por paso, RespuestasFiscales.cs
Escritorio/Configuracion/              MisDatos, Impuestos, Numeracion, FormasDePago
Aplicacion/Emisor/                     GuardarDatosEmisor.cs, PerfilFiscal.cs, TextoAlPie.cs
Aplicacion/Series/                     GuardarSerie.cs, CrearSeriesDelAnio.cs
```

**Funcionalidades.** Barra lateral, tema, instancia única y avisos. Asistente inicial, salvo los pasos de Hacienda y copias, que se completan en las fases 6 y 7. Mis datos, logotipo, texto al pie, impuestos, numeración y formas de pago. Creación automática de las series del
año nuevo.

**Dependencias.** Fase 1. Decisión D-04 (actividad, régimen de IVA y si hay local).

**Aceptación.**

- Cerrar el asistente a mitad y volver continúa donde estaba.
- Indicar un territorio o un régimen de IVA no cubierto detiene el asistente con una explicación.
- Con inicio de actividad en 2026, el 1-1-2029 (reloj simulado) la retención propuesta pasa del 7 % al 15 %, y se avisa.
- Sin local abierto al público, el texto al pie incluye la información sobre hojas de quejas.
- Cambiar «Mis datos» crea una versión nueva y conserva la anterior.
- El 1 de enero (con el reloj simulado) aparecen las series del año sin intervención.
- Todo se maneja con teclado y se ve bien al 100, 150 y 200 %.

**Pruebas.** Interfaz sin pantalla con capturas; reloj simulado; revisión con el Narrador.

---

### Fase 3 · Clientes y productos — M

**Objetivo.** Fichas que después ahorran trabajo al facturar.

**Leer antes.** [UX_UI_PLAN.md](UX_UI_PLAN.md) §5.9 y §5.11. [DATABASE_DESIGN.md §4.2](DATABASE_DESIGN.md#42-fichas).

**Requisitos legales.** L-27.

**Archivos.**

```text
Dominio/Clientes/                      Cliente.cs, TipoCliente.cs
Dominio/Texto/                         Normalizador.cs: minúsculas y sin tildes, para buscar
Aplicacion/Clientes/                   GuardarCliente, BuscarClientes, ArchivarCliente, BloquearCliente, ExportarDatosDeCliente
Aplicacion/Articulos/                  GuardarArticulo, BuscarArticulos
Infraestructura/BaseDatos/             RepositorioClientes.cs, RepositorioArticulos.cs
Escritorio/Clientes/                   ListaClientes, FichaCliente, FormularioCliente
Escritorio/Articulos/                  ListaArticulos, FormularioArticulo
```

**Funcionalidades.** Crear, editar, buscar, archivar y bloquear clientes. Validación del NIF al escribir y aviso de duplicados. Fecha de aceptación del correo. Productos y servicios. Exportar los datos de un cliente. Importar clientes desde CSV o Excel (si D-09 lo requiere).

**Dependencias.** Fase 2. Decisiones D-06 y D-09.

**Aceptación.**

- Busca «garcia» y encuentra «García»; busca por parte del NIF.
- Con 5.000 clientes, los resultados salen en menos de 0,2 s.
- Un particular se crea sin retención; una empresa y una comunidad de propietarios, según la configuración fiscal.
- Cambiar un precio no altera documentos anteriores.
- Un cliente con facturas no se puede eliminar, y se explica por qué.

**Pruebas.** Unitarias de búsqueda y NIF, interfaz, rendimiento con datos generados.

---

### Fase 4 · Borradores y vista previa — L

**Objetivo.** La pantalla más importante: elegir cliente y escribir una factura rápido y sin dudas.

**Leer antes.** [UX_UI_PLAN.md](UX_UI_PLAN.md) §5.4, §5.5, §6 y §10. [ARCHITECTURE.md §10](ARCHITECTURE.md#10-pdf-e-impresión).

**Requisitos legales.** L-03, L-20, L-23.

**Archivos.**

```text
Dominio/Facturas/                      Factura.cs, LineaFactura.cs, EstadoFactura.cs, ReglasEmision.cs
Aplicacion/Facturas/                   GuardarBorrador, DescartarBorrador, DuplicarComoBorrador, VistaPrevia
Infraestructura/BaseDatos/             RepositorioFacturas.cs
Infraestructura/Pdf/                   PlantillaA41.cs, GeneradorPdf.cs, VisorPaginas.cs, Fuentes/
Escritorio/Facturas/Editor/            ElegirCliente, EditorFactura, LineasFactura, Totales, MasOpciones
Escritorio/Facturas/Previa/            VistaPrevia, ComprobacionesPrevias
```

**Funcionalidades.** Elegir cliente entre los últimos o crearlo. Editor completo, guardado automático y botón «Guardar borrador», líneas desde el catálogo, precio con IVA incluido, descuentos, retención, casos especiales de IVA. Duplicar una factura anterior. Descartar y recuperar. PDF de borrador con marca de agua. Avisos de plazo de pago y de expedición.

**Dependencias.** Fase 3.

**Aceptación.**

- Cerrar el programa a mitad de una factura no pierde nada escrito hace más de dos segundos.
- «Guardar borrador» y volver al día siguiente deja la factura igual.
- Diez líneas con teclado, sin ratón.
- Pantalla y PDF muestran siempre los mismos importes, con los casos C-01 a C-16.
- El caso C-05 avisa de que el total será 99,99 €.
- El borrador no lleva número ni QR y dice «sin validez fiscal».
- Duplicar copia el contenido, **no** el número, las fechas ni los cobros.
- **Dos personas ajenas al proyecto** rellenan una factura sin ayuda. Se corrige lo que falle antes de seguir.

**Pruebas.** Interfaz, contenido del PDF, cierre brusco, primera prueba con usuarios.

---

### Fase 5 · Emisión con registro fiscal — XL

**Objetivo.** Convertir un borrador en una factura definitiva, inalterable y con su registro encadenado. Aún sin enviarlo.

**Leer antes.** [LEGAL_REQUIREMENTS.md](LEGAL_REQUIREMENTS.md) §6.1 a §6.4, §6.8 y §8. [ARCHITECTURE.md](ARCHITECTURE.md) §7 y §9. [DATABASE_DESIGN.md §8.1](DATABASE_DESIGN.md#81-emitir).

**Requisitos legales.** L-01, L-03, L-04, L-05, L-06, L-09, L-13, L-14, L-17, L-28, L-29.

**Archivos.**

```text
Fiscal.Verifactu/Entorno.cs            Direcciones de la AEAT y datos del productor, leídos al compilar de un archivo que git ignora
Fiscal.Verifactu/Registros/            RegistroAlta.cs, GeneradorRegistros.cs, EscritorXml.cs
Fiscal.Verifactu/Huella/               CalculadoraHuella.cs
Fiscal.Verifactu/Cadena/               Cadena.cs, NumeroInstalacion.cs
Fiscal.Verifactu/Qr/                   UrlQr.cs
Fiscal.Verifactu/Esquemas/             ValidadorXsd.cs, con los XSD de recursos/aeat incrustados
Aplicacion/Facturas/                   EmitirFactura.cs, GenerarDuplicado.cs, ListarFacturas.cs, DetalleFactura.cs
Infraestructura/Pdf/                   CodigoQr.cs, MarcaDuplicado.cs
Infraestructura/Impresion/             ImpresoraWindows.cs
Infraestructura/Archivos/              CopiaEnCarpeta.cs, CarpetaLocal.cs: detecta si una nube la sincroniza
Escritorio/Facturas/                   Emitida, ListaFacturas, DetalleFactura
```

**Funcionalidades.** Emisión en una transacción. Numeración. Registro de alta en XML, huella y encadenamiento. QR y leyenda. PDF definitivo guardado y copiado en la carpeta de facturas. Impresión. Listado con búsqueda, filtros y orden. Detalle con historial. Duplicado.

**Dependencias.** Fase 4. Decisión D-05 (tiques).

**Aceptación.**

- Los **tres vectores de huella de la AEAT** coinciden, y el XML de C-02 es idéntico al de [ARCHITECTURE.md §9](ARCHITECTURE.md#registro-de-alta-de-ejemplo).
- Todos los XML generados son válidos contra los XSD vigentes: los de C-01 a C-16, y un cliente con `&` y tildes en el nombre.
- 1.000 emisiones seguidas: numeración sin huecos y cadena correcta.
- **Matar el proceso en cualquier punto** deja todo como antes o la factura completa. Nunca a medias.
- El QR del PDF se lee y contiene la URL correcta. Mide 35 mm ± 1 mm, arriba, con sus dos textos.
- El PDF contiene todo lo de la [lista de control legal](LEGAL_REQUIREMENTS.md#8-contenido-obligatorio-de-la-factura), incluido el texto al pie.
- `v_incoherencia` está vacía.
- La carpeta de los PDF no admite una ubicación sincronizada con OneDrive u otra nube. Se comprueba en un Windows con OneDrive activado.
- La compilación de pruebas usa la URL de pruebas, muestra su banda y no abre datos reales.

**Pruebas.** Fiscales, resistencia, lectura del QR, impresión real en papel, rendimiento con 10.000 facturas.

---

### Fase 6 · Comunicación con la AEAT — XL

**Objetivo.** Que el envío funcione solo y que los fallos se entiendan.

**Leer antes.** [LEGAL_REQUIREMENTS.md](LEGAL_REQUIREMENTS.md) §6.5 a §6.10 y §9. [UX_UI_PLAN.md §7](UX_UI_PLAN.md#7-mensajes-de-problemas).

**Requisitos legales.** L-07, L-08, L-11, L-19.

**Archivos.**

```text
Fiscal.Verifactu/Envio/                ClienteAeat.cs, SobreSoap.cs, RemisionPendiente.cs, ControlDeFlujo.cs
Fiscal.Verifactu/Respuestas/           LectorRespuesta.cs, ErroresAeat.cs: cada código, con su texto comprensible
Fiscal.Verifactu/Consulta/             ConsultaRegistros.cs
Fiscal.Verifactu/Censo/                ComprobadorNif.cs
Fiscal.Verifactu/Declaracion/          DeclaracionResponsable.cs
Infraestructura/Certificados/          CertificadosWindows.cs
Infraestructura/SegundoPlano/          ServicioEnvios.cs
Escritorio/Hacienda/                   ElegirCertificado, EstadoEnvios, DetalleRechazo, Declaracion
tests/…/ServidorAeatSimulado/          Todas las respuestas posibles, sin red
docs/evidencias/                       Respuestas del entorno de pruebas, con NIF y nombres tapados
```

**Funcionalidades.** Elección y prueba del certificado, avisos de caducidad. Envío automático con control de flujo, cola, reintentos e incidencia. Interpretación de respuestas. Consulta. Comprobación del NIF contra el censo. Estado en la barra lateral. Pantalla de declaración responsable, vacía hasta la puerta de producción.

**Dependencias.** Fase 5. Certificado real (D-07). Los datos del productor son los del propio autónomo (D-14).

**Aceptación.**

- **Una factura de prueba queda aceptada** en el entorno de pruebas y se localiza escaneando su QR. Se guarda la evidencia.
- También se prueban allí: con errores, rechazada, duplicada, anulación, subsanación y venta con recargo.
- Sin red se emiten cinco facturas; al volver, se envían en orden y con `Incidencia = S`.
- Se respeta el tiempo de espera que indica la AEAT.
- Nunca pasa más de una hora entre reintentos, y siempre se ve cuántas faltan.
- Sin un certificado instalado y en vigor, la edición real no emite, y dice por qué. La de pruebas sí, y avisa.
- Un cliente con NIF correcto pero ausente del censo queda comunicado, con la [subsanación prevista](LEGAL_REQUIREMENTS.md#67-subsanar-y-anular-combinaciones-válidas).
- Ningún envío bloquea la pantalla.

**Pruebas.** Servidor simulado con todas las respuestas; entorno de pruebas real, **manual y documentado**; cortes de red.

---

### Fase 7 · Copias y restauración — L

**Objetivo.** Que romper el ordenador no sea una tragedia.

**Leer antes.** [ARCHITECTURE.md §12](ARCHITECTURE.md#12-copias-de-seguridad) entero y [DATABASE_DESIGN.md §8.4](DATABASE_DESIGN.md#84-restaurar-una-copia). [UX_UI_PLAN.md §5.15](UX_UI_PLAN.md#515-copias-y-recuperación).

**Requisitos legales.** L-12, L-15.

**Archivos.**

```text
Aplicacion/Copias/                     HacerCopia.cs, VerificarCopia.cs, RestaurarCopia.cs, ConciliarConAeat.cs, ExportarTodo.cs, PoliticaConservacion.cs
Infraestructura/Copias/                InstantaneaSqlite.cs, PaqueteCopia.cs, DestinoCarpeta.cs
Infraestructura/Pdf/                   HojaRecuperacion.cs
Infraestructura/SegundoPlano/          ServicioCopias.cs
Escritorio/Copias/                     Copias, Restaurar, Conciliacion, PasoCopiasAsistente
```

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
- La exportación abierta se entiende sin el programa: PDF, Excel y XML.
- No ofrece ni acepta ningún destino sincronizado con una nube, y explica por qué.
- Se imprimen dos hojas de recuperación, que recuerdan tener una fuera de casa y dos USB que se turnan.

**Pruebas.** Automáticas de cada fallo y el simulacro, manual, en dos equipos.

---

### Fase 8 · Correcciones — L

**Objetivo.** Corregir bien sin saber de facturación.

**Leer antes.** [LEGAL_REQUIREMENTS.md §7](LEGAL_REQUIREMENTS.md#7-cómo-corregir-una-factura-emitida) y §6.7. [DATABASE_DESIGN.md §8.2](DATABASE_DESIGN.md#82-cobros-cuando-hay-rectificativas). [UX_UI_PLAN.md §5.8](UX_UI_PLAN.md#58-corregir-una-factura).

**Requisitos legales.** L-02, L-10.

**Archivos.**

```text
Dominio/Correcciones/                  TipoCorreccion.cs, DecisorCorreccion.cs: de «¿qué ha pasado?» a la clave legal
Aplicacion/Correcciones/               CorregirFactura.cs, AnularFactura.cs, Subsanar.cs, Compensar.cs
Fiscal.Verifactu/Registros/            RegistroAnulacion.cs, RegistroSubsanacion.cs
Escritorio/Corregir/                   QueHaPasado, RevisarCorreccion
```

**Funcionalidades.** Asistente «¿Qué ha pasado?». Rectificativas por diferencias y por sustitución. Anulación. Subsanación tras rechazo. Compensaciones automáticas. Rectificar facturas del programa anterior.

**Dependencias.** Fase 6. Asesor (D-13) para el criterio `R1`/`R4`.

**Aceptación.**

- Cada fila de la [tabla de correcciones](LEGAL_REQUIREMENTS.md#7-cómo-corregir-una-factura-emitida) genera el documento y el registro previstos, aceptados por la AEAT de pruebas.
- La R-2027-0001 y la R-2027-0002 de [TEST_CASES.md §2](TEST_CASES.md#2-un-juego-de-datos-completo) dan los importes y las compensaciones previstos.
- No se puede anular una factura cobrada o enviada: se explica y se ofrece rectificar.
- No se puede rectificar por más de lo facturado, ni subir el IVA después a un particular.
- El asesor ha confirmado el criterio `R1`/`R4`.

**Pruebas.** Fiscales con todos los casos, interfaz, entorno de la AEAT.

---

### Fase 9 · Cobros — M

**Objetivo.** Saber quién debe dinero, de un vistazo.

**Leer antes.** [UX_UI_PLAN.md](UX_UI_PLAN.md) §5.7 y §5.9. [DATABASE_DESIGN.md §6](DATABASE_DESIGN.md#6-vistas).

**Requisitos legales.** L-22.

**Archivos.**

```text
Aplicacion/Cobros/                     RegistrarCobro.cs, AnularCobro.cs, RegistrarDevolucion.cs, SituacionCobros.cs
Escritorio/Cobros/                     RegistrarCobro, y los filtros de facturas y clientes
```

**Funcionalidades.** Registrar, anular y devolver. Cobros parciales. Vencidas. «Me deben dinero», por cliente. Aviso de efectivo.

**Dependencias.** Fases 5 y 8.

**Aceptación.**

- Registrar un cobro completo cuesta dos clics desde la lista. Pulsar dos veces «Registrar» crea un solo cobro.
- «Vencida» cambia sola al pasar el día, con el reloj simulado.
- Con el juego de datos de prueba, el 30/04/2027 hay 1.193,00 € pendientes, 663,00 € vencidos y 27,50 € a devolver.
- La suma de pendientes por cliente coincide con el total general.
- No se cobra más de lo pendiente sin confirmarlo. Un cobro anulado deja rastro.

**Pruebas.** Unitarias con reloj simulado, interfaz.

---

### Fase 10 · Correo — M

**Objetivo.** Enviar la factura sin salir del programa, o con el correo de siempre.

**Leer antes.** [ARCHITECTURE.md §11](ARCHITECTURE.md#11-correo-electrónico), [UX_UI_PLAN.md §5.14](UX_UI_PLAN.md#514-enviar-por-correo) y [LEGAL_REQUIREMENTS.md §4.15](LEGAL_REQUIREMENTS.md#415-clientes-particulares-y-normativa-andaluza).

**Requisitos legales.** L-27.

**Archivos.**

```text
Infraestructura/Secretos/              SecretosWindows.cs: DPAPI, en un archivo fuera de la base de datos
Infraestructura/Correo/                ClienteSmtp.cs, ProveedoresConocidos.cs, CorreoExterno.cs
Infraestructura/SegundoPlano/          ServicioCorreo.cs
Aplicacion/Correo/                     EnviarDocumento.cs, PlantillaMensaje.cs, AceptacionCorreo.cs
Escritorio/Correo/                     EnviarCorreo, ConfigurarCorreo
```

**Funcionalidades.** Configuración guiada por proveedor con prueba. Envío con PDF y plantilla. Historial. Vía alternativa con el programa de correo del usuario. Aceptación del cliente.

**Dependencias.** Fase 5. Decisión D-08.

**Aceptación.**

- La contraseña no aparece en la base de datos, las copias ni los registros de error (se comprueba buscándola).
- Se niega a enviar sin TLS o con un certificado no válido.
- Un corte tras enviar el mensaje no provoca un segundo envío automático.
- El adjunto es idéntico, byte a byte, al PDF original.
- A un particular sin aceptación anotada se le pide antes de enviar.
- Sin configurar nada en el programa, la vía alternativa abre el correo habitual del usuario con el mensaje preparado y enseña el PDF para adjuntarlo.

**Pruebas.** Servidor SMTP local, y una cuenta real por cada proveedor que se anuncie como compatible.

---

### Fase 11 · Presupuestos — M

**Objetivo.** Del presupuesto a la factura sin volver a escribir.

**Leer antes.** [UX_UI_PLAN.md §5.10](UX_UI_PLAN.md#510-presupuestos) y [DATABASE_DESIGN.md §4.3](DATABASE_DESIGN.md#43-presupuestos).

**Requisitos legales.** L-20, L-28, L-29.

**Archivos.**

```text
Dominio/Presupuestos/                  Presupuesto.cs, EstadoPresupuesto.cs
Aplicacion/Presupuestos/               GuardarPresupuesto, EntregarPresupuesto, MarcarDecision, ConvertirEnFactura
Infraestructura/Pdf/                   PlantillaPresupuesto.cs
Escritorio/Presupuestos/               ListaPresupuestos, EditorPresupuesto, DetallePresupuesto
```

**Funcionalidades.** Crear, entregar, revisar, aceptar, rechazar, caducar, convertir, enviar e imprimir.

**Dependencias.** Fase 4. El envío por correo, de la 10.

**Aceptación.**

- El PDF dice «Presupuesto», no lleva QR y no puede confundirse con una factura. Muestra el precio final con impuestos y el texto al pie.
- Cada revisión entregada se conserva.
- Al convertir se aplica el IVA vigente ese día y se avisa si ha cambiado. No se factura dos veces.
- Los enlaces entre presupuesto y factura funcionan en ambos sentidos.

**Pruebas.** Unitarias, interfaz, contenido del PDF.

---

### Fase 12 · Inicio, informes y exportación — M

**Objetivo.** Respuestas claras para el autónomo y datos útiles para su asesor.

**Leer antes.** [UX_UI_PLAN.md](UX_UI_PLAN.md) §5.2 y §5.12. [LEGAL_REQUIREMENTS.md §4.9](LEGAL_REQUIREMENTS.md#49-libros-registro). [TEST_CASES.md §2](TEST_CASES.md#2-un-juego-de-datos-completo).

**Requisitos legales.** L-18.

**Archivos.**

```text
Aplicacion/Informes/                   ResumenInicio, InformeVentas, InformeIva, InformeRetenciones, InformeCobros, ExportarLibroAeat
Infraestructura/Excel/                 ExportadorExcel.cs, ExportadorCsv.cs, LibroAeat.cs
Escritorio/Inicio/                     Inicio, GraficoMeses
Escritorio/Informes/                   Informes
```

**Funcionalidades.** Inicio completo. Informes de ventas, clientes, IVA, retenciones y cobros, por mes, trimestre y año. Excel y CSV. Libro de facturas expedidas en el formato de la AEAT.

**Dependencias.** Fase 9.

**Aceptación.**

- Con el [juego de datos completo](TEST_CASES.md#2-un-juego-de-datos-completo), **cada cifra coincide al céntimo**, incluidas rectificativas, anuladas y sustituidas.
- El libro exportado **se importa sin errores** en el servicio de la AEAT (Pre303), comprobado con un caso de prueba.
- El CSV se abre bien en Excel en español: separador, tildes y decimales.
- Cada informe dice qué incluye y qué no.

**Pruebas.** Unitarias con datos de referencia, importación manual en la AEAT, revisión del asesor.

---

### Fase 13 · Pruebas completas, seguridad e instalador — L

**Objetivo.** Un programa comprobado de punta a punta, listo para el ordenador en el que se va a facturar.

**Leer antes.** [ARCHITECTURE.md](ARCHITECTURE.md) §13, §14, §15 y §17.

**Requisitos legales.** L-11, L-12, L-15.

**Archivos.**

```text
Aplicacion/Seguridad/                  Bloqueo.cs, RestablecerPin.cs
Infraestructura/Actualizaciones/       BuscadorActualizaciones.cs, VerificadorPaquete.cs, MarcaInstalacion.cs
Escritorio/Bloqueo/                    Bloqueo
Escritorio/Ayuda/                      Una página por pantalla, y modelos de textos legales
herramientas/                          publicar.ps1: compila, firma el paquete y lo deja en una carpeta
```

**Funcionalidades.** PIN o contraseña, bloqueo automático y recuperación. Instalador. Actualización desde carpeta o archivo, con firma propia y copia previa. Ayuda integrada. Informe para soporte. Plantilla del registro de tratamiento de datos. **Repaso completo de lo hecho hasta aquí y corrección de lo que falle**, sin añadir funciones.

**Dependencias.** Fases 7, 10, 11 y 12.

**Aceptación.**

- Todas las pruebas, los casos C-01 a C-16 y el juego de datos completo pasan con el programa **instalado**, no solo en desarrollo.
- El simulacro de restauración de la fase 7 se repite con el instalador definitivo, en otro equipo.
- No queda abierto ningún fallo de importes, numeración, registros, copias o seguridad. Los menores están anotados y el usuario los acepta.
- Instala en un Windows 11 limpio y sin permisos de administrador, y **arranca en el ordenador del autónomo**.
- Desinstalar no borra datos, y reinstalar los encuentra, con un número de instalación nuevo. Actualizar conserva el número.
- Actualizar desde la versión anterior conserva todo; si la migración falla, se vuelve a la copia.
- Se rechaza una actualización manipulada o firmada con otra clave.
- Una compilación de publicación **falla** si faltan los datos del productor.
- El informe para soporte no contiene datos personales.
- Revisión de seguridad hecha, sin problemas graves abiertos.

**Pruebas.** Máquinas virtuales limpias, actualización encadenada de tres versiones, revisión manual de [ARCHITECTURE.md §13](ARCHITECTURE.md#13-seguridad).

---

### Fase 14 · Piloto y versión 1.0 — M

**Objetivo.** Comprobar con la realidad.

**Leer antes.** [UX_UI_PLAN.md §11](UX_UI_PLAN.md#11-cómo-se-comprueba).

**Archivos.** Ninguno nuevo, salvo `Aplicacion/Importacion/` si D-09 pide traer el histórico.

**Funcionalidades.** Ninguna nueva. Importación del histórico, si D-09 lo pide.

**Dependencias.** Puerta de producción superada.

**Aceptación.**

- Las pruebas de uso, con tres personas, dan el resultado previsto.
- Un trimestre de uso real, contrastado con el asesor al presentar los impuestos.
- Ningún fallo abierto que afecte a importes, numeración, registros o copias.
- Un simulacro de restauración hecho por el propio autónomo.

**Pruebas.** Uso real.

---

### Fase 15 · Factura electrónica entre empresas — XL

**Objetivo.** Emitir por la vía oficial las facturas a empresas españolas, obligatorio desde el **6 de octubre de 2028**. Conviene **empezarla a principios de 2028**, y no antes de que la AEAT cierre las especificaciones.

**Fuera de esta fase.** Recibir las facturas electrónicas de los proveedores, obligatorio el mismo día, y comunicar sus estados y pagos, obligatorio para una persona física desde el **6 de octubre de 2029**. FactuDesk no lleva gastos: se hace en la solución pública de la AEAT.

**Leer antes.** [LEGAL_REQUIREMENTS.md §4.5](LEGAL_REQUIREMENTS.md#45-factura-electrónica-entre-empresas-ley-182022-rd-2382026-y-orden-hac10282026), y las especificaciones de la SPFE que existan entonces.

**Requisitos legales.** L-24.

**Archivos.** Biblioteca nueva, `Fiscal.FacturaElectronica/{Ubl,Spfe}`, y ampliación de la emisión y del detalle.

**Funcionalidades.** Generar la factura en UBL según EN 16931, con los datos que falten (categorías de IVA y tipo de retención). Enviarla a la solución pública con el certificado. Consultar si el cliente la acepta y la paga: una sociedad lo comunica desde 2028; otro autónomo, desde el 6-10-2029. Distinguir a quién se le manda electrónica y a quién PDF.

**Dependencias.** Fase 14. Especificaciones de la SPFE y confirmación de que un programa de escritorio puede conectarse directamente.

**Aceptación.** Se definirá entonces. Como mínimo: aceptación en el entorno de pruebas de la SPFE, y que ninguna factura a una empresa española salga solo en PDF desde esa fecha.

**Pruebas.** Se definirán entonces.

**Plan B:** si la conexión directa no fuera posible, exportar la factura para subirla al formulario gratuito de la AEAT, o integrarse con una plataforma privada.

---

### Fase 16 · Diseño de la API y elección del servicio — M

**Objetivo.** Decidir con datos reales dónde vive la API, y dejar su contrato por escrito antes de programarla.

**Leer antes.** [ARCHITECTURE.md §16](ARCHITECTURE.md#16-preparado-para-el-futuro) entero. En [LEGAL_REQUIREMENTS.md](LEGAL_REQUIREMENTS.md), [el móvil y la nube](LEGAL_REQUIREMENTS.md#el-móvil-y-la-nube) y §4.12.

**Requisitos legales.** L-30, L-31.

**Archivos.**

```text
docs/API.md                            Contrato explicado, permisos y amenazas
contratos/openapi-v1.yaml              El contrato
contratos/vectores-cifrado.json        Mismos datos, mismo cifrado en .NET y en Android
experimentos/E7 y E8/                  Desechables: se borran al cerrar la fase
```

**Funcionalidades.** Ninguna para el usuario. Dos experimentos:

| N.º | Pregunta | Cómo | Se acepta si… |
|---|---|---|---|
| E7 | ¿Cuánto tarda y cuánto cuesta de verdad? | Una API mínima en el servicio elegido, dos semanas, con el uso previsto | Responde en menos de 5 s tras estar apagada, el coste no pasa de lo aprobado y la alerta de gasto llega |
| E8 | ¿Se entienden .NET y Android? | Cifrar en uno y descifrar en el otro, en los dos sentidos y en el Samsung | Todos los vectores coinciden |

**Dependencias.** Fase 14, con el programa en uso. Decisión D-18.

**Aceptación.**

- Precio, región y contrato de encargado, comprobados **ese mes** en las páginas oficiales, con su fecha.
- El usuario ha aprobado el servicio, el gasto máximo y a nombre de quién va la cuenta.
- El contrato OpenAPI es válido, y tiene un ejemplo de cada operación y de cada error.
- No existe ninguna operación que emita, cambie o numere facturas.
- E7 y E8, con su resultado real.

**Pruebas.** Los experimentos, y validación automática del contrato.

---

### Fase 17 · API — L

**Objetivo.** Un buzón que guarda lo que publica el ordenador y lo que apunta el móvil, sin poder leerlo.

**Leer antes.** `docs/API.md` y [ARCHITECTURE.md](ARCHITECTURE.md) §16.4 a §16.6.

**Requisitos legales.** L-15, L-31.

**Archivos.**

```text
src/FactuDesk.Contratos/               Tipos del contrato, compartidos con el programa
src/FactuDesk.Api/                     Dispositivos, Publicaciones, Cobros, Documentos, Limites
tests/FactuDesk.Api.Pruebas/           Con el almacenamiento simulado
despliegue/                            Guiones para crear, actualizar y borrar el servicio
```

**Funcionalidades.** Emparejar y revocar. Publicar y leer. Dejar, recoger y contestar cobros. PDF. Límites. Borrar todo.

**Dependencias.** Fase 16.

**Aceptación.**

- Sin credencial no contesta nada. Con la del móvil no se puede publicar, ni borrar, ni revocar.
- Una credencial revocada deja de valer en la petición siguiente. Un código de emparejamiento usado o caducado no sirve.
- Cien envíos simultáneos del mismo cobro guardan uno.
- No acepta una publicación más antigua que la que ya tiene.
- Buscando en lo almacenado un nombre, un NIF o un importe conocidos, **no aparece nada**.
- Los registros del servicio no contienen datos personales ni credenciales.
- Un guion crea el servicio desde cero, y otro lo borra entero.
- Revisión contra la lista de riesgos de OWASP para API, sin fallos graves abiertos.

**Pruebas.** Integración, concurrencia y abuso de límites en Linux, y una pasada contra el servicio real.

---

### Fase 18 · Sincronización en el ordenador — L

**Objetivo.** Que lo del ordenador llegue al móvil, y los cobros del móvil al ordenador, sin duplicar ni perder nada.

**Leer antes.** [ARCHITECTURE.md](ARCHITECTURE.md) §16.2 a §16.6, [DATABASE_DESIGN.md §10](DATABASE_DESIGN.md#10-ampliación-prevista-para-el-móvil), [UX_UI_PLAN.md §12.5](UX_UI_PLAN.md#125-en-el-ordenador) y [TEST_CASES.md §5](TEST_CASES.md#5-cobros-desde-el-móvil).

**Requisitos legales.** L-11, L-15.

**Archivos.**

```text
Aplicacion/Sincronizacion/             PrepararPublicacion, AplicarCobroDelMovil, ResolverCobroPorRevisar
Infraestructura/Sincronizacion/        ClienteApi.cs, CifradoPaquetes.cs
Infraestructura/Migraciones/           NNN_movil.sql, copiado de DATABASE_DESIGN.md §10
Infraestructura/SegundoPlano/          ServicioSincronizacion.cs
Escritorio/Movil/                      Emparejar, MiMovil, CobrosPorRevisar
tests/…/MovilSimulado/                 Un móvil de mentira, con su reloj y sus cortes de red
```

**Funcionalidades.** Activar, emparejar con un QR, publicar, recoger cobros, revisar los dudosos, revocar y borrar todo.

**Dependencias.** Fase 17.

**Aceptación.**

- **Viene apagada.** Sin activarla, el programa no abre ninguna conexión nueva y todas las pruebas anteriores siguen en verde.
- Los casos M-01 a M-14 dan exactamente esos resultados.
- Lo publicado coincide al céntimo con Inicio e Informes, con el juego de datos completo.
- Restaurar una copia antigua recupera los cobros del móvil, también en otro ordenador. El móvil sigue recibiendo datos después, y el ordenador anterior ya no puede entrar.
- Con cobros al azar, repetidos, desordenados y con cortes de red, los dos lados acaban siempre igual.
- Sin conexión no se bloquea nada.
- La versión lleva su propia declaración responsable.

**Pruebas.** Móvil y reloj simulados, cortes de red y pruebas de propiedades.

---

### Fase 19 · App de Android: consultar — L

**Objetivo.** Ver en el móvil lo mismo que en el ordenador, también con el ordenador apagado.

**Leer antes.** [UX_UI_PLAN.md §12](UX_UI_PLAN.md#12-la-app-del-móvil-etapa-4) y [ARCHITECTURE.md](ARCHITECTURE.md) §16.6 y §16.8.

**Requisitos legales.** L-15, L-27, L-31.

**Archivos.**

```text
android/                               Proyecto aparte, con Kotlin y Jetpack Compose
android/…/datos/                       ClienteApi, Paquetes
android/…/cifrado/                     ClavesAndroid, CifradoPaquetes
android/…/pantallas/                   Emparejar, Inicio, Facturas, Factura, Clientes, Presupuestos, Ajustes
```

**Funcionalidades.** Emparejar. Abrir con huella, cara o PIN. Inicio con la facturación del mes y del año y lo pendiente. Facturas, clientes y presupuestos, con búsqueda. Ver y compartir el PDF.

**Dependencias.** Fase 18. Decisión D-19 (modelo, versión de Android y forma de instalarla).

**Aceptación.**

- Con el ordenador apagado y el móvil en modo avión se ve lo último descargado, y de cuándo es.
- Cada cifra coincide con la del ordenador.
- El PDF compartido es idéntico, byte a byte, al original.
- Avisa antes de compartir con un cliente que no ha aceptado recibir facturas en formato electrónico.
- Ninguna pantalla crea ni cambia una factura.
- Si se revoca desde el ordenador, la app borra sus datos en cuanto se conecta.
- Copiando el almacenamiento de la app a otro sitio no se lee nada.
- Funciona en el Samsung del autónomo, con letra grande y con TalkBack.

**Pruebas.** Unitarias, de interfaz en emulador y en el móvil real.

---

### Fase 20 · App de Android: cobros e instalación — M

**Objetivo.** Apuntar el cobro donde se recibe, y dejar la app instalada.

**Leer antes.** [UX_UI_PLAN.md §12.4](UX_UI_PLAN.md#124-apuntar-un-cobro), [ARCHITECTURE.md §16.5](ARCHITECTURE.md#165-conflictos-y-duplicados) y [TEST_CASES.md §5](TEST_CASES.md#5-cobros-desde-el-móvil).

**Requisitos legales.** L-22, L-31.

**Archivos.**

```text
android/…/pantallas/                   ApuntarCobro, CobrosPorEnviar
android/…/segundoplano/                EnvioCobros
herramientas/                          publicar-android: compila y firma, con la clave fuera del repositorio
```

**Funcionalidades.** Cobrada del todo, cobro parcial, deshacer y cobros por llegar. Aviso de efectivo. Instalación y actualización.

**Dependencias.** Fase 19.

**Aceptación.**

- Marcar una factura como cobrada son dos toques.
- Sin conexión, el cobro se guarda y sale solo al volver. Mientras tanto se lee «Pendiente de llegar al ordenador».
- Cerrar la app a mitad de un cobro ni lo pierde ni lo duplica.
- Los casos M-01 a M-14, repetidos con el Samsung y el ordenador reales.
- Se instala por la vía elegida y se actualiza una vez sin perder datos.
- Un mes de uso real sin diferencias entre los dos.

**Pruebas.** El guion de los casos en los dos aparatos, y uso real.

## 4. Puerta de producción

Antes de emitir **la primera factura real**, todas:

- [ ] Fases 0 a 13 terminadas
- [ ] Resueltas las [dudas legales](LEGAL_REQUIREMENTS.md#12-dudas-abiertas-y-puntos-sin-verificar) marcadas «antes de facturar»
- [ ] Plazos y especificaciones de la AEAT comprobados de nuevo ese mismo mes
- [ ] Evidencias de la aceptación en el entorno de pruebas de la AEAT
- [ ] Un asesor fiscal ha revisado `LEGAL_REQUIREMENTS.md`, el PDF de una factura y una rectificativa
- [ ] Declaración responsable de esa versión completa, con los datos del autónomo como persona productora (D-14) y **suscrita por él**
- [ ] Simulacro de restauración superado en otro equipo
- [ ] Certificado del autónomo instalado y probado en producción
- [ ] Copia automática funcionando en un disco distinto, y otra copia fuera de casa. Hoja de recuperación impresa, con un segundo ejemplar en otro sitio
- [ ] Protección de datos: registro de actividades de tratamiento hecho ([modelo](PROTECCION_DE_DATOS.md))
- [ ] Numeración inicial acordada: última factura del programa anterior y fecha de cambio

Hasta entonces, el autónomo sigue facturando con su programa actual. No es buena idea cambiar de programa a mitad de trimestre.

## 5. Mantenimiento después de la 1.0

| Cuándo | Qué |
|---|---|
| Cada versión | Nueva declaración responsable; revisar plazos y documentos de la AEAT; probar la actualización desde las dos anteriores |
| Cada mes | Vulnerabilidades en dependencias; [página de la AEAT](https://sede.agenciatributaria.gob.es/Sede/iva/sistemas-informaticos-facturacion-verifactu.html) y FAQ de desarrolladores |
| Cada diciembre | Tipos de IVA y retención del año siguiente; formato del libro registro |
| Antes de noviembre de 2028 | Pasar a la siguiente versión LTS de .NET |
| Con la API en marcha | Cada mes, el gasto. Cada año, precio, condiciones y contrato del servicio |
| Con la app en marcha | Cada año, versión mínima que exige Android y reglas de instalación de Google y Samsung |

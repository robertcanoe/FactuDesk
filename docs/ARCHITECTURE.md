# Arquitectura

Cómo se construye el programa y por qué. Los requisitos legales están en [LEGAL_REQUIREMENTS.md](LEGAL_REQUIREMENTS.md) y las tablas en
[DATABASE_DESIGN.md](DATABASE_DESIGN.md).

Describe la versión 1.0 tal como está hecha, a 23-12-2026. Lo que se comprobó con pruebas técnicas, con su resultado, está en [EXPERIMENTS.md](EXPERIMENTS.md). Las secciones 16 y siguientes son planes para después.

## 1. Decisiones principales

| N.º | Decisión | Motivo principal | Estado |
|---|---|---|---|
| A-01 | Aplicación de escritorio para Windows, instalable, un solo proceso. **La versión 1, sin servidor, nube, suscripciones ni costes recurrentes** | Funciona sin red; nada que administrar | **Decidida** |
| A-02 | C# sobre **.NET 10 LTS** | Usa directamente el almacén de certificados de Windows, que VERI\*FACTU necesita. Soporte hasta el 14-11-2028 | **Decidida** |
| A-03 | Interfaz con **Avalonia 12** | Nativa y ligera, y se puede ejecutar y probar fuera de Windows | **Decidida** y comprobada |
| A-04 | **SQLite** en un archivo local cifrado | Sin instalación, muy estable, copia sencilla | **Decidida** y comprobada |
| A-05 | Programa «solo VERI\*FACTU» | Cumple con menos mecanismos y menos riesgo | Hecha |
| A-06 | Emitir es **una transacción local**; todo lo que usa la red va después | La factura nunca depende de internet | Hecha |
| A-07 | Clave de cifrado protegida por Windows **y** por una clave de recuperación impresa | Si se rompe el ordenador, las copias se abren en otro | Hecha y comprobada |
| A-08 | Los PDF se guardan dentro de la base de datos | Una sola copia lo protege todo | Hecha |
| A-09 | Cuatro bibliotecas de proyecto más la interfaz, sin microservicios, *plugins* ni mediadores | Lo mantiene una persona | Hecha |
| A-10 | Actualizaciones desde una carpeta o un archivo, sin servidor ni descarga pública | Es para un solo usuario: menos piezas y nada que exponer | Hecha y comprobada |
| A-11 | La futura app de Android consulta y apunta cobros **a través de una API**. No emite facturas, no genera registros de facturación y no toca la base de datos | Una numeración, una cadena y una sola fuente de verdad: el ordenador | **Decidida** |
| A-12 | Esa API será un buzón propio y mínimo, con los datos cifrados de extremo a extremo | Funciona con el ordenador apagado, y quien la aloja no puede leer nada | Propuesta. Se confirma en la fase 16 |

«Decidida»: confirmada por el usuario el 23-12-2026. «Hecha»: propuesta en el diseño y puesta en práctica en la versión 1.0.

## 2. Qué condiciona el diseño

1. **Una factura emitida es un hecho legal.** La prioridad es que no se pierda, no se duplique y no se altere. Por delante de la velocidad
   y de la comodidad.
2. **El usuario no es informático.** No sabe qué es un puerto SMTP ni un certificado. Cada fallo debe decirle qué pasa y qué hacer.
3. **Lo desarrolla, lo mantiene y lo usa la misma persona**, con ayuda de una IA. Menos piezas, menos dependencias.
4. **Debe durar.** La normativa ya obliga a volver sobre él en 2028.
5. **Habrá una app en el móvil, pero después.** No puede retrasar ni complicar la versión 1. Hoy solo se prepara lo que no cuesta nada ([§16](#16-preparado-para-el-futuro)).

## 3. Alternativas estudiadas

### 3.1 Tecnología de la aplicación

El criterio que más descarta es poco visible: **VERI\*FACTU exige conectarse con el certificado electrónico del usuario**, que está en el almacén de Windows y a
menudo con la clave no exportable. En .NET es una línea de código. En Electron o Tauri hay que recurrir a componentes nativos propios o
pedir al usuario que exporte su certificado a un archivo, justo lo que no conviene hacer.

| Opción | A favor | En contra | Veredicto |
|---|---|---|---|
| **.NET 10 + Avalonia 12** | Nativa, un proceso, licencia MIT. Funciona en Windows, Linux y macOS. Pruebas de interfaz sin pantalla. La versión 11 recibió parches durante 3 años y medio y aún los recibe ocho meses después de salir la 12 | No es de Microsoft. Cada versión mayor trae cambios incompatibles (la 12, unos 37). No trae impresión: hay que añadirla | **Elegida** |
| .NET 10 + WPF | La más estable: 20 años, soporte mientras exista .NET. Impresión y accesibilidad incluidas | **Solo se ejecuta en Windows**: no se puede ver ni probar la interfaz en Linux, donde trabajan los agentes de IA en la nube y casi toda la integración continua. El estilo moderno sigue «en desarrollo», según Microsoft | **Plan B**, muy cercana |
| .NET 10 + WinUI 3 | Aspecto Windows 11 y es la opción que promociona Microsoft | Cada versión del SDK tiene unos 12 meses de soporte: actualizaciones forzosas cada año | Descartada |
| .NET 10 + Blazor en WebView2 | HTML y CSS, reutilizable en web | Dos motores (navegador y .NET) y más memoria. El componente se publica con MAUI, cuyo soporte para la versión 10 acaba el 11-05-2027 | Descartada para v1 |
| Tauri 2 | Muy ligera | Lógica en Rust: certificados de Windows, SOAP, PDF y Excel mucho menos resueltos | Descartada |
| Electron | Muy extendida | Versión mayor cada ocho semanas (seis en 2026) y solo se mantienen las últimas: actualización constante. Más memoria | Descartada |
| Aplicación web alojada | Acceso desde cualquier sitio | Contradice el uso sin conexión y añade servidor, coste y custodia de datos ajenos | Descartada |

**Avalonia y WPF quedaban muy cerca.** Decidió la posibilidad de probar la interfaz en cualquier entorno, porque la calidad de este programa depende
sobre todo de su interfaz. La elección **no es irreversible**: la interfaz es una capa fina, y pasar de una a otra obliga a rehacer las vistas, no la
lógica. La fase 0 lo confirma con el editor de líneas, que es la pieza más exigente.

### 3.2 Base de datos

| Opción | Veredicto |
|---|---|
| **SQLite** | Un archivo, sin servicio, transaccional, resiste cortes de luz. Formato con compatibilidad garantizada a muy largo plazo |
| SQL Server Express, PostgreSQL | Exigen instalar y mantener un servicio de Windows. Desproporcionado para un usuario |
| Archivos JSON o XML | Sin transacciones: inaceptable para numeración y cadena de registros |

**Aviso importante:** la base de datos **no puede vivir en una carpeta de red ni en OneDrive**. SQLite documenta que ambas situaciones pueden corromperla. En un
disco de red solo se guardan **copias**; en la nube, nada ([§5](#nada-se-guarda-en-la-nube)).

### 3.3 ¿Sigue valiendo todo con una app de Android a la vista?

Revisado el 23-12-2026. **Sí, sin cambios.**

| Pieza | ¿Sigue valiendo? | Por qué |
|---|---|---|
| C# y .NET 10 | Sí | La API se escribirá en el mismo lenguaje, con las mismas pruebas. El proyecto se queda en dos: C# y Kotlin |
| Avalonia | Sí | También funciona en Android, pero compartir pantallas entre una ventana de 1.180 px y un móvil no ahorra casi nada. La app será nativa, con Kotlin y Jetpack Compose (D-15) |
| Que Kotlin no comparta código con C# | No es un problema | El móvil **no calcula facturas**: recibe los importes ya hechos. No hay reglas que mantener dos veces |
| SQLite cifrada | Sí | El móvil no la toca. Un servidor de base de datos en el ordenador no arreglaría nada: se apagaría con él |
| Windows, sin servidor | Sí | Será el ordenador quien se conecte a la API. No se abren puertos ni se expone nada |

## 4. Stack tecnológico

| Pieza | Elección | Licencia | Notas |
|---|---|---|---|
| Lenguaje y plataforma | C#, .NET 10 LTS (10.0.16) | MIT | Pasar a .NET 12 LTS (prevista para noviembre de 2027) antes de noviembre de 2028 |
| Interfaz | Avalonia 12.2.1 | MIT | Las tablas son listas propias, sin `DataGrid`: se leen mejor y hacen lo justo. `TreeDataGrid` **no** declara licencia MIT |
| Patrón de vistas | CommunityToolkit.Mvvm 8.4.2 | MIT | |
| Base de datos | `Microsoft.Data.Sqlite.Core` 10.0.16 | MIT | SQL explícito, sin Entity Framework: en datos fiscales interesa ver cada sentencia. Una clase de 150 líneas hace de Dapper y, además, se niega a guardar un importe como número de coma flotante |
| Cifrado | `SQLite3MC.PCLRaw.bundle` 2.8.0 | MIT | Sustituye a `bundle_e_sqlcipher`, **obsoleto** en NuGet |
| PDF | QuestPDF 2026.9.2 | Community | Gratis si los ingresos anuales no llegan a 1 M USD; permite uso comercial y distribución |
| Código QR | QRCoder 1.9.0 | MIT | |
| Ver e imprimir PDF | PDFium 152 (`bblanchon.PDFium`), llamado directamente, y `System.Drawing.Printing` | BSD y Apache-2.0 / MIT | Bastan ocho funciones: sobra una biblioteca intermedia. Se imprime solo en Windows |
| Correo | MailKit 5.0.0 | MIT | |
| Excel | ClosedXML 0.105.1 | MIT | |
| Instalador y actualizaciones | Velopack 1.2.161 | MIT | Instala por usuario, sin permisos de administrador |
| Registro de errores | Propio | — | Tacha los datos personales antes de escribir. Con una biblioteca habría que hacerlo igual |
| Pruebas | xUnit v3, Avalonia.Headless, PdfPig, ZXing.Net | MIT / Apache-2.0 | ZXing lee el QR del PDF generado |

El gráfico de Inicio son doce barras: se dibuja a mano, sin biblioteca de gráficos.

Las versiones exactas están en `Directory.Packages.props`. De varias (Avalonia, QRCoder, MailKit) había otra más nueva publicada esa misma quincena: se ha usado la anterior, por la política de más abajo.

**Sin contenedor de inyección de dependencias.** Una clase, `Programa`, crea las piezas y las une: se lee de arriba abajo y no hay nada que configurar.

**Descartadas por licencia:**

- **PDFsharp / MigraDoc:** desde la 6.5.0 (14-10-2026) es **AGPL o comercial**. La última con licencia MIT es la 6.2.4, sin más correcciones. Un `dotnet
  update` descuidado cambiaría la licencia de todo el programa.
- **iText:** AGPL o comercial.

**Política de dependencias:** versiones fijadas en `Directory.Packages.props` con archivo de bloqueo; nada con menos de 14 días de
publicado, salvo parches de seguridad; revisar la licencia en cada actualización; auditoría de vulnerabilidades en la integración continua.

**Sistemas admitidos:** Windows 11 de 64 bits. En Windows 10 puede funcionar, pero .NET 10 ya no lo incluye en su lista de compatibles (salvo ediciones
LTSC) y Microsoft terminó su soporte en octubre de 2025. No es buen sitio para las facturas.

## 5. Vista general

```mermaid
flowchart LR
    U(["Autónomo"]) --> UI
    subgraph PC["Ordenador del autónomo"]
        subgraph APP["Programa (un solo proceso)"]
            UI["Interfaz"] --> CU["Casos de uso"]
            CU --> DOM["Dominio:<br/>cálculo y reglas"]
            CU --> FIS["Módulo fiscal<br/>VERI*FACTU"]
            CU --> INF["Infraestructura"]
            SEG["Tareas en segundo plano:<br/>envío, correo, copias"]
        end
        INF --> DB[("facturacion.db<br/>cifrada")]
        SEG --> DB
        INF --> PDF["Carpeta Facturas<br/>copia de los PDF"]
        CERT["Almacén de<br/>certificados de Windows"]
        FIS -.-> CERT
    end
    SEG -->|"HTTPS + certificado"| AEAT["Agencia Tributaria"]
    SEG -->|"SMTP con TLS"| MAIL["Servidor de correo"]
    SEG --> COP["Copias locales: USB,<br/>disco externo o de red propio"]
    UPD["Carpeta de<br/>actualizaciones"] --> SEG
```

Todo lo que cruza la frontera del ordenador es **prescindible en el momento**: si falla, se reintenta. No se abre ningún puerto de red. Las únicas conexiones a internet son con la AEAT y con el servidor de correo.

### Ubicación de los datos

| Qué | Dónde |
|---|---|
| Programa | `%LOCALAPPDATA%\FactuDesk\` (lo gestiona Velopack; se borra al desinstalar) |
| Registro del instalador | `%LOCALAPPDATA%\velopack\` (lo escribe Velopack; no lleva datos de facturación, y **no** se borra al desinstalar) |
| Datos | `%LOCALAPPDATA%\FactuDeskDatos\` — **fuera** de la carpeta anterior, para que desinstalar nunca borre la facturación |
| PDF para el usuario | `%USERPROFILE%\Facturas\AAAA\F-2027-0001 Cliente.pdf`. **No en «Documentos»**, por lo que sigue |
| Errores | `FactuDeskDatos\registros\`, 30 días |

### Nada se guarda en la nube

La versión 1 es exclusivamente local. No basta con no ofrecer la nube: **OneDrive puede llevarse el Escritorio, Documentos e Imágenes**, y es fácil aceptarlo sin darse cuenta. Los PDF de los clientes acabarían en internet.

- Los datos, los PDF y las copias van a carpetas que OneDrive no sincroniza por su cuenta.
- Si el usuario elige otra, el programa le pregunta a Windows si está sincronizada con alguna nube (`CfGetSyncRootInfoByPath`). Si lo está, **no la acepta**, explica por qué y propone una local. Detecta OneDrive y las nubes que usan el mismo sistema de Windows; otras podrían escaparse, y la ayuda lo dice.
- Las únicas conexiones son con la AEAT, que VERI\*FACTU exige, y con el correo, si se usa.

## 6. Módulos

```text
src/
  FactuDesk.Dominio/              Dinero, cálculo de factura, NIF, estados. Sin dependencias externas.
  FactuDesk.Aplicacion/           Casos de uso y contratos (interfaces) de lo que necesita de fuera.
  FactuDesk.Fiscal.Verifactu/     Registros, huella, cadena, XML, QR, envío y respuestas de la AEAT.
  FactuDesk.Infraestructura/      SQLite, migraciones, PDF, impresión, correo, copias, Excel, claves.
  FactuDesk.Escritorio/           Vistas, modelos de vista, arranque y composición.
tests/                            Un proyecto de pruebas por biblioteca. Las de la interfaz pulsan y escriben en la ventana.
recursos/aeat/                    XSD y WSDL oficiales, con su fecha de descarga y su suma.
herramientas/                     Crear el instalador, abrir una copia sin el programa y reunir las licencias.
```

**Regla de dependencias:** `Dominio ← Aplicacion ← {Fiscal, Infraestructura} ← Escritorio`. La imponen las referencias entre proyectos. La interfaz no
contiene cálculos ni SQL: lo vigila una prueba automática desde la fase 1.

### Servicios

Cada uno reúne los casos de uso de un tema. El código que enseña la pantalla no hace nada más que llamarlos.

| Servicio | Qué hace |
|---|---|
| `ServicioFacturas` | Borradores, vista previa, **`Emitir`**, duplicados, y adjuntar el PDF de una factura recuperada |
| `ServicioCorrecciones` | De «¿qué ha pasado?» a rectificativa o anulación |
| `ServicioCobros` | Registrar, anular y prever el efecto antes de hacerlo |
| `ServicioPresupuestos` | Entregar, revisiones, decisión y convertir en factura |
| `ServicioClientes`, `ServicioArticulos`, `ImportadorClientes` | Fichas, archivar, bloquear e importar |
| `ServicioConfiguracion`, `ServicioInicio`, `ServicioInformes` | Ajustes, avisos de Inicio, informes y libro de facturas |
| `ServicioBloqueo`, `ServicioIntegridad`, `ServicioCorreo` | PIN, comprobar que nada se ha cambiado por fuera, y correo |
| `ServicioHacienda`, `ServicioConciliacion` (módulo fiscal) | Comunicar, consultar, comprobar NIF y certificado, y conciliar tras restaurar |
| `ServicioCopias`, `AlmacenDatos`, `ServicioExportacion` (infraestructura) | Copias, abrir los datos y llevárselos en formato abierto |

### Contratos que permiten cambiar piezas

`IBaseDatos` (una transacción), `IModuloFiscal`, `IGeneradorPdf`, `IImpresora`, `IEnviadorCorreo`, `ISecretos`, `IProtectorLocal`, `ICertificados`, `ITransporteAeat`, `IReloj`. Se crean
porque hay una razón concreta para sustituirlas (otro territorio fiscal, otro sistema, pruebas), no por costumbre.

## 7. Comunicación entre componentes

- **Llamadas directas** dentro del proceso. Los servicios son síncronos y sencillos; es la interfaz quien los ejecuta fuera del hilo de la pantalla, para que no se pare.
- **Un caso de uso no abre ventanas.** Si necesita una confirmación («vas a cobrar más de lo pendiente»), la devuelve como resultado, y pregunta quien lo llamó.
- **La base de datos es la cola.** Un registro sin respuesta está «por enviar»; un correo en `PENDIENTE` está «por mandar». Si el programa se cierra, al
  abrirse continúa donde estaba. No hay colas en memoria que perder.
- **Dos avisos internos**, de las tareas de fondo a la pantalla: Hacienda ha contestado, y copia hecha. Si la pantalla está ocupada, se pone al día al terminar.
- **Un solo escritor.** Todas las escrituras pasan por una conexión serializada; las lecturas van por conexiones aparte (modo WAL).
- **Una sola instancia abierta.** La segunda trae al frente la primera.

### Emitir una factura

```mermaid
sequenceDiagram
    actor U as Usuario
    participant I as Interfaz
    participant E as ServicioFacturas
    participant F as Módulo fiscal
    participant B as Base de datos
    participant S as Segundo plano
    U->>I: Pulsa «Emitir»
    I->>E: Borrador y revisión vista
    E->>E: Valida cliente, NIF, líneas, hora
    rect rgb(235, 243, 250)
    Note over E,B: Una transacción. O todo, o nada
    E->>B: BEGIN IMMEDIATE, siguiente número
    E->>F: Generar registro de alta
    F->>B: Lee la huella anterior
    F-->>E: XML validado, huella, URL del QR
    E->>E: Genera el PDF definitivo
    E->>B: Congela la factura, guarda registro y PDF
    E->>B: COMMIT
    end
    E-->>I: F-2027-0001 emitida
    par Después, sin bloquear
        S->>S: Copia el PDF a la carpeta Facturas
        S->>S: Envía el registro a la AEAT
    end
```

## 8. Reglas de cálculo

Valen para la pantalla, el PDF, el registro y los informes. **Un único código las implementa**, en `FactuDesk.Dominio`.

1. Tipo `decimal`. Nunca `double`.
2. Redondeo a 2 decimales, **medio hacia arriba en valor absoluto** (`MidpointRounding.AwayFromZero`). El redondeo por defecto de .NET es el bancario y da resultados distintos.
3. Importe de línea = `redondear(cantidad × precio × (1 − descuento))`.
4. Se suman las líneas con el mismo tratamiento fiscal: esa es la base del grupo.
5. Cuota = `redondear(base del grupo × tipo)`. **Por grupo, no por línea.** Es también la regla del modelo europeo de factura electrónica.
6. Total factura = bases + cuotas + recargos.
7. Retención = `redondear(base con retención × %)`.
8. **Total a pagar** = total factura − retención + suplidos.
9. Una línea puede ser negativa (por ejemplo, para descontar un anticipo ya facturado), pero la base de cada grupo no: una factura en negativo es una rectificativa.
10. **Precio con IVA incluido:** se guarda el precio sin IVA con cuatro decimales, `precio ÷ (1 + tipo)`, y se aplican las reglas anteriores. El total puede variar algún céntimo: se enseña antes de emitir y nunca se
    retoca la cuota.

**Ejemplo comprobado:**

| Concepto | Cantidad × precio | Dto. | Importe | IVA |
|---|---|---|---|---|
| Diseño web | 12,5 h × 48,00 | 10 % | 540,00 | 21 % |
| Mantenimiento mensual | 1 × 89,95 | | 89,95 | 21 % |
| Manual impreso | 3 × 14,95 | | 44,85 | 4 % |

Base 21 %: 629,95 → cuota 132,2895 → **132,29**. Base 4 %: 44,85 → cuota 1,794 → **1,79**. Total factura **808,88 €**. Retención 15 % de 674,80 → **101,22**. Total a
pagar **707,66 €**.

**Casos límite para las pruebas:**

- 10,50 € al 21 % son 2,205 → **2,21**. Con redondeo bancario saldría 2,20.
- Tres líneas de 10,07 € al 21 %: por grupo **6,34**; línea a línea saldría 6,33.
- 100,00 € con el 21 % incluido: precio 82,6446 → base 82,64 y cuota 17,35 → **99,99**. El total exacto no existe: con 82,65 saldría 100,01.

Todos los casos, con un juego de datos completo para los informes, en [TEST_CASES.md](TEST_CASES.md).

**Qué fecha cuenta en cada informe:** facturación e Inicio, la de **expedición**. IVA y libro de facturas, la de **operación** (devengo) o, si no hay, la de expedición. En las
rectificativas, la de expedición ⚠ (a confirmar con el asesor). Retenciones, la de expedición ⚠: el cliente las ingresa cuando paga, y el informe lo dice. Cobros, la del cobro. Las vistas `v_venta` y `v_venta_impuesto` ya lo aplican.

## 9. Módulo VERI\*FACTU

La especificación completa está en [LEGAL_REQUIREMENTS.md §6](LEGAL_REQUIREMENTS.md#6-especificación-verifactu-para-implementar).

| Componente | Responsabilidad |
|---|---|
| `ModuloVerifactu` | Traduce una factura congelada a su registro, lo encadena con el anterior de la instalación activa y comprueba las cadenas |
| `RegistroXml`, `EsquemasAeat` | Escribe el XML y lo valida contra el XSD oficial **antes** de guardarlo |
| `Huella` | Función pura. Se prueba con los tres vectores de la AEAT |
| `UrlQr` | Compone la URL de cotejo |
| `Mensajes`, `TransporteHttps` | SOAP sobre `HttpClient`, con el certificado del almacén de Windows |
| `ServicioHacienda` | Decide qué enviar, cuándo y qué hacer con cada respuesta. Pregunta por el NIF de un cliente |
| `ServicioConciliacion` | Después de restaurar: qué facturas faltan |
| `ExplicadorErrores` | De un código de la AEAT a algo que se entienda y se pueda resolver |
| `DeclaracionResponsable` | Los apartados obligatorios, con los datos que se pusieron al compilar |

Los sobres SOAP se escriben y leen con `XElement` y `XDocument`. Los XSD solo se usan para validar. Se evita generar clases desde el
WSDL: producen mucho código difícil de controlar byte a byte, y aquí lo que se guarda es exactamente lo que se envía.

### Situación de cada registro

```mermaid
stateDiagram-v2
    [*] --> Pendiente: factura emitida
    Pendiente --> Enviando: hay red y ha pasado la espera
    Enviando --> Pendiente: sin respuesta, se reintenta
    Enviando --> Correcto
    Enviando --> AceptadoConErrores
    Enviando --> Incorrecto
    AceptadoConErrores --> [*]: se subsana con un registro nuevo
    Incorrecto --> [*]: se corrige con un registro nuevo
    Correcto --> [*]
```

### Bucle de envío

1. Reunir los registros pendientes, por orden de generación y hasta 1.000. Si quedan de una instalación anterior, van antes y en su propio envío.
2. Esperar los segundos que indicó la última respuesta (60 la primera vez).
3. Enviar. Si alguno debió salir antes y no pudo, `Incidencia = S`.
4. Guardar la respuesta íntegra y el resultado de cada registro.
5. Si falla la red: reintentar a 1, 5, 15, 30 y 60 minutos, y después **cada hora**.

**Al cerrar con registros pendientes:** si hay red, se espera a terminar unos segundos. Si no, se avisa: «Quedan 2 facturas por comunicar a Hacienda.
Se enviarán cuando vuelvas a abrir el programa». No se ha añadido una tarea programada de Windows que lo abra a escondidas: complica y sorprende. Se queda en la lista de ideas.

### Entorno de pruebas y de producción

Se elige **al compilar**, no en la configuración. Una versión de pruebas usa otra carpeta de datos, otro nombre y una banda visible, y no puede abrir datos reales. Así es
imposible mandar pruebas a producción por error.

### Registro de alta de ejemplo

Corresponde a la factura de §8. **Validado contra el XSD oficial** (`SuministroLR.xsd`). Datos ficticios.

```xml
<sum:RegFactuSistemaFacturacion
    xmlns:sum="https://www2.agenciatributaria.gob.es/static_files/common/internet/dep/aplicaciones/es/aeat/tike/cont/ws/SuministroLR.xsd"
    xmlns:sum1="https://www2.agenciatributaria.gob.es/static_files/common/internet/dep/aplicaciones/es/aeat/tike/cont/ws/SuministroInformacion.xsd">
  <sum:Cabecera>
    <sum1:ObligadoEmision>
      <sum1:NombreRazon>Ana Ejemplo Ficticio</sum1:NombreRazon>
      <sum1:NIF>89890001K</sum1:NIF>
    </sum1:ObligadoEmision>
  </sum:Cabecera>
  <sum:RegistroFactura>
    <sum1:RegistroAlta>
      <sum1:IDVersion>1.0</sum1:IDVersion>
      <sum1:IDFactura>
        <sum1:IDEmisorFactura>89890001K</sum1:IDEmisorFactura>
        <sum1:NumSerieFactura>F-2027-0001</sum1:NumSerieFactura>
        <sum1:FechaExpedicionFactura>15-01-2027</sum1:FechaExpedicionFactura>
      </sum1:IDFactura>
      <sum1:NombreRazonEmisor>Ana Ejemplo Ficticio</sum1:NombreRazonEmisor>
      <sum1:TipoFactura>F1</sum1:TipoFactura>
      <sum1:DescripcionOperacion>Diseño web, mantenimiento y manual impreso</sum1:DescripcionOperacion>
      <sum1:Destinatarios>
        <sum1:IDDestinatario>
          <sum1:NombreRazon>Cliente Ficticio SL</sum1:NombreRazon>
          <sum1:NIF>B12345674</sum1:NIF>
        </sum1:IDDestinatario>
      </sum1:Destinatarios>
      <sum1:Desglose>
        <sum1:DetalleDesglose>
          <sum1:Impuesto>01</sum1:Impuesto>
          <sum1:ClaveRegimen>01</sum1:ClaveRegimen>
          <sum1:CalificacionOperacion>S1</sum1:CalificacionOperacion>
          <sum1:TipoImpositivo>21</sum1:TipoImpositivo>
          <sum1:BaseImponibleOimporteNoSujeto>629.95</sum1:BaseImponibleOimporteNoSujeto>
          <sum1:CuotaRepercutida>132.29</sum1:CuotaRepercutida>
        </sum1:DetalleDesglose>
        <sum1:DetalleDesglose>
          <sum1:Impuesto>01</sum1:Impuesto>
          <sum1:ClaveRegimen>01</sum1:ClaveRegimen>
          <sum1:CalificacionOperacion>S1</sum1:CalificacionOperacion>
          <sum1:TipoImpositivo>4</sum1:TipoImpositivo>
          <sum1:BaseImponibleOimporteNoSujeto>44.85</sum1:BaseImponibleOimporteNoSujeto>
          <sum1:CuotaRepercutida>1.79</sum1:CuotaRepercutida>
        </sum1:DetalleDesglose>
      </sum1:Desglose>
      <sum1:CuotaTotal>134.08</sum1:CuotaTotal>
      <sum1:ImporteTotal>808.88</sum1:ImporteTotal>
      <sum1:Encadenamiento>
        <sum1:PrimerRegistro>S</sum1:PrimerRegistro>
      </sum1:Encadenamiento>
      <sum1:SistemaInformatico>
        <sum1:NombreRazon>Ana Ejemplo Ficticio</sum1:NombreRazon>
        <sum1:NIF>89890001K</sum1:NIF>
        <sum1:NombreSistemaInformatico>FactuDesk</sum1:NombreSistemaInformatico>
        <sum1:IdSistemaInformatico>01</sum1:IdSistemaInformatico>
        <sum1:Version>1.0.0</sum1:Version>
        <sum1:NumeroInstalacion>20270101090000-7K2M9Q</sum1:NumeroInstalacion>
        <sum1:TipoUsoPosibleSoloVerifactu>S</sum1:TipoUsoPosibleSoloVerifactu>
        <sum1:TipoUsoPosibleMultiOT>N</sum1:TipoUsoPosibleMultiOT>
        <sum1:IndicadorMultiplesOT>N</sum1:IndicadorMultiplesOT>
      </sum1:SistemaInformatico>
      <sum1:FechaHoraHusoGenRegistro>2027-01-15T10:20:30+01:00</sum1:FechaHoraHusoGenRegistro>
      <sum1:TipoHuella>01</sum1:TipoHuella>
      <sum1:Huella>9BD25B38584347A0AC19BAB6715358B38731C2DA5452B138E5F7642BF51A8EB7</sum1:Huella>
    </sum1:RegistroAlta>
  </sum:RegistroFactura>
</sum:RegFactuSistemaFacturacion>
```

El productor (`SistemaInformatico`) y el emisor son la misma persona, como en este proyecto. La retención (101,22 €) no aparece: no forma parte del registro. La URL del QR de esta factura sería:
`https://www2.agenciatributaria.gob.es/wlpl/TIKE-CONT/ValidarQR?nif=89890001K&numserie=F-2027-0001&fecha=15-01-2027&importe=808.88`

## 10. PDF e impresión

- **Una plantilla, A4, con versión** (`A4-2`). La factura guarda qué versión usó. Las antiguas nunca se regeneran.
- Tipografía incrustada con licencia libre (Lato): el PDF se ve igual en cualquier equipo. Se guarda como **PDF/A-3B**, pensado para conservarse muchos años.
- **El borrador lleva marca de agua** «BORRADOR SIN VALIDEZ FISCAL», sin número ni QR.
- **Previsualizar** muestra las páginas como imágenes dentro del programa; no depende de tener un lector de PDF.
- **Imprimir** usa el PDF guardado, a **escala 100 %**. Ajustar a página podría dejar el QR por debajo de 30 mm.
- El logotipo se reduce al importarlo (600 px de ancho) y se guarda como PNG o JPEG. No se admite SVG.

## 11. Correo electrónico

Opcional. El programa funciona completo sin configurarlo.

| Proveedor | Qué funciona a finales de 2026 | En el programa |
|---|---|---|
| Dominio propio (hosting) | Usuario y contraseña | v1 |
| Gmail | **Contraseña de aplicación**, con verificación en dos pasos | v1, con guía paso a paso |
| **Outlook.com, Hotmail** | **La contraseña no vale desde el 16-09-2024**: exige OAuth 2.0 | v1: abrir su propio correo. OAuth 2.0, después |
| Microsoft 365 de empresa | Contraseña desactivada por defecto desde finales de diciembre de 2026, según el calendario publicado en enero; el administrador puede reactivarla | Igual que Outlook.com |

Esto **limita el requisito original** de «configurar SMTP con una cuenta propia»: no es posible para todos los proveedores. Por eso hay dos vías:

1. **SMTP** con TLS obligatorio. Nunca se conecta sin cifrar ni acepta certificados no válidos.
2. **«Abrir en mi programa de correo»:** deja el mensaje preparado y la carpeta con el PDF seleccionado para adjuntarlo. El programa anota que se abrió, no que se
   envió, porque no puede saberlo.

**Envíos dudosos:** si se corta la conexión tras mandar el mensaje, no se reintenta solo. Se marca como `DUDOSO` («no sabemos si llegó») y se pide mirar la carpeta de enviados. Duplicar
una factura en el buzón de un cliente es peor que preguntar.

La contraseña se protege con Windows (DPAPI, usuario actual) en un archivo **fuera de la base de datos**. No viaja en las copias: al restaurar en otro equipo se vuelve a
pedir.

## 12. Copias de seguridad

Cómo recuperarlas, su formato exacto y qué se ha probado: [RECUPERACION.md](RECUPERACION.md).

### 12.1 Qué contiene una copia

Un archivo `FactuDesk 2027-01-15 2030.copia` (formato ZIP) con:

| Dentro | Para qué |
|---|---|
| `facturacion.db` | Instantánea **cifrada**, con todos los PDF y registros |
| `manifiesto.json` | Versión, fecha, número de facturas, último número de cada serie y SHA-256 |
| `clave.json` | Clave de la base de datos, cifrada con la **clave de recuperación** |
| `LEEME.txt` | Cómo recuperarla, en lenguaje llano |

### 12.2 Cómo se hace

```mermaid
flowchart LR
    A["Instantánea con la API<br/>de copia de SQLite"] --> B["Abrir la copia y verificar:<br/>integridad, claves foráneas,<br/>v_incoherencia vacía, recuento"]
    B --> C["Empaquetar y<br/>calcular SHA-256"]
    C --> D["Copiar al destino<br/>como .tmp"]
    D --> E["Releer del destino<br/>y comparar SHA-256"]
    E --> F["Renombrar y<br/>anotar como verificada"]
    B -->|falla| X["Aviso claro.<br/>No se borra ninguna copia anterior"]
    E -->|falla| X
```

Copiar el archivo de la base de datos sin más **no es una copia**: puede pillar una escritura a medias. Una copia sin verificar no cuenta como copia.

| Aspecto | Valor de fábrica |
|---|---|
| Cuándo | Al cerrar, si hubo cambios, y cada 24 horas si sigue abierto. Siempre antes de actualizar o restaurar |
| Dónde | Uno o varios destinos **locales**: USB, disco externo o disco de red propio |
| Cuántas | 7 diarias, 4 semanales, 12 mensuales y todas las anuales. Solo borra archivos que creó el propio programa, y nunca la última verificada |
| Sin copia en ninguno de sus destinos en 7 días | Aviso permanente en Inicio. Las que se quedan en el ordenador porque el USB no estaba no cuentan, y se llevan a él en cuanto se conecta |
| Destino en el mismo disco | Aviso: «si se rompe este disco, perderás también la copia» |
| Destino no disponible (USB sin conectar) | Se guarda en local y se avisa |
| Carpeta sincronizada con una nube | No se acepta ([por qué](#nada-se-guarda-en-la-nube)) |

La frecuencia y los destinos se cambian en Configuración. Una copia manual se puede guardar en cualquier carpeta local.

**Lo que las copias locales no cubren:** un robo o un incendio puede llevarse a la vez el ordenador y la copia. La ayuda y la hoja de recuperación recomiendan **dos USB que se turnan, con uno siempre fuera de casa**. Van cifrados: quien encuentre uno no
puede leerlo. Por lo mismo, **tampoco sirve de nada sin la clave de recuperación**: hace falta otra hoja fuera de casa, en un sitio distinto del USB. Y la AEAT conserva los datos esenciales de cada factura.

### 12.3 La clave de recuperación

El riesgo real de cifrar es perder la clave. Si solo la protegiera Windows, **al romperse el ordenador las copias serían ilegibles**: exactamente lo que se quiere evitar.

- La base de datos se cifra con una clave aleatoria de 256 bits.
- Esa clave se guarda dos veces: protegida por la cuenta de Windows (uso diario, invisible) y cifrada con una **clave de recuperación** (AES-256-GCM, clave derivada con PBKDF2-SHA256).
- La clave de recuperación la genera el programa: 25 caracteres en cinco grupos de cinco, sin letras confundibles. Equivale a 120 bits al azar; el último carácter es de control y detecta una letra mal copiada.
- La clave cifrada se guarda también junto a los datos (`recuperacion.json`). Si Windows deja de poder abrir la suya, por ejemplo al restablecer la contraseña de la cuenta, basta con la hoja: no hace falta una copia.
- El asistente inicial imprime **dos ejemplares de la hoja de recuperación**, uno para casa y otro para fuera, y pide escribir dos de los grupos para confirmar que se guardó. No se puede omitir en silencio.
- Se puede volver a imprimir desde Configuración: el programa la conserva dentro de la propia base cifrada.
- **Red de seguridad adicional:** «Exportar todo» crea un ZIP con los PDF, un Excel, los registros en XML y todas las tablas en CSV, legible sin el programa. Y una copia normal se puede abrir sin FactuDesk ([cómo](RECUPERACION.md#abrir-una-copia-sin-el-programa)).

### 12.4 Restaurar

Restaurar una copia antigua es la operación más delicada: las facturas emitidas **después** de la copia existen para el cliente y para la AEAT, pero no para el programa. Si
se siguiera facturando sin más, se repetirían números y se bifurcaría la cadena.

```mermaid
flowchart TD
    A["Elegir copia"] --> B["Verificar y mostrar resumen:<br/>fecha, n.º de facturas, última factura"]
    B --> C["Guardar una copia de lo actual"]
    C --> D["Sustituir la base de datos"]
    D --> E["Cerrar la instalación anterior<br/>y crear un número de instalación nuevo"]
    E --> F{"¿Hay conexión<br/>y certificado?"}
    F -->|No| J["No se puede emitir<br/>hasta que los haya"]
    J --> F
    F -->|Sí| G["Consultar a la AEAT, mes a mes,<br/>todo lo que tiene de este programa"]
    G --> M["Poner al día las que ya estaban:<br/>enviadas, arregladas o anuladas<br/>después de la copia"]
    M --> H["Incorporar las facturas que faltan<br/>como RECUPERADAS y buscar su PDF<br/>en la carpeta Facturas"]
    H --> K["Decir qué números faltan en medio<br/>y preguntar si hizo alguna<br/>después de la última encontrada"]
    K --> N["Escribir las que solo tiene<br/>el cliente"]
    N --> I["Ajustar los contadores"]
    I --> L["Listo para facturar"]
```

- **Cadena nueva.** La AEAT exige otro número de instalación al reinstalar. Aplicarlo **siempre** al restaurar es la regla prudente y evita bifurcar la cadena.
- **Cómo se consulta.** La AEAT obliga a filtrar por el mes de la **fecha de operación**, no por el de expedición. Buscar solo desde el mes de la copia dejaría fuera una
  factura de enero por un trabajo de noviembre, o una rectificativa de una venta del año anterior. Por eso se recorren los **48 meses anteriores a la copia** (el plazo máximo
  habitual para rectificar) y los posteriores. Son unas 50 consultas pequeñas. Se piden con `MostrarSistemaInformatico = S` para no mezclar facturas hechas con otro programa.
- **No se limita a lo expedido desde la copia.** Una factura anterior pudo enviarse, corregirse o anularse después, y la copia no lo sabe. Con cada una se compara lo que hay aquí y lo que tiene la AEAT, y manda lo que tiene la AEAT:

  | En la copia | En la AEAT | Qué se hace |
  |---|---|---|
  | Alta pendiente, rechazada o con un aviso | Ese mismo registro, u otro posterior que se perdió con el equipo | Queda como consta allí. No se vuelve a enviar |
  | Alta comunicada de nuevo y pendiente | Todavía el registro anterior | Sigue pendiente, y se envía |
  | Alta comunicada de nuevo como si la AEAT no tuviera ninguna (`RechazoPrevio` = `X`) | Un registro anterior, que aquí consta rechazado y se aceptó después de la copia | Queda como consta allí: la AEAT no la admitiría nunca |
  | Anulación pendiente | La factura, en vigor | Sigue pendiente, y se envía |
  | Factura en vigor | Anulada | Se anula también aquí, deshaciendo los saldos si era una rectificativa. Si tiene cobros, se dice |
  | Una factura | Otra distinta con ese número: no coinciden la fecha o el total | No se toca, y se dice |

- **El programa no espera a esa comprobación para enviar lo pendiente.** Si la AEAT ya lo tenía, contesta «duplicado» y se compara la huella: solo se da por bueno si es el mismo registro.
- **Los números que faltan en medio.** La AEAT no guarda las facturas que rechaza. Si después aceptó otra, queda un hueco, y se dice: esa factura solo la tiene el cliente. También se sabe que existió si una rectificativa la cita. Esa rectificativa
  **espera** a que se escriba la que corrige: sin ella, en los libros contarían las dos.
- **Lo que la AEAT no puede saber.** Una factura emitida sin conexión, en un equipo que se rompió antes de enviarla, también la tiene solo el cliente, y se detecta preguntando por la última de cada numeración. Se pregunta por todas las que pudieron usarse,
  incluidas las del año nuevo si la copia es del anterior. El usuario la escribe: entra con su número y su fecha originales y se comunica entonces ⚠. De una rectificativa se pregunta qué factura corrige; la clave se deduce de sus importes.
- La AEAT devuelve importes, cliente y huella, **no las líneas, los suplidos ni el PDF**. Una factura recuperada es incompleta y se marca así; se le puede adjuntar el PDF. Si es una rectificativa, ajusta los saldos igual que al emitirla.
- Su documentación no aclara dos cosas de las facturas anuladas ⚠: qué huella devuelve, y si el estado viene como `Anulado` (el esquema) o «Anulada» (el ejemplo del manual). El programa funciona en los dos casos.

Todo esto lo recorre una prueba que trabaja al azar, rompe el ordenador en cualquier momento, restaura una copia de antes y comprueba que no falta ninguna factura ([las pruebas](EXPERIMENTS.md#las-pruebas-automáticas)).

VERI\*FACTU actúa aquí como una segunda red: la AEAT conserva los datos esenciales de cada factura.

## 13. Seguridad

### 13.1 Amenazas y medidas

| Amenaza | Medida |
|---|---|
| Avería, pérdida o robo del ordenador | Copias externas verificadas y clave de recuperación |
| Robo del equipo o de un USB con copias | Cifrado de la base de datos y de las copias |
| Alguien usa el ordenador encendido | Contraseña o PIN, y bloqueo automático a los 15 minutos (configurable) |
| *Ransomware* | Copias en unidades desconectadas y varias versiones. Se recomienda en la ayuda: una copia siempre conectada también se cifra |
| Manipulación de facturas antiguas | Disparadores, huella de contenido, cadena de auditoría y registros en la AEAT |
| Robo de la contraseña del correo | DPAPI; nunca en la base de datos, las copias ni los registros de error |
| Uso indebido del certificado | La clave no sale del almacén de Windows; solo se guarda qué certificado se eligió |
| Actualización falsa | Cada paquete lleva una firma propia (ECDSA P-256). El programa incluye la clave pública y no instala nada que no la cumpla |
| XML malicioso | DTD prohibidas y sin resolución de entidades externas |
| Corte de luz | WAL, `synchronous=FULL` y transacciones |
| Reloj equivocado | Se compara con la hora que devuelve el servidor de la AEAT y se avisa |

### 13.2 Qué protege el PIN, y qué no

El PIN evita que quien se sienta ante el ordenador abra las facturas. **No** detiene a un experto que ya haya entrado en la cuenta de Windows: esa protección la dan la contraseña de
Windows y BitLocker. La ayuda lo explica sin exagerar.

PIN de al menos 6 cifras o contraseña de al menos 8 caracteres. Se guarda su huella PBKDF2-SHA256 con sal. Tras 5 fallos, espera creciente. Si se olvida, se restablece con la clave de
recuperación.

### 13.3 Acceso de la Administración

El RD 1007/2023 pide separar la información fiscal de otra confidencial. En VERI\*FACTU se presume cumplido. La exportación abierta cubre lo necesario. Queda en la lista de ideas «Abrir en modo consulta»: solo facturas y registros, sin notas internas ni
clientes sin facturas.

### 13.4 Revisión de seguridad del 23-12-2026

| Qué se ha mirado | Resultado |
|---|---|
| Dependencias, directas e indirectas | Ninguna con vulnerabilidades conocidas ni retirada. La integración continua falla si aparece una |
| Secretos y datos personales en el repositorio y en **toda su historia** | Ninguno. Los NIF, nombres y correos son inventados |
| SQL | Todos los datos van como parámetros. Lo único que se compone son nombres de tablas, columnas y orden, de listas fijas |
| XML de fuera | Sin DTD ni entidades externas, y validado con los esquemas oficiales |
| Copias y Excel de fuera | De una copia solo se sacan sus archivos conocidos, a una carpeta propia, y se comprueba su suma antes de abrirla. Una celda que empieza por `=` no se ejecuta |
| Claves | Al azar, de 256 bits, y borradas de la memoria al terminar. Comparaciones en tiempo constante. PIN y hoja, con PBKDF2 y 600.000 vueltas |
| Red | Solo sale hacia la AEAT y el correo, siempre con TLS y comprobando el certificado. No escucha en ningún puerto |
| Registro de errores | Tacha NIF, correos, importes, números de factura y lo que va entre comillas. Un nombre suelto dentro de un mensaje de otra biblioteca podría pasar: por eso el informe de errores se puede leer antes de mandarlo |
| Lo que **no** protege | Los PDF de la carpeta Facturas, que están para abrirlos. Contra quien ya ha entrado en la cuenta de Windows no hay defensa: para eso, contraseña y BitLocker |

Es una revisión propia. No la ha hecho nadie de fuera.

## 14. Instalación, firma y actualizaciones

Es un programa para **un solo usuario**: no hacen falta tienda, servidor de descargas ni certificado de firma comprado.

- **Instalador por usuario**, sin permisos de administrador. Incluye .NET: no hay que instalar nada más. Se copia a mano, con un USB o una carpeta local.
- **Actualizar desde el programa:** «Instalar una versión nueva…», en Ayuda y versión, y se elige la carpeta donde se publicó: local, de un USB o de la red propia. Hace una copia, trae el paquete a una carpeta privada, comprueba allí la firma y las
  sumas, lo instala y vuelve a abrirse. No busca nada solo ni mira en internet. También sirve ejecutar el instalador nuevo, con la diferencia que se explica abajo.
- **No se publican instaladores en el repositorio**, que es público: sería ponerlos a disposición de cualquiera ([por qué importa](LEGAL_REQUIREMENTS.md#5-este-caso-córdoba-y-uso-propio)).
- **Reinstalar cambia el número de instalación; actualizar, no.** Así lo exige la AEAT. El programa guarda una marca en su propia carpeta, que sobrevive a las actualizaciones y desaparece al
  desinstalar. Si no coincide con la de la base de datos, al emitir la siguiente factura cierra la instalación anterior y empieza una cadena nueva. Comprobado: actualizar desde el programa la conserva; ejecutar otra vez el instalador la borra, y
  cuenta como reinstalación ([experimento E5](EXPERIMENTS.md#e5--instalar-actualizar-y-desinstalar)).
- **Cada versión lleva su declaración responsable.** Publicar una actualización es también un acto legal: conviene agrupar cambios en pocas versiones.

### La firma propia de los paquetes

`herramientas/publicar.cs` crea la primera vez una clave ECDSA P-256 que se queda en el ordenador de quien publica, protegida por Windows, y firma con ella el índice de versiones, que a su vez lleva la suma SHA-256 de cada paquete. La clave pública va dentro del programa: no instala nada que
no cumpla las dos cosas. Evita instalar un archivo manipulado o equivocado. No sirve para Windows: para eso está lo siguiente.

Si se pierde la clave no pasa nada grave: la versión siguiente se instala con su instalador, y lleva la clave nueva.

### Windows puede bloquear un programa sin firmar

Hay dos protecciones distintas, y conviene mirarlas **antes** de terminar el programa:

| Protección | Qué hace con un programa sin firma comprada | Qué hacer |
|---|---|---|
| SmartScreen | Avisa la primera vez: «Más información» → «Ejecutar de todas formas» | Lo hace quien instala. Puede repetirse con cada instalador nuevo |
| **Control inteligente de aplicaciones** (Windows 11) | Si está **activado, lo bloquea siempre**, también después de instalado. No admite excepciones por programa | Comprobar si está activado en ese ordenador (D-10) |

Se ve en *Seguridad de Windows → Control de aplicaciones y navegador*. Suele estar activado solo en equipos con Windows 11 recién instalado. Si lo está, hay dos salidas: desactivarlo en ese equipo, o firmar el
programa. No se decide hasta saberlo.

| Firma | Coste | ¿Sirve? |
|---|---|---|
| Ninguna | — | **Elegida**, si el control anterior está desactivado |
| Certificado OV | 150–300 $/año | Sí. Es la alternativa si hay que firmar |
| Azure Artifact Signing | ~10 $/mes | No para particulares de la UE (solo EE. UU. y Canadá) |
| Certificado EV | 400 $/año o más | No aporta nada más: no compensa |
| Microsoft Store | Gratis | No procede: es distribución pública |

## 15. Errores y soporte

- Registro local rotativo, 30 días. **Sin** nombres, NIF, importes, XML ni contraseñas: solo identificadores internos y códigos.
- Mensajes con tres partes: qué ha pasado, qué significa para ti y qué puedes hacer. El detalle técnico, plegado.
- «Guardar un informe de errores…» crea un ZIP con textos que se pueden abrir y leer antes de mandárselo a nadie. Nada se envía solo.
- Sin telemetría.

## 16. Preparado para el futuro

### 16.1 Qué queda listo hoy

Lo que se deja preparado cuesta casi nada. Lo demás **no se construye**.

| Función futura | Qué queda preparado | Qué faltaría |
|---|---|---|
| **App de Android y sincronización** | Las seis reglas de [§16.3](#163-qué-cumple-ya-la-versión-1) | API, sincronización y app: **etapas 3 y 4**, en los apartados siguientes |
| Emitir facturas electrónicas B2B (obligatorio desde el 6-10-2028) | Unidades, formas de pago y categorías de IVA codificadas; tipo de cliente; `documento.clase = FACTURA_ELECTRONICA` | Generar UBL y conectarse a la SPFE. **Fase 15** |
| Dos ordenadores que emiten | Emisión en un solo punto | Son dos SIF, con cadenas y series distintas. No está previsto |
| Varias personas | `auditoria.usuario` | Identidad y permisos |
| Banca y conciliación | Cobros con referencia y fecha | Importar Norma 43 y proponer coincidencias |
| Recordatorios de pago | Vencimientos y correo | Plantillas y reglas |
| Facturación recurrente | `DuplicarComoBorrador` | Calendario. Debe crear **borradores**, no emitir sola |
| Asesorías | Exportación en formato de la AEAT | Envío o acceso compartido |
| Varios contribuyentes | Un archivo por contribuyente | Selector y cambio de `TipoUsoPosibleMultiOT` |
| TicketBAI | `IModuloFiscal` | Otro módulo fiscal completo |

**De aquí al final de §16 es el diseño previsto de las etapas 3 y 4.** No se programa en la versión 1. **El vigente está en [movil/docs/ARQUITECTURA.md](../movil/docs/ARQUITECTURA.md)**, que lo adapta a una versión 1.0 congelada; lo que sigue queda como antecedente.

### 16.2 El móvil: quién hace qué

La app será un complemento. **El ordenador sigue siendo el único que factura y el único que tiene la verdad.**

| | Ordenador | Móvil |
|---|---|---|
| Emitir, corregir y anular facturas | Sí | **No** |
| Crear o cambiar clientes, presupuestos y productos | Sí | No |
| Consultar facturas, clientes, presupuestos, facturación del mes y del año, y quién debe dinero | Sí | Sí, también sin conexión |
| Marcar como cobrada, apuntar un cobro parcial y deshacerlo | Sí | Sí |
| Ver y compartir el PDF | Sí | Sí: el archivo original |

```mermaid
flowchart LR
    subgraph PC["Ordenador · la única fuente de verdad"]
        UI2["Interfaz"] --> CU2["Casos de uso"]
        SIN["Sincronización"] --> CU2
        CU2 --> DB2[("SQLite cifrada")]
    end
    subgraph NUBE["API · siempre disponible"]
        PUB["Lo publicado:<br/>facturas, clientes, totales,<br/>presupuestos y PDF"]
        OPE["Cobros por recoger"]
    end
    subgraph MOV["Móvil Samsung"]
        APP["App"] --- LOC["Copia cifrada, para<br/>ver sin conexión"]
    end
    SIN -->|"1 · publica"| PUB
    PUB -->|"2 · descarga"| APP
    APP -->|"3 · deja un cobro"| OPE
    OPE -->|"4 · recoge y aplica"| SIN
```

- **Nadie llama al ordenador.** Es él quien se conecta, mientras el programa está abierto. No se abre ningún puerto y la base de datos no sale de él.
- **La API es un buzón, no una segunda base de datos.** Guarda una copia de consulta y los cobros por recoger, todo cifrado con una clave que solo tienen el ordenador y el móvil.
- **Si se borra la nube entera, no se pierde nada:** el ordenador la vuelve a publicar, y el móvil guarda cada cobro hasta que el ordenador lo confirma. Cambiar de proveedor es publicar en otro sitio.
- **El móvil no calcula.** Enseña los importes que le da el ordenador. Lo único que hace es descontar sus propios cobros aún sin recoger, y lo dice.

### 16.3 Qué cumple ya la versión 1

Ni API, ni cuentas, ni tablas, ni pantallas para el móvil. Solo seis reglas que ya convienen por sí mismas:

| Regla | Para qué sirve hoy | Para qué servirá |
|---|---|---|
| La interfaz no calcula ni toca la base de datos | Todo se prueba sin pantallas | La sincronización llama a los mismos casos de uso |
| Un caso de uso no abre ventanas: devuelve la pregunta | Lo mismo | Un cobro que no encaja queda «por revisar», no bloquea nada |
| Clientes, facturas, presupuestos **y cobros** llevan un `uid` | Pulsar dos veces no cobra dos veces | Repetir un envío no duplica |
| Un solo escritor, y una transacción por cambio | Nada queda a medias | Da igual desde dónde llegue el cobro |
| El PDF se guarda una vez y no se regenera | Reimprimir da siempre lo mismo | El móvil comparte ese mismo archivo |
| Cada cifra sale de un solo sitio: vistas y casos de uso | Inicio, cobros e informes no se contradicen | El móvil las recibe hechas |

La sincronización llegará como código nuevo y una migración que **solo añade tablas** ([ya probada](DATABASE_DESIGN.md#10-ampliación-prevista-para-el-móvil)). Apagada, el programa se comporta igual que antes.

### 16.4 La API

En C#, con ASP.NET Core. Contrato escrito en OpenAPI y con número de versión (`/v1`), para que la app y el programa no se desajusten.

| Operación | Quién puede | Qué hace |
|---|---|---|
| Emparejar | El ordenador | Enseña un QR con un código de un solo uso, válido 10 minutos, y la clave de cifrado |
| Registrar el móvil | Quien lea ese QR | Le entrega una credencial propia |
| Publicar | El ordenador | Sube lo que ha cambiado, cifrado y con número de versión. No admite una versión más antigua |
| Leer lo publicado | El móvil | Descarga lo posterior a lo último que tiene, y los PDF cuando se piden |
| Dejar un cobro, o deshacerlo | El móvil | Lo guarda hasta que el ordenador lo recoja. Repetirlo no crea otro |
| Recoger y responder | El ordenador | Contesta «aplicado», «por revisar» o «descartado», y el móvil lo enseña |
| Revocar un móvil | El ordenador | Corta su acceso al momento |
| Borrar todo | El ordenador | Vacía el servicio |

- **Qué se publica:** un resumen, los clientes, y las facturas y presupuestos de cada año, en JSON. Con 500 facturas al año son unos 250 KB de datos y 50 MB de PDF.
- **Cuándo:** el ordenador publica al emitir, cobrar o cambiar algo, y recoge los cobros al abrirse y cada 15 minutos. El móvil descarga al abrirse y cada pocas horas. Sin avisos instantáneos: no hacen falta y añadirían otro servicio.
- **La credencial del ordenador** se crea al instalar el servicio. El móvil recibe la suya al emparejarse.

### 16.5 Conflictos y duplicados

Solo los cobros se escriben en dos sitios, así que solo ahí puede haber conflicto. El ordenador aplica esta regla, por orden:

1. ¿Ya había llegado ese `uid`? No se hace nada.
2. ¿La factura no está emitida, o se anuló? **Por revisar.**
3. ¿La fecha es futura? **Por revisar.**
4. ¿Supera lo pendiente? **Por revisar.** Cubre la factura ya cobrada y la sustituida por otra.
5. ¿Hay un cobro del ordenador en esa factura, del mismo importe y con tres días o menos de diferencia? **Por revisar:** quizá es el mismo.
6. Si no, se aplica.

«Por revisar» no cambia ningún importe: el ordenador lo pregunta en una frase ([pantalla](UX_UI_PLAN.md#125-en-el-ordenador)). Los 14 casos previstos, con sus resultados, están en [TEST_CASES.md §5](TEST_CASES.md#5-cobros-desde-el-móvil).

**No se usa «el último que escribe, gana»**, aunque es lo habitual en aplicaciones de móvil. Con dinero no es aceptable borrar en silencio lo que se apuntó en el otro aparato.

**Al restaurar una copia antigua** no se pierden los cobros del móvil. La API guarda los de los últimos 12 meses y el ordenador los vuelve a pedir. También pregunta por qué número de versión va, para seguir desde ahí: si no, el móvil
rechazaría los datos por antiguos.

**Si algún día se quisiera cambiar un cliente desde el móvil**, sería otra operación del mismo buzón. Llevaría la fecha de la ficha que se estaba viendo; si en el ordenador ya hubiera cambiado, quedaría por revisar. No obliga a rehacer nada, y no está previsto.

### 16.6 Seguridad y datos personales

| Riesgo | Medida |
|---|---|
| Alguien entra en el servicio de la nube, o el proveedor mira los datos | Cifrado de extremo a extremo (AES-256-GCM). El servicio no tiene la clave |
| Se pierde o roban el móvil | Se abre con huella, cara o PIN. La copia local va cifrada con una clave del *Android Keystore*, que no se puede sacar del aparato. Desde el ordenador se revoca: acceso cortado, clave nueva y todo publicado otra vez |
| Se pierde o roban el ordenador | Al restaurar en otro se corta el acceso del antiguo, se cambia la clave y se empareja el móvil otra vez |
| Un extraño llama a la API | Credencial de 256 bits, distinta para cada aparato; la API solo guarda su huella. TLS obligatorio y límite de peticiones |
| El móvil hace más de lo que debe | Su credencial solo permite leer lo publicado y dejar cobros. La operación «emitir» no existe |
| Alguien reenvía un paquete antiguo | El número de versión va dentro del cifrado: el móvil no acepta uno anterior al que tiene |
| Un gasto inesperado | Una sola copia del servicio en marcha como máximo, alerta de gasto y borrado completo con un botón |
| Datos de clientes en otra empresa | Región de la UE y [contrato de encargado](LEGAL_REQUIREMENTS.md#412-protección-de-datos-rgpd-y-lopdgdd) |
| La copia automática de Android los sube a Google | Desactivada en esta app |

**Sin usuarios ni contraseñas.** Dos aparatos se emparejan con un QR: no hay nada que recordar, que adivinar ni que recuperar. El cifrado propio cuesta unas decenas de líneas a cada lado, con funciones que ya traen .NET y Android.

### 16.7 Dónde vivirá la API: alternativas y costes

Lo que decide es que debe funcionar **con el ordenador apagado**. Uso previsto: un ordenador, un móvil, menos de 5.000 peticiones al mes y menos de 1 GB en cinco años.

| Alternativa | ¿Con el ordenador apagado? | Coste | A favor | En contra | Veredicto |
|---|---|---|---|---|---|
| El propio ordenador, con una VPN | **No** | 0 € | Nada sale de casa | No cumple lo principal | Descartada |
| Un aparato siempre encendido en casa (mini PC, Raspberry Pi) | Sí, si en casa hay luz e internet | Unos 100–150 € una vez, más la luz ⚠ | Los datos no salen de casa | Es otro ordenador que mantener y hacer accesible desde fuera. Si falla estando de viaje, no hay arreglo | Descartada |
| Una carpeta en la nube como buzón (OneDrive, Google Drive) | Sí | 0 € con cuenta personal, que se rige por condiciones de consumidor ⚠. Con cuenta de empresa, desde 5,40 € al mes más IVA | Ningún servicio propio | No es una API: sin permisos por aparato, y quien tenga la cuenta puede borrarlo todo. Depende del inicio de sesión de otra empresa | Plan B, si no se quiere ningún servicio propio. Usa el mismo formato y el mismo cifrado |
| **API propia en un servicio gestionado que se apaga solo**, como Azure Container Apps | Sí | **0 € con el uso previsto**, más unos céntimos de almacenamiento. Si quedara encendida todo el mes, del orden de 5 a 15 $ ⚠ | En C#. Sin sistema operativo que cuidar. HTTPS incluido. Regiones en la UE; Azure tiene una en España | Pide cuenta con tarjeta. **No tiene un tope de gasto automático**: hay que poner alertas. La cuota gratuita puede cambiar. Tarda unos segundos en despertar | **Recomendada** |
| API propia en un servidor alquilado (VPS) | Sí | Desde 4,61 € al mes, IVA incluido, y un dominio | Precio fijo. Fácil de mover | Hay que mantener el sistema, los certificados y la seguridad mientras dure | Alternativa, si se prefiere una cuota fija |
| La misma API en Cloudflare Workers | Sí | 0 € hasta 100.000 peticiones al día | Gratis y siempre despierta. Permite guardar los datos en la UE | Obliga a un tercer lenguaje, TypeScript | Plan B de la recomendada |
| Una plataforma con todo hecho (Supabase, Firebase) | Sí | 0 € al principio, pero Supabase **para** los proyectos gratuitos tras una semana sin uso. Sin esa pausa, desde 25 $ al mes | Cuentas y base de datos listas | El móvil hablaría con una base de datos, justo lo que se quiere evitar. Cuesta irse | Descartada |

**Cuentas de la recomendada.** El contenedor más pequeño (0,25 vCPU y 0,5 GB), encendido 8 horas durante 22 días, gasta 158.400 vCPU-segundos y 316.800 GB-segundos al mes. La cuota gratuita es de 180.000 y 360.000, y de 2 millones de
peticiones. El uso real será bastante menor, porque se apaga cuando nadie llama.

**Decidido el 24-12-2026 (D-18): Cloudflare Workers, plan gratuito.** Pesó más que no pueda costar dinero por sorpresa que escribir la API en C#. Está medido y montado: [ALOJAMIENTO](../movil/docs/ALOJAMIENTO.md). La tabla de arriba es el análisis anterior, con precios del 23-12-2026. Como la API no guarda nada único,
equivocarse de proveedor se arregla publicando en otro.

### 16.8 La app en el Samsung

Kotlin y Jetpack Compose, en su propia carpeta (`android/`), con sus pruebas y su versión.

| Pieza | Previsto | Motivo |
|---|---|---|
| Datos | Los mismos paquetes cifrados que descarga, abiertos en memoria | Son unos cientos de KB: una base de datos en el móvil no aporta nada |
| Claves | *Android Keystore* | La clave no sale del aparato |
| Abrir la app | `BiometricPrompt`: huella, cara o el PIN del móvil | No hay otra contraseña que recordar |
| Cobros sin enviar | WorkManager | Los manda cuando hay conexión, aunque se cierre la app |
| Compartir el PDF | `FileProvider` y el menú de compartir de Android | WhatsApp, correo o lo que use |

**Cómo se instala.** No irá a la tienda como app pública. Y hay un cambio con fecha: **durante 2027 Google extenderá a todo el mundo la obligación de registrar las apps que se instalan fuera de su tienda.** Ya rige en cuatro países desde el 30-9-2026.

| Vía | Coste | Qué pide | A tener en cuenta |
|---|---|---|---|
| **Prueba interna de Google Play** | 25 $, una vez | Que quien publica verifique su identidad | No es pública: solo la ven las cuentas invitadas, hasta 100. Se instala y se actualiza desde la tienda, sin tocar las protecciones del móvil |
| Cuenta de distribución limitada de Google, e instalar el archivo | 0 € | Cuenta de Google con verificación en dos pasos, nombre y dirección. Sin documento de identidad | Hasta 50 aparatos. Es para uso personal y «sin intención comercial»: hay que confirmar que encaja con una herramienta de trabajo ⚠ |
| Por cable, desde un ordenador (ADB) | 0 € | Las herramientas de Android | Para desarrollar. Google no la limita |
| Archivo sin registrar | 0 € | Activar en el móvil el «flujo avanzado», con una espera de 24 horas la primera vez | Último recurso |

**Samsung añade su propio bloqueo, el «Bloqueador automático».** Si está activado, impide instalar y actualizar lo que no venga de Google Play o de la Galaxy Store, y también las órdenes por cable: con las tres últimas vías habría que
desactivarlo cada vez. Por eso, a priori, **la primera es la más cómoda y segura para el autónomo**. De momento se instala con el archivo, que es gratis (D-19).

## 17. Estrategia de pruebas

| Nivel | Qué cubre | Dónde |
|---|---|---|
| Unitarias | Cálculo, redondeo, NIF, huella, URL del QR | Linux y Windows |
| Base de datos | Las 84 comprobaciones de [DATABASE_DESIGN.md §9](DATABASE_DESIGN.md#9-comprobaciones-realizadas) y cada migración sobre datos de la versión anterior | Linux y Windows |
| Fiscal | XML contra los XSD; cadena de 1.000 registros; todas las respuestas posibles con un servidor simulado: rechazo, duplicado, sin respuesta, `SOAPFault` | Linux y Windows |
| PDF | Contenido obligatorio presente (PdfPig); QR legible y con la URL correcta (ZXing); QR de 35 mm | Linux y Windows |
| Interfaz | Flujos completos sin pantalla, y acciones al azar si se piden | Linux y Windows |
| Al azar | Meses de operaciones sin orden: facturas, cobros, informes y AEAT tienen que cuadrar entre sí | Linux y Windows |
| Resistencia | Matar el proceso en cada paso de emitir, copiar y restaurar; disco lleno; USB retirado a mitad | Windows |
| Integración real | Entorno de pruebas de la AEAT con un certificado real | Manual, en Windows |
| Uso | Una persona sin conocimientos emite su primera factura sin ayuda | Manual, fases 4 y 14 |
| Dependencias entre capas | Falla si la interfaz usa SQL, o si el dominio conoce a otra capa | Linux y Windows |
| Sincronización (etapas 3 y 4) | Los casos M-01 a M-14, con el ordenador y el móvil simulados, sin red y en cualquier orden | Linux; al final, en el Samsung |

La integración con la AEAT **no se da por válida con el servidor simulado**: requiere una prueba real registrada.

**Objetivos medibles:** abrir en menos de 3 s; emitir en menos de 1 s; buscar entre 10.000 facturas en menos de 0,2 s; menos de 250 MB de memoria.

## 18. Riesgos técnicos

| Riesgo | Prob. | Impacto | Qué se hace |
|---|---|---|---|
| Windows bloquea el programa por no estar firmado | Media | Alto | Comprobarlo en el ordenador real en la fase 0, no al final (§14) |
| Cambia otra vez la normativa | Alta | Medio | Módulo fiscal aislado, tipos con vigencia, revisión legal en cada versión |
| Restaurar mal y duplicar números | Media | Muy alto | Conciliación obligatoria (§12.4) y restricciones en la base de datos |
| El usuario pierde la clave de recuperación | Media | Muy alto | Confirmación en el asistente, reimpresión y exportación abierta |
| El usuario no hace copias | Alta | Muy alto | Automáticas, verificadas y con aviso permanente |
| Se pierden a la vez el ordenador y la copia | Baja | Muy alto | Dos USB que se turnan, uno fuera de casa, y una segunda hoja de recuperación (§12.2) |
| Su correo no admite contraseña | Alta | Medio | Abrir en su programa de correo; OAuth 2.0 después |
| Certificado caducado o mal instalado | Alta | Medio | Asistente con prueba de conexión y avisos desde un mes antes. Sin uno que valga no se emite |
| NIF de cliente erróneo: la AEAT rechaza | Alta | Medio | Dígito de control y consulta al censo antes de emitir |
| Un cambio incompatible en Avalonia | Media | Medio | Interfaz fina; WPF como plan B; actualizar solo en versiones mayores planificadas |
| La biblioteca de cifrado deja de mantenerse | Baja | Alto | Contrato aislado; se puede volver a cifrar con otra o pasar a SQLite estándar |
| QuestPDF cambia de licencia, como PDFsharp | Baja | Medio | Versión fijada; plantilla en un solo archivo |
| Todo depende de una persona | Alta | Alto | Documentación, pruebas y formatos abiertos |
| La parte móvil complica o retrasa la versión 1 | Media | Alto | Etapas separadas. La versión 1 solo cumple las reglas de §16.3 |
| El servicio de la nube cambia de precio, de condiciones o cierra | Media | Bajo | No guarda nada único: se publica en otro sitio |
| Google cambia otra vez cómo se instala una app propia | Alta | Medio | Se decide al abrir la etapa 4. Hay cuatro vías |
| El mismo cobro, apuntado en los dos aparatos | Alta | Medio | Regla de §16.5: se pregunta, no se duplica |

## 19. Fuentes técnicas

- .NET: [ciclo de vida](https://github.com/dotnet/core/blob/main/release-notes/releases-index.json) y [sistemas admitidos por .NET 10](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md)
- Microsoft: [novedades de WPF en .NET 10](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/whats-new/net100),
  [servicio del Windows App SDK](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/release-channels),
  [opciones de firma de código](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options),
  [Control inteligente de aplicaciones](https://learn.microsoft.com/en-us/windows/apps/develop/smart-app-control/overview),
  [ciclo de Windows 10](https://learn.microsoft.com/en-us/lifecycle/products/windows-10-home-and-pro),
  [ámbitos de DPAPI](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.dataprotectionscope),
  [carpetas que OneDrive puede llevarse](https://learn.microsoft.com/en-us/sharepoint/redirect-known-folders),
  [saber si una carpeta está sincronizada](https://learn.microsoft.com/en-us/windows/win32/api/cfapi/nf-cfapi-cfgetsyncrootinfobypath)
- SQLite: [cómo se corrompe una base de datos](https://www.sqlite.org/howtocorrupt.html) · Cifrado: [opciones para SQLitePCLRaw](https://github.com/ericsink/SQLitePCL.raw/wiki/SQLite-encryption-options-for-use-with-SQLitePCLRaw)
- Licencias: [QuestPDF](https://www.questpdf.com/pricing), [PDFsharp](https://docs.pdfsharp.net/General/License/License.html)
- Avalonia: [cambios incompatibles de la versión 12](https://docs.avaloniaui.net/docs/avalonia12-breaking-changes)
- Correo: [retirada de la autenticación básica en Exchange Online](https://techcommunity.microsoft.com/blog/exchange/updated-exchange-online-smtp-auth-basic-authentication-deprecation-timeline/4489835),
  [en Outlook.com](https://support.microsoft.com/en-us/office/f4202ebf-89c6-4a8a-bec3-3d60cf7deaef)
- Soporte de [.NET MAUI](https://dotnet.microsoft.com/en-us/platform/support/policy/maui)
- Android: [registro obligatorio de apps](https://developer.android.com/developer-verification/guides), [cuenta de distribución limitada](https://developer.android.com/developer-verification/guides/limited-distribution),
  [preguntas frecuentes](https://developer.android.com/developer-verification/guides/faq), [datos sin conexión y conflictos](https://developer.android.com/topic/architecture/data-layer/offline-first),
  [Keystore](https://developer.android.com/privacy-and-security/keystore), [BiometricPrompt](https://developer.android.com/identity/sign-in/biometric-auth),
  [prueba interna de Google Play](https://support.google.com/googleplay/android-developer/answer/9845334) y
  [Bloqueador automático de Samsung](https://www.samsung.com/es/support/mobile-devices/protege-tu-dispositivo-galaxy-con-la-nueva-funcion-auto-blocker/)
- Servicios para la API: Azure Container Apps, [cuota gratuita](https://learn.microsoft.com/en-us/azure/container-apps/billing) y [apagado sin uso](https://learn.microsoft.com/en-us/azure/container-apps/scale-app);
  [límite de gasto en Azure](https://learn.microsoft.com/en-us/azure/cost-management-billing/manage/spending-limit) y [sus regiones](https://learn.microsoft.com/en-us/azure/reliability/regions-list);
  [Microsoft como encargado del tratamiento](https://learn.microsoft.com/en-us/compliance/regulatory/gdpr); [VPS de OVHcloud](https://www.ovhcloud.com/es-es/vps/);
  [Cloudflare Workers](https://developers.cloudflare.com/workers/platform/pricing/) y [dónde guarda los datos](https://developers.cloudflare.com/r2/reference/data-location/); [Supabase](https://supabase.com/pricing);
  [Microsoft 365 para empresas](https://www.microsoft.com/es/microsoft-365/business-e)

Las páginas de SQLite, Avalonia, Exchange, Outlook.com, PDFsharp, MAUI, Google Play, Samsung, OVHcloud, Cloudflare, Supabase y Microsoft 365 se conocen por buscador, no por lectura directa. El precio de un aparato en casa y las tarifas de Azure por encima de la cuota son orientativos: no se han podido confirmar en una fuente oficial. Las versiones y licencias de los paquetes proceden de la API de NuGet.

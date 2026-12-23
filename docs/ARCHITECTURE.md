# Arquitectura

Cómo se construye el programa y por qué. Los requisitos legales están en [LEGAL_REQUIREMENTS.md](LEGAL_REQUIREMENTS.md) y las tablas en
[DATABASE_DESIGN.md](DATABASE_DESIGN.md).

Versiones y licencias comprobadas en NuGet y en la documentación oficial el **23-12-2026**. Las decisiones marcadas ◐ se confirman con una prueba
técnica en la fase 0, antes de construir nada encima.

## 1. Decisiones principales

| N.º | Decisión | Motivo principal | Estado |
|---|---|---|---|
| A-01 | Aplicación de escritorio para Windows, instalable, un solo proceso, sin servidor | Funciona sin red; nada que administrar | **Decidida** |
| A-02 | C# sobre **.NET 10 LTS** | Usa directamente el almacén de certificados de Windows, que VERI\*FACTU necesita. Soporte hasta el 14-11-2028 | **Decidida** |
| A-03 | Interfaz con **Avalonia 12** | Nativa y ligera, y se puede ejecutar y probar fuera de Windows | **Decidida** ◐ |
| A-04 | **SQLite** en un archivo local cifrado | Sin instalación, muy estable, copia sencilla | **Decidida** ◐ |
| A-05 | Programa «solo VERI\*FACTU» | Cumple con menos mecanismos y menos riesgo | Propuesta |
| A-06 | Emitir es **una transacción local**; todo lo que usa la red va después | La factura nunca depende de internet | Propuesta |
| A-07 | Clave de cifrado protegida por Windows **y** por una clave de recuperación impresa | Si se rompe el ordenador, las copias se abren en otro | Propuesta ◐ |
| A-08 | Los PDF se guardan dentro de la base de datos | Una sola copia lo protege todo | Propuesta |
| A-09 | Cuatro bibliotecas de proyecto más la interfaz, sin microservicios, *plugins* ni mediadores | Lo mantiene una persona | Propuesta |
| A-10 | Actualizaciones desde una carpeta o un archivo, sin servidor ni descarga pública | Es para un solo usuario: menos piezas y nada que exponer | Propuesta ◐ |

«Decidida»: confirmada por el usuario el 23-12-2026. «Propuesta»: se da por aprobada al aprobar esta documentación.

## 2. Qué condiciona el diseño

1. **Una factura emitida es un hecho legal.** La prioridad es que no se pierda, no se duplique y no se altere. Por delante de la velocidad
   y de la comodidad.
2. **El usuario no es informático.** No sabe qué es un puerto SMTP ni un certificado. Cada fallo debe decirle qué pasa y qué hacer.
3. **Mantiene el programa una persona**, probablemente con ayuda de una IA. Menos piezas, menos dependencias.
4. **Debe durar.** La normativa ya obliga a volver sobre él en 2028 y 2029.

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

**Aviso importante:** la base de datos **no puede vivir en una carpeta de red ni en OneDrive**. SQLite documenta que ambas situaciones pueden corromperla. En esas
ubicaciones solo se guardan **copias**. Por eso tampoco se guarda en «Documentos», que en muchos equipos está sincronizada sin que el usuario lo sepa.

## 4. Stack tecnológico

| Pieza | Elección | Licencia | Notas |
|---|---|---|---|
| Lenguaje y plataforma | C#, .NET 10 LTS (10.0.16) | MIT | Pasar a .NET 12 LTS (prevista para noviembre de 2027) antes de noviembre de 2028 |
| Interfaz | Avalonia 12.2.2, con `Avalonia.Controls.DataGrid` 12.1.2 | MIT | `TreeDataGrid` **no** declara licencia MIT: no usarlo |
| Patrón de vistas | CommunityToolkit.Mvvm 8.4.2 | MIT | |
| Base de datos | `Microsoft.Data.Sqlite.Core` (línea 10.0) + Dapper 2.1.100 | MIT / Apache-2.0 | SQL explícito; sin Entity Framework: en datos fiscales interesa ver cada sentencia |
| Cifrado | `SQLite3MC.PCLRaw.bundle` 2.8.0 ◐ | MIT | Sustituye a `bundle_e_sqlcipher`, **obsoleto** en NuGet |
| PDF | QuestPDF 2026.9.2 | Community | Gratis si los ingresos anuales no llegan a 1 M USD; permite uso comercial y distribución |
| Código QR | QRCoder 1.10.0 | MIT | |
| Ver e imprimir PDF | PDFtoImage 6.1.0 + `System.Drawing.Printing` ◐ | MIT | Impresión solo en Windows |
| Correo | MailKit 5.2.0 | MIT | |
| Excel | ClosedXML 0.105.1 | MIT | |
| Actualizaciones | Velopack 1.2.161 ◐ | MIT | Instala por usuario, sin permisos de administrador |
| Registro de errores | Serilog 4.4.2 | Apache-2.0 | |
| Pruebas | xUnit v3, Avalonia.Headless, PdfPig, ZXing.Net | MIT / Apache-2.0 | ZXing lee el QR del PDF generado |

El gráfico de Inicio son doce barras: se dibuja a mano, sin biblioteca de gráficos.

Son las últimas versiones a 23-12-2026. Varias se publicaron esa misma quincena (MailKit, QRCoder, PDFtoImage, Avalonia): al empezar hay que aplicarles la política de
dependencias de más abajo.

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
        INF --> PDF["Documentos\Facturas<br/>copia de los PDF"]
        CERT["Almacén de<br/>certificados de Windows"]
        FIS -.-> CERT
    end
    SEG -->|"HTTPS + certificado"| AEAT["Agencia Tributaria"]
    SEG -->|"SMTP con TLS"| MAIL["Servidor de correo"]
    SEG --> COP["Copias: USB, red,<br/>carpeta de OneDrive"]
    UPD["Carpeta de<br/>actualizaciones"] --> SEG
```

Todo lo que cruza la frontera del ordenador es **prescindible en el momento**: si falla, se reintenta. No se abre ningún puerto de red. Las únicas conexiones a internet son con la AEAT y con el servidor de correo.

### Ubicación de los datos

| Qué | Dónde |
|---|---|
| Programa | `%LOCALAPPDATA%\FactuDesk\` (lo gestiona Velopack; se borra al desinstalar) |
| Datos | `%LOCALAPPDATA%\FactuDeskDatos\` — **fuera** de la carpeta anterior, para que desinstalar nunca borre la facturación |
| PDF para el usuario | `Documentos\Facturas\AAAA\F-2027-0001 Cliente.pdf` |
| Errores | `FactuDeskDatos\registros\`, 30 días |

## 6. Módulos

```text
src/
  FactuDesk.Dominio/              Dinero, cálculo de factura, NIF, estados. Sin dependencias externas.
  FactuDesk.Aplicacion/           Casos de uso y contratos (interfaces) de lo que necesita de fuera.
  FactuDesk.Fiscal.Verifactu/     Registros, huella, cadena, XML, QR, envío y respuestas de la AEAT.
  FactuDesk.Infraestructura/      SQLite, migraciones, PDF, impresión, correo, copias, Excel, secretos.
  FactuDesk.Escritorio/           Vistas, modelos de vista, arranque y composición.
tests/                            Un proyecto de pruebas por biblioteca, más pruebas de extremo a extremo.
recursos/aeat/                    XSD y WSDL oficiales, con su fecha de descarga.
```

**Regla de dependencias:** `Dominio ← Aplicacion ← {Fiscal, Infraestructura} ← Escritorio`. La imponen las referencias entre proyectos. La interfaz no
contiene cálculos ni SQL.

### Casos de uso principales

| Módulo | Casos de uso |
|---|---|
| Facturas | `GuardarBorrador`, `DescartarBorrador`, `DuplicarComoBorrador`, `VistaPrevia`, **`EmitirFactura`**, `GenerarDuplicado` |
| Correcciones | `CorregirFactura` (elige rectificativa, anulación o subsanación) |
| Cobros | `RegistrarCobro`, `AnularCobro`, `RegistrarDevolucion` |
| Configuración | `GuardarDatosEmisor`, `GuardarSerie`, `CrearSeriesDelAnio` |
| Clientes y conceptos | `GuardarCliente`, `BuscarClientes`, `BloquearCliente`, `ExportarDatosDeCliente`, `GuardarArticulo` |
| Presupuestos | `GuardarPresupuesto`, `EntregarPresupuesto`, `MarcarDecision`, `ConvertirEnFactura` |
| AEAT | `EnviarPendientes`, `ConsultarRegistros`, `ComprobarCertificado`, `ComprobarNif` |
| Copias | `HacerCopia`, `VerificarCopia`, `RestaurarCopia`, `ConciliarConAeat` |
| Correo | `EnviarDocumento` |
| Informes | `ResumenInicio`, `InformeVentas`, `InformeIva`, `InformeRetenciones`, `InformeCobros`, `ExportarLibroAeat` |

### Contratos que permiten cambiar piezas

`IUnidadDeTrabajo` (una transacción), `IModuloFiscal`, `IRepositorioFacturas`, `IGeneradorPdf`, `IImpresora`, `ICorreo`, `ICopias`, `IProteccionSecretos`, `ICertificados`, `IReloj`. Se crean
porque hay una razón concreta para sustituirlas (otro territorio fiscal, otro correo, pruebas), no por costumbre.

## 7. Comunicación entre componentes

- **Llamadas directas** dentro del proceso. La interfaz invoca casos de uso asíncronos.
- **La base de datos es la cola.** Un registro sin respuesta está «por enviar»; un correo en `PENDIENTE` está «por mandar». Si el programa se cierra, al
  abrirse continúa donde estaba. No hay colas en memoria que perder.
- **Avisos internos** para refrescar la pantalla: `FacturaEmitida`, `RegistroRespondido`, `CopiaTerminada`, `ConexionCambiada`.
- **Un solo escritor.** Todas las escrituras pasan por una conexión serializada; las lecturas van por conexiones aparte (modo WAL).
- **Una sola instancia abierta.** La segunda trae al frente la primera.

### Emitir una factura

```mermaid
sequenceDiagram
    actor U as Usuario
    participant I as Interfaz
    participant E as EmitirFactura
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
        S->>S: Copia el PDF a Documentos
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

**Qué fecha cuenta en cada informe:** facturación e Inicio, la de **expedición**. IVA, la de **operación** (devengo) o, si no hay, la de expedición. En las
rectificativas, la de expedición ⚠ (a confirmar con el asesor). Retenciones, la de expedición ⚠: el cliente las ingresa cuando paga, y el informe lo dice. Cobros, la del cobro. Las vistas `v_venta` y `v_venta_impuesto` ya lo aplican.

## 9. Módulo VERI\*FACTU

La especificación completa está en [LEGAL_REQUIREMENTS.md §6](LEGAL_REQUIREMENTS.md#6-especificación-verifactu-para-implementar).

| Componente | Responsabilidad |
|---|---|
| `GeneradorRegistros` | Traduce una factura congelada a `RegistroAlta` o `RegistroAnulacion`, y valida contra el XSD |
| `CalculadoraHuella` | Función pura. Se prueba con los tres vectores de la AEAT |
| `Cadena` | Obtiene el registro anterior de la instalación activa y comprueba el último enlace |
| `UrlQr` | Compone la URL de cotejo |
| `ClienteAeat` | SOAP sobre `HttpClient`, con el certificado del almacén de Windows |
| `RemisionPendiente` | Decide qué enviar, cuándo y qué hacer con cada respuesta |
| `ComprobadorNif` | Pregunta a la AEAT si el NIF de un cliente está en el censo |

Los sobres SOAP se escriben y leen con `XmlWriter` y `XDocument` a partir de plantillas propias. Los XSD solo se usan para validar. Se evita generar clases desde el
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
Se enviarán cuando vuelvas a abrir el programa». **[R]** Una tarea programada de Windows, del propio usuario, puede abrir el programa en segundo plano cada hora mientras quede algo pendiente. Se valora en la fase 6.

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
        <sum1:NombreRazon>Productor Ficticio</sum1:NombreRazon>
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

La retención (101,22 €) no aparece: no forma parte del registro. La URL del QR de esta factura sería:
`https://www2.agenciatributaria.gob.es/wlpl/TIKE-CONT/ValidarQR?nif=89890001K&numserie=F-2027-0001&fecha=15-01-2027&importe=808.88`

## 10. PDF e impresión

- **Una plantilla, A4, con versión** (`A4-1`). La factura guarda qué versión usó. Las antiguas nunca se regeneran.
- Tipografía incrustada con licencia libre (Inter o similar): el PDF se ve igual en cualquier equipo.
- **El borrador lleva marca de agua** «BORRADOR — SIN VALIDEZ FISCAL», sin número ni QR.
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
| Dónde | Uno o varios destinos: USB, red o carpeta sincronizada |
| Cuántas | 7 diarias, 4 semanales, 12 mensuales y todas las anuales. Solo borra archivos que creó el propio programa, y nunca la última verificada |
| Sin copia verificada en 7 días | Aviso permanente en Inicio |
| Destino en el mismo disco | Aviso: «si se rompe este disco, perderás también la copia» |
| Destino no disponible (USB sin conectar) | Se guarda en local y se avisa |

La frecuencia, los destinos y el número de copias se cambian en Configuración. Una copia manual se puede guardar en cualquier carpeta.

### 12.3 La clave de recuperación

El riesgo real de cifrar es perder la clave. Si solo la protegiera Windows, **al romperse el ordenador las copias serían ilegibles**: exactamente lo que se quiere evitar.

- La base de datos se cifra con una clave aleatoria de 256 bits.
- Esa clave se guarda dos veces: protegida por la cuenta de Windows (uso diario, invisible) y cifrada con una **clave de recuperación** (AES-256-GCM, clave derivada con PBKDF2-SHA256).
- La clave de recuperación la genera el programa: 26 caracteres en grupos, sin letras confundibles.
- El asistente inicial imprime una **hoja de recuperación** y pide escribir dos de los grupos para confirmar que se guardó. No se puede omitir en silencio.
- Se puede volver a imprimir desde Configuración: el programa la conserva dentro de la propia base cifrada.
- **Red de seguridad adicional:** «Exportar todo en formato abierto» crea una carpeta con los PDF, un Excel y los XML, legible sin el programa.

### 12.4 Restaurar

Restaurar una copia antigua es la operación más delicada: las facturas emitidas **después** de la copia existen para el cliente y para la AEAT, pero no para el programa. Si
se siguiera facturando sin más, se repetirían números y se bifurcaría la cadena.

```mermaid
flowchart TD
    A["Elegir copia"] --> B["Verificar y mostrar resumen:<br/>fecha, n.º de facturas, última factura"]
    B --> C["Guardar una copia de lo actual"]
    C --> D["Sustituir la base de datos"]
    D --> E["Cerrar la instalación anterior<br/>y crear un número de instalación nuevo"]
    E --> F{"¿Hay conexión?"}
    F -->|Sí| G["Consultar a la AEAT, mes a mes,<br/>lo expedido desde la copia"]
    G --> H["Incorporar las facturas que faltan<br/>como RECUPERADAS y buscar su PDF<br/>en Documentos\Facturas"]
    H --> K["Preguntar si hizo alguna<br/>después de la última encontrada"]
    F -->|No| J["No se puede emitir hasta conciliar,<br/>o hasta que el usuario confirme<br/>su última factura de cada serie"]
    K --> I["Ajustar los contadores"]
    J --> I
    I --> L["Listo para facturar"]
```

- **Cadena nueva.** La AEAT exige otro número de instalación al reinstalar. Aplicarlo **siempre** al restaurar es la regla prudente y evita bifurcar la cadena.
- **Cómo se consulta.** La AEAT obliga a filtrar por el mes de la **fecha de operación**, no por el de expedición. Buscar solo desde el mes de la copia dejaría fuera una
  factura de enero por un trabajo de noviembre, o una rectificativa de una venta del año anterior. Por eso se recorren los **48 meses anteriores a la copia** (el plazo máximo
  habitual para rectificar) y los posteriores, siempre con `RangoFechaExpedicion` desde el día de la copia. Son unas 50 consultas pequeñas. Se piden con
  `MostrarSistemaInformatico = S` para no mezclar facturas hechas con otro programa.
- **Lo que la AEAT no puede saber.** Una factura emitida sin conexión, en un equipo que se rompió antes de enviarla, solo la tiene el cliente. Se detecta por un hueco en la
  numeración o preguntando por la última. El usuario la recupera con su PDF: entra con su número y su fecha originales y se comunica entonces ⚠.
- La AEAT devuelve importes, cliente y huella, **no las líneas ni el PDF**. Una factura recuperada es incompleta y se marca así; se le puede adjuntar el PDF.
- Un registro que en la copia constaba como pendiente quizá sí se envió. Se compara su huella con la que devuelve la AEAT antes de reenviarlo.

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

## 14. Instalación, firma y actualizaciones

Es un programa para **un solo usuario**: no hacen falta tienda, servidor de descargas ni certificado de firma comprado.

- **Instalador por usuario**, sin permisos de administrador. Incluye .NET: no hay que instalar nada más. Se entrega a mano: USB, carpeta compartida o correo.
- **Actualizar, de dos formas:**
  1. **Carpeta de actualizaciones** (opcional): una carpeta de OneDrive compartida, o de red. El programa la mira al abrir y ofrece la versión nueva.
  2. **«Instalar una versión nueva…»** en Configuración: se elige el archivo.

  En ambos casos comprueba la firma del paquete, hace una copia verificada y aplica el cambio **al volver a abrir**, nunca mientras se trabaja. Se puede posponer. Velopack ya
  admite carpetas locales y de red como origen (`SimpleFileSource`).
- **No se publican instaladores en el repositorio**, que es público: sería ponerlos a disposición de cualquiera ([por qué importa](LEGAL_REQUIREMENTS.md#5-este-caso-córdoba-y-uso-propio)).
- **Reinstalar cambia el número de instalación; actualizar, no.** Así lo exige la AEAT. El programa guarda una marca en su propia carpeta, que sobrevive a las actualizaciones y desaparece al
  desinstalar. Si al arrancar no coincide con la de la base de datos, cierra la instalación anterior y empieza una cadena nueva. ◐ Se comprueba en el experimento E5.
- **Cada versión lleva su declaración responsable.** Publicar una actualización es también un acto legal: conviene agrupar cambios en pocas versiones.

### La firma propia de los paquetes

La clave privada la guarda quien desarrolla, **fuera del repositorio** y con copia. Se firma en su equipo, no en la integración continua. Cuesta unas decenas de líneas con las clases de .NET y evita
instalar un archivo manipulado o equivocado. No sirve para Windows: para eso está lo siguiente.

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
- «Guardar informe para soporte» enseña su contenido **antes** de guardarlo. Nada se envía solo.
- Sin telemetría.

## 16. Preparado para el futuro

Lo que se deja listo cuesta casi nada hoy. Lo demás **no se construye**.

| Función futura | Qué queda preparado | Qué faltaría |
|---|---|---|
| Factura electrónica B2B (obligatoria en 2028) | Unidades, formas de pago y categorías de IVA codificadas; tipo de cliente; `documento.clase = FACTURA_ELECTRONICA` | Generar UBL y conectarse a la SPFE. **Fase 15** |
| Sincronizar equipos | Identificadores `uid` únicos; emisión en un solo punto | Un servidor. Dos equipos que emiten son dos SIF, con cadenas y series distintas |
| Aplicación móvil, multiusuario | Casos de uso separados de la interfaz; `auditoria.usuario` | API, identidad y permisos |
| Banca y conciliación | Cobros con referencia y fecha | Importar Norma 43 y proponer coincidencias |
| Recordatorios de pago | Vencimientos y correo | Plantillas y reglas |
| Facturación recurrente | `DuplicarComoBorrador` | Calendario. Debe crear **borradores**, no emitir sola |
| Asesorías | Exportación en formato de la AEAT | Envío o acceso compartido |
| Varios contribuyentes | Un archivo por contribuyente | Selector y cambio de `TipoUsoPosibleMultiOT` |
| TicketBAI | `IModuloFiscal` | Otro módulo fiscal completo |

## 17. Estrategia de pruebas

| Nivel | Qué cubre | Dónde |
|---|---|---|
| Unitarias | Cálculo, redondeo, NIF, huella, URL del QR | Linux y Windows |
| Base de datos | Las 78 comprobaciones de [DATABASE_DESIGN.md §9](DATABASE_DESIGN.md#9-comprobaciones-realizadas) y cada migración sobre datos de la versión anterior | Linux y Windows |
| Fiscal | XML contra los XSD; cadena de 1.000 registros; todas las respuestas posibles con un servidor simulado: rechazo, duplicado, sin respuesta, `SOAPFault` | Linux y Windows |
| PDF | Contenido obligatorio presente (PdfPig); QR legible y con la URL correcta (ZXing); QR de 35 mm | Linux y Windows |
| Interfaz | Flujos completos sin pantalla y capturas comparadas | Linux y Windows |
| Resistencia | Matar el proceso en cada paso de emitir, copiar y restaurar; disco lleno; USB retirado a mitad | Windows |
| Integración real | Entorno de pruebas de la AEAT con un certificado real | Manual, en Windows |
| Uso | Una persona sin conocimientos emite su primera factura sin ayuda | Manual, fases 4 y 14 |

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
| Su correo no admite contraseña | Alta | Medio | Abrir en su programa de correo; OAuth 2.0 después |
| Certificado caducado o mal instalado | Alta | Medio | Asistente con prueba de conexión y avisos de caducidad. Se sigue facturando mientras tanto |
| NIF de cliente erróneo: la AEAT rechaza | Alta | Medio | Dígito de control y consulta al censo antes de emitir |
| Un cambio incompatible en Avalonia | Media | Medio | Interfaz fina; WPF como plan B; actualizar solo en versiones mayores planificadas |
| La biblioteca de cifrado deja de mantenerse | Baja | Alto | Contrato aislado; se puede volver a cifrar con otra o pasar a SQLite estándar |
| QuestPDF cambia de licencia, como PDFsharp | Baja | Medio | Versión fijada; plantilla en un solo archivo |
| Todo depende de una persona | Alta | Alto | Documentación, pruebas y formatos abiertos |

## 19. Fuentes técnicas

- .NET: [ciclo de vida](https://github.com/dotnet/core/blob/main/release-notes/releases-index.json) y [sistemas admitidos por .NET 10](https://github.com/dotnet/core/blob/main/release-notes/10.0/supported-os.md)
- Microsoft: [novedades de WPF en .NET 10](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/whats-new/net100),
  [servicio del Windows App SDK](https://learn.microsoft.com/en-us/windows/apps/windows-app-sdk/release-channels),
  [opciones de firma de código](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options),
  [Control inteligente de aplicaciones](https://learn.microsoft.com/en-us/windows/apps/develop/smart-app-control/overview),
  [ciclo de Windows 10](https://learn.microsoft.com/en-us/lifecycle/products/windows-10-home-and-pro),
  [ámbitos de DPAPI](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.dataprotectionscope)
- SQLite: [cómo se corrompe una base de datos](https://www.sqlite.org/howtocorrupt.html) · Cifrado: [opciones para SQLitePCLRaw](https://github.com/ericsink/SQLitePCL.raw/wiki/SQLite-encryption-options-for-use-with-SQLitePCLRaw)
- Licencias: [QuestPDF](https://www.questpdf.com/pricing), [PDFsharp](https://docs.pdfsharp.net/General/License/License.html)
- Avalonia: [cambios incompatibles de la versión 12](https://docs.avaloniaui.net/docs/avalonia12-breaking-changes)
- Correo: [retirada de la autenticación básica en Exchange Online](https://techcommunity.microsoft.com/blog/exchange/updated-exchange-online-smtp-auth-basic-authentication-deprecation-timeline/4489835),
  [en Outlook.com](https://support.microsoft.com/en-us/office/f4202ebf-89c6-4a8a-bec3-3d60cf7deaef)
- Soporte de [.NET MAUI](https://dotnet.microsoft.com/en-us/platform/support/policy/maui)

Las páginas de SQLite, Avalonia, Exchange, Outlook.com, PDFsharp y MAUI se conocen por buscador, no por lectura directa. Las versiones y licencias de los paquetes proceden de la API de NuGet.

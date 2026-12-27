# FactuDesk

Programa de escritorio para Windows con el que un autónomo hace sus facturas y presupuestos, los imprime o envía, y sabe quién le debe dinero. Pensado para quien no sabe de
informática ni de contabilidad:

**abrir → seleccionar cliente → crear factura → guardar → imprimir o enviar**

![Pantalla de inicio](docs/img/inicio.png)

*La pantalla de inicio: los avisos de lo que hay pendiente, lo facturado, lo cobrado y lo que falta por cobrar, la facturación mes a mes y las últimas facturas, cada una con su estado.*

> **No es un producto y no se ofrece a nadie.** Lo desarrolla, para su propio uso, el mismo autónomo que facturará con él. No se vende, no se distribuye y no se publican instaladores.
>
> **Todavía no se factura con él de verdad.** La versión 1.0 está programada y probada, pero falta comprobarla contra la Agencia Tributaria con un certificado real, la revisión de un asesor y la declaración responsable de su productor. Superar las pruebas técnicas **no** es
> ninguna certificación legal. Lo que falta está en la [puerta de producción](docs/DEVELOPMENT_PLAN.md#4-puerta-de-producción).
>
> **La versión 1.0.2 está congelada** desde el 25 de diciembre de 2026. Su autor aún no la ha podido probar en su propio ordenador, porque no dispone de uno con Windows. Hasta que lo haga no se cambia nada de ella ([cómo está todo](docs/ESTADO.md)).

## Qué hace

- **Facturas** con IVA, retención, recargo, descuentos y suplidos; borradores que se guardan solos, vista previa, PDF e impresión. Una factura emitida no se puede cambiar ni borrar: se corrige con otra.
- **VERI\*FACTU:** registro encadenado con su huella, código QR y comunicación con la Agencia Tributaria, con cola cuando no hay internet.
- **Presupuestos** con revisiones, que se convierten en factura sin volver a escribirlos.
- **Clientes, productos y cobros**, totales o parciales. Quién debe qué, y desde cuándo.
- **Informes** de ventas, IVA y retenciones, en Excel, y el libro de facturas en el formato de la Agencia Tributaria.
- **Correo** con la cuenta propia, o abriendo el programa de correo que ya se use.
- **Copias de seguridad cifradas** en USB o discos propios, comprobadas una a una, y recuperación en otro ordenador con una hoja de papel.

Todo se queda en el ordenador. Funciona sin internet; solo se conecta para hablar con la Agencia Tributaria y con el correo. No tiene servidor, no guarda nada en la nube y no hay cuotas.

## Documentación

| Documento | Qué contiene |
|---|---|
| **[ESTADO](docs/ESTADO.md)** | **Qué está terminado, qué falta ver en el ordenador y qué falta con Hacienda.** Y qué hay que guardar para recuperar el proyecto |
| [MANUAL](docs/MANUAL.md) | Cómo se usa, para quien factura |
| [RECUPERACION](docs/RECUPERACION.md) | Qué hacer si se rompe el ordenador, y cómo se abre una copia sin el programa |
| [INSTALACION](docs/INSTALACION.md) | Compilar, instalar, actualizar y pasar a facturas reales |
| [PRUEBA_AISLADA](docs/PRUEBA_AISLADA.md) | Cómo probarlo paso a paso, sin certificado, y borrarlo todo al acabar |
| [PROTECCION_DE_DATOS](docs/PROTECCION_DE_DATOS.md) | Qué tiene que hacer quien factura con los datos de sus clientes, con modelos |
| [PROJECT_OVERVIEW](docs/PROJECT_OVERVIEW.md) | Qué es, alcance, contradicciones resueltas y decisiones. **Para programar, empieza por aquí** |
| [LEGAL_REQUIREMENTS](docs/LEGAL_REQUIREMENTS.md) | Qué exige la ley, qué cumple ya el programa y qué falta |
| [ARCHITECTURE](docs/ARCHITECTURE.md) | Tecnología, módulos, cálculo, copias, seguridad e instalación |
| [DATABASE_DESIGN](docs/DATABASE_DESIGN.md) | SQL completo, ejecutado y probado |
| [UX_UI_PLAN](docs/UX_UI_PLAN.md) | Pantallas, textos y flujos |
| [EXPERIMENTS](docs/EXPERIMENTS.md) | Qué se ha comprobado de verdad, con sus resultados, y qué no |
| [DEVELOPMENT_PLAN](docs/DEVELOPMENT_PLAN.md) | Cuatro etapas, con sus fases y criterios de aceptación |
| [TEST_CASES](docs/TEST_CASES.md) | Casos con resultados exactos |
| [TODO](docs/TODO.md) | Tareas y puntos abiertos |

Quien vaya a programar debe leer también [CLAUDE.md](CLAUDE.md).

## Probarlo

Con el [SDK de .NET 10](https://dotnet.microsoft.com/download), en Windows 11 o Linux:

```text
dotnet test --solution FactuDesk.slnx
dotnet run --project src/FactuDesk.Escritorio
```

Se compila la **edición de pruebas**: usa sus propios datos, comunica sus facturas solo al entorno de pruebas de la Agencia Tributaria y las marca como «documento de prueba sin validez». [Cómo probarla sin riesgos](docs/PRUEBA_AISLADA.md). La edición real no se puede compilar sin los datos de su productor, que no están aquí.

## Tecnología

C# y .NET 10, interfaz con Avalonia y base de datos SQLite cifrada. Las bibliotecas de terceros y sus licencias están en [LICENCIAS.txt](LICENCIAS.txt).

Tiene una app complementaria para Android, con la que consultar y apuntar cobros. No hace facturas. Está aparte, en la carpeta [`movil/`](movil/README.md), sin tocar el programa de escritorio.

## Licencia

Sin licencia: todos los derechos reservados. El código y los documentos se pueden leer, pero no reutilizar.

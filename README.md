# FactuDesk

Programa de escritorio para Windows con el que un autónomo hace sus facturas y presupuestos, los imprime o envía, y sabe quién le debe dinero. Pensado para quien no sabe de
informática ni de contabilidad:

**abrir → seleccionar cliente → crear factura → guardar → imprimir o enviar**

Más adelante tendrá una app complementaria para Android, con la que consultar y apuntar cobros. No hará facturas.

> **En desarrollo. No sirve para facturar.**
> De momento solo hay documentación. Es un proyecto de uso propio: lo desarrolla el mismo autónomo que lo usará. No se vende, no se distribuye y no se ofrece a terceros. No publica instaladores ni incluye declaración responsable.

## Documentación

| Documento | Qué contiene |
|---|---|
| [PROJECT_OVERVIEW](docs/PROJECT_OVERVIEW.md) | Qué es, alcance, contradicciones resueltas y decisiones. **Empieza por aquí** |
| [LEGAL_REQUIREMENTS](docs/LEGAL_REQUIREMENTS.md) | Qué exige la ley, a quién y desde cuándo, y la especificación VERI\*FACTU |
| [ARCHITECTURE](docs/ARCHITECTURE.md) | Tecnología, módulos, cálculo, copias, seguridad e instalación |
| [DATABASE_DESIGN](docs/DATABASE_DESIGN.md) | SQL completo, ejecutado y probado |
| [UX_UI_PLAN](docs/UX_UI_PLAN.md) | Pantallas, textos y flujos |
| [DEVELOPMENT_PLAN](docs/DEVELOPMENT_PLAN.md) | Cuatro etapas, con sus fases, criterios de aceptación y pruebas |
| [TEST_CASES](docs/TEST_CASES.md) | Casos con resultados exactos |
| [TODO](docs/TODO.md) | Tareas y puntos abiertos |

Quien vaya a programar debe leer también [CLAUDE.md](CLAUDE.md).

## Tecnología

C# y .NET 10, interfaz con Avalonia y base de datos SQLite cifrada en el propio ordenador. Funciona sin internet; solo se conecta para comunicar las facturas a la Agencia Tributaria y para el correo. No tiene servidor, no guarda nada en la nube y no hay cuotas.

La app de Android, en Kotlin con Jetpack Compose, y la API que la une con el ordenador son etapas posteriores e independientes.

## Licencia

Sin licencia: todos los derechos reservados. El código y los documentos se pueden leer, pero no reutilizar.

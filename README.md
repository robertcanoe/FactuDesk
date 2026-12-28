<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/img/portada-dark.webp">
    <img src="docs/img/portada-light.webp" alt="FactuDesk: facturas y presupuestos para un autónomo. La pantalla de inicio y la vista previa de una factura">
  </picture>
</p>

# FactuDesk

Programa de escritorio para Windows con el que un autónomo hace sus facturas y presupuestos, los imprime o envía, y sabe quién le debe dinero. Pensado para quien no sabe de informática ni de contabilidad: abrir, elegir el cliente, escribir el trabajo y emitir.

[![Comprobaciones](https://github.com/robertcanoe/FactuDesk/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/robertcanoe/FactuDesk/actions/workflows/ci.yml)
[![Móvil](https://github.com/robertcanoe/FactuDesk/actions/workflows/movil.yml/badge.svg?branch=main)](https://github.com/robertcanoe/FactuDesk/actions/workflows/movil.yml)
![Windows 11](https://img.shields.io/badge/Windows-11-0078D4)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![Avalonia 12](https://img.shields.io/badge/Avalonia-12-1F5FA6)
![Sin nube](https://img.shields.io/badge/nube-ninguna-1C6E40)

Versión actual: **1.0.2**, congelada · [Cómo está todo](docs/ESTADO.md) · [Novedades](CHANGELOG.md) · [Documentación](docs/README.md)

> [!IMPORTANT]
> **No es un producto y no se ofrece a nadie.** Lo desarrolla, para su propio uso, el mismo autónomo que facturará con él. No se vende, no se distribuye y no se publican instaladores.
>
> **Todavía no se factura con él de verdad.** Está programado y probado, pero falta comprobarlo contra la Agencia Tributaria con un certificado real, la revisión de un asesor y la declaración responsable de su productor. Superar las pruebas técnicas **no** es ninguna certificación legal: lo que falta está en la [puerta de producción](docs/DEVELOPMENT_PLAN.md#4-puerta-de-producción).
>
> **La 1.0.2 está congelada** desde el 25 de diciembre de 2026. Su autor aún no la ha podido probar en su propio ordenador, porque no dispone de uno con Windows. Hasta que lo haga no se cambia nada de ella.

## Qué hace

| Parte | Qué hace |
| --- | --- |
| **Facturas** | IVA, retención, recargo, descuentos y suplidos. Los borradores se guardan solos; una factura emitida no se cambia ni se borra, se corrige con otra |
| **VERI\*FACTU** | Registros encadenados con su huella, código QR y comunicación con la Agencia Tributaria, con cola cuando no hay internet. Probado contra una imitación, [no contra la AEAT](docs/EXPERIMENTS.md#e1--hablar-con-la-aeat-de-verdad) |
| **Presupuestos** | Con revisiones. El aceptado se convierte en factura sin volver a escribirlo |
| **Clientes y cobros** | Quién debe qué y desde cuándo, con cobros totales o parciales |
| **Informes** | Ventas, IVA y retenciones, en Excel, y el libro de facturas en el formato de la Agencia Tributaria |
| **Correo** | Con la cuenta propia, o abriendo el programa de correo que ya se use |
| **Copias de seguridad** | Cifradas, en USB o discos propios y comprobadas una a una. Se recuperan en otro ordenador con una hoja de papel |

Todo se queda en el ordenador. Funciona sin internet, no tiene servidor ni cuotas, y solo se conecta para hablar con la Agencia Tributaria y con el correo.

## Empezar

Con el [SDK de .NET 10](https://dotnet.microsoft.com/download), en Windows 11 o Linux:

```bash
git clone https://github.com/robertcanoe/FactuDesk.git
cd FactuDesk
dotnet run --project src/FactuDesk.Escritorio
```

Se abre la **edición de pruebas**: usa sus propios datos, comunica sus facturas solo al entorno de pruebas de la Agencia Tributaria y las marca como «documento de prueba sin validez». [Así se prueba sin riesgos](docs/PRUEBA_AISLADA.md). La edición real no se puede compilar sin los datos de su productor, que no están aquí.

## Documentación

| Para usarlo | Por dentro |
| --- | --- |
| [Las pantallas](docs/PANTALLAS.md), con capturas | [Visión general](docs/PROJECT_OVERVIEW.md). Para programar, empieza aquí |
| [Manual](docs/MANUAL.md) | [Arquitectura](docs/ARCHITECTURE.md) |
| [Instalación](docs/INSTALACION.md) y [recuperación](docs/RECUPERACION.md) | [Requisitos legales](docs/LEGAL_REQUIREMENTS.md) |
| [Protección de datos](docs/PROTECCION_DE_DATOS.md) | [Desarrollo, pruebas y versiones](docs/DESARROLLO.md) |

El resto, en el [índice](docs/README.md). Tiene una app complementaria para Android, con la que consultar y apuntar cobros sin hacer facturas: va aparte, en [`movil/`](movil/README.md).

**Sin licencia:** todos los derechos reservados. El código y los documentos se pueden leer, pero no reutilizar. Las bibliotecas de terceros y sus licencias están en [LICENCIAS.txt](LICENCIAS.txt).

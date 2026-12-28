# Desarrollo

Cómo abrir FactuDesk, comprobarlo y mantener su documentación. Las reglas para tocarlo están en [CLAUDE.md](../CLAUDE.md), y mandan sobre lo que ponga aquí. El diseño, en [ARCHITECTURE](ARCHITECTURE.md).

> [!IMPORTANT]
> **La versión 1.0.2 está congelada.** No se cambia nada en `src/`, `tests/`, `herramientas/`, `recursos/`, `.github/scripts/`, los archivos de compilación de la raíz ni `ci.yml`. Lo vigila la integración continua.

- [Abrirlo y probarlo](#abrirlo-y-probarlo)
- [Integración continua](#integración-continua)
- [Versiones](#versiones)
- [Imágenes de la documentación](#imágenes-de-la-documentación)
- [Enlaces](#enlaces)

## Abrirlo y probarlo

Con el [SDK de .NET 10](https://dotnet.microsoft.com/download), en Windows 11 o Linux:

```bash
dotnet test --solution FactuDesk.slnx
dotnet run --project src/FactuDesk.Escritorio
```

Las pruebas tardan unos dos minutos. Un aviso del compilador es un error. Hay más órdenes, también para probar al azar y medir el rendimiento, en [CLAUDE.md](../CLAUDE.md#órdenes). Para crear el instalador, [INSTALACION](INSTALACION.md#qué-hace-falta-para-compilar).

## Integración continua

| Flujo | Qué hace |
| --- | --- |
| **Comprobaciones** (`ci.yml`) | Compila y prueba en Ubuntu y en Windows. Instala, usa, actualiza y desinstala el programa en dos Windows |
| **FactuDesk Mobile** (`movil.yml`) | Lo mismo con la app, el servidor y el Enlace. Vigila que el escritorio siga congelado y que no haya secretos ni datos personales, tampoco en la historia |
| **Documentación** (`docs.yml`) | Enlaces, imágenes y que la versión sea la misma en todas partes. Cuando un número nuevo pasa las comprobaciones en `main`, publica sus novedades |

**Ningún flujo publica un programa.** [Por qué](INSTALACION.md#los-instaladores-no-se-publican).

## Versiones

El número está en `Directory.Build.props`. Cuando se pueda volver a cambiar:

1. Sube el número. Cada versión es un acto legal nuevo: [agrupa los cambios](INSTALACION.md#tus-datos-de-productor).
2. Añádela al principio de [CHANGELOG.md](../CHANGELOG.md), con su fecha y lo que cambia para quien factura.
3. Cambia **Versión actual** en el `README.md`.
4. Comprueba que todo coincide:

   ```bash
   python3 docs/herramientas/version.py comprobar
   ```

Al llegar a `main`, y si pasa todas las comprobaciones, sus novedades quedan publicadas en GitHub. Solo las novedades.

## Imágenes de la documentación

Las pantallas las dibujan las pruebas de la interfaz, con datos inventados. Las de la app del móvil salen de `movil/docs/img`. A todas se les pone el marco, y con ellas se compone la portada, con [Node](https://nodejs.org) 22 o posterior:

```bash
CAPTURAS=/tmp/pantallas ESCALA=2 dotnet run --project tests/FactuDesk.Escritorio.Pruebas
node docs/herramientas/capturas.mjs /tmp/pantallas
```

La primera orden tarda varios minutos. Al dibujar al doble de tamaño, alguna prueba puede agotar su tiempo: no es un fallo si sin `ESCALA` pasa. La segunda descarga Playwright, la primera vez, en una carpeta temporal: no se añade al proyecto. **Mira cada imagen antes de subirla:** ni un dato real, ni una clave, tampoco de una prueba.

## Enlaces

```bash
python3 docs/herramientas/comprobar_enlaces.py
```

Avisa de los enlaces rotos entre documentos y de las imágenes que no usa nadie. Las direcciones de fuera no las comprueba.

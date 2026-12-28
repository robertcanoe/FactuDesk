# Instalar y publicar FactuDesk

Para quien lo desarrolla y lo usa, que es la misma persona. Quien solo lo usa tiene el [manual](MANUAL.md).

## Dos ediciones

Se elige **al compilar**. Un programa ya compilado no puede cambiar de una a otra: así una factura de prueba no acaba nunca en la Hacienda de verdad.

| | Pruebas | Real |
|---|---|---|
| Comunicar las facturas, y su QR | Entorno de pruebas de la AEAT (`prewww1` y `prewww2.aeat.es`). Sin efectos | Producción (`www1` y `www2.agenciatributaria.gob.es`). **Lo que se envía tiene efectos** |
| Comprobar el NIF de un cliente | **En el censo de verdad**, porque la AEAT no tiene otro para pruebas. Es una consulta: no deja nada. Sin certificado no se hace | Igual |
| Se reconoce por | La banda de arriba, y «(pruebas)» en el nombre y los accesos directos | No lleva banda |
| Facturas y presupuestos | Cruzados con «DOCUMENTO DE PRUEBA SIN VALIDEZ» | De verdad |
| Emitir sin certificado, con uno caducado o con uno que no está en el ordenador | Sí: quedan por comunicar | No |
| Emitir con un NIF que no sea el del productor | Sí | No: es de uso propio |
| Declaración responsable | Un borrador, sin suscribir. Si no hay `productor.props`, con un productor inventado | Completa y con su fecha. Sin ella no se compila |
| Datos | `%LOCALAPPDATA%\FactuDeskPruebasDatos` | `%LOCALAPPDATA%\FactuDeskDatos` |
| PDF | `Facturas de prueba`, en tu carpeta de usuario | `Facturas` |
| Instalador | `FactuDeskPruebas-win-Setup.exe` | `FactuDesk-win-Setup.exe` |
| Para crearla | Nada | `productor.props` con tus datos, y todo confirmado en git |

**Todo lo demás es el mismo código.** Compiladas las dos desde el mismo punto (23-12-2026), 253 de sus 255 archivos son idénticos. Solo cambian `FactuDesk.dll`, que lleva dentro la edición y el productor, y `FactuDesk.exe`, que lleva el nombre.

Las dos pueden estar instaladas a la vez. No comparten nada, y la copia de una no se abre en la otra. **De la de pruebas no se pasa a la real:** se instala aparte y se empieza de cero.

## Qué hace falta para compilar

Windows 11 y el [SDK de .NET 10](https://dotnet.microsoft.com/download). La edición de pruebas se puede compilar también en Linux.

```text
git clone https://github.com/robertcanoe/FactuDesk.git
cd FactuDesk
dotnet test --solution FactuDesk.slnx
dotnet run herramientas/publicar.cs -- pruebas
```

Al terminar dice dónde está el instalador: `publicado\pruebas\FactuDeskPruebas-win-Setup.exe`.

## Instalar

Doble clic en `…-win-Setup.exe`. No pide permisos de administrador y no hay que instalar nada más. Deja un acceso directo en el escritorio y otro en el menú Inicio.

**Windows avisará de que no conoce el programa**, porque no lleva una firma comprada. Con SmartScreen: «Más información» → «Ejecutar de todas formas». Hay otra protección, el **control inteligente de aplicaciones**, que en algunos equipos con Windows 11 recién
instalado bloquea sin dejar elegir. Mírala antes en *Seguridad de Windows → Control de aplicaciones y navegador*. Si está activada, las opciones están en [ARCHITECTURE §14](ARCHITECTURE.md#14-instalación-firma-y-actualizaciones).

**Desinstalar no borra tus datos.** Siguen en su carpeta. Para borrarlos hay que hacerlo a mano, y las facturas hay que conservarlas. Los de la edición de pruebas sí se pueden borrar: [cómo](PRUEBA_AISLADA.md#7-quítalo-y-bórralo-todo).

## Antes de la primera factura real

**No compiles la edición real hasta tener todo esto.** El programa pasa sus pruebas técnicas, pero eso no lo hace legal por sí solo.

- [ ] La [prueba en un entorno aislado](PRUEBA_AISLADA.md), hecha por ti, con la edición de pruebas y sin certificado.
- [ ] La [reunión con el asesor](LEGAL_REQUIREMENTS.md#12-dudas-abiertas-y-puntos-sin-verificar), con las respuestas a las dudas abiertas.
- [ ] El **experimento E1**: el programa hablando con el entorno de pruebas de la AEAT con tu certificado, y sus respuestas revisadas. [Cómo se hace](EXPERIMENTS.md#e1--hablar-con-la-aeat-de-verdad).
- [ ] La [puerta de producción](DEVELOPMENT_PLAN.md#4-puerta-de-producción) completa.
- [ ] Una copia restaurada en otro ordenador, con tu hoja.
- [ ] Una factura impresa en tu impresora y su QR medido con una regla: entre 30 y 40 mm.

### Tus datos de productor

La ley te considera productor del programa, y cada versión lleva dentro una **declaración responsable** firmada por ti.

1. Copia `productor.ejemplo.props` como `productor.props`.
2. Rellénalo. La fecha es la del día en que suscribes la declaración de **esa** versión. La dirección lleva el código postal, y el lugar de la firma, el país: el propio archivo dice cómo escribirlos, y sin ellos la edición real no se crea.
3. `git status` no debe mostrarlo: está excluido. **No lo subas nunca.**

```text
dotnet run herramientas/publicar.cs -- produccion
```

Exige que no haya cambios sin confirmar en git: la versión que declaras tiene que poder recuperarse. Ejecuta todas las pruebas antes de empaquetar. En `LEEME.txt` quedan el código exacto y la suma del instalador; guárdalo con la declaración. **Copia también el instalador y `productor.props` al USB de las copias:** si se rompe el ordenador, no están en ningún otro sitio.

Sube el número en `Directory.Build.props` antes de cada versión, y [apunta qué trae](DESARROLLO.md#versiones). Cada una es un acto legal nuevo: agrupa los cambios.

**Con la primera edición real instalada,** abre Configuración → Ayuda y versión → «Verla», léela entera, imprímela y fírmala.

## Actualizar

Lo mejor es hacerlo **desde el programa**: Configuración → Ayuda y versión → «Instalar una versión nueva…», y elegir la carpeta `publicado\…`. Hace una copia, comprueba que la versión la has firmado tú, la instala y vuelve a abrirse.

La firma la pone `publicar.cs` con una clave que crea la primera vez y que se queda en tu ordenador, en `%APPDATA%\FactuDesk publicación`, protegida por Windows. Si la pierdes, la versión siguiente se instala con su instalador.

**Volver a ejecutar el instalador también funciona**, y no toca los datos, pero para la AEAT es una reinstalación: el programa empieza otra serie de registros con otro número de instalación. Lo hace solo y no hay que hacer nada; aun así, mejor actualizar desde dentro.

Si una versión cambia la base de datos, al abrirla se hace antes una copia aparte.

## Los instaladores no se publican

Ni en GitHub ni en ningún sitio. Ofrecer el programa a otros, aunque sea gratis, te convierte en productor **para ellos**, con otras obligaciones ([LEGAL_REQUIREMENTS §5](LEGAL_REQUIREMENTS.md#5-este-caso-córdoba-y-uso-propio)). La integración continua crea uno para probarlo y lo tira. De cada versión, en GitHub solo se publican [sus novedades](../CHANGELOG.md).

## Comprobar lo instalado

```text
"%LOCALAPPDATA%\FactuDeskPruebas\current\FactuDesk.exe" --autoprueba C:\Temp\prueba
```

Crea datos inventados en esa carpeta, emite una factura, la dibuja, hace y restaura una copia, y abre la ventana. El resultado queda en `autoprueba.txt`. No toca tus datos.

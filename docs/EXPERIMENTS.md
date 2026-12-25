# Experimentos y resultados

Lo que el diseño daba por supuesto y había que comprobar, con lo que ha salido de verdad. Fecha: 23-12-2026.

| N.º | Pregunta | Resultado |
|---|---|---|
| [E1](#e1--hablar-con-la-aeat-de-verdad) | ¿Acepta la AEAT lo que envía el programa? | ✗ **Sin hacer.** Hace falta un certificado digital |
| [E2](#e2--cifrado-copia-y-recuperación) | ¿Se cifra, se copia en marcha y se abre en otro sitio solo con la hoja? | ✓ |
| [E3](#e3--el-qr-en-papel) | ¿Mide el QR lo que exige la ley y se lee? | ◐ En PDF e imprimiendo con Windows, sí. Falta el papel |
| [E4](#e4--una-factura-sin-ratón) | ¿Se hace una factura sin tocar el ratón? | ✓ |
| [E5](#e5--instalar-actualizar-y-desinstalar) | ¿Instala y actualiza sin permisos y sin tocar los datos? | ✓ Falta tu ordenador |
| [E6](#e6--arranque-memoria-y-velocidad) | ¿Arranca pronto y ocupa poco? | ✓ |
| [E7](#e7--el-libro-de-facturas-en-el-validador-de-la-aeat) | ¿Vale el libro de facturas para la AEAT? | ✓ |

## E1 · Hablar con la AEAT de verdad

**Es lo más importante que falta.** Nada de lo que hay en el repositorio demuestra que la AEAT acepte los registros. Lo que sí se ha hecho:

- La huella coincide con los tres ejemplos que publica la AEAT, y el registro de alta de su documentación sale idéntico.
- Cada registro y cada mensaje se validan contra los XSD oficiales, descargados y guardados con su suma en `recursos/aeat`.
- El envío, los reintentos, las respuestas perdidas, los rechazos y la consulta se prueban contra una **imitación** escrita para el proyecto. Aplica las reglas publicadas, pero no es la AEAT.
- El certificado de cliente se presenta bien en una conexión TLS real entre dos programas, también si está **instalado en el almacén de Windows y su clave no se puede exportar**, como los de verdad.

**Cómo hacerlo.** En un ordenador con tu certificado instalado:

1. Rellena `productor.props` con tus datos y crea la edición de pruebas: `dotnet run herramientas/publicar.cs -- pruebas`. Con los datos inventados que lleva si no, la AEAT rechazaría el bloque del programa.
2. Instálala, pon **tus datos reales** en el asistente y elige tu certificado. «Usar este certificado» ya hace una consulta de verdad: si dice que Hacienda te ha reconocido, la conexión funciona.
3. Emite: una factura a una empresa real, una a un NIF que no exista, una rectificativa por diferencias, una por sustitución y una anulación. **Es el entorno de pruebas: no tiene efectos.** Aun así, no uses datos de clientes. El NIF que escribas en la ficha de un cliente se comprueba en el censo **de verdad**, porque la AEAT no tiene otro: es solo una consulta.
4. Quita internet, emite, y vuelve a ponerlo.
5. Restaura una copia de antes y comprueba que encuentra las posteriores, que echa en falta la que rechazó y que la anulada después de la copia queda anulada. Apunta cómo devuelve la consulta una factura anulada: el estado y la huella, que [su documentación no aclara](ARCHITECTURE.md#124-restaurar).
6. Lee con el móvil el QR de una factura y de una rectificativa.
7. Apunta aquí qué ha contestado la AEAT a cada cosa, **sin tu NIF ni el de nadie**.

Resuelve además las dudas 6 a 9 de [LEGAL_REQUIREMENTS §12](LEGAL_REQUIREMENTS.md#12-dudas-abiertas-y-puntos-sin-verificar).

## E2 · Cifrado, copia y recuperación

✓ Con SQLite3 Multiple Ciphers. La copia se hace con el programa trabajando, se comprueba y se restaura en otra carpeta y con otro usuario. Además la abre un programa independiente, escrito en Python con otras bibliotecas, a partir solo de la copia y la clave de la hoja.
Detalles en [RECUPERACION.md](RECUPERACION.md#qué-se-ha-probado).

En Windows de verdad, la protección de la clave con DPAPI funciona, y sin esa clave la base no se abre.

## E3 · El QR en papel

- En el PDF: 35 mm. Se lee con ZXing desde la página dibujada, y contiene la dirección que corresponde a esa factura.
- En Windows, imprimiendo por el sistema con «Microsoft Print to PDF»: conserva la medida, dentro de los 30 a 40 mm.
- **Falta** hacerlo con tu impresora: imprimir una factura y medirlo con una regla. El programa imprime siempre a tamaño real, pero algunas impresoras tienen su propio ajuste de «encajar en la página».

## E4 · Una factura sin ratón

✓ En la integración continua, sobre el programa instalado en Windows, se abre, se pulsa `Ctrl+N`, se escriben tres letras del cliente, el concepto, la cantidad y el precio, y `Ctrl+Intro` dos veces. El PDF de la factura aparece en su carpeta.

## E5 · Instalar, actualizar y desinstalar

✓ En Windows de 64 bits y en Windows 11 ARM, con el instalador que crea `herramientas/publicar.cs`:

| Paso | Resultado |
|---|---|
| Instalar | En la carpeta del usuario, con accesos directos. No pide permisos de administrador: probado con una cuenta de Windows que no los tiene |
| Abrir dos veces | La segunda trae al frente la primera |
| Actualizar desde el programa, con el paquete firmado | Instala la versión nueva, vuelve a abrirse y **conserva la marca de instalación** |
| Un paquete cambiado, sin firma o firmado por otro | No se instala |
| Ejecutar otra vez el instalador encima | Funciona, pero **pierde la marca**: el programa lo trata como una reinstalación, que es lo que pide la AEAT |
| Desinstalar | Desaparecen el programa, su marca, los accesos directos y su entrada en Aplicaciones instaladas. **Los datos siguen** |
| Borrar los datos de prueba | En una cuenta de Windows recién creada se anota cada archivo que aparece. Tras desinstalar y ejecutar las mismas órdenes que da [la guía](PRUEBA_AISLADA.md#7-quítalo-y-bórralo-todo), **no queda ninguno** del programa ni nada con su nombre en el registro de Windows de esa cuenta. En las carpetas comunes del ordenador solo están las marcas vacías con las que .NET apunta qué bibliotecas se usan |
| Con quién habla | Con el registro de conexiones de Windows encendido de principio a fin, y sin certificado ni correo: **con nadie**, ni el programa ni su instalador |
| Qué lleva dentro | 190 archivos de Microsoft y de otros fabricantes, con su firma intacta. Lo propio va sin firmar y no lleva carpetas ni cuentas de quien lo compila. Windows Defender no encuentra nada |

El instalador ocupa unos 90 MB, porque lleva .NET dentro.

**Dos compilaciones del mismo punto dan los mismos archivos**, también una en Linux y otra en Windows, si las dos usan la misma versión del SDK de .NET. La integración continua escribe la suma de cada archivo que instala: así se comprueba que un instalador lleva lo mismo que se ha probado.

**Falta** instalarlo en tu ordenador y mirar si Windows lo deja abrir: ni SmartScreen ni el control inteligente de aplicaciones se pueden comprobar en la integración continua. Tampoco el Espacio aislado de Windows: `herramientas/prueba-aislada.wsb` sigue la documentación de Microsoft, pero no se ha podido abrir.

## E6 · Arranque, memoria y velocidad

| Medida | Objetivo | Windows de 64 bits | Windows 11 ARM¹ |
|---|---|---|---|
| Desde que se abre hasta que se ve la ventana | 3 s | **1,3 a 1,6 s** | 3,8 s |
| Memoria, recién abierto | 250 MB | **123 MB** | 187 MB |

¹ Allí el programa se traduce sobre la marcha: está compilado para 64 bits de Intel y AMD.

**Con cinco mil facturas de diez años y cinco mil clientes** (en un Linux de cuatro núcleos; `dotnet run --project tests/FactuDesk.Aplicacion.Pruebas -- -explicit only -showLiveOutput`):

| Operación | Tiempo |
|---|---|
| Pantalla de Inicio | 76 ms |
| Lista de un año | 11 ms |
| Las cinco mil | 47 ms |
| Buscar en todos los años | 8 ms |
| Lista de los cinco mil clientes | 48 ms |
| Buscar un cliente | 25 ms |
| IVA de un trimestre | 7 ms |
| Emitir, sin contar el PDF | 9 ms |
| Repasar la integridad de todas | 1 s |

Un PDF ocupa unos 60 KB. Con trescientas facturas al año, la base de datos crece unos 20 MB cada año, y cada copia ocupa lo mismo que la base.

## E7 · El libro de facturas en el validador de la AEAT

✓ El Excel del libro de facturas expedidas, **con datos inventados**, pasó por el validador público de libros registro de la AEAT: «Fichero validado correctamente», para IVA y para Renta, primer y segundo trimestre. El primer intento se rechazó por un epígrafe que no existe: desde
entonces el programa solo deja elegir los de la lista oficial. Queda un aviso porque la hoja de gastos va vacía, y es correcto: el programa no lleva gastos.

✓ **El 25-12-2026, con lo que cambia de trimestre y de año,** también con datos inventados: dos trabajos de diciembre facturados en enero, una rectificativa `R4` de una factura del año anterior, otra `R1` y una tercera que sustituye a una rectificativa. Los dos libros, el de 2025 y el de 2026,
«Fichero validado correctamente». Hasta la 1.0.0 el validador los rechazaba: elegía las facturas por la fecha de emisión y no por la del trabajo, y restaba la sustituida con su fecha antigua. La regla que aplica es esta: el trimestre de cada fila tiene que ser el de la operación o, si no la lleva, el de expedición;
en las rectificativas, siempre el de expedición. Una prueba automática la comprueba en cada cambio.

Esto valida el formato del libro. **No tiene nada que ver con VERI\*FACTU.**

## Las pruebas automáticas

Unas seiscientas, en Ubuntu y Windows, en cada cambio. No sustituyen a E1 ni a una persona usando el programa.

| Qué | Cómo |
|---|---|
| Cálculo, NIF, reglas y fechas | Casos con el resultado escrito a mano, y cinco mil facturas al azar que siempre cuadran |
| Base de datos | SQLite cifrada de verdad. Todo lo que no se debe poder hacer se intenta: borrar una factura emitida, cambiarla, romper la cadena |
| Numeración y cadena | Mil facturas seguidas con los registros de VERI\*FACTU de verdad, a lo largo de tres años: cada uno empieza en el 1, sin huecos y con una sola cadena |
| Cierres inesperados | El programa se **mata desde fuera** cinco veces mientras emite. La restauración se corta después de cada uno de sus pasos. El disco se llena a mitad de una copia |
| Operaciones al azar | Facturar, cobrar, corregir, anular y presupuestar sin orden, con la AEAT simulada fallando a ratos. Facturas, cobros, informes, Inicio y lo que consta en la AEAT cuentan siempre lo mismo. En cada cambio, 450; se han probado más de 20.000, unos treinta años de trabajo |
| Averías al azar | Lo mismo, con Hacienda rechazando facturas a ratos. En cualquier momento se rompe el ordenador, se restaura una copia de antes, se pregunta a la AEAT simulada y se escribe lo que solo tienen los clientes. No falta ni sobra ninguna factura, y todo vuelve a cuadrar. En cada cambio, unas quince averías; se han probado más de mil |
| Pulsaciones al azar | Pulsar, elegir y escribir cualquier cosa en cualquier sitio, unas 15.000 veces: ningún error inesperado y los datos, íntegros. Solo se ejecuta si se pide (`AlAzarPruebas`) |
| Interfaz | Una ventana sin pantalla en la que se pulsa, se despliega y se escribe. Lo de dentro es todo de verdad salvo Hacienda, la impresora y el correo |
| La guía de la prueba aislada | Se sigue al pie de la letra, sin certificado: cada texto y cada cifra que dice [la guía](PRUEBA_AISLADA.md) tiene que ser lo que sale en la pantalla |
| Programa instalado | En dos Windows, con una cuenta de administrador y con otra que no lo es: se instala, emite una factura con el teclado, hace y restaura una copia, se actualiza y se desinstala |

**Cobertura: 92 % de las líneas** (dominio 98 %, casos de uso 97 %, módulo fiscal 93 %, infraestructura 91 %, interfaz 89 %), medida en Linux. Lo que falta es sobre todo lo que solo corre en Windows, que se ejecuta en la integración continua pero no se cuenta: imprimir, el almacén de certificados, el arranque
y la autoprueba. La cifra dice por dónde se ha pasado, no que esté bien: el fallo más grave que tuvo la interfaz, un desplegable de IVA que no guardaba lo elegido, estaba en líneas ya cubiertas.

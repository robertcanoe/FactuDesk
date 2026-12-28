# Reglas de trabajo en FactuDesk

Para quien programe aquí, persona o IA. El usuario es quien decide; sus indicaciones van por delante de este archivo.

## Estado

**La versión 1.0 está programada y probada; no validada para facturar.** Las etapas 1 y 2 están hechas salvo lo que solo puede hacer el usuario: probar con la AEAT y su certificado, instalarlo en su ordenador, la revisión del asesor y suscribir la declaración. El resumen, en tres listas que no se mezclan, está en [docs/ESTADO.md](docs/ESTADO.md). El detalle, en [docs/TODO.md](docs/TODO.md) y en la
[puerta de producción](docs/DEVELOPMENT_PLAN.md#4-puerta-de-producción).

**La versión 1.0.2 de escritorio está congelada** desde el 25-12-2026, por decisión del usuario, en el punto `52d056d`. Es la 1.0.0 del día anterior (`7c36bab`) con los fallos que encontraron una revisión legal y otra del código, que pidió corregir. Aún no tiene un ordenador con Windows; cuando lo tenga, hará él mismo la validación. Hasta entonces:

- No se cambia nada en `src/`, `tests/`, `herramientas/`, `recursos/`, los archivos de compilación de la raíz ni `.github/workflows/ci.yml`. Ni funciones nuevas, ni arreglos, ni el instalador, ni el número de versión.
- Si aparece un fallo, se anota en [docs/TODO.md](docs/TODO.md) y se le cuenta.
- **La app de Android, su servidor y lo que la une con el escritorio van en [`movil/`](movil/README.md)**, con su documentación. Si algo de ahí pareciera necesitar un cambio en el escritorio, primero se justifica y se propone cómo mantener la compatibilidad.
- **Lo del móvil también está terminado y en espera** desde el 25-12-2026, por decisión del usuario: ni funciones nuevas ni cambios por iniciativa propia, salvo para corregir un fallo de verdad.

## Antes de tocar nada

1. Lee [docs/PROJECT_OVERVIEW.md](docs/PROJECT_OVERVIEW.md) y mira en [docs/TODO.md](docs/TODO.md) qué está abierto.
2. Lee lo que toque: la ley en [LEGAL_REQUIREMENTS](docs/LEGAL_REQUIREMENTS.md), cómo está hecho en [ARCHITECTURE](docs/ARCHITECTURE.md), las tablas en [DATABASE_DESIGN](docs/DATABASE_DESIGN.md) y las pantallas en [UX_UI_PLAN](docs/UX_UI_PLAN.md).
3. Si falta una decisión del usuario, pregunta. No la inventes.

## Lo que no se negocia

- **Una factura emitida no se borra ni se cambia.** Nunca, ni «solo para probar», ni con una función de mantenimiento. Lo impiden los disparadores: no se quitan ni se rodean.
- **Los importes son enteros en céntimos** en la base de datos y `decimal` en el código. Nunca `double`. Un único código calcula, para la pantalla, el PDF y el registro.
- **Nada de cumplimiento aparente.** No se dice que algo está validado por la AEAT si no se ha probado con la AEAT. Las imitaciones de `tests/` son eso, y se dice.
- **Las pruebas usan el entorno de pruebas de la AEAT.** Una factura de prueba en producción es, para Hacienda, una factura real.
- **El repositorio es público.** Ni NIF, ni nombres, ni certificados, ni contraseñas, ni facturas reales, ni `productor.props`, ni la clave privada con la que se firman los paquetes. Tampoco dentro de una captura. No se
  publican instaladores.
- **La versión 1 es exclusivamente local.** Ni servidores, ni nube, ni costes recurrentes. La base de datos vive en el ordenador, nunca en una carpeta de red. Las copias van a discos propios. Ningún dato, PDF o copia se guarda en una carpeta sincronizada.
- **El productor es el propio autónomo.** Toda versión con la que se facture lleva su declaración, suscrita por él. Sus datos se leen al compilar y nunca están en el repositorio. Una compilación de desarrollo no abre datos reales.
- **Los datos reales de clientes no se usan para desarrollar** ni se pasan a servicios externos, tampoco a una IA.
- **Una migración publicada no se cambia.** Se añade otra. `001_inicial.sql` sale de DATABASE_DESIGN.md, y una prueba comprueba que coinciden.
- **Solo factura el ordenador.** Ni la API ni la app de Android emiten, numeran, cambian o fabrican facturas, registros, PDF o QR. Tampoco acceden a la base de datos.
- **La versión 1 no lleva nada del móvil.** Ni cuentas, ni puertos, ni tablas «por si acaso». Solo las [seis reglas](docs/ARCHITECTURE.md#163-qué-cumple-ya-la-versión-1) que lo harán posible.
- **Lo que no se ha comprobado no se da por hecho.** Se dice y se deja abierto.

## Cómo se escribe

- Todo en español: código, comentarios, mensajes y documentación. Los nombres de código, sin tildes ni ñ.
- La interfaz habla como una persona y tutea. Las claves fiscales no aparecen en pantalla ([vocabulario](docs/UX_UI_PLAN.md#4-vocabulario)).
- En cálculo, numeración, registros y copias, la prueba se escribe antes. Los resultados esperados están en [docs/TEST_CASES.md](docs/TEST_CASES.md).
- Las pruebas de la interfaz pulsan y escriben en la ventana, como una persona (`Escenario`). Se llaman como lo que comprueban, en una frase.
- Sin dependencias nuevas sin justificarlas. **PDFsharp, MigraDoc e iText no valen**: su licencia obligaría a cambiar la de todo el programa. Al cambiar una, `python3 herramientas/licencias.py`.
- La documentación se actualiza en el mismo cambio que el código. Las imágenes y el historial de versiones, como dice [docs/DESARROLLO.md](docs/DESARROLLO.md).
- En los commits no se pone el nombre del modelo de IA, por decisión del usuario (25-12-2026). Si firma Claude, la línea es `Co-Authored-By: Claude <noreply@anthropic.com>`. Los ya subidos se dejan como están.

## Órdenes

```text
dotnet build FactuDesk.slnx                                      compilar. Un aviso es un error
dotnet test --solution FactuDesk.slnx                            probarlo todo: unos dos minutos
dotnet run --project src/FactuDesk.Escritorio                    abrir la edición de pruebas
dotnet format whitespace . --folder                              dar formato
dotnet run herramientas/publicar.cs -- pruebas                   crear el instalador (docs/INSTALACION.md)
python3 docs/herramientas/comprobar_enlaces.py                   que en la documentación no haya enlaces ni imágenes rotos
```

Una sola prueba, y otras cosas útiles:

```text
dotnet run --project tests/FactuDesk.Escritorio.Pruebas -- -method "*Primera_factura*"
CAPTURAS=carpeta dotnet run --project tests/FactuDesk.Escritorio.Pruebas        guarda una imagen de cada pantalla
dotnet run --project tests/FactuDesk.Aplicacion.Pruebas -- -explicit only -showLiveOutput       rendimiento con cinco mil facturas
SEMILLA=7 PASOS=1000 dotnet run --project tests/FactuDesk.Fiscal.Pruebas -- -method "*de_trabajo_al_azar" -explicit only       operaciones al azar que tienen que cuadrar
SEMILLA=7 PASOS=150 AVERIAS=6 dotnet run --project tests/FactuDesk.Fiscal.Pruebas -- -method "*de_trabajo_al_azar" -explicit only       lo mismo, rompiendo el ordenador y restaurando copias
SEMILLA=7 PASOS=400 dotnet run --project tests/FactuDesk.Escritorio.Pruebas -- -method "*al_azar*" -explicit only              pulsar y escribir al azar
FactuDesk.exe --autoprueba carpeta                                              comprueba un programa ya instalado
PYTHON_COPIAS=python3 dotnet run --project tests/FactuDesk.Infraestructura.Pruebas   incluye abrir una copia sin el programa
```

La integración continua repite todo en Ubuntu y Windows, y además instala, usa, actualiza y desinstala el programa en dos Windows. No publica ningún programa: de cada versión, solo sus novedades.

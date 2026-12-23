# Reglas de trabajo en FactuDesk

Para quien programe aquí, persona o IA. El usuario es quien decide; sus indicaciones van por delante de este archivo.

## Estado

**Solo hay documentación. No se escribe código hasta que el usuario apruebe el inicio de una fase.** Al terminar cada fase se para, se enseña lo hecho y se espera otro visto bueno.

El plan tiene [cuatro etapas](docs/DEVELOPMENT_PLAN.md#2-etapas-orden-y-dependencias). La API y la app de Android son la 3 y la 4.

Fase abierta: **ninguna**.

## Antes de tocar nada

1. Lee [docs/PROJECT_OVERVIEW.md](docs/PROJECT_OVERVIEW.md) y mira en [docs/TODO.md](docs/TODO.md) qué fase está abierta y qué decisiones faltan.
2. Lee la fase en [docs/DEVELOPMENT_PLAN.md](docs/DEVELOPMENT_PLAN.md) y lo que pide en «Leer antes».
3. Si falta una decisión que la fase necesita, pregunta. No la inventes.

## Lo que no se negocia

- **Una factura emitida no se borra ni se cambia.** Nunca, ni «solo para probar», ni con una función de mantenimiento. Lo impiden los disparadores: no se quitan ni se rodean.
- **Los importes son enteros en céntimos** en la base de datos y `decimal` en el código. Nunca `double`. Un único código calcula, para la pantalla, el PDF y el registro.
- **Nada de cumplimiento aparente.** Sin la parte fiscal completa no hay QR, ni leyenda VERI\*FACTU, ni declaración responsable, ni facturas reales.
- **Las pruebas usan el entorno de pruebas de la AEAT.** Una factura de prueba en producción es, para Hacienda, una factura real.
- **El repositorio es público.** Ni NIF, ni nombres, ni certificados, ni contraseñas, ni facturas reales, ni la clave privada con la que se firman los paquetes. Tampoco dentro de una captura. No se
  publican instaladores.
- **La versión 1 es exclusivamente local.** Ni servidores, ni nube, ni costes recurrentes. La base de datos vive en el ordenador, nunca en una carpeta de red. Las copias van a discos propios. Ningún dato, PDF o copia se guarda en una carpeta sincronizada.
- **El productor es el propio autónomo.** Toda versión con la que se facture lleva su declaración, suscrita por él. Sus datos se leen al compilar y nunca están en el repositorio. Una compilación de desarrollo no abre datos reales.
- **Los datos reales de clientes no se usan para desarrollar** ni se pasan a servicios externos, tampoco a una IA.
- **Solo factura el ordenador.** Ni la API ni la app de Android emiten, numeran, cambian o fabrican facturas, registros, PDF o QR. Tampoco acceden a la base de datos.
- **La versión 1 no lleva nada del móvil.** Ni cuentas, ni puertos, ni tablas «por si acaso». Solo las [seis reglas](docs/ARCHITECTURE.md#163-qué-cumple-ya-la-versión-1) que lo harán posible.
- **Lo que no se ha comprobado no se da por hecho.** Se dice y se deja abierto.

## Cómo se escribe

- Todo en español: código, comentarios, mensajes y documentación. Los nombres de código, sin tildes ni ñ.
- La interfaz habla como una persona y tutea. Las claves fiscales no aparecen en pantalla ([vocabulario](docs/UX_UI_PLAN.md#4-vocabulario)).
- En cálculo, numeración, registros y copias, la prueba se escribe antes. Los resultados esperados están en [docs/TEST_CASES.md](docs/TEST_CASES.md).
- Sin dependencias nuevas sin justificarlas. **PDFsharp, MigraDoc e iText no valen**: su licencia obligaría a cambiar la de todo el programa.
- La documentación se actualiza en el mismo cambio que el código.

## Órdenes

Se completan en la fase 0: compilar, probar, dar formato y publicar.

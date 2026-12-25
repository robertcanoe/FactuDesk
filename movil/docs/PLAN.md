# Plan de FactuDesk Mobile

Empezado el 24-12-2026. Sustituye a las fases 16 a 20 del [plan del escritorio](../../docs/DEVELOPMENT_PLAN.md), escritas cuando la 1.0 aún se podía cambiar.

**Terminado el 25-12-2026.** Falta lo que solo se puede ver en el ordenador y en el móvil del usuario, y lo fiscal: [cómo está el proyecto](../../docs/ESTADO.md).

Marcas: `[ ]` pendiente · `[x]` hecho **y comprobado** · `[~]` hecho, falta comprobar lo que se dice.

## 1. Fases

### M0 · Congelar la 1.0

- [x] Documentar que está congelada y que falta la validación en el ordenador del usuario
- [x] Comprobación automática de que ningún archivo del escritorio cambia

### M1 · Diseño

- [x] Revisar la arquitectura existente y cómo mantener la compatibilidad
- [x] Arquitectura, API, seguridad, protección de datos, alojamiento y pantallas

### M2 · Estructura

- [x] Proyecto de Android con sus tres capas, servidor y Enlace: compilan y se prueban
- [x] Integración continua para los tres

### M3 · Contrato y cifrado

**Se acepta si** los mismos vectores pasan en C# y en Kotlin, en los dos sentidos.

- [x] Contrato OpenAPI y esquemas de los paquetes
- [x] Cifrado en C# y en Kotlin

### M4 · Servidor

**Se acepta si**

- [x] cada operación contesta solo a quien debe, con todas las combinaciones probadas
- [x] una credencial revocada deja de valer en la petición siguiente, y un código usado o caducado no sirve
- [x] cien envíos a la vez del mismo cobro guardan uno
- [x] no acepta una versión más antigua que la que tiene
- [x] buscando en su base de datos un nombre, un NIF o un importe conocidos no aparece nada
- [x] pasa las mismas pruebas en Node y en el motor de Cloudflare

### M5 · Enlace

**Se acepta si**

- [x] publica el [juego de datos completo](../../docs/TEST_CASES.md#2-un-juego-de-datos-completo) y coincide al céntimo con Inicio e Informes
- [x] los [casos M-01 a M-14](../../docs/TEST_CASES.md#5-cobros-desde-el-móvil) dan exactamente esos resultados
- [x] en la base de datos de FactuDesk no cambia nada más que los cobros, con su anotación en la auditoría
- [x] con cobros al azar, repetidos y con cortes de red, los dos lados acaban igual
- [x] funciona en Windows con el cifrado de Windows de verdad, y con su Programador de tareas

### M6 · App: datos y sincronización

**Se acepta si**

- [x] con el móvil sin conexión se ve lo último descargado, y de cuándo es
- [x] cortar la descarga en cualquier punto deja los datos de antes, completos
- [x] cerrar la app a mitad de un cobro ni lo pierde ni lo duplica
- [x] copiando el almacenamiento de la app a otro sitio no se lee nada
- [x] al revocarla borra sus datos en cuanto se conecta

### M7 · App: pantallas

**Se acepta si**

- [x] están todas las de [PANTALLAS](PANTALLAS.md), con datos de ejemplo hechos por FactuDesk 1.0
- [x] marcar una factura como cobrada son dos toques
- [x] el PDF compartido es idéntico, byte a byte, al original
- [x] se puede usar con letra al 200 % y tema oscuro
- [~] y con TalkBack. Cada botón dice qué es, y se prueba. Falta oírlo en un móvil

### M8 · De punta a punta

- [x] FactuDesk 1.0 → Enlace → servidor → app, y vuelta, con programas de verdad: cobrar, deshacer, una duda y su respuesta
- [x] Lo mismo con la versión final instalada en Android 9 y en Android 16: conectar, el PIN, cobrar, y cobrar sin conexión. Cerrada y bloqueada, lo entrega sola al volver la red
- [x] Copiando los archivos de la app de esos teléfonos no se lee ningún nombre, NIF, número ni PDF

### M9 · Entrega

- [x] APK firmado, instalado y abierto en un emulador: el mismo archivo que se entrega
- [x] Manual, instalación en el Samsung e informe

### M10 · En Cloudflare, sin que pueda costar dinero

- [x] Límites del plan gratuito leídos en su documentación, y consumo medido: un día normal gasta menos de un 4 % de cada límite
- [x] Al llegar a un límite se para, lo dice y no se pierde nada
- [x] Ni la configuración ni la publicación admiten nada de pago
- [x] Montado en la cuenta del usuario, con los datos en la UE. La cadena entera, probada allí con datos de ejemplo
- [x] Revisada para el Galaxy S23: su pantalla, de pie y tumbado, con el zoom y la letra al máximo

### M11 · Todo listo para el día del ordenador

**Se acepta si** ese día no hay que programar nada: instalar, conectar y usar.

- [x] Instalador del Enlace que lleva de la mano, probado en Windows con procesador Intel y ARM, sin permisos de administrador y con una cuenta con espacios, eñes y tildes
- [x] [Auditoría independiente](AUDITORIA.md) de la app, el Enlace, el servidor y el protocolo. Lo encontrado, corregido y con su prueba
- [x] Recuperación de cada pieza: el móvil, el ordenador, el servidor y la cuenta, sin perder cobros
- [x] Actualizar la app, el Enlace y el servidor con un cobro a medio camino
- [x] La versión final instalada lee ella sola el código con la cámara, en un teléfono simulado
- [x] [Guía única](GUIA.md), con lo que solo se puede comprobar ese día

### Lo que solo puede hacer el usuario

- [x] Decidir el alojamiento (D-18): Cloudflare Workers, plan gratuito
- [ ] Tener un ordenador con Windows, validar FactuDesk 1.0 y seguir la [GUIA](GUIA.md)
- [ ] Guardar los [códigos de recuperación de Cloudflare](RECUPERACION.md#la-cuenta-de-cloudflare)
- [ ] Registro de actividades e información a los clientes

## 2. Pruebas

| Nivel | Qué | Con qué | Dónde |
|---|---|---|---|
| Unitarias | Reglas, importes, estadísticas, cifrado, sincronización y sesión | JUnit, `node:test`, xUnit | En cada cambio |
| Integración | La app contra el servidor de verdad. El Enlace contra bases de datos hechas por FactuDesk 1.0 | Los mismos, con el servidor en marcha | En cada cambio |
| Interfaz | Cada pantalla: se pulsa, se escribe y se lee, como una persona | Compose, sin emulador | En cada cambio |
| En Android 9, 14, 16 y 17 | Las claves, los PDF y los archivos, por dentro. La versión final, instalada y usada desde fuera, como una persona | Emulador | En cada cambio |
| La cámara | La versión final lee un código colgado en la pared de una casa dibujada | La cámara del emulador | En cada cambio |
| De punta a punta | FactuDesk 1.0 → Enlace → servidor → app, y vuelta. Un cobro sin conexión, con la app cerrada | Los programas de verdad, y el emulador | En cada cambio |
| Seguridad | Permisos, datos en claro, secretos y dependencias | Pruebas propias y auditorías | En cada cambio |
| Al azar | Cobros y cortes de red sin orden | Semillas que se pueden repetir | En cada cambio, pocas; muchas, a mano |

**Lo que no se puede probar aquí** está en la [GUIA §9](GUIA.md#9-lo-que-no-se-ha-podido-comprobar-sin-el-ordenador-ni-el-móvil), con hasta dónde se ha llegado en cada cosa.

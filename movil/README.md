# FactuDesk Mobile

App de Android que acompaña a FactuDesk: ver facturas, clientes y presupuestos, saber quién debe dinero, apuntar un cobro y compartir el PDF. **También con el ordenador apagado y sin conexión.** No hace facturas.

> **Versión 0.9.1: hecha y probada, sin estrenar.** Se instala y se usa con datos de ejemplo. El [servidor](docs/ALOJAMIENTO.md) está montado en Cloudflare, gratis, y también con datos de ejemplo. No está unida a ningún ordenador: FactuDesk 1.0 está [pendiente de validar](../docs/TODO.md#ahora) en el ordenador del usuario. Es para uso propio de su autor y no se publica en ninguna tienda.

## Qué hay aquí

| Carpeta | Qué es |
|---|---|
| [`android/`](android) | La app, en Kotlin y Jetpack Compose |
| [`servidor/`](servidor) | La API que guarda los datos **cifrados** entre el ordenador y el móvil, en TypeScript |
| [`enlace/`](enlace) | El programa que une FactuDesk 1.0 con el servidor **sin modificarlo**, en C# |
| [`contrato/`](contrato) | Lo que los tres cumplen igual: la API, el formato de los datos y los vectores de cifrado |

| Documento | Qué contiene |
|---|---|
| [ARQUITECTURA](docs/ARQUITECTURA.md) | Las piezas, cómo se sincronizan, los conflictos y la compatibilidad con la 1.0 |
| [API](docs/API.md) | Las operaciones, sus reglas y sus errores |
| [SEGURIDAD](docs/SEGURIDAD.md) | Riesgos, permisos, cifrado y protección de datos |
| [ALOJAMIENTO](docs/ALOJAMIENTO.md) | Dónde vive el servidor, por qué no puede costar dinero y cómo se maneja |
| [MANUAL](docs/MANUAL.md) | Cómo se usa la app |
| [INSTALACION](docs/INSTALACION.md) | Instalarla en el Samsung, ponerla en marcha, quitarla y firmarla |
| [PANTALLAS](docs/PANTALLAS.md) | Qué se ve en cada una |
| [PLAN](docs/PLAN.md) | Fases, criterios de aceptación, pruebas y qué falta |

## Reglas

- **El escritorio está congelado.** Desde aquí no se cambia nada fuera de `movil/`, salvo su propio flujo de integración continua y los enlaces de la documentación.
- **El móvil no emite, numera, corrige ni fabrica facturas, PDF o QR**, ni accede a ninguna base de datos.
- **No se contrata nada ni se activa nada de pago** sin que lo decida el usuario. Si el servidor gratuito llega a un límite, se para.
- El repositorio es público: ni datos reales, ni credenciales, ni la clave con la que se firma la app. **El APK no se publica.**
- Todo en español, como en el resto del proyecto. Los importes, en céntimos enteros.

# FactuDesk Mobile

App de Android que acompaña a FactuDesk: ver facturas, clientes y presupuestos, saber quién debe dinero, apuntar un cobro y compartir el PDF. **También con el ordenador apagado y sin conexión.** No hace facturas.

> **App 0.9.2, Enlace 0.3.0 y servidor 0.2.2: hechos, [auditados](docs/AUDITORIA.md) y sin estrenar.** El servidor está montado en Cloudflare, gratis y sin datos de nadie. Todo espera a que el usuario tenga su ordenador con Windows ([cómo está cada cosa](../docs/ESTADO.md)). Hasta entonces no se cambia nada, salvo para corregir un fallo de verdad. Ese día se sigue la **[GUIA](docs/GUIA.md)**. Es para uso propio de su autor y no se publica en ninguna tienda.

## Qué hay aquí

| Carpeta | Qué es |
|---|---|
| [`android/`](android) | La app, en Kotlin y Jetpack Compose |
| [`servidor/`](servidor) | La API que guarda los datos **cifrados** entre el ordenador y el móvil, en TypeScript |
| [`enlace/`](enlace) | El programa que une FactuDesk 1.0 con el servidor **sin modificarlo**, en C# |
| [`contrato/`](contrato) | Lo que los tres cumplen igual: la API, el formato de los datos y los vectores de cifrado |

| Documento | Qué contiene |
|---|---|
| **[GUIA](docs/GUIA.md)** | **De un Windows recién puesto al primer cobro desde el Galaxy S23**, y qué falta por comprobar ese día |
| [MANUAL](docs/MANUAL.md) | Cómo se usa la app |
| [RECUPERACION](docs/RECUPERACION.md) | Cuando algo se pierde, se rompe o se cambia: el móvil, el ordenador, el servidor o la cuenta. Qué pasa con cada cobro |
| [INSTALACION](docs/INSTALACION.md) | Actualizar sin perder nada, quitarlo, y crear y firmar los archivos |
| [SEGURIDAD](docs/SEGURIDAD.md) | Riesgos, permisos, cifrado y protección de datos |
| [AUDITORIA](docs/AUDITORIA.md) | Qué encontró la revisión independiente y qué se hizo con ello |
| [ALOJAMIENTO](docs/ALOJAMIENTO.md) | Dónde vive el servidor, por qué no puede costar dinero y cómo se maneja |
| [ARQUITECTURA](docs/ARQUITECTURA.md) | Las piezas, cómo se sincronizan, los conflictos y la compatibilidad con la 1.0 |
| [API](docs/API.md) | Las operaciones, sus reglas y sus errores |
| [PANTALLAS](docs/PANTALLAS.md) | Qué se ve en cada una |
| [PLAN](docs/PLAN.md) | Fases, criterios de aceptación, pruebas y qué falta |

## Reglas

- **El escritorio está congelado.** Desde aquí no se cambia nada fuera de `movil/`, salvo su propio flujo de integración continua y los enlaces de la documentación.
- **El móvil no emite, numera, corrige ni fabrica facturas, PDF o QR**, ni accede a ninguna base de datos.
- **No se contrata nada ni se activa nada de pago** sin que lo decida el usuario. Si el servidor gratuito llega a un límite, se para.
- El repositorio es público: ni datos reales, ni credenciales, ni la clave con la que se firma la app. **El APK no se publica.**
- Todo en español, como en el resto del proyecto. Los importes, en céntimos enteros.

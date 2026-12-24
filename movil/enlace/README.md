# Enlace

El programa que une FactuDesk 1.0 con el móvil **sin cambiar el escritorio**. Abre su base de datos con las mismas bibliotecas congeladas, publica lo que hay, cifrado, y apunta los cobros del móvil con el mismo caso de uso que la ventana de cobro. Cómo encaja, en [ARQUITECTURA](../docs/ARQUITECTURA.md).

```bash
dotnet test --solution movil/enlace/Enlace.slnx     # Hacen falta .NET 10 y Node 24: las pruebas usan el servidor de verdad
dotnet run movil/enlace/publicar.cs                 # Crea el instalador: publicado/enlace/FactuDeskEnlace-win-Setup.exe
```

| Carpeta | Qué tiene |
|---|---|
| `Enlace/Contrato` | La forma de los datos. De aquí sale [`datos.schema.json`](../contrato/datos.schema.json) |
| `Enlace/Cifrado` | El cifrado de extremo a extremo y el código de conexión |
| `Enlace/Datos` | Abrir FactuDesk y leer lo que ve el móvil |
| `Enlace/Cobros` | Las reglas de los cobros que llegan |
| `Enlace/Servidor` | El cliente de la API |
| `Enlace/Sincronizador.cs` | Una pasada completa |
| `Enlace/Asistente.cs` | Lo que se ve al abrirlo desde el menú Inicio: lleva de la mano la primera vez, y después es un menú |
| `Enlace/Ordenes.cs` | Las órdenes del programa. `ayuda` las enseña |
| `Enlace/TareaProgramada.cs` | La tarea de Windows que sincroniza cada quince minutos, y lo que hay que hacer con ella al instalar, actualizar y quitar |

- Si cambia el contrato a propósito: `REHACER_CONTRATO=1` al probar vuelve a escribir los archivos de `movil/contrato`. La app tiene que cambiar a la vez.
- `SEMILLAS=500` prueba quinientas secuencias al azar de cobros y cortes de red. `FACTURAS=2000` mide con dos mil facturas: 0,6 s por pasada si no hay cambios.
- **Se instala** en `%LOCALAPPDATA%\FactuDeskEnlace`, y lo que recuerda va aparte, en `FactuDeskEnlaceDatos`: actualizar y desinstalar no lo tocan.
- `comprobar-instalador.ps1` lo instala, lo conecta con el asistente, lo actualiza con un cobro a medio camino, lo quita y lo vuelve a poner. También con una cuenta de Windows sin permisos de administrador.
- `comprobar-en-windows.ps1` prueba el programa entero en Windows: cifrado, tarea programada y datos hechos por el propio FactuDesk. Lo ejecuta la integración continua.

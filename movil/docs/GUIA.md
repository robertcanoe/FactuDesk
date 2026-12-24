# Guía única: de un Windows recién puesto al primer cobro desde el Galaxy S23

Todo el recorrido, por orden, con la **edición de pruebas** y **datos inventados**. Hazlo entero así antes de pensar en los datos reales: el [paso 7](#7-pasar-a-los-datos-reales) dice qué falta para eso.

No hay que programar ni compilar nada. Marca cada casilla; si algo no sale como dice aquí, apunta qué ponía la pantalla y párate.

## 0. Tenlo a mano

- [ ] **Los archivos de la entrega.** No están en este repositorio, que es público, ni en ninguna tienda

| Archivo | Para qué | Si se ha perdido |
|---|---|---|
| `FactuDeskPruebas-win-Setup.exe` y su `LEEME.txt` | FactuDesk 1.0, edición de pruebas | [Se vuelve a crear](../../docs/INSTALACION.md#qué-hace-falta-para-compilar) |
| `FactuDeskEnlace-win-Setup.exe` y su `LEEME.txt` | Une FactuDesk con el móvil | [Se vuelve a crear](INSTALACION.md#4-compilar-y-firmar) |
| `FactuDeskMobile-*.apk` | La app | [Se vuelve a crear](INSTALACION.md#4-compilar-y-firmar), con la misma firma |
| `FactuDeskMobile-firma.zip` | Solo para hacer versiones nuevas de la app. **Guárdala con las hojas de recuperación** | La versión siguiente no se podrá instalar encima: habrá que quitar la app y volver a conectarla |

- [ ] **Los códigos de recuperación de Cloudflare**, guardados fuera del móvil: [por qué importan tanto](RECUPERACION.md#la-cuenta-de-cloudflare)
- [ ] El S23 con **PIN y huella** puestos, y un cable USB que sirva para datos
- [ ] Un USB para las copias de FactuDesk

## 1. El ordenador

1. Termina de instalar Windows 11 y **todas sus actualizaciones**, y reinicia. Usa siempre la misma cuenta de Windows para FactuDesk y para el Enlace. No hace falta que sea administradora.
2. **Mira el control inteligente de aplicaciones:** *Seguridad de Windows → Control de aplicaciones y navegador → Control inteligente de aplicaciones*. En un ordenador nuevo suele estar activado o evaluándose, y activado [no deja abrir programas sin una firma comprada](https://learn.microsoft.com/es-es/windows/apps/develop/smart-app-control/overview), como estos. No admite excepciones.
   - **Desactivado:** sigue.
   - **Activado o en evaluación:** hay que desactivarlo para usar FactuDesk. En evaluación hoy dejaría, pero puede activarse solo más adelante. Windows dice en esa misma pantalla si después se podrá volver a activar. Si prefieres dejarlo, párate aquí: la salida es [firmar los programas](../../docs/ARCHITECTURE.md#windows-puede-bloquear-un-programa-sin-firmar), y cuesta dinero.
3. **Cifra el disco:** *Configuración → Privacidad y seguridad → Cifrado del dispositivo*. Guarda su clave de recuperación.

## 2. FactuDesk 1.0

1. Comprueba la suma e instala, como dice la [prueba aislada](../../docs/PRUEBA_AISLADA.md#1-comprueba-el-instalador) (apartados 1 y 3). Windows avisará de que no lo conoce: «Más información» → «Ejecutar de todas formas».
2. Rellena el asistente con los [datos inventados](../../docs/PRUEBA_AISLADA.md#4-el-asistente) y elige el USB para las copias.
3. Haz **dos facturas inventadas** y no apuntes ningún cobro. Quédate con lo que pone Inicio en «Pendiente de cobro»: es la cifra que tiene que salir en el móvil.

## 3. El Enlace

Doble clic en `FactuDeskEnlace-win-Setup.exe`. Al acabar se abre una ventana de texto que lleva de la mano. Son cuatro pasos:

| Paso | Qué hay que hacer |
|---|---|
| **1. La dirección de tu servidor** | Está en [Cloudflare](https://dash.cloudflare.com/?to=/:account/workers-and-pages): entra en `factudesk-movil` y copia la de *Visit*. Empieza por `https://` y acaba en `workers.dev`. Para pegar en la ventana, clic derecho |
| **2. La clave de instalación** | El Enlace crea una y la deja copiada. En Cloudflare, dentro de `factudesk-movil`: *Settings → Variables and Secrets*, edita `CLAVE_INSTALACION`, borra lo que ponga, **pega con Ctrl + V** y pulsa *Deploy*. Vuelve a la ventana y pulsa Intro. No hay que guardarla: si algún día hace falta otra, se hace otra |
| **3. Que se haga solo** | Nada: lo programa él. Desde ahora, cada quince minutos y al encender el ordenador |
| **4. El móvil** | **Espera en esta pantalla** y prepara el móvil con el apartado siguiente |

Si cierras la ventana no pasa nada: *Inicio → FactuDesk Enlace*, y sigue por donde iba.

## 4. La app en el Galaxy S23

### Instalarla

1. Abre el `.apk` desde *Mis archivos → Descargas*.
2. Si lo impide el **Bloqueador automático** de Samsung: *Ajustes → Seguridad y privacidad → Bloqueador automático*, y desactívalo un momento.
3. Android dirá que esa app no puede instalar otras: *Ajustes*, activa el permiso, vuelve atrás y sigue. Si *Play Protect* avisa, *Más detalles → Instalar de todas formas*.
4. **Al acabar, vuelve a activar el Bloqueador** y quita el permiso del punto 3.

### Si Android no la deja instalar: por el cable

A lo largo de 2027 Google [exigirá en todo el mundo](https://developer.android.com/developer-verification) que las apps de fuera de su tienda estén registradas, y esta no lo está. La regla no afecta a lo que se instala [por cable desde un ordenador](https://developer.android.com/developer-verification/guides/faq): es gratis y no hay que esperar. Sirve también para actualizar.

1. En el ordenador, descarga de Google las [SDK Platform-Tools para Windows](https://developer.android.com/tools/releases/platform-tools) y descomprímelas en `C:\platform-tools`.
2. En el S23: *Ajustes → Acerca del teléfono → Información de software*, y toca siete veces *Número de compilación*. Después, *Ajustes → Opciones de desarrollador → Depuración por USB*. El Bloqueador automático tiene que estar desactivado.
3. Conecta el cable y acepta en el móvil «¿Permitir depuración por USB?».
4. En el ordenador, en *Terminal*, con la carpeta donde esté el archivo:

```powershell
C:\platform-tools\adb.exe install -r "$env:USERPROFILE\Downloads\FactuDeskMobile-0.9.2.apk"
```

Tiene que contestar `Success`. **Después desactiva la depuración por USB** y vuelve a activar el Bloqueador.

### Dejar el móvil preparado


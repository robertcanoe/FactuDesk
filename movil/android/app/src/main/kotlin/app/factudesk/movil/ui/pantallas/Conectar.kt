package app.factudesk.movil.ui.pantallas

import android.Manifest
import android.content.ActivityNotFoundException
import android.content.ClipboardManager
import android.content.Intent
import android.content.pm.PackageManager
import android.provider.Settings
import android.util.Size
import androidx.activity.compose.BackHandler
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.contract.ActivityResultContracts
import androidx.camera.compose.CameraXViewfinder
import androidx.camera.core.CameraSelector
import androidx.camera.core.ImageAnalysis
import androidx.camera.core.Preview
import androidx.camera.core.SurfaceRequest
import androidx.camera.core.resolutionselector.ResolutionSelector
import androidx.camera.core.resolutionselector.ResolutionStrategy
import androidx.camera.lifecycle.ProcessCameraProvider
import androidx.camera.lifecycle.awaitInstance
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.core.content.ContextCompat
import androidx.core.content.getSystemService
import androidx.lifecycle.compose.LocalLifecycleOwner
import app.factudesk.movil.Contenedor
import app.factudesk.movil.datos.cifrado.CodigoConexion
import app.factudesk.movil.seguridad.CofreAveriadoException
import app.factudesk.movil.seguridad.HayQueIdentificarseException
import app.factudesk.movil.seguridad.Identificacion
import app.factudesk.movil.sesion.Conexion
import app.factudesk.movil.ui.actividad
import app.factudesk.movil.ui.comunes.Barra
import app.factudesk.movil.ui.comunes.BotonGrande
import app.factudesk.movil.ui.comunes.BotonSecundario
import app.factudesk.movil.ui.comunes.Cuerpo
import app.factudesk.movil.ui.comunes.LectorQr
import app.factudesk.movil.ui.comunes.Recuadro
import app.factudesk.movil.ui.tema.Iconos
import app.factudesk.movil.ui.tema.Tema
import java.util.concurrent.Executors
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.awaitCancellation
import kotlinx.coroutines.launch

@Composable
fun PantallaConectar(piezas: Contenedor, volver: () -> Unit, camara: @Composable (alLeer: (String) -> Unit) -> Unit = { Camara(it) }) {
    val contexto = LocalContext.current
    val ventana = actividad()
    val ambito = rememberCoroutineScope()
    var conectando by remember { mutableStateOf(false) }
    var problema by rememberSaveable { mutableStateOf<String?>(null) }
    var escribiendo by rememberSaveable { mutableStateOf(false) }
    var faltaBloqueo by remember { mutableStateOf(false) }
    var escrito by remember { mutableStateOf("") } // No se guarda: lleva la clave
    var parada by remember { mutableStateOf(false) } // Apuntando aún al mismo código, el fallo se repetiría sin parar
    var permiso by remember { mutableStateOf(ContextCompat.checkSelfPermission(contexto, Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED) }
    val pedirPermiso = rememberLauncherForActivityResult(ActivityResultContracts.RequestPermission()) { dado ->
        permiso = dado
        if (!dado) escribiendo = true
    }

    fun usar(texto: String) {
        if (conectando) return
        val codigo = CodigoConexion.leer(texto) ?: run {
            problema = "Ese código no es el de FactuDesk. Es el que enseña el Enlace en el ordenador."
            return
        }
        if (!piezas.identificador.hayBloqueoDePantalla()) {
            faltaBloqueo = true
            return
        }
        conectando = true
        problema = null
        // Si se ha pegado, sigue en el portapapeles, y lleva la clave de todos los datos
        if (escribiendo) contexto.getSystemService<ClipboardManager>()?.clearPrimaryClip()
        ambito.launch {
            problema = when (val r = piezas.identificador.identificar(ventana, "Proteger tus datos")) {
                Identificacion.Correcta -> try {
                    piezas.sesion.conectar(codigo).takeIf { it != Conexion.HECHA }?.mensaje
                } catch (_: HayQueIdentificarseException) {
                    "Con eso no basta para proteger tus datos. Usa la huella, o el PIN, el patrón o la contraseña del teléfono."
                } catch (_: CofreAveriadoException) {
                    COFRE_AVERIADO
                }
                Identificacion.Cancelada -> "Para conectar hace falta que confirmes que eres tú: con eso se protege la clave de tus datos."
                is Identificacion.Imposible -> r.motivo
            }
            conectando = false
            parada = problema != null
        }
    }

    BackHandler(onBack = volver)
    Column(Modifier.fillMaxSize().safeDrawingPadding().imePadding()) {
        Barra("Conectar con el ordenador", volver)
        Cuerpo(Modifier.verticalScroll(rememberScrollState())) {
            problema?.let { Recuadro(it, Iconos.Aviso, Tema.colores.ojo) }
            when {
                conectando -> Column(Modifier.fillMaxWidth().padding(48.dp), Arrangement.spacedBy(18.dp), Alignment.CenterHorizontally) {
                    CircularProgressIndicator()
                    Text("Conectando…")
                }
                faltaBloqueo -> {
                    Recuadro("Este móvil no tiene bloqueo de pantalla. Ponle una huella, un PIN o un patrón: sin él no hay forma de proteger tus datos si lo pierdes.", Iconos.Candado, Tema.colores.ojo)
                    BotonGrande("Abrir los ajustes del teléfono", {
                        faltaBloqueo = false
                        try {
                            contexto.startActivity(Intent(Settings.ACTION_SECURITY_SETTINGS))
                        } catch (_: ActivityNotFoundException) {
                            problema = "Ábrelos tú desde el teléfono: están en Seguridad."
                        }
                    })
                }
                escribiendo -> EscribirCodigo(escrito, { escrito = it }, ::usar)
                parada && permiso -> BotonGrande("Volver a leer el código", {
                    parada = false
                    problema = null
                }, icono = Iconos.Qr)
                permiso -> {
                    Text("En el ordenador, abre el Enlace y usa «emparejar». Después apunta aquí:", style = MaterialTheme.typography.bodyLarge)
                    camara(::usar)
                }
                else -> {
                    Text("1. En el ordenador, abre el Enlace de FactuDesk y usa «emparejar».", style = MaterialTheme.typography.bodyLarge)
                    Text("2. Lee con la cámara el código que aparece. Vale diez minutos y sirve para un solo móvil.", style = MaterialTheme.typography.bodyLarge)
                    BotonGrande("Leer el código", { pedirPermiso.launch(Manifest.permission.CAMERA) }, icono = Iconos.Qr)
                }
            }
            if (!conectando && !faltaBloqueo) {
                if (!escribiendo) BotonSecundario("Pegar el código", { escribiendo = true })
                else if (permiso) BotonSecundario("Usar la cámara", { escribiendo = false })
                Recuadro("No enseñes ese código ni le hagas fotos: mientras vale, da acceso a todas tus facturas.", Iconos.Escudo, Tema.colores.neutro)
            }
        }
    }
}

@Composable
private fun EscribirCodigo(texto: String, alCambiar: (String) -> Unit, alTerminar: (String) -> Unit) {
    Text("Con «emparejar --texto», el Enlace escribe el código en vez de dibujarlo.", style = MaterialTheme.typography.bodyLarge)
    val conectar = { alTerminar(texto.filterNot(Char::isWhitespace)) } // Copiado de una consola puede venir partido en varias líneas
    OutlinedTextField(
        texto, { alCambiar(it.take(400)) }, Modifier.fillMaxWidth(), label = { Text("Código de conexión") }, singleLine = true,
        // Como una contraseña, para que el teclado ni lo corrija ni se lo aprenda
        keyboardOptions = KeyboardOptions(autoCorrectEnabled = false, keyboardType = KeyboardType.Password, imeAction = ImeAction.Go), keyboardActions = KeyboardActions(onGo = { conectar() }),
    )
    BotonGrande("Conectar", conectar, activo = texto.isNotBlank())
}

@Composable
private fun Camara(alLeer: (String) -> Unit) {
    val contexto = LocalContext.current
    val ciclo = LocalLifecycleOwner.current
    var superficie by remember { mutableStateOf<SurfaceRequest?>(null) }
    var fallo by remember { mutableStateOf(false) }
    LaunchedEffect(ciclo) {
        val camara = try {
            ProcessCameraProvider.awaitInstance(contexto)
        } catch (e: CancellationException) {
            throw e
        } catch (_: Exception) { // Sin cámara, o no deja usarla
            fallo = true
            return@LaunchedEffect
        }
        val hilo = Executors.newSingleThreadExecutor()
        try {
            val vista = Preview.Builder().build().apply { setSurfaceProvider { superficie = it } }
            // Lo normal son 640 × 480. A medio metro de la pantalla, el código se quedaría en dos puntos por cuadro y no se leería
            val grande = ResolutionSelector.Builder().setResolutionStrategy(ResolutionStrategy(Size(1280, 960), ResolutionStrategy.FALLBACK_RULE_CLOSEST_HIGHER_THEN_LOWER)).build()
            val analisis = ImageAnalysis.Builder().setResolutionSelector(grande).setBackpressureStrategy(ImageAnalysis.STRATEGY_KEEP_ONLY_LATEST).build()
            val lector = LectorQr()
            analisis.setAnalyzer(hilo) { imagen -> imagen.use { lector.leer(it) }?.let { texto -> launch { alLeer(texto) } } }
            camara.bindToLifecycle(ciclo, CameraSelector.DEFAULT_BACK_CAMERA, vista, analisis)
            awaitCancellation()
        } catch (_: IllegalArgumentException) {
            fallo = true
        } finally {
            camara.unbindAll()
            hilo.shutdown()
        }
    }
    if (fallo) Recuadro("No se puede usar la cámara. Pega el código.", Iconos.Aviso, Tema.colores.ojo)
    else Box(Modifier.fillMaxWidth().aspectRatio(1f).clip(MaterialTheme.shapes.large).background(Color.Black).semantics { contentDescription = "Lo que ve la cámara" }, Alignment.Center) {
        superficie?.let { CameraXViewfinder(it, Modifier.fillMaxSize()) } ?: Text("Abriendo la cámara…", color = Color.White, textAlign = TextAlign.Center)
    }
}

package app.factudesk.movil

import android.app.Application
import android.content.Context
import android.content.pm.ActivityInfo
import android.graphics.Bitmap
import android.graphics.Color
import androidx.compose.ui.platform.ViewRootForTest
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.semantics.SemanticsNode
import androidx.compose.ui.test.assertCountEquals
import androidx.compose.ui.test.hasAnyDescendant
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isRoot
import androidx.compose.ui.test.junit4.AndroidComposeTestRule
import androidx.compose.ui.test.junit4.v2.createAndroidComposeRule
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onLast
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performScrollToNode
import androidx.core.graphics.Insets
import androidx.core.view.ViewCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.drawToBitmap
import androidx.fragment.app.FragmentActivity
import androidx.test.core.app.ApplicationProvider
import androidx.test.espresso.Espresso
import androidx.test.ext.junit.rules.ActivityScenarioRule
import app.factudesk.movil.datos.CLAVE_EJEMPLO
import app.factudesk.movil.datos.almacen.Almacen
import app.factudesk.movil.datos.cifrado.Credencial
import app.factudesk.movil.datos.red.Buzon
import app.factudesk.movil.datos.red.BuzonHttp
import app.factudesk.movil.pdf.DibujantePdf
import app.factudesk.movil.pdf.Paginas
import app.factudesk.movil.seguridad.ClavePerdidaException
import app.factudesk.movil.seguridad.Cofre
import app.factudesk.movil.seguridad.CofreAveriadoException
import app.factudesk.movil.seguridad.HayQueIdentificarseException
import app.factudesk.movil.seguridad.Identificacion
import app.factudesk.movil.seguridad.Identificador
import app.factudesk.movil.sesion.Ajustes
import app.factudesk.movil.sesion.SegundoPlano
import app.factudesk.movil.sesion.Sesion
import app.factudesk.movil.ui.Raiz
import com.sun.net.httpserver.HttpExchange
import com.sun.net.httpserver.HttpServer
import java.io.File
import java.io.FileOutputStream
import java.net.HttpURLConnection
import java.net.InetSocketAddress
import java.net.URI
import java.nio.file.Files
import java.security.MessageDigest
import java.security.ProviderException
import java.time.Duration
import java.util.concurrent.TimeUnit
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.MainScope
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import org.junit.rules.RuleChain
import org.junit.rules.TestRule
import org.junit.rules.TestWatcher
import org.junit.runner.Description
import org.junit.runners.model.Statement
import org.robolectric.Shadows
import org.robolectric.shadows.ShadowLooper

/** Imita el almacén de claves del teléfono: lo que cierra uno no lo abre otro, y puede pedir que se identifiquen antes. */
class CofreDePrueba(private val nombre: String, var identificado: Boolean = true) : Cofre {
    var perdida = false
    var averiado = false
    private var sal = 0

    override fun cerrar(contenido: ByteArray): ByteArray {
        if (!identificado) throw HayQueIdentificarseException()
        perdida = false
        return "$nombre|${++sal}|".encodeToByteArray() + contenido.map { (it.toInt() xor 0x5a).toByte() }.toByteArray()
    }

    override fun abrir(cerrado: ByteArray): ByteArray {
        if (averiado) throw CofreAveriadoException(ProviderException("Keystore operation failed"))
        if (perdida) throw ClavePerdidaException()
        if (!identificado) throw HayQueIdentificarseException()
        val texto = cerrado.toString(Charsets.ISO_8859_1)
        if (!texto.startsWith("$nombre|")) throw ClavePerdidaException()
        val desde = texto.indexOf('|', nombre.length + 1) + 1
        return cerrado.copyOfRange(desde, cerrado.size).map { (it.toInt() xor 0x5a).toByte() }.toByteArray()
    }

    override fun destruir() {
        perdida = true
    }
}

class IdentificadorDePrueba(var respuesta: Identificacion = Identificacion.Correcta, var bloqueo: Boolean = true) : Identificador {
    var preguntas = 0

    /** Lo que se tarda en poner el dedo. */
    var tarda = 0L
    override var preguntando = false
    override var ultimaVez: Long? = null

    override fun hayBloqueoDePantalla() = bloqueo

    override suspend fun identificar(actividad: FragmentActivity, titulo: String): Identificacion {
        preguntas++
        delay(tarda)
        return respuesta
    }
}

class SegundoPlanoDePrueba : SegundoPlano {
    val pedidos = mutableListOf<String>()

    override fun enviar() {
        pedidos += "enviar"
    }

    override fun cadaRato() {
        pedidos += "cada rato"
    }

    override fun parar() {
        pedidos += "parar"
    }
}

/** Fuera de Android no se pueden dibujar los PDF: se comprueba que llega el de verdad y se devuelve una hoja en blanco. */
class DibujanteDePrueba : DibujantePdf {
    var recibido: ByteArray? = null

    override suspend fun paginas(pdf: ByteArray, ancho: Int): Paginas {
        recibido = pdf
        return Paginas(listOf(Bitmap.createBitmap(ancho, ancho * 297 / 210, Bitmap.Config.ARGB_8888).apply { eraseColor(Color.WHITE) }), total = 1)
    }
}

/** La app entera con el teléfono imitado. */
class Piezas(
    val carpeta: File = Files.createTempDirectory("app").toFile(),
    contexto: Context = ApplicationProvider.getApplicationContext(),
    fondo: CoroutineDispatcher = Dispatchers.Main,
    nuevoBuzon: (String, Credencial) -> Buzon = ::BuzonHttp,
) : Contenedor {
    override val ajustes = Ajustes(contexto)
    override val identificador = IdentificadorDePrueba()
    override val dibujante = DibujanteDePrueba()
    val datos = CofreDePrueba("datos")
    val conexion = CofreDePrueba("conexion")
    val segundoPlano = SegundoPlanoDePrueba()
    var transcurrido: Duration = Duration.ZERO
    override val sesion = Sesion(
        carpeta, ajustes, datos, conexion, CoroutineScope(SupervisorJob() + Dispatchers.Main), fondo, nombreDelMovil = "Samsung de prueba", nuevoBuzon = nuevoBuzon, esperaEjemplo = Duration.ofMillis(1),
        transcurrido = {
            transcurrido += Duration.ofSeconds(1)
            transcurrido
        },
        segundoPlano = segundoPlano,
    )
}

/** Se pone entre la app y el servidor, y se traga la respuesta que le digan: la petición llega, pero quien la hizo no se entera. */
class Intermediario(destino: String) : AutoCloseable {
    var tragar: (HttpExchange) -> Boolean = { false }
    private val http = HttpServer.create(InetSocketAddress("127.0.0.1", 0), 0).apply {
        createContext("/") { x ->
            val c = URI(destino + x.requestURI).toURL().openConnection() as HttpURLConnection
            c.requestMethod = x.requestMethod
            for (n in listOf("Authorization", "Content-Type", "X-Suma")) x.requestHeaders.getFirst(n)?.let { c.setRequestProperty(n, it) }
            x.requestBody.readBytes().takeIf { it.isNotEmpty() }?.let { cuerpo ->
                c.doOutput = true
                c.outputStream.use { it.write(cuerpo) }
            }
            val respuesta = (if (c.responseCode < 400) c.inputStream else c.errorStream)?.readBytes() ?: ByteArray(0)
            if (!tragar(x)) {
                for (n in listOf("Content-Type", "X-Suma", "X-Version")) c.getHeaderField(n)?.let { x.responseHeaders[n] = listOf(it) }
                x.sendResponseHeaders(c.responseCode, if (respuesta.isEmpty()) -1 else respuesta.size.toLong())
                x.responseBody.use { if (respuesta.isNotEmpty()) it.write(respuesta) }
            }
            x.close()
        }
        start()
    }
    val direccion = "http://127.0.0.1:${http.address.port}"

    override fun close() = http.stop(0)
}

typealias Regla = AndroidComposeTestRule<ActivityScenarioRule<FragmentActivity>, FragmentActivity>

/** Las pruebas necesitan una ventana cualquiera, y Android solo abre las que constan en el manifiesto. */
class VentanaDePrueba : TestRule {
    override fun apply(base: Statement, description: Description) = object : Statement() {
        override fun evaluate() {
            val app = ApplicationProvider.getApplicationContext<Application>()
            Shadows.shadowOf(app.packageManager).addOrUpdateActivity(
                ActivityInfo().apply {
                    packageName = app.packageName
                    name = FragmentActivity::class.java.name
                    theme = R.style.Theme_FactuDesk
                },
            )
            base.evaluate()
        }
    }
}

fun regla(): Regla = createAndroidComposeRule<FragmentActivity>()

/** La ventana, la app y, si algo falla, una foto de lo que se veía. */
fun reglas(app: Regla): RuleChain = RuleChain.outerRule(VentanaDePrueba()).around(app).around(object : TestWatcher() {
    override fun failed(e: Throwable, description: Description) = app.capturar("fallos/${description.methodName}")
})

fun Regla.abrir(piezas: Piezas) {
    setContent { Raiz(piezas) }
    waitForIdle()
}

/** Abre la app con los datos de ejemplo, como quien la prueba por primera vez. */
fun Regla.abrirEjemplo(piezas: Piezas = Piezas()): Piezas {
    abrir(piezas)
    tocar("Probar con datos de ejemplo")
    esperar("Pendiente de cobro")
    return piezas
}

/**
 * Imita las barras del teléfono: la hora arriba y los tres botones abajo. En las pruebas no hay, y tapan de verdad.
 * @param tumbado El agujero de la cámara queda a la izquierda, y los botones a la derecha.
 */
fun Regla.conBarrasDelTelefono(tumbado: Boolean = false) {
    fun bordes(izquierda: Int = 0, arriba: Int = 0, derecha: Int = 0, abajo: Int = 0) = activity.resources.displayMetrics.density.let { d -> Insets.of((izquierda * d).toInt(), (arriba * d).toInt(), (derecha * d).toInt(), (abajo * d).toInt()) }
    val barras = WindowInsetsCompat.Builder()
        .setInsets(WindowInsetsCompat.Type.statusBars(), bordes(arriba = HORA))
        .setInsets(WindowInsetsCompat.Type.displayCutout(), if (tumbado) bordes(izquierda = CAMARA) else bordes(arriba = CAMARA))
        .setInsets(WindowInsetsCompat.Type.navigationBars(), if (tumbado) bordes(derecha = BOTONES) else bordes(abajo = BOTONES)).build()
    runOnUiThread { ViewCompat.dispatchApplyWindowInsets(activity.window.decorView, barras) }
    waitForIdle()
}

private const val HORA = 24
const val CAMARA = 32
const val BOTONES = 48

fun Regla.esperar(texto: String, parte: Boolean = false) = hasta { onAllNodesWithText(texto, parte).fetchSemanticsNodes().isNotEmpty() }

/** Espera a que ocurra algo, dejando que pase el tiempo en el teléfono imitado. */
fun Regla.hasta(ocurre: () -> Boolean) {
    waitUntil(10_000) {
        ShadowLooper.idleMainLooper(50, TimeUnit.MILLISECONDS)
        waitForIdle()
        ocurre()
    }
}

/** Espera a que se vaya el aviso de abajo, que tapa lo que tiene detrás. */
fun Regla.sinAviso() {
    mainClock.advanceTimeBy(11_000)
    waitForIdle()
}

fun Regla.tocar(texto: String, parte: Boolean = false) {
    buscar(texto, parte)
    val n = onAllNodesWithText(texto, parte).onLast()
    if (n.fetchSemanticsNode().ancestros().any { SemanticsActions.ScrollBy in it.config }) n.performScrollTo()
    n.performClick()
    waitForIdle()
}

/** Baja por la lista hasta encontrarlo, como quien la recorre con el dedo. */
fun Regla.buscar(texto: String, parte: Boolean = false) {
    waitForIdle()
    if (onAllNodesWithText(texto, parte).fetchSemanticsNodes().isEmpty()) {
        val listas = onAllNodes(hasScrollToNodeAction())
        if (listas.fetchSemanticsNodes().isNotEmpty()) listas.onLast().performScrollToNode(hasText(texto, parte))
    }
    esperar(texto, parte)
}

fun Regla.atras() {
    Espresso.pressBack()
    waitForIdle()
}

fun Regla.onAllNodesPorTexto(texto: String) = onAllNodesWithText(texto)

fun Regla.tocarUltimo(texto: String) {
    onAllNodesWithText(texto).onLast().performClick()
    waitForIdle()
}

fun Regla.noEsta(texto: String, parte: Boolean = false) {
    waitForIdle()
    onAllNodesWithText(texto, parte).assertCountEquals(0)
}

fun suma(b: ByteArray) = MessageDigest.getInstance("SHA-256").digest(b).joinToString("") { "%02x".format(it) }

fun CoroutineScope.lanzar(que: suspend () -> Unit) = launch { que() }

/** Hace algo en el hilo de la pantalla y espera a que termine. */
fun <T> Regla.enPantalla(que: suspend () -> T): T {
    var hecho: Result<T>? = null
    MainScope().lanzar { hecho = runCatching { que() } }
    hasta { hecho != null }
    return hecho!!.getOrThrow()
}

/** Deja la app como si se hubiera conectado hace tiempo: con la clave y la credencial guardadas. */
fun conectadaDeAntes(carpeta: File) = Almacen(File(carpeta, "datos")).run {
    guardar("clave", CofreDePrueba("datos").cerrar(CLAVE_EJEMPLO))
    guardar("conexion", CofreDePrueba("conexion").cerrar("""{"servidor":"https://buzon.example","id":"yo","secreto":"s"}""".encodeToByteArray()))
}

fun Regla.tocarIcono(descripcion: String) {
    onNodeWithContentDescription(descripcion).performClick()
    waitForIdle()
}

fun SemanticsNode.ancestros(): Sequence<SemanticsNode> = generateSequence(parent) { it.parent }

/** Guarda lo que se ve en build/capturas. */
fun Regla.capturar(nombre: String, conTexto: String? = null) {
    waitForIdle()
    val archivo = File(System.getProperty("capturas")!!, "$nombre.png").apply { parentFile!!.mkdirs() }
    // Los menús y las preguntas son otra ventana: se elige por algo que solo esté en ella
    val raiz = onAllNodes(if (conTexto == null) isRoot() else isRoot() and hasAnyDescendant(hasText(conTexto, substring = true))).onLast()
    val vista = (raiz.fetchSemanticsNode().root as ViewRootForTest).view.rootView
    FileOutputStream(archivo).use { vista.drawToBitmap().compress(Bitmap.CompressFormat.PNG, 100, it) }
}

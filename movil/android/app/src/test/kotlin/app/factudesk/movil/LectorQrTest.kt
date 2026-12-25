package app.factudesk.movil

import android.Manifest
import android.app.Application
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.mutableStateOf
import androidx.test.core.app.ApplicationProvider
import app.factudesk.movil.seguridad.Identificacion
import app.factudesk.movil.sesion.Aspecto
import app.factudesk.movil.ui.comunes.LectorQr
import app.factudesk.movil.ui.pantallas.PantallaConectar
import app.factudesk.movil.ui.tema.TemaFactuDesk
import com.google.zxing.BarcodeFormat
import com.google.zxing.BinaryBitmap
import com.google.zxing.DecodeHintType
import com.google.zxing.EncodeHintType
import com.google.zxing.MultiFormatReader
import com.google.zxing.NotFoundException
import com.google.zxing.PlanarYUVLuminanceSource
import com.google.zxing.common.BitMatrix
import com.google.zxing.common.HybridBinarizer
import com.google.zxing.qrcode.QRCodeWriter
import com.google.zxing.qrcode.decoder.ErrorCorrectionLevel
import java.util.Random
import kotlinx.coroutines.delay
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.rules.RuleChain
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows

/** El código de conexión visto por la cámara. */
@RunWith(RobolectricTestRunner::class)
class LectorQrTest {
    private val app = regla()

    @get:Rule
    val reglas: RuleChain = reglas(app)

    private val lector = LectorQr()

    // De la misma longitud que uno de verdad, y con la misma corrección de errores que usa el Enlace
    private val texto = "FACTUDESK1;https://factudesk-movil.ejemplo.workers.dev;AAAAAAAAAAAAAAAAAAAAAA;BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB"
    private val qr = codigo(texto)

    private fun codigo(texto: String): BitMatrix = QRCodeWriter().encode(texto, BarcodeFormat.QR_CODE, 420, 420, mapOf(EncodeHintType.ERROR_CORRECTION to ErrorCorrectionLevel.M))

    /** Una imagen de 640 × 480 como la que da la cámara, con el código en medio. */
    private fun imagen(paso: Int = ANCHO, claro: Int = 215, oscuro: Int = 45, ruido: Int = 0, girado: Boolean = false, qr: BitMatrix = this.qr): ByteArray {
        val azar = Random(7)
        return ByteArray(paso * ALTO) { i ->
            val x = i % paso - (ANCHO - qr.width) / 2
            val y = i / paso - (ALTO - qr.height) / 2
            val negro = x in 0..<qr.width && y in 0..<qr.height && if (girado) qr[y, qr.width - 1 - x] else qr[x, y]
            ((if (negro) oscuro else claro) + if (ruido > 0) azar.nextInt(2 * ruido) - ruido else 0).coerceIn(0, 255).toByte()
        }
    }

    @Test
    fun `Lee el codigo de la pantalla del ordenador`() {
        assertEquals(texto, lector.leer(imagen(), ANCHO, ANCHO, ALTO))
        assertEquals("Con poca luz y grano", texto, lector.leer(imagen(claro = 120, oscuro = 60, ruido = 18), ANCHO, ANCHO, ALTO))
        assertEquals("Con el móvil tumbado", texto, lector.leer(imagen(girado = true), ANCHO, ANCHO, ALTO))
        assertEquals("En una consola oscura: claro sobre oscuro", texto, lector.leer(imagen(claro = 30, oscuro = 220), ANCHO, ANCHO, ALTO))
    }

    @Test
    fun `Lee de cerca con mucho grano, y de lejos aunque se vea pequeno`() {
        val cuadros = QRCodeWriter().encode(texto, BarcodeFormat.QR_CODE, 1, 1, mapOf(EncodeHintType.ERROR_CORRECTION to ErrorCorrectionLevel.M))
        fun foto(puntos: Int, grano: Int): ByteArray { // Lo que da la cámara: 1280 × 960, y cada cuadro del código ocupa tantos puntos
            val azar = Random(11)
            return ByteArray(2 * ANCHO * 2 * ALTO) { i ->
                val x = (i % (2 * ANCHO) - (2 * ANCHO - cuadros.width * puntos) / 2).floorDiv(puntos)
                val y = (i / (2 * ANCHO) - (2 * ALTO - cuadros.height * puntos) / 2).floorDiv(puntos)
                val negro = x in 0..<cuadros.width && y in 0..<cuadros.height && cuadros[x, y]
                ((if (negro) 70 else 180) + azar.nextGaussian() * grano).toInt().coerceIn(0, 255).toByte()
            }
        }
        assertEquals("De cerca, y con poca luz", texto, lector.leer(foto(puntos = 13, grano = 32), 2 * ANCHO, 2 * ANCHO, 2 * ALTO))
        assertEquals("De lejos: una décima parte del ancho", texto, lector.leer(foto(puntos = 2, grano = 4), 2 * ANCHO, 2 * ANCHO, 2 * ALTO))
    }

    @Test
    fun `Lee tambien los codigos que confunden al lector normal`() {
        val azar = Random(1)
        val letras = ('A'..'Z') + ('a'..'z') + ('0'..'9') + '-' + '_'
        fun alAzar(n: Int) = String(CharArray(n) { letras[azar.nextInt(letras.size)] })
        var confusos = 0
        repeat(500) {
            val texto = "FACTUDESK1;https://factudesk-movil.ejemplo.workers.dev;${alAzar(22)};${alAzar(43)}"
            val gris = imagen(qr = codigo(texto))
            try {
                MultiFormatReader().decode(BinaryBitmap(HybridBinarizer(PlanarYUVLuminanceSource(gris, ANCHO, ALTO, 0, 0, ANCHO, ALTO, false))), mapOf(DecodeHintType.POSSIBLE_FORMATS to listOf(BarcodeFormat.QR_CODE), DecodeHintType.TRY_HARDER to true))
            } catch (_: NotFoundException) {
                confusos++
            }
            assertEquals(texto, lector.leer(gris, ANCHO, ANCHO, ALTO))
        }
        assertTrue("Si no hay ninguno, esta prueba no prueba nada", confusos > 0)
    }

    @Test
    fun `Entiende las camaras que dejan hueco al final de cada fila`() {
        val conHueco = imagen(paso = ANCHO + 32)
        assertEquals(texto, lector.leer(conHueco, ANCHO + 32, ANCHO, ALTO))
        assertEquals("A la última fila le falta el hueco", texto, lector.leer(conHueco.copyOf(conHueco.size - 32), ANCHO + 32, ANCHO, ALTO))
        assertNull("Una imagen a medias no es nada", lector.leer(conHueco.copyOf(conHueco.size / 2), ANCHO + 32, ANCHO, ALTO))
    }

    @Test
    fun `Si no hay codigo no se inventa nada, y despues sigue leyendo`() {
        assertNull(lector.leer(ByteArray(ANCHO * ALTO) { 128.toByte() }, ANCHO, ANCHO, ALTO))
        assertNull(lector.leer(ByteArray(ANCHO * ALTO).also(Random(3)::nextBytes), ANCHO, ANCHO, ALTO))
        assertEquals(texto, lector.leer(imagen(), ANCHO, ANCHO, ALTO))
    }

    @Test
    fun `Apuntando siempre al mismo codigo no se pregunta una y otra vez`() {
        Shadows.shadowOf(ApplicationProvider.getApplicationContext<Application>()).grantPermissions(Manifest.permission.CAMERA)
        val piezas = Piezas()
        piezas.identificador.respuesta = Identificacion.Cancelada
        val loQueVe = mutableStateOf("https://www.ejemplo.example/carta")
        app.setContent {
            TemaFactuDesk(Aspecto.CLARO) {
                PantallaConectar(piezas, {}) { alLeer ->
                    LaunchedEffect(alLeer) {
                        while (true) {
                            alLeer(loQueVe.value)
                            delay(100)
                        }
                    }
                }
            }
        }
        app.esperar("Ese código no es el de FactuDesk", parte = true)
        assertEquals("Un código cualquiera no pide la huella", 0, piezas.identificador.preguntas)
        loQueVe.value = texto
        app.esperar("Para conectar hace falta que confirmes que eres tú", parte = true)
        app.mainClock.advanceTimeBy(5_000)
        app.waitForIdle()
        assertEquals(1, piezas.identificador.preguntas)
        app.tocar("Volver a leer el código")
        app.hasta { piezas.identificador.preguntas == 2 }
    }

    private companion object {
        const val ANCHO = 640
        const val ALTO = 480
    }
}

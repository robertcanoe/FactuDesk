package app.factudesk.movil.ui.comunes

import androidx.camera.core.ImageProxy
import com.google.zxing.BarcodeFormat
import com.google.zxing.BinaryBitmap
import com.google.zxing.DecodeHintType
import com.google.zxing.LuminanceSource
import com.google.zxing.MultiFormatReader
import com.google.zxing.NotFoundException
import com.google.zxing.PlanarYUVLuminanceSource
import com.google.zxing.common.HybridBinarizer

/** Busca un código QR en cada imagen de la cámara, sin conexión y sin guardarla. */
class LectorQr {
    private val lector = MultiFormatReader().apply { setHints(mapOf(DecodeHintType.POSSIBLE_FORMATS to listOf(BarcodeFormat.QR_CODE), DecodeHintType.TRY_HARDER to true)) }

    fun leer(imagen: ImageProxy): String? {
        val gris = imagen.planes[0]
        val datos = ByteArray(gris.buffer.remaining()).also { gris.buffer.get(it) }
        return leer(datos, gris.rowStride, imagen.width, imagen.height)
    }

    /** @param paso Los bytes que hay de una fila a la siguiente: algunas cámaras dejan hueco. */
    fun leer(gris: ByteArray, paso: Int, ancho: Int, alto: Int): String? {
        if (gris.size < paso * (alto - 1) + ancho) return null
        val completo = if (gris.size < paso * alto) gris.copyOf(paso * alto) else gris // A la última fila le puede faltar el hueco
        val fuente = PlanarYUVLuminanceSource(completo, paso, alto, 0, 0, ancho, alto, false)
        return buscar(fuente) ?: buscar(fuente.invert()) // También claro sobre oscuro
    }

    private fun buscar(fuente: LuminanceSource): String? = try {
        lector.decodeWithState(BinaryBitmap(HybridBinarizer(fuente))).text
    } catch (_: NotFoundException) {
        null
    } finally {
        lector.reset()
    }
}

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
import com.google.zxing.multi.qrcode.QRCodeMultiReader

/** Busca un código QR en cada imagen de la cámara, sin conexión y sin guardarla. */
class LectorQr {
    private val lector = MultiFormatReader().apply { setHints(mapOf(DecodeHintType.POSSIBLE_FORMATS to listOf(BarcodeFormat.QR_CODE), DecodeHintType.TRY_HARDER to true)) }
    private val lectorDeVarios = QRCodeMultiReader()

    fun leer(imagen: ImageProxy): String? {
        val gris = imagen.planes[0]
        val datos = ByteArray(gris.buffer.remaining()).also { gris.buffer.get(it) }
        return leer(datos, gris.rowStride, imagen.width, imagen.height)
    }

    /** @param paso Los bytes que hay de una fila a la siguiente: algunas cámaras dejan hueco. */
    fun leer(gris: ByteArray, paso: Int, ancho: Int, alto: Int): String? {
        if (gris.size < paso * (alto - 1) + ancho) return null
        val completo = if (gris.size < paso * alto) gris.copyOf(paso * alto) else gris // A la última fila le puede faltar el hueco
        // De cerca se lee mejor a la mitad de tamaño, que se come el grano. De lejos hacen falta todos los puntos
        val aLaMitad = if (ancho >= GRANDE) buscarEn(PlanarYUVLuminanceSource(reducir(completo, paso, ancho / 2, alto / 2), ancho / 2, alto / 2, 0, 0, ancho / 2, alto / 2, false)) else null
        return aLaMitad ?: buscarEn(PlanarYUVLuminanceSource(completo, paso, alto, 0, 0, ancho, alto, false))
    }

    /** Cada punto es la media de cuatro. */
    private fun reducir(gris: ByteArray, paso: Int, ancho: Int, alto: Int) = ByteArray(ancho * alto) { i ->
        val desde = i / ancho * 2 * paso + i % ancho * 2
        (((gris[desde].toInt() and 255) + (gris[desde + 1].toInt() and 255) + (gris[desde + paso].toInt() and 255) + (gris[desde + paso + 1].toInt() and 255)) / 4).toByte()
    }

    private fun buscarEn(fuente: LuminanceSource): String? = buscar(fuente) ?: buscar(fuente.invert()) ?: buscarMejor(fuente) // El segundo, claro sobre oscuro

    private fun buscar(fuente: LuminanceSource): String? = try {
        lector.decodeWithState(BinaryBitmap(HybridBinarizer(fuente))).text
    } catch (_: NotFoundException) {
        null
    } finally {
        lector.reset()
    }

    /**
     * En uno de cada cien códigos los datos imitan por azar las marcas de las esquinas, y el lector normal se confunde siempre. Este está hecho para
     * imágenes con varios códigos: prueba todas las combinaciones de marcas.
     */
    private fun buscarMejor(fuente: LuminanceSource): String? = try {
        lectorDeVarios.decodeMultiple(BinaryBitmap(HybridBinarizer(fuente))).firstOrNull()?.text
    } catch (_: NotFoundException) {
        null
    }

    private companion object {
        const val GRANDE = 1_000
    }
}

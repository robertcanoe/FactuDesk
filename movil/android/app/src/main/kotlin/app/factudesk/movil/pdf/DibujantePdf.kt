package app.factudesk.movil.pdf

import android.content.Context
import android.graphics.Bitmap
import android.graphics.Color
import android.graphics.pdf.PdfRenderer
import androidx.core.graphics.createBitmap
import java.io.IOException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

/** Convierte un PDF en imágenes, una por página. */
interface DibujantePdf {
    /** @throws IOException si no se puede leer. */
    suspend fun paginas(pdf: ByteArray, ancho: Int): List<Bitmap>
}

class DibujantePdfDeAndroid(private val contexto: Context) : DibujantePdf {
    override suspend fun paginas(pdf: ByteArray, ancho: Int): List<Bitmap> = withContext(Dispatchers.IO) {
        try {
            PdfRenderer(PdfEnMemoria.abrir(contexto, pdf)).use { lector ->
                List(minOf(lector.pageCount, MAXIMO)) { i ->
                    lector.openPage(i).use { p ->
                        createBitmap(ancho, ancho * p.height / p.width).also {
                            it.eraseColor(Color.WHITE)
                            p.render(it, null, null, PdfRenderer.Page.RENDER_MODE_FOR_DISPLAY)
                        }
                    }
                }
            }
        } catch (e: SecurityException) { // Con contraseña: FactuDesk no los hace así
            throw IOException(e)
        }
    }

    private companion object {
        const val MAXIMO = 20
    }
}

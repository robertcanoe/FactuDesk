package app.factudesk.movil.pdf

import android.content.Context
import android.graphics.Bitmap
import android.graphics.Color
import android.graphics.pdf.PdfRenderer
import androidx.core.graphics.createBitmap
import java.io.IOException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

/** @property total Cuántas tiene el PDF. Puede haber más de las que se han dibujado. */
class Paginas(val dibujadas: List<Bitmap>, val total: Int)

/** Convierte un PDF en imágenes, una por página. */
interface DibujantePdf {
    /** @throws IOException si no se puede leer. */
    suspend fun paginas(pdf: ByteArray, ancho: Int): Paginas
}

class DibujantePdfDeAndroid(private val contexto: Context) : DibujantePdf {
    override suspend fun paginas(pdf: ByteArray, ancho: Int): Paginas = withContext(Dispatchers.IO) {
        try {
            PdfRenderer(PdfEnMemoria.abrir(contexto, pdf)).use { lector ->
                // Una página nítida ocupa 25 MB de memoria. Con muchas se dibujan con menos detalle, para que quepan
                val lado = if (lector.pageCount <= 2) ancho else minOf(ancho, 1_080)
                Paginas(
                    List(minOf(lector.pageCount, MAXIMO)) { i ->
                        lector.openPage(i).use { p ->
                            createBitmap(lado, lado * p.height / p.width).also {
                                it.eraseColor(Color.WHITE)
                                p.render(it, null, null, PdfRenderer.Page.RENDER_MODE_FOR_DISPLAY)
                            }
                        }
                    },
                    lector.pageCount,
                )
            }
        } catch (e: SecurityException) { // Con contraseña: FactuDesk no los hace así
            throw IOException(e)
        }
    }

    private companion object {
        const val MAXIMO = 12
    }
}

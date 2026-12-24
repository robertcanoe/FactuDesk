package app.factudesk.movil.pdf

import android.content.ContentProvider
import android.content.ContentValues
import android.content.Context
import android.database.Cursor
import android.database.MatrixCursor
import android.net.Uri
import android.os.Handler
import android.os.HandlerThread
import android.os.ParcelFileDescriptor
import android.os.ProxyFileDescriptorCallback
import android.os.storage.StorageManager
import android.provider.OpenableColumns
import androidx.core.content.getSystemService
import java.io.FileNotFoundException
import java.util.UUID

/** Un PDF que otro programa puede leer sin que llegue a escribirse en el teléfono. */
internal object PdfEnMemoria {
    private val hilo by lazy { HandlerThread("pdf").apply { start() } }

    fun abrir(contexto: Context, contenido: ByteArray): ParcelFileDescriptor = contexto.getSystemService<StorageManager>()!!.openProxyFileDescriptor(
        ParcelFileDescriptor.MODE_READ_ONLY,
        object : ProxyFileDescriptorCallback() {
            override fun onGetSize() = contenido.size.toLong()

            override fun onRead(offset: Long, size: Int, data: ByteArray): Int {
                val n = minOf(size.toLong(), contenido.size - offset).toInt()
                if (n <= 0) return 0
                contenido.copyInto(data, 0, offset.toInt(), offset.toInt() + n)
                return n
            }

            override fun onRelease() = Unit
        },
        Handler(hilo.looper),
    )
}

/**
 * Entrega un PDF a la app que se elige al compartir: solo a ella, solo para leer y solo mientras esta app siga viva. Cada vez que se comparte se
 * estrena una dirección que no se puede adivinar.
 */
class ProveedorPdf : ContentProvider() {
    override fun onCreate() = true

    override fun openFile(uri: Uri, mode: String): ParcelFileDescriptor {
        if (mode != "r") throw SecurityException("Solo se puede leer")
        return PdfEnMemoria.abrir(context!!, buscar(uri).contenido)
    }

    override fun getType(uri: Uri) = TIPO

    override fun query(uri: Uri, projection: Array<out String>?, selection: String?, selectionArgs: Array<out String>?, sortOrder: String?): Cursor {
        val c = buscar(uri)
        val columnas = projection ?: arrayOf(OpenableColumns.DISPLAY_NAME, OpenableColumns.SIZE)
        return MatrixCursor(columnas, 1).apply {
            addRow(columnas.map {
                when (it) {
                    OpenableColumns.DISPLAY_NAME -> c.nombre
                    OpenableColumns.SIZE -> c.contenido.size
                    else -> null
                }
            })
        }
    }

    override fun insert(uri: Uri, values: ContentValues?): Uri? = throw UnsupportedOperationException()

    override fun update(uri: Uri, values: ContentValues?, selection: String?, selectionArgs: Array<out String>?): Int = throw UnsupportedOperationException()

    override fun delete(uri: Uri, selection: String?, selectionArgs: Array<out String>?): Int = throw UnsupportedOperationException()

    private fun buscar(uri: Uri): Compartido = synchronized(compartidos) { compartidos[uri.pathSegments.firstOrNull()] } ?: throw FileNotFoundException("Ese PDF ya no se está compartiendo")

    private class Compartido(val nombre: String, val contenido: ByteArray)

    companion object {
        const val TIPO = "application/pdf"
        private const val MAXIMO = 3
        private val compartidos = LinkedHashMap<String, Compartido>()

        /** Al borrar los datos, tampoco quedan en memoria para la app con la que se compartieron. */
        fun olvidar() = synchronized(compartidos) { compartidos.clear() }

        /** Lo deja listo para compartir y devuelve su dirección. */
        fun preparar(contexto: Context, nombre: String, contenido: ByteArray): Uri {
            val clave = UUID.randomUUID().toString()
            synchronized(compartidos) {
                compartidos[clave] = Compartido(nombre, contenido)
                while (compartidos.size > MAXIMO) compartidos.remove(compartidos.keys.first())
            }
            return Uri.Builder().scheme("content").authority("${contexto.packageName}.pdf").appendPath(clave).appendPath(nombre).build()
        }
    }
}

package app.factudesk.movil

import android.Manifest
import android.app.KeyguardManager
import android.content.Context
import android.content.pm.ApplicationInfo
import android.content.pm.PackageManager
import android.content.pm.PermissionInfo
import android.net.Uri
import android.os.ParcelFileDescriptor
import android.provider.OpenableColumns
import androidx.core.content.getSystemService
import androidx.test.core.app.ApplicationProvider
import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import app.factudesk.movil.datos.almacen.Almacen
import app.factudesk.movil.datos.almacen.Vigente
import app.factudesk.movil.datos.cifrado.Claves
import app.factudesk.movil.datos.cifrado.Uso
import app.factudesk.movil.datos.ejemplo.OrdenadorDeEjemplo
import app.factudesk.movil.dominio.Reloj
import app.factudesk.movil.pdf.DibujantePdfDeAndroid
import app.factudesk.movil.pdf.ProveedorPdf
import app.factudesk.movil.seguridad.ClavePerdidaException
import app.factudesk.movil.seguridad.CofreDelTelefono
import app.factudesk.movil.seguridad.HayQueIdentificarseException
import java.io.File
import java.io.FileNotFoundException
import java.util.zip.ZipInputStream
import kotlin.math.abs
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith

/** Lo que solo existe en un teléfono: su almacén de claves, su lector de PDF y su forma de compartir. */
@RunWith(AndroidJUnit4::class)
class EnUnTelefonoTest {
    private val contexto: Context get() = ApplicationProvider.getApplicationContext()

    /** Ejecuta una orden como desde el ordenador, y espera a que acabe. */
    private fun orden(o: String): String =
        ParcelFileDescriptor.AutoCloseInputStream(InstrumentationRegistry.getInstrumentation().uiAutomation.executeShellCommand(o)).bufferedReader().use { it.readText() }

    private fun archivos(): List<File> = listOfNotNull(contexto.dataDir, contexto.externalCacheDir?.parentFile).flatMap { it.walk() }.filter { it.isFile }

    /** Un PDF de FactuDesk, de los datos de ejemplo. */
    private fun unPdf(): ByteArray {
        ZipInputStream(OrdenadorDeEjemplo::class.java.getResourceAsStream("/ejemplo.zip")!!).use { zip ->
            while (true) {
                val e = zip.nextEntry ?: error("No hay ningún PDF")
                if (e.name.startsWith("documentos/")) return OrdenadorDeEjemplo.claves().abrir(Uso.DOCUMENTOS, Claves.deDocumento(e.name.substringAfter('/')), zip.readBytes())
            }
        }
    }

    @Test
    fun loQueCierraUnaClaveNoLoAbreOtraNiDespuesDeDestruirla() {
        val (uno, otro) = listOf("prueba-1", "prueba-2").map { CofreDelTelefono(contexto, it, pideIdentificarse = false) }
        val secreto = "una clave de 32 bytes, o casi…!!".encodeToByteArray()
        val cerrado = uno.cerrar(secreto)
        assertArrayEquals(secreto, uno.abrir(cerrado))
        assertArrayEquals("Sirve en otro arranque de la app", secreto, CofreDelTelefono(contexto, "prueba-1", pideIdentificarse = false).abrir(cerrado))
        assertFalse(cerrado.toString(Charsets.ISO_8859_1).contains("clave"))
        otro.cerrar(secreto)
        assertThrows(ClavePerdidaException::class.java) { otro.abrir(cerrado) }
        cerrado[cerrado.size - 1] = (cerrado.last() + 1).toByte()
        assertThrows(ClavePerdidaException::class.java) { uno.abrir(cerrado) }
        uno.destruir()
        otro.destruir()
        assertThrows(ClavePerdidaException::class.java) { uno.abrir(cerrado) }
    }

    @Test
    fun laClaveDeLosDatosNoSePuedeUsarSinIdentificarse() {
        orden("locksettings set-pin $PIN")
        try {
            assertTrue(contexto.getSystemService<KeyguardManager>()!!.isDeviceSecure)
            val cofre = CofreDelTelefono(contexto, "prueba-3", pideIdentificarse = true)
            Thread.sleep(31_000) // Por si se acaba de escribir el PIN en otra prueba
            assertThrows(HayQueIdentificarseException::class.java) { cofre.cerrar(ByteArray(32)) }
            cofre.destruir()
        } finally {
            orden("locksettings clear --old $PIN")
        }
    }

    @Test
    fun unPdfDeFactuDeskSeDibujaDeVerdad() = runBlocking {
        val pagina = DibujantePdfDeAndroid(contexto).paginas(unPdf(), 600).dibujadas.single()
        assertEquals("Una hoja A4", 600 * 297 / 210, pagina.height, 3)
        val puntos = IntArray(pagina.width * pagina.height).also { pagina.getPixels(it, 0, pagina.width, 0, 0, pagina.width, pagina.height) }
        val oscuros = puntos.count { (it and 0xff) < 100 && (it shr 16 and 0xff) < 100 }
        assertTrue("Se ve algo escrito: $oscuros puntos oscuros", oscuros > 3_000)
    }

    @Test
    fun loCompartidoEsIdenticoYNoSeEscribeEnNingunSitio() {
        val pdf = unPdf()
        val antes = archivos().map { it.path }.toSet()
        val uri = ProveedorPdf.preparar(contexto, "F-2027-0001 Ejemplo.pdf", pdf)
        val leido = contexto.contentResolver.openInputStream(uri)!!.use { it.readBytes() }
        assertArrayEquals(pdf, leido)
        contexto.contentResolver.query(uri, null, null, null, null)!!.use {
            it.moveToFirst()
            assertEquals("F-2027-0001 Ejemplo.pdf", it.getString(it.getColumnIndexOrThrow(OpenableColumns.DISPLAY_NAME)))
            assertEquals(pdf.size.toLong(), it.getLong(it.getColumnIndexOrThrow(OpenableColumns.SIZE)))
        }
        assertEquals("application/pdf", contexto.contentResolver.getType(uri))
        for (a in archivos()) assertFalse("Hay un PDF en claro en ${a.path}", a.path !in antes && a.readBytes().take(5) == "%PDF-".encodeToByteArray().toList())
        assertThrows(SecurityException::class.java) { contexto.contentResolver.openOutputStream(uri) }
        assertThrows(FileNotFoundException::class.java) { contexto.contentResolver.openInputStream(Uri.parse("content://${uri.authority}/inventada/x.pdf")) }
        // Solo se recuerdan los tres últimos
        repeat(3) { ProveedorPdf.preparar(contexto, "otro.pdf", pdf) }
        assertThrows(FileNotFoundException::class.java) { contexto.contentResolver.openInputStream(uri) }
    }

    @Test
    fun nadieDeFueraPuedeLeerElProveedorNiHayMasPuertasDeLaCuenta() {
        val paquete = contexto.packageManager.getPackageInfo(contexto.packageName, PackageManager.GET_PROVIDERS or PackageManager.GET_ACTIVITIES or PackageManager.GET_SERVICES or PackageManager.GET_RECEIVERS or PackageManager.GET_PERMISSIONS)
        assertTrue(paquete.providers!!.single { it.name == ProveedorPdf::class.java.name }.run { !exported && grantUriPermissions })
        val abiertas = (paquete.activities.orEmpty().toList() + paquete.services.orEmpty() + paquete.receivers.orEmpty() + paquete.providers.orEmpty()).filter { it.exported }.map { it.name }
        // Las de las bibliotecas de Android piden un permiso que solo tiene el sistema
        val sinPermiso = paquete.activities.orEmpty().filter { it.exported && it.permission == null }.map { it.name } + paquete.services.orEmpty().filter { it.exported && it.permission == null }.map { it.name } +
            paquete.receivers.orEmpty().filter { it.exported && it.permission == null }.map { it.name } + paquete.providers.orEmpty().filter { it.exported && it.readPermission == null }.map { it.name }
        val nuestras = sinPermiso.filter { !it.startsWith("androidx.compose.ui.tooling") && !it.startsWith("androidx.activity") && !it.startsWith("androidx.test") }
        assertEquals("$abiertas", listOf(MainActivity::class.java.name), nuestras)
        val peligrosos = paquete.requestedPermissions.orEmpty().filter { contexto.packageManager.getPermissionInfo(it, 0).protection == PermissionInfo.PROTECTION_DANGEROUS }
        assertEquals("El único permiso que se pide a la persona", listOf(Manifest.permission.CAMERA), peligrosos)
        assertEquals("No se copia a la nube de Google", 0, paquete.applicationInfo!!.flags and ApplicationInfo.FLAG_ALLOW_BACKUP)
    }

    @Test
    fun elAlmacenFuncionaIgualEnLosArchivosDeAndroid() {
        val a = Almacen(File(contexto.cacheDir, "almacen-de-prueba"))
        fun versiones() = a.paquetes("resumen").map { it.version }
        repeat(3) { a.guardarPaquete("resumen", it + 1, ByteArray(1_000)) }
        a.anadirOrden("00000000-0000-0000-0000-000000000001", ByteArray(5), Reloj.SISTEMA.ahora())
        assertEquals(listOf(3, 2, 1), versiones())
        a.conservar("resumen", Vigente(3, Reloj.SISTEMA.ahora(), setOf(a.paquetes("resumen").first().archivo)))
        assertEquals(listOf(3), versiones())
        assertEquals(1, a.ordenes().size)
        a.borrarTodo()
        assertTrue(a.ordenes().isEmpty())
    }

    private companion object {
        const val PIN = "1357"
    }

    private fun assertEquals(mensaje: String, esperado: Int, real: Int, margen: Int) = assertTrue("$mensaje: $real en vez de $esperado", abs(esperado - real) <= margen)

}

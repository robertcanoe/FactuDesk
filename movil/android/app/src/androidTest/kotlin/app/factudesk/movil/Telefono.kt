package app.factudesk.movil

import android.app.KeyguardManager
import android.content.Context
import android.content.Intent
import android.graphics.Bitmap
import android.os.Build
import androidx.core.content.getSystemService
import androidx.test.core.app.ApplicationProvider
import androidx.test.platform.app.InstrumentationRegistry
import androidx.test.uiautomator.By
import androidx.test.uiautomator.BySelector
import androidx.test.uiautomator.Direction
import androidx.test.uiautomator.UiDevice
import androidx.test.uiautomator.UiObject2
import androidx.test.uiautomator.Until
import java.io.File
import java.util.regex.Pattern
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.rules.TestWatcher
import org.junit.runner.Description

/** El teléfono, manejado desde fuera de la app: como quien lo tiene en la mano. */
object Telefono {
    const val PIN = "1357"
    private const val ESPERA = 20_000L
    val dispositivo: UiDevice = UiDevice.getInstance(InstrumentationRegistry.getInstrumentation())
    val contexto: Context get() = ApplicationProvider.getApplicationContext()

    fun ponerPin() {
        orden("locksettings set-pin $PIN")
        assertTrue("El teléfono tiene que tener PIN", contexto.getSystemService<KeyguardManager>()!!.isDeviceSecure)
    }

    fun quitarPin() {
        orden("locksettings clear --old $PIN")
    }

    fun orden(o: String): String = dispositivo.executeShellCommand(o)

    /** La abre de cero, como desde el icono. */
    fun abrirApp() {
        val intent = contexto.packageManager.getLaunchIntentForPackage(contexto.packageName)!!.addFlags(Intent.FLAG_ACTIVITY_CLEAR_TASK or Intent.FLAG_ACTIVITY_NEW_TASK)
        contexto.startActivity(intent)
        assertTrue("No se ha abierto", dispositivo.wait(Until.hasObject(By.pkg(contexto.packageName).depth(0)), ESPERA))
    }

    private fun texto(t: String): BySelector = By.text(Pattern.compile("(?s)\\Q$t\\E.*"))

    fun esperar(t: String): UiObject2 = dispositivo.wait(Until.findObject(texto(t)), ESPERA) ?: throw AssertionError("No aparece «$t»")

    fun hay(t: String) = dispositivo.hasObject(texto(t))

    /** Busca un texto bajando por la pantalla si hace falta, y lo toca. */
    fun tocar(t: String) {
        repeat(6) {
            dispositivo.wait(Until.findObject(texto(t)), if (it == 0) 5_000 else 1_000)?.let { o ->
                o.click()
                dispositivo.waitForIdle()
                return
            }
            dispositivo.findObject(By.scrollable(true))?.scroll(Direction.DOWN, 0.7f)
        }
        throw AssertionError("No aparece «$t» para tocarlo")
    }

    fun tocarIcono(descripcion: String) {
        (dispositivo.wait(Until.findObject(By.desc(descripcion)), ESPERA) ?: throw AssertionError("No aparece el botón «$descripcion»")).click()
        dispositivo.waitForIdle()
    }

    /** Contesta con el PIN a la pregunta de Android. */
    fun identificarse() {
        val campo = dispositivo.wait(Until.findObject(By.clazz("android.widget.EditText").pkg(Pattern.compile("com\\.android\\.(systemui|settings)"))), ESPERA)
        if (campo != null) campo.text = PIN else orden("input text $PIN")
        dispositivo.pressEnter()
        dispositivo.waitForIdle()
    }

    /** Todo lo que se puede leer en la pantalla. */
    fun loQueSeVe(): String = java.io.ByteArrayOutputStream().also { dispositivo.dumpWindowHierarchy(it) }.toString("UTF-8")

    fun foto(nombre: String) {
        val carpeta = File(contexto.externalCacheDir, "fotos").apply { mkdirs() }
        InstrumentationRegistry.getInstrumentation().uiAutomation.takeScreenshot()?.let { b -> File(carpeta, "$nombre-api${Build.VERSION.SDK_INT}.png").outputStream().use { b.compress(Bitmap.CompressFormat.PNG, 90, it) } }
    }

    /** Los archivos de la app, para buscar en ellos lo que no debería estar. */
    fun archivos(): List<File> = listOfNotNull(contexto.dataDir, contexto.externalCacheDir?.parentFile).flatMap { it.walk() }.filter { it.isFile && "fotos" !in it.path }

    fun borrarDatos() {
        // Lo que haría «Borrar los datos» de Android, sin matar la prueba, que vive en el mismo proceso
        contexto.noBackupFilesDir.listFiles().orEmpty().filter { it.name in setOf("datos", "ejemplo") }.forEach { it.deleteRecursively() }
        contexto.getSharedPreferences("ajustes", Context.MODE_PRIVATE).edit().clear().commit().also { assertEquals(true, it) }
    }
}

/** Si algo falla, una foto de lo que se veía. */
class FotoDelFallo : TestWatcher() {
    override fun failed(e: Throwable, description: Description) = Telefono.foto("fallo-${description.methodName.take(60)}")
}

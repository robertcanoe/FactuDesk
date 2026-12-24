package app.factudesk.movil

import androidx.test.ext.junit.runners.AndroidJUnit4
import org.junit.After
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/** La app instalada, de verdad, usada con los datos de ejemplo desde el icono. */
@RunWith(AndroidJUnit4::class)
class RecorridoTest {
    @get:Rule
    val foto = FotoDelFallo()

    @Before
    fun deCero() = Telefono.borrarDatos()

    @After
    fun dejarLimpio() = Telefono.borrarDatos()

    @Test
    fun usarlaConLosDatosDeEjemplo() {
        Telefono.abrirApp()
        Telefono.esperar("FactuDesk en tu móvil")
        Telefono.foto("1-bienvenida")
        Telefono.tocar("Probar con datos de ejemplo")
        Telefono.esperar("Pendiente de cobro")
        Telefono.esperar("Datos de ejemplo: nada de esto es real")
        Telefono.foto("2-inicio")

        Telefono.tocar("Facturas")
        Telefono.tocar("Estudio Norte SL")
        Telefono.tocar("Ver PDF")
        Telefono.dispositivo.wait(androidx.test.uiautomator.Until.findObject(androidx.test.uiautomator.By.descStartsWith("F-2027-0011")), 20_000) ?: throw AssertionError("No se ve el PDF")
        Telefono.foto("3-pdf")
        Telefono.tocarIcono("Volver")

        Telefono.tocar("Cobrada: ")
        Telefono.foto("4-confirmar")
        Telefono.tocar("Apuntar cobro")
        Telefono.esperar("Apuntado. ")
        // El ordenador de ejemplo lo recoge a los pocos segundos
        Telefono.esperar("Apuntado desde el móvil")
        Telefono.foto("5-cobrada")
    }

    @Test
    fun compartirAbreElMenuDeAndroid() {
        Telefono.abrirApp()
        Telefono.tocar("Probar con datos de ejemplo")
        Telefono.tocar("Facturas")
        Telefono.tocar("Estudio Norte SL")
        Telefono.tocar("Compartir")
        val menu = java.util.regex.Pattern.compile("com\\.android\\.intentresolver|android|com\\.google\\.android\\.intentresolver")
        assertTrue("No se ha abierto el menú de compartir", Telefono.dispositivo.wait(androidx.test.uiautomator.Until.hasObject(androidx.test.uiautomator.By.pkg(menu)), 20_000))
        Telefono.foto("6-compartir")
        Telefono.dispositivo.pressBack()
    }

    @Test
    fun loApuntadoSigueAhiAlCerrarYVolverAAbrir() {
        Telefono.abrirApp()
        Telefono.tocar("Probar con datos de ejemplo")
        Telefono.tocar("Facturas")
        Telefono.tocar("Hotel Mar SA")
        Telefono.tocar("Cobro parcial")
        Telefono.dispositivo.wait(androidx.test.uiautomator.Until.findObject(androidx.test.uiautomator.By.clazz("android.widget.EditText")), 10_000).text = "56,48"
        Telefono.esperar("Quedarán pendientes 800,00")
        Telefono.dispositivo.pressBack() // Quita el teclado
        Telefono.tocar("Apuntar cobro")
        Telefono.esperar("Apuntado. ")
        Telefono.abrirApp() // Una ventana nueva, como al volver al cabo de un rato
        Telefono.esperar("Pendiente de cobro")
        Telefono.tocar("Facturas")
        Telefono.esperar("800,00")
        assertFalse(Telefono.hay("856,48"))
    }

    @Test
    fun conElTelefonoTumbadoYLetraGrandeTambienSeUsa() {
        try {
            Telefono.orden("settings put system font_scale 1.6")
            Telefono.abrirApp()
            Telefono.tocar("Probar con datos de ejemplo")
            Telefono.esperar("Pendiente de cobro")
            Telefono.dispositivo.setOrientationLeft()
            Telefono.esperar("Pendiente de cobro") // No se ha perdido nada al girarlo
            Telefono.foto("7-tumbado")
        } finally {
            Telefono.dispositivo.setOrientationNatural()
            Telefono.dispositivo.unfreezeRotation()
            Telefono.orden("settings put system font_scale 1.0")
        }
    }
}

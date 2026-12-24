package app.factudesk.movil

import androidx.test.ext.junit.runners.AndroidJUnit4
import androidx.test.platform.app.InstrumentationRegistry
import androidx.test.uiautomator.By
import androidx.test.uiautomator.Until
import org.junit.After
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Assume.assumeNotNull
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith

/**
 * La cadena entera con la app instalada: los datos los ha creado FactuDesk 1.0, los ha publicado el Enlace y están en el servidor. La lanza
 * movil/punta-a-punta.sh, que le pasa el código de conexión.
 */
@RunWith(AndroidJUnit4::class)
class PuntaAPuntaTest {
    @get:Rule
    val foto = FotoDelFallo()

    private val codigo: String? = InstrumentationRegistry.getArguments().getString("codigo")

    @Before
    fun preparar() {
        assumeNotNull("Solo dentro de punta-a-punta.sh", codigo)
        Telefono.borrarDatos()
        Telefono.ponerPin()
    }

    @After
    fun dejarLimpio() {
        if (codigo != null) Telefono.quitarPin()
    }

    @Test
    fun conectarVerCobrarYQueLlegue() {
        Telefono.abrirApp()
        Telefono.tocar("Conectar con el ordenador")
        Telefono.tocar("Pegar el código")
        Telefono.dispositivo.wait(Until.findObject(By.clazz("android.widget.EditText")), 10_000).text = codigo!!
        Telefono.dispositivo.pressBack()
        Telefono.tocar("Conectar")
        Telefono.identificarse()
        Telefono.esperar("Pendiente de cobro")
        assertFalse(Telefono.hay("Datos de ejemplo"))
        // Las cifras de docs/TEST_CASES.md §2, que se calcularon a mano
        Telefono.esperar("1.193,00")
        Telefono.foto("8-conectada")
        Telefono.tocar("Facturas")
        Telefono.tocar("Hotel Mar SA")
        Telefono.esperar("F-2027-0008")
        Telefono.tocar("Cobro parcial")
        Telefono.dispositivo.wait(Until.findObject(By.clazz("android.widget.EditText")), 10_000).text = "100"
        Telefono.esperar("Quedarán pendientes 430,00")
        Telefono.dispositivo.pressBack()
        Telefono.tocar("Apuntar cobro")
        Telefono.esperar("Apuntado. Llegará al ordenador cuando se encienda")

        // En el teléfono no queda nada que se pueda leer
        for (a in Telefono.archivos()) {
            val t = a.readBytes().toString(Charsets.ISO_8859_1)
            for (no in listOf("Hotel Mar", "B12345674", "F-2027-0008", "%PDF-", "10.0.2.2")) assertFalse("«$no» en ${a.path}", t.contains(no))
        }

        // Al volver a abrirla pide el PIN, y hasta entonces no enseña nada
        val sesion = (Telefono.contexto as FactuDeskApp).contenedor.sesion
        InstrumentationRegistry.getInstrumentation().runOnMainSync { sesion.bloquear() }
        Telefono.esperar("Abrir FactuDesk")
        assertFalse(Telefono.loQueSeVe().contains("Hotel Mar"))
        Telefono.identificarse()
        Telefono.esperar("F-2027-0008")
        assertTrue(Telefono.hay("430,00") || Telefono.hay("Pendiente"))
    }
}

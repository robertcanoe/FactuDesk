package app.factudesk.movil

import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performTextInput
import app.factudesk.movil.datos.ejemplo.OrdenadorDeEjemplo
import org.junit.Rule
import org.junit.Test
import org.junit.rules.RuleChain
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.RuntimeEnvironment
import org.robolectric.annotation.Config

/** Recorre la app como lo haría una persona y guarda una imagen de cada pantalla: así se ve de un vistazo si algo se ha descolocado. */
@RunWith(RobolectricTestRunner::class)
class CapturasTest {
    private val app = regla()

    @get:Rule
    val reglas: RuleChain = reglas(app)

    private fun recorrer(donde: String) {
        app.abrir(Piezas())
        app.capturar("$donde/01-bienvenida")
        app.tocar("Probar con datos de ejemplo")
        app.esperar("Pendiente de cobro")
        app.capturar("$donde/02-inicio")
        app.tocar("Estadísticas")
        app.capturar("$donde/03-estadisticas")
        app.tocar("IVA y retenciones por trimestre")
        app.capturar("$donde/04-estadisticas-meses")
        app.tocarIcono("Volver")
        app.tocarIcono("Ajustes")
        app.capturar("$donde/05-ajustes")
        app.tocarIcono("Volver")
        app.tocar("Presupuestos")
        app.capturar("$donde/06-presupuestos")
        app.tocar("Folletos de otoño", parte = true)
        app.capturar("$donde/07-presupuesto")
        app.tocarIcono("Volver")
        app.tocar("Clientes")
        app.capturar("$donde/08-clientes")
        app.tocar("Academia Punto y Coma SL")
        app.capturar("$donde/09-cliente")
        app.tocarIcono("Volver")
        app.tocar("Facturas")
        app.capturar("$donde/10-facturas")
        app.tocar("Academia Punto y Coma SL")
        app.capturar("$donde/11-factura")
        app.tocar("Cobrada: 517,60", parte = true)
        app.capturar("$donde/12-confirmar-cobro", conTexto = "Cobrar 517,60")
        app.atras()
        app.tocar("Cobro parcial")
        app.onNodeWithText("¿Cuánto te han pagado?").performTextInput("200")
        app.capturar("$donde/13-cobro-parcial")
        app.tocar("Apuntar cobro")
        app.capturar("$donde/14-factura-con-cobro")
        app.tocarIcono("Volver")
        app.tocar("Marta Gil Pérez")
        app.tocar("Cobrada: ", parte = true)
        app.tocar("Apuntar cobro")
        app.tocarIcono("Volver")
        app.tocar("Inicio")
        app.esperar("El ordenador tiene una duda con un cobro")
        app.capturar("$donde/15-inicio-con-duda")
        app.tocar("El ordenador tiene una duda con un cobro")
        app.capturar("$donde/16-cobros-del-movil")
        check(OrdenadorDeEjemplo.LA_QUE_YA_ESTABA_COBRADA == "F-2027-0016")
    }

    @Test
    fun claro() = recorrer("claro")

    @Test
    @Config(qualifiers = "+night")
    fun oscuro() = recorrer("oscuro")

    @Test
    fun letraAlDoble() {
        RuntimeEnvironment.setFontScale(2f)
        recorrer("letra-200")
    }

    /** Un Galaxy S23 con el «Zoom de pantalla» y el tamaño de fuente al máximo. */
    @Test
    @Config(qualifiers = "es-w320dp-h693dp-xhdpi")
    fun zoomYLetraAlMaximo() {
        RuntimeEnvironment.setFontScale(2f)
        recorrer("zoom-y-letra")
    }

    @Test
    @Config(qualifiers = "es-w320dp-h568dp-xhdpi")
    fun movilPequeno() = recorrer("pequeno")

    @Test
    @Config(qualifiers = "es-w411dp-h891dp-xhdpi")
    fun movilGrande() = recorrer("grande")

    @Test
    @Config(qualifiers = "es-w891dp-h411dp-land-xhdpi")
    fun tumbado() = recorrer("tumbado")
}

package app.factudesk.movil

import android.view.inputmethod.EditorInfo
import androidx.compose.ui.platform.ViewRootForTest
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.semantics.getOrNull
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.isRoot
import androidx.compose.ui.test.onFirst
import androidx.compose.ui.test.onLast
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performTextClearance
import androidx.compose.ui.test.performTextInput
import app.factudesk.movil.datos.Libro
import app.factudesk.movil.datos.almacen.Almacen
import app.factudesk.movil.datos.ejemplo.OrdenadorDeEjemplo
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.dominio.EstadoApunte
import app.factudesk.movil.dominio.Importe
import app.factudesk.movil.dominio.Orden
import app.factudesk.movil.sesion.EstadoSesion
import java.io.File
import kotlinx.coroutines.MainScope
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.rules.RuleChain
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner

/** Lo que de verdad hace la app: apuntar cobros. Se pulsa y se escribe como lo haría una persona. */
@RunWith(RobolectricTestRunner::class)
class CobrarTest {
    private val app = regla()

    @get:Rule
    val reglas: RuleChain = reglas(app)

    private val piezas = Piezas()

    private val cartera: Cartera get() = (piezas.sesion.estado.value as EstadoSesion.Abierta).cartera!!

    private fun factura(numero: String) = cartera.facturas.single { it.numero == numero }

    private fun irA(cliente: String) {
        app.abrirEjemplo(piezas)
        app.tocar("Facturas")
        app.tocar(cliente)
    }

    @Test
    fun `Marcar como cobrada son dos toques`() {
        irA("Estudio Norte SL")
        app.tocar("Cobrada: ", parte = true)
        app.tocar("Apuntar cobro")
        app.esperar("Apuntado. ", parte = true)
        val f = factura("F-2027-0011")
        assertTrue(f.pendiente.esCero)
        assertEquals(1, cartera.apuntes.size)
        assertEquals("Con la forma de pago de la factura y la fecha de hoy", listOf(1L, piezas.sesion.reloj.hoy()), cartera.apuntes[0].orden.let { listOf(it.formaPago, it.fecha) })
        app.noEsta("Cobrada: ", parte = true)
        app.noEsta("Cobro parcial")
        // Y el ordenador lo recoge solo
        app.hasta { cartera.apuntes[0].estado == EstadoApunte.APUNTADO }
        app.esperar("Apuntado desde el móvil")
    }

    @Test
    fun `Tocar dos veces seguidas no cobra dos veces`() {
        irA("Hotel Mar SA")
        app.tocar("Cobro parcial")
        app.onNodeWithText("¿Cuánto te han pagado?").performTextInput("50")
        val boton = app.onNodeWithText("Apuntar cobro")
        app.mainClock.autoAdvance = false
        boton.performClick()
        runCatching { boton.performClick() }.let { app.mainClock.autoAdvance = true }
        app.esperar("Apuntado. ", parte = true)
        assertEquals(1, cartera.apuntes.size)
    }

    @Test
    fun `Ni al marcarla como cobrada, aunque el telefono entregue los dos toques juntos`() {
        irA("Hotel Mar SA")
        app.tocar("Cobrada: ", parte = true)
        val tocar = accion("Apuntar cobro")
        app.runOnUiThread { assertTrue(tocar() && tocar()) }
        app.esperar("Apuntado. ", parte = true)
        app.sinAviso()
        assertEquals(listOf(Importe(85_648)), cartera.apuntes.map { it.orden.importe })
    }

    @Test
    fun `Pasar un cobro a la factura nueva lo apunta entero y una sola vez, y lo primero es apuntarlo`() {
        app.abrirEjemplo(piezas)
        val (vieja, nueva) = factura("F-2027-0014") to factura("F-2027-0015")
        val hoy = piezas.sesion.reloj.hoy()
        app.enPantalla { piezas.sesion.cobrar(vieja, Importe(100), hoy, 2, "En mano") }
        val duda = cartera.apuntes.single().run { copy(orden = orden.copy(importe = nueva.pendiente + Importe(1))) } // Un céntimo de más: que lo pregunte el ordenador, y no se pierda
        val cobro = duda.orden
        repeat(2) { app.enPantalla { piezas.sesion.pasarA(nueva, duda) } }
        val guardadas = Libro(Almacen(File(piezas.carpeta, "ejemplo/movil")), OrdenadorDeEjemplo.claves(), "movil-de-ejemplo", piezas.sesion.reloj).ordenes()
        assertEquals("Si se corta en medio, el cobro ya está a salvo", listOf("Cobrar", "Cobrar", "Responder"), guardadas.map { it::class.simpleName })
        val pasado = guardadas[1] as Orden.Cobrar
        assertEquals(listOf(nueva.uid, cobro.importe, hoy, 2L, "En mano"), listOf(pasado.factura.uid, pasado.importe, pasado.fecha, pasado.formaPago, pasado.nota))
        assertEquals(cobro.uid to false, (guardadas[2] as Orden.Responder).run { this.cobro to apuntar })
    }

    @Test
    fun `El teclado no aprende lo que se escribe`() {
        app.abrirEjemplo(piezas)
        fun aprende(): Boolean {
            app.waitForIdle()
            val como = EditorInfo()
            app.runOnUiThread { (app.onAllNodes(isRoot()).onLast().fetchSemanticsNode().root as ViewRootForTest).view.onCreateInputConnection(como) }
            assertTrue("Hay un campo escribiéndose", como.inputType != 0)
            return como.imeOptions and EditorInfo.IME_FLAG_NO_PERSONALIZED_LEARNING == 0
        }
        app.tocar("Clientes")
        app.onNode(hasSetTextAction()).performClick()
        assertFalse(aprende())
        app.tocar("Facturas")
        app.tocar("Hotel Mar SA")
        app.tocar("Cobro parcial")
        app.onNodeWithText("Nota (si quieres)").performClick()
        assertFalse(aprende())
    }

    @Test
    fun `Deshacer desde el aviso y desde la factura`() {
        irA("Comunidad Sol 5")
        val debia = factura("F-2027-0014").pendiente
        app.tocar("Cobrada: ", parte = true)
        app.tocar("Apuntar cobro")
        app.esperar("Deshacer")
        app.tocarUltimo("Deshacer") // El del aviso
        app.hasta { factura("F-2027-0014").pendiente == debia }
        app.esperar("Cobrada: ", parte = true)

        app.tocar("Cobrada: ", parte = true)
        app.tocar("Apuntar cobro")
        app.hasta { cartera.apuntes.any { it.estado == EstadoApunte.APUNTADO } }
        app.sinAviso()
        app.tocar("Deshacer") // El de la lista de cobros
        app.hasta { factura("F-2027-0014").pendiente == debia && cartera.porLlegar == 0 }
        app.esperar("Anulado: deshecho desde el móvil")
    }

    @Test
    fun `Un cobro parcial avisa de lo que no cuadra antes de guardarlo`() {
        irA("Hotel Mar SA")
        app.tocar("Cobro parcial")
        app.tocar("Apuntar cobro")
        app.esperar("Escribe el importe.")
        val importe = app.onNodeWithText("¿Cuánto te han pagado?")
        importe.performTextInput("100000")
        app.esperar("Es más de lo que se debe", parte = true)
        app.tocar("Apuntar cobro")
        assertTrue(cartera.apuntes.isEmpty())
        importe.performTextClearance()
        importe.performTextInput("56,48")
        app.esperar("Quedarán pendientes ${Importe(80_000).texto}.")
        importe.performTextClearance()
        importe.performTextInput("856.48")
        app.esperar("Quedará cobrada del todo.")
        importe.performTextClearance()
        importe.performTextInput("56,48")
        app.onAllNodes(hasSetTextAction()).let { it[1].performTextInput("  En la obra  ") }
        app.tocar("Efectivo")
        app.tocar("Apuntar cobro")
        app.esperar("Apuntado. ", parte = true)
        assertEquals(listOf(Importe(5_648), 2L, "En la obra"), cartera.apuntes.single().orden.let { listOf(it.importe, it.formaPago, it.nota) })
    }

    @Test
    fun `Si parece repetido se pregunta, y decir que no lo deja como estaba`() {
        irA("Hotel Mar SA")
        repeat(2) { vez ->
            app.tocar("Cobro parcial")
            app.onNodeWithText("¿Cuánto te han pagado?").performTextInput("100")
            app.tocar("Apuntar cobro")
            if (vez == 0) app.hasta { cartera.apuntes.any { it.estado == EstadoApunte.APUNTADO } }
        }
        app.esperar("¿Este es otro?", parte = true)
        app.tocar("No")
        assertEquals(1, cartera.apuntes.size)
        app.tocar("Apuntar cobro")
        app.tocar("Sí, apuntarlo")
        app.hasta { cartera.apuntes.size == 2 }
        assertEquals(Importe(65_648), factura("F-2027-0015").pendiente)
    }

    @Test
    fun `En efectivo y de mil euros o mas, la ley se dice antes`() {
        irA("Academia Punto y Coma SL") // 1.161,60 en total, aunque solo falten 517,60
        app.tocar("Cobrada: ", parte = true)
        app.tocar("Efectivo")
        app.esperar("La ley no permite pagos en efectivo", parte = true)
        app.tocar("Transferencia")
        app.noEsta("La ley no permite pagos en efectivo", parte = true)
        app.tocar("Efectivo")
        app.tocar("Apuntarlo de todas formas")
        app.hasta { cartera.apuntes.size == 1 }
    }

    @Test
    fun `Si no cabe en el telefono se dice, y no se da por apuntado`() {
        irA("Hotel Mar SA")
        // Donde iría la carpeta de los cobros hay otra cosa: guardar falla, como con el teléfono lleno
        File(piezas.carpeta, "ejemplo/movil/ordenes").writeText("ocupado")
        app.tocar("Cobrada: ", parte = true)
        app.tocar("Apuntar cobro")
        app.esperar("No se ha podido guardar.", parte = true)
        app.noEsta("Apuntado. ", parte = true)
        assertTrue(cartera.apuntes.isEmpty())
        app.sinAviso()
        app.tocar("Cobro parcial")
        app.onNodeWithText("¿Cuánto te han pagado?").performTextInput("10")
        app.tocar("Apuntar cobro")
        app.esperar("No se ha podido guardar.", parte = true)
        // Lo escrito sigue ahí, y al hacer sitio se puede repetir
        File(piezas.carpeta, "ejemplo/movil/ordenes").delete()
        app.sinAviso()
        app.tocar("Apuntar cobro")
        app.hasta { cartera.apuntes.size == 1 }
    }

    @Test
    fun `Una duda del ordenador se contesta en dos toques`() {
        irA("Marta Gil Pérez")
        app.tocar("Cobrada: ", parte = true)
        app.tocar("Apuntar cobro")
        app.hasta { cartera.dudas.size == 1 }
        app.sinAviso()
        app.tocar("El ordenador tiene una duda con un cobro de ", parte = true)
        app.onNodeWithText("Esta factura ya consta cobrada en el ordenador. ¿Es el mismo cobro?").assertIsDisplayed()
        app.tocar("Sí, es el mismo")
        app.hasta { cartera.dudas.isEmpty() && cartera.apuntes.single().estado == EstadoApunte.DESCARTADO }
        app.esperar("Deshecho o descartado")
        assertEquals("Consta un solo cobro", 1, factura("F-2027-0016").cobros.size)
    }

    @Test
    fun `Dos toques al contestar una duda son una respuesta, y dice a que pregunta`() {
        irA("Marta Gil Pérez")
        app.tocar("Cobrada: ", parte = true)
        app.tocar("Apuntar cobro")
        app.hasta { cartera.dudas.size == 1 }
        val pregunta = cartera.dudas.single().pregunta
        app.sinAviso()
        app.tocar("El ordenador tiene una duda con un cobro de ", parte = true)
        val tocar = accion("No, me han pagado dos veces")
        app.runOnUiThread { assertTrue(tocar() && tocar()) }
        app.hasta { cartera.apuntes.single().estado == EstadoApunte.APUNTADO }
        // Con dos, la segunda contestaría a la pregunta siguiente, que no ha visto nadie
        val respuesta = Libro(Almacen(File(piezas.carpeta, "ejemplo/movil")), OrdenadorDeEjemplo.claves(), "movil-de-ejemplo", piezas.sesion.reloj).ordenes().filterIsInstance<Orden.Responder>().single()
        assertEquals(listOf(true, pregunta), listOf(respuesta.apuntar, respuesta.pregunta))
    }

    /** Lo que hace un botón, para tocarlo dos veces sin que la pantalla cambie en medio. */
    private fun accion(texto: String): () -> Boolean {
        var boton = app.onAllNodesPorTexto(texto).onLast().fetchSemanticsNode()
        while (boton.config.getOrNull(SemanticsActions.OnClick) == null) boton = boton.parent!!
        return boton.config[SemanticsActions.OnClick].action!!
    }

    @Test
    fun `Y si de verdad pagaron dos veces, tambien`() {
        irA("Marta Gil Pérez")
        app.tocar("Cobrada: ", parte = true)
        app.tocar("Apuntar cobro")
        app.hasta { cartera.dudas.size == 1 }
        app.tocarIcono("Volver")
        app.tocar("Inicio")
        app.tocar("El ordenador tiene una duda con un cobro")
        app.tocar("No, me han pagado dos veces")
        app.hasta { cartera.apuntes.single().estado == EstadoApunte.APUNTADO }
        assertTrue(factura("F-2027-0016").pendiente.esNegativo)
    }

    @Test
    fun `Lo que no se puede cobrar no ofrece cobrarlo`() {
        app.abrirEjemplo(piezas)
        app.tocar("Facturas")
        app.tocar("Todas")
        app.tocar("F-2027-0009", parte = true) // Anulada
        app.esperar("Está anulada", parte = true)
        app.noEsta("Cobro parcial")
        app.tocarIcono("Volver")
        app.tocar("F-2027-0001 ", parte = true) // Cobrada
        app.noEsta("Cobro parcial")
    }

    @Test
    fun `El boton de confirmar se apaga si la factura ha cambiado mientras tanto`() {
        irA("Estudio Norte SL")
        app.tocar("Cobrada: ", parte = true)
        val f = factura("F-2027-0011")
        app.runOnUiThread { MainScope().lanzar { piezas.sesion.cobrar(f, Importe(100), piezas.sesion.reloj.hoy(), 1, null) } }
        app.hasta { cartera.apuntes.size == 1 }
        app.onAllNodesPorTexto("Apuntar cobro").onFirst().assertIsNotEnabled()
    }
}

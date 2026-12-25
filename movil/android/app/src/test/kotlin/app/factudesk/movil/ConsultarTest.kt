package app.factudesk.movil

import android.app.Application
import android.content.Intent
import android.net.Uri
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.semantics.SemanticsNode
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.semantics.getOrNull
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.isRoot
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onFirst
import androidx.compose.ui.test.onLast
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.unit.dp
import androidx.core.content.IntentCompat
import androidx.test.core.app.ApplicationProvider
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.sesion.EstadoSesion
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.rules.RuleChain
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config
import org.robolectric.Shadows

@RunWith(RobolectricTestRunner::class)
class ConsultarTest {
    private val app = regla()

    @get:Rule
    val reglas: RuleChain = reglas(app)

    private val piezas = Piezas()

    private val cartera: Cartera get() = (piezas.sesion.estado.value as EstadoSesion.Abierta).cartera!!

    private fun abierto(): Intent? = Shadows.shadowOf(ApplicationProvider.getApplicationContext<Application>()).nextStartedActivity

    @Test
    fun `Inicio dice de cuando son los datos y lleva a lo que se debe`() {
        app.abrirEjemplo(piezas)
        app.esperar("Datos del ordenador: hoy, 18:40")
        app.esperar(cartera.pendiente.texto)
        app.tocar("2 vencidas: ", parte = true)
        app.esperar("2 facturas")
        app.esperar("Estudio Norte SL")
        app.noEsta("Marta Gil Pérez")
        app.tocar("Inicio")
        app.tocar("Pendiente de cobro")
        app.esperar("6 facturas")
    }

    @Test
    fun `Buscar y filtrar facturas`() {
        app.abrirEjemplo(piezas)
        app.tocar("Facturas")
        app.tocar("Todas")
        val buscador = app.onNode(hasSetTextAction())
        buscador.performTextInput("ayuntamiento")
        app.esperar("2 facturas")
        app.tocar("Todos los años")
        app.tocar("2026")
        app.esperar("1 factura")
        app.tocarIcono("Borrar la búsqueda")
        app.esperar("${cartera.facturas.count { it.fecha.year == 2026 }} facturas")
        buscador.performTextInput("no hay nadie así")
        app.esperar("Ninguna coincide con «no hay nadie así»")
    }

    @Test
    fun `Un cliente, su telefono, su correo y su direccion`() {
        app.abrirEjemplo(piezas)
        app.tocar("Clientes")
        app.tocar("Deben")
        app.tocar("Academia Punto y Coma SL")
        app.tocar("000 000 007")
        assertEquals(Intent.ACTION_DIAL to "tel:000%20000%20007", abierto()!!.let { it.action to it.dataString })
        app.tocar("secretaria@puntoycoma.example")
        assertEquals(Intent.ACTION_SENDTO to "mailto:secretaria%40puntoycoma.example", abierto()!!.let { it.action to it.dataString })
        app.tocar("Av. Ficticia 30", parte = true)
        assertEquals("geo:0,0?q=" + Uri.encode("Av. Ficticia 30, 14001 Córdoba"), abierto()!!.dataString)
        app.tocar("F-2027-0002")
        app.esperar("Cobrada")
    }

    @Test
    fun `El PDF que se ve y el que se comparte son el original, byte a byte`() {
        app.abrirEjemplo(piezas)
        app.tocar("Facturas")
        app.tocar("Estudio Norte SL")
        val original = cartera.facturas.single { it.numero == "F-2027-0011" }.pdf!!
        app.tocar("Ver PDF")
        app.hasta { piezas.dibujante.recibido != null }
        assertEquals(original.suma, suma(piezas.dibujante.recibido!!))
        app.onNodeWithContentDescription("Compartir").performClick()
        app.hasta { Shadows.shadowOf(ApplicationProvider.getApplicationContext<Application>()).peekNextStartedActivity() != null }
        val menu = abierto()!!
        val envio = IntentCompat.getParcelableExtra(menu, Intent.EXTRA_INTENT, Intent::class.java)!!
        assertEquals(listOf(Intent.ACTION_CHOOSER, Intent.ACTION_SEND, "application/pdf"), listOf(menu.action, envio.action, envio.type))
        assertTrue("Permiso solo para quien se elija", envio.flags and Intent.FLAG_GRANT_READ_URI_PERMISSION != 0 && envio.clipData != null)
        val uri = IntentCompat.getParcelableExtra(envio, Intent.EXTRA_STREAM, Uri::class.java)!!
        assertEquals("${ApplicationProvider.getApplicationContext<Application>().packageName}.pdf", uri.authority)
        assertEquals("F-2027-0011 Estudio Norte SL.pdf", uri.lastPathSegment)
    }

    @Test
    fun `Si no consta que acepte facturas electronicas se pregunta antes de compartir`() {
        app.abrirEjemplo(piezas)
        app.tocar("Facturas")
        app.tocar("Comunidad Sol 5")
        app.tocar("Compartir")
        app.esperar("No consta que este cliente acepte", parte = true)
        app.tocar("Cancelar")
        assertEquals(null, abierto())
        app.tocar("Compartir")
        app.tocarUltimo("Compartir")
        app.hasta { Shadows.shadowOf(ApplicationProvider.getApplicationContext<Application>()).peekNextStartedActivity() != null }
        // Un presupuesto no es una factura: no hace falta
        abierto()
        app.tocarIcono("Volver")
        app.tocar("Presupuestos")
        app.tocar("Asociación Vecinal El Ejemplo")
        app.tocar("Compartir")
        app.hasta { Shadows.shadowOf(ApplicationProvider.getApplicationContext<Application>()).peekNextStartedActivity() != null }
    }

    /** Igual que en el ordenador: un particular tiene que aceptarlo de forma expresa (Ley de Consumidores, art. 63.3). */
    @Test
    fun `A un particular no se le comparte la factura sin que haya dicho que si`() {
        app.abrirEjemplo(piezas)
        app.tocar("Facturas")
        app.tocar("Todas")
        app.tocar(cartera.facturas.first { it.clienteNombre == "Marta Gil Pérez" && it.pdf != null && !it.anulada }.numero, parte = true)
        app.tocar("Compartir")
        app.esperar("la ley exige que acepte expresamente", parte = true)
        app.tocar("Cancelar")
        assertEquals(null, abierto())
        app.tocar("Compartir")
        app.tocar("Ha dicho que sí")
        app.hasta { Shadows.shadowOf(ApplicationProvider.getApplicationContext<Application>()).peekNextStartedActivity() != null }
    }

    /** El PDF es el que se guardó al emitirla: no dice que después se anuló. */
    @Test
    fun `Una factura anulada avisa antes de compartirse, tambien desde su PDF`() {
        app.abrirEjemplo(piezas)
        app.tocar("Facturas")
        app.tocar("Todas")
        app.tocar(cartera.facturas.first { it.anulada && it.pdf != null }.numero, parte = true)
        app.tocar("Compartir")
        app.esperar("Esta factura está anulada, y el PDF no lo dice", parte = true)
        app.tocar("Cancelar")
        app.tocar("Ver PDF")
        app.hasta { piezas.dibujante.recibido != null }
        app.onNodeWithContentDescription("Compartir").performClick()
        app.esperar("Esta factura está anulada, y el PDF no lo dice", parte = true)
        assertEquals(null, abierto())
        app.tocarUltimo("Compartir")
        app.hasta { Shadows.shadowOf(ApplicationProvider.getApplicationContext<Application>()).peekNextStartedActivity() != null }
    }

    @Test
    fun `Cada pantalla se puede usar con el dedo y con TalkBack, y ninguna ofrece facturar`() {
        app.abrirEjemplo(piezas)
        val vistas = mutableListOf<String>()
        fun revisar(pantalla: String) {
            app.waitForIdle()
            vistas += pantalla
            for (raiz in app.onAllNodes(isRoot()).fetchSemanticsNodes()) recorrer(raiz) { n ->
                val textos = n.textos()
                if (SemanticsActions.OnClick in n.config) {
                    val (ancho, alto) = with(app.density) { n.touchBoundsInRoot.width.toDp() to n.touchBoundsInRoot.height.toDp() }
                    // Lo que asoma por el borde de una lista mide menos: solo cuenta lo que se ve entero
                    val entero = n.boundsInRoot.let { b -> b.width >= n.size.width - 1 && b.height >= n.size.height - 1 }
                    if (entero && n.config.getOrNull(SemanticsProperties.Role)?.toString() != "Tab") assertTrue("$pantalla: «$textos» mide $ancho × $alto", ancho >= 47.5.dp && alto >= 39.5.dp)
                    assertTrue("$pantalla: algo que se toca y no dice qué es", textos.isNotBlank())
                }
                for (no in FACTURAR) assertTrue("$pantalla ofrece «$textos»", !Regex("(?i)^(${no})").containsMatchIn(textos))
            }
        }
        revisar("Inicio")
        app.tocar("Estadísticas")
        revisar("Estadísticas")
        app.tocarIcono("Volver")
        app.tocarIcono("Ajustes")
        revisar("Ajustes")
        app.tocar("Cobros del móvil")
        revisar("Cobros del móvil")
        app.tocarIcono("Volver")
        app.tocarIcono("Volver")
        for (seccion in listOf("Facturas" to "Hotel Mar SA", "Clientes" to "Hotel Mar SA", "Presupuestos" to "Hotel Mar SA")) {
            app.tocar(seccion.first)
            revisar(seccion.first)
            app.tocar(seccion.second)
            revisar("${seccion.first}: detalle")
            if (seccion.first == "Facturas") {
                app.tocar("Cobro parcial")
                revisar("Cobro parcial")
                app.tocarIcono("Volver")
                app.tocar("Cobrada: ", parte = true)
                revisar("Confirmar cobro")
                app.atras()
            }
            app.tocarIcono("Volver")
        }
        assertEquals(12, vistas.size)
    }

    private fun recorrer(n: SemanticsNode, ver: (SemanticsNode) -> Unit) {
        ver(n)
        n.children.forEach { recorrer(it, ver) }
    }

    private fun SemanticsNode.textos(): String = (config.getOrNull(SemanticsProperties.ContentDescription).orEmpty() + config.getOrNull(SemanticsProperties.Text).orEmpty().map { it.text } + listOfNotNull(config.getOrNull(SemanticsProperties.EditableText)?.text))
        .joinToString(" ").ifBlank { children.joinToString(" ") { it.textos() } }

    @Test
    fun `Quien busca como facturar lee donde se hace`() {
        app.abrirEjemplo(piezas)
        app.tocarIcono("Ajustes")
        app.tocar("¿Cómo hago una factura?")
        app.esperar("En el ordenador, con FactuDesk.", parte = true)
        app.tocar("Privacidad")
        app.esperar("ni quien aloja el servidor puede leerlos", parte = true)
        app.tocar("Licencias", parte = true)
        app.esperar("Lucide", parte = true)
    }

    private companion object {
        val FACTURAR = listOf("Nueva factura", "Emitir", "Anular", "Corregir", "Rectificar", "Editar", "Nuevo cliente", "Nuevo presupuesto", "Convertir en factura")
    }

    @Test
    fun `Los botones del telefono no tapan el final de ninguna pantalla`() {
        app.abrirEjemplo()
        app.conBarrasDelTelefono()
        val limite = with(app.density) { app.onAllNodes(isRoot()).onFirst().fetchSemanticsNode().size.height - 48.dp.roundToPx() }
        fun seVe(texto: String) {
            val n = app.onAllNodesWithText(texto, substring = true).onLast()
            if (n.fetchSemanticsNode().ancestros().any { SemanticsActions.ScrollBy in it.config }) n.performScrollTo()
            app.waitForIdle()
            val abajo = n.fetchSemanticsNode().boundsInRoot.bottom
            assertTrue("«$texto» acaba en $abajo, y los botones empiezan en $limite", abajo <= limite)
        }
        app.tocar("Facturas")
        app.tocar("Academia Punto y Coma SL")
        app.tocar("Cobro parcial")
        app.onNodeWithText("¿Cuánto te han pagado?").performTextInput("10")
        seVe("Apuntar cobro")
        app.tocar("Apuntar cobro")
        seVe("Apuntado. ") // El aviso, que tiene su «Deshacer»
        app.capturar("barras/factura")
        app.sinAviso()
        seVe("Deshacer")
        app.tocarIcono("Volver")
        app.tocar("Presupuestos")
        seVe("Inicio") // La barra de secciones
        app.tocar("Folletos de otoño", parte = true)
        seVe("Total")
        app.tocarIcono("Volver")
        app.tocar("Inicio")
        app.tocarIcono("Ajustes")
        seVe("Licencias")
        app.capturar("barras/ajustes")
        app.tocar("Cobros del móvil")
        seVe("Academia Punto y Coma SL")
        app.tocarIcono("Volver")
        app.tocarIcono("Volver")
        app.tocar("Estadísticas")
        seVe("faltan tus gastos")
    }

    @Test
    @Config(qualifiers = "es-w780dp-h360dp-land-xhdpi")
    fun `Tumbado, ni la camara ni los botones del telefono tapan nada`() {
        app.abrirEjemplo()
        app.conBarrasDelTelefono(tumbado = true)
        var textos = 0
        fun revisar(pantalla: String) {
            app.waitForIdle()
            val raiz = app.onAllNodes(isRoot()).onLast().fetchSemanticsNode()
            val (desde, hasta) = with(app.density) { CAMARA.dp.toPx() to raiz.size.width - BOTONES.dp.toPx() }
            recorrer(raiz) { n ->
                val texto = (n.config.getOrNull(SemanticsProperties.Text)?.joinToString(" ") { it.text } ?: n.config.getOrNull(SemanticsProperties.ContentDescription)?.joinToString(" ")).orEmpty()
                val donde = n.boundsInRoot
                // Lo que queda por debajo de la pantalla no mide nada. La banda del ejemplo va de lado a lado, con el texto en el centro
                if (texto.isNotBlank() && donde.width > 0 && !texto.startsWith("Datos de ejemplo:")) {
                    textos++
                    assertTrue("$pantalla: «$texto» va de ${donde.left} a ${donde.right}, y se ve de $desde a $hasta", donde.left >= desde && donde.right <= hasta)
                }
            }
        }
        revisar("Inicio")
        app.capturar("barras/tumbado-inicio")
        app.tocar("Facturas")
        app.capturar("barras/tumbado-facturas")
        revisar("Facturas")
        app.tocar("Academia Punto y Coma SL")
        revisar("Una factura")
        app.capturar("barras/tumbado-factura")
        app.tocar("Cobro parcial")
        revisar("Cobro parcial")
        app.tocarIcono("Volver")
        app.tocarIcono("Volver")
        app.tocar("Clientes")
        revisar("Clientes")
        app.tocar("Inicio")
        app.tocarIcono("Ajustes")
        revisar("Ajustes")
        assertTrue("$textos textos", textos > 40)
    }
}

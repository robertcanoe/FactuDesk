package app.factudesk.movil

import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleOwner
import androidx.lifecycle.LifecycleRegistry
import app.factudesk.movil.datos.CLAVE_EJEMPLO
import app.factudesk.movil.datos.RelojDePrueba
import app.factudesk.movil.datos.almacen.Almacen
import app.factudesk.movil.datos.ejemplo.OrdenadorDeEjemplo
import app.factudesk.movil.datos.red.Buzon
import app.factudesk.movil.datos.red.FalloBuzon
import app.factudesk.movil.sesion.Aspecto
import app.factudesk.movil.sesion.Bloqueo
import app.factudesk.movil.sesion.Cerrojo
import app.factudesk.movil.sesion.EstadoSesion
import app.factudesk.movil.sesion.Preferencias
import java.io.File
import java.nio.file.Files
import java.util.concurrent.TimeUnit
import kotlinx.coroutines.MainScope
import kotlinx.coroutines.launch
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.shadows.ShadowLooper

/** Cuándo se cierra sola y cuándo se pone al día. */
@RunWith(RobolectricTestRunner::class)
class CerrojoTest {
    private var viajes = 0
    private var agotado = false
    private val servidor = OrdenadorDeEjemplo(Almacen(Files.createTempDirectory("pc").toFile()), "x", RelojDePrueba())
    private val piezas = Piezas(nuevoBuzon = { _, _ ->
        object : Buzon by servidor {
            override suspend fun paquetes() = servidor.paquetes().also { viajes++ }
        }
    })
    private var reloj = 0L
    private val app = object : LifecycleOwner {
        override val lifecycle = LifecycleRegistry(this)
    }

    init {
        // Conectada de antes: con la clave y la credencial en el disco, y los datos cerrados
        val datos = Almacen(File(piezas.carpeta, "datos"))
        datos.guardar("clave", piezas.datos.cerrar(CLAVE_EJEMPLO))
        datos.guardar("conexion", piezas.conexion.cerrar("""{"servidor":"https://buzon.example","id":"yo","secreto":"s"}""".encodeToByteArray()))
    }

    private val yo = Piezas(piezas.carpeta, nuevoBuzon = { _, _ ->
        object : Buzon by servidor {
            override suspend fun paquetes() = servidor.paquetes().also {
                viajes++
                if (agotado) throw FalloBuzon.LimiteDiario()
            }
        }
    })

    private fun pasan(segundos: Long, dormido: Boolean = false) {
        reloj += segundos * 1_000
        if (!dormido) ShadowLooper.idleMainLooper(segundos, TimeUnit.SECONDS)
    }

    private fun abierta() = yo.sesion.estado.value is EstadoSesion.Abierta

    private fun empezar(bloqueo: Bloqueo) {
        yo.ajustes.cambiar(Preferencias(Aspecto.CLARO, bloqueo))
        app.lifecycle.addObserver(Cerrojo(yo.sesion, yo.ajustes) { reloj })
        app.lifecycle.currentState = Lifecycle.State.RESUMED
        MainScope().launch { yo.sesion.abrir() }
        ShadowLooper.idleMainLooper()
        assertTrue(abierta())
    }

    @Test
    fun `Se cierra al cabo del rato elegido, y no antes`() {
        empezar(Bloqueo.UN_MINUTO)
        app.lifecycle.currentState = Lifecycle.State.CREATED
        pasan(50)
        app.lifecycle.currentState = Lifecycle.State.RESUMED
        assertTrue(abierta())
        app.lifecycle.currentState = Lifecycle.State.CREATED
        pasan(61)
        assertEquals("Sin esperar a que se vuelva a abrir", EstadoSesion.Bloqueada, yo.sesion.estado.value)
    }

    @Test
    fun `Con el telefono dormido la cuenta atras se para, pero al volver se cierra igual`() {
        empezar(Bloqueo.CINCO_MINUTOS)
        app.lifecycle.currentState = Lifecycle.State.CREATED
        pasan(3_600, dormido = true)
        assertTrue(abierta())
        app.lifecycle.currentState = Lifecycle.State.RESUMED
        assertEquals(EstadoSesion.Bloqueada, yo.sesion.estado.value)
    }

    @Test
    fun `Nada mas salir es nada mas salir`() {
        empezar(Bloqueo.ENSEGUIDA)
        app.lifecycle.currentState = Lifecycle.State.CREATED
        pasan(0)
        assertEquals(EstadoSesion.Bloqueada, yo.sesion.estado.value)
    }

    @Test
    fun `Mientras se mira se pone al dia sola, y al salir deja de hacerlo`() {
        empezar(Bloqueo.CINCO_MINUTOS)
        val antes = viajes
        pasan(125)
        assertEquals(antes + 2, viajes)
        app.lifecycle.currentState = Lifecycle.State.CREATED
        pasan(200)
        assertEquals(antes + 2, viajes)
    }

    @Test
    fun `Si el servidor ha gastado lo de hoy no se le insiste, salvo que lo pida el usuario`() {
        empezar(Bloqueo.CINCO_MINUTOS)
        agotado = true
        val antes = viajes
        pasan(600)
        assertEquals("Con la primera respuesta basta", antes + 1, viajes)
        MainScope().launch { yo.sesion.sincronizar() }
        ShadowLooper.idleMainLooper()
        assertEquals(antes + 2, viajes)
    }
}

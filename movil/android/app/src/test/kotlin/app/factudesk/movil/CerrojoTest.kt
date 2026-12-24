package app.factudesk.movil

import android.app.Application
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleOwner
import androidx.lifecycle.LifecycleRegistry
import androidx.test.core.app.ApplicationProvider
import androidx.work.Configuration
import androidx.work.NetworkType
import androidx.work.WorkManager
import app.factudesk.movil.datos.RelojDePrueba
import app.factudesk.movil.datos.almacen.Almacen
import app.factudesk.movil.datos.ejemplo.OrdenadorDeEjemplo
import app.factudesk.movil.datos.red.Buzon
import app.factudesk.movil.datos.red.Codigos
import app.factudesk.movil.datos.red.FalloBuzon
import app.factudesk.movil.dominio.Importe
import app.factudesk.movil.seguridad.HayQueIdentificarseException
import app.factudesk.movil.sesion.Aspecto
import app.factudesk.movil.sesion.Bloqueo
import app.factudesk.movil.sesion.Cerrojo
import app.factudesk.movil.sesion.EstadoSesion
import app.factudesk.movil.sesion.Preferencias
import app.factudesk.movil.sesion.SegundoPlanoDeAndroid
import java.io.IOException
import java.nio.file.Files
import java.util.concurrent.TimeUnit
import kotlin.coroutines.CoroutineContext
import kotlinx.coroutines.CoroutineDispatcher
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
    private var reloj = 0L
    private val app = object : LifecycleOwner {
        override val lifecycle = LifecycleRegistry(this)
    }

    private val carpeta = Files.createTempDirectory("app").toFile().also { conectadaDeAntes(it) }

    private val yo = Piezas(carpeta, nuevoBuzon = { _, _ ->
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
        app.lifecycle.addObserver(Cerrojo(yo.sesion, yo.ajustes, yo.identificador) { reloj })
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
    fun `Volver a tiempo para la cuenta atras`() {
        empezar(Bloqueo.UN_MINUTO)
        app.lifecycle.currentState = Lifecycle.State.CREATED
        pasan(40)
        app.lifecycle.currentState = Lifecycle.State.RESUMED
        pasan(40)
        assertTrue(abierta())
    }

    @Test
    fun `Poner el PIN en una pantalla de Android no es salir`() {
        empezar(Bloqueo.ENSEGUIDA)
        yo.identificador.preguntando = true
        app.lifecycle.currentState = Lifecycle.State.CREATED
        pasan(20)
        assertTrue(abierta())
        yo.identificador.ultimaVez = reloj
        yo.identificador.preguntando = false
        app.lifecycle.currentState = Lifecycle.State.RESUMED
        assertTrue(abierta())
        // Pero si se va sin contestar, se cierra
        yo.identificador.preguntando = true
        app.lifecycle.currentState = Lifecycle.State.CREATED
        pasan(20)
        yo.identificador.preguntando = false
        pasan(2)
        assertEquals(EstadoSesion.Bloqueada, yo.sesion.estado.value)
    }

    @Test
    fun `Bloqueada no queda nada abierto, ni se puede cobrar`() {
        empezar(Bloqueo.CINCO_MINUTOS)
        val f = (yo.sesion.estado.value as EstadoSesion.Abierta).cartera!!.facturas.first { it.pdf != null }
        yo.sesion.bloquear()
        var fallos = 0
        MainScope().launch {
            if (yo.sesion.pdf(f.pdf!!).isFailure) fallos++
            try {
                yo.sesion.cobrar(f, Importe(100), yo.sesion.reloj.hoy(), 1, null)
            } catch (_: IOException) {
                fallos++
            }
            yo.datos.identificado = false
            try {
                yo.sesion.abrir()
            } catch (_: HayQueIdentificarseException) {
                fallos++
            }
        }
        ShadowLooper.idleMainLooper()
        assertEquals(3, fallos)
        assertEquals(EstadoSesion.Bloqueada, yo.sesion.estado.value)
        assertEquals(0, yo.sesion.sinEnviar())
    }

    @Test
    fun `Se bloquee cuando se bloquee, se queda bloqueada`() {
        var veces = 0
        for (paso in 1..60) {
            val cola = ArrayDeque<Runnable>()
            val p = Piezas(carpeta, fondo = object : CoroutineDispatcher() {
                override fun dispatch(context: CoroutineContext, block: Runnable) {
                    cola += block
                }
            }, nuevoBuzon = { _, _ -> servidor })
            fun avanzar(pasos: Int) = repeat(pasos) {
                ShadowLooper.idleMainLooper()
                cola.removeFirstOrNull()?.run()
            }
            MainScope().launch { p.sesion.abrir() }
            avanzar(paso)
            if (p.sesion.estado.value !is EstadoSesion.Abierta) continue
            veces++
            p.sesion.bloquear()
            avanzar(60)
            assertEquals("Al paso $paso", EstadoSesion.Bloqueada, p.sesion.estado.value)
        }
        assertTrue("$veces", veces > 5)
    }

    @Test
    fun `Lo que no sale en segundo plano se vuelve a intentar, y lo que no tiene arreglo no`() {
        val casos = listOf(
            FalloBuzon.SinConexion(IOException()) to true, FalloBuzon.MasTarde("HTTP 503") to true, FalloBuzon.LimiteDiario() to true, FalloBuzon.NoEsElBuzon("un wifi de hotel") to true,
            FalloBuzon.Rechazo(Codigos.CREDENCIAL_NO_VALIDA, "") to false, null to false,
        )
        for ((fallo, otraVez) in casos) {
            val p = Piezas(carpeta, nuevoBuzon = { _, _ ->
                object : Buzon by servidor {
                    override suspend fun paquetes() = if (fallo != null) throw fallo else servidor.paquetes()
                }
            })
            var repetir: Boolean? = null
            MainScope().launch { repetir = p.sesion.enviarEnSegundoPlano() }
            ShadowLooper.idleMainLooper()
            assertEquals("$fallo", otraVez, repetir)
        }
    }

    @Test
    fun `Android lo despierta cada tres horas y al volver la red, y deja de hacerlo al parar`() {
        val contexto = ApplicationProvider.getApplicationContext<Application>()
        if (!WorkManager.isInitialized()) WorkManager.initialize(contexto, Configuration.Builder().build()) // En un teléfono lo hace Android al abrir la app
        fun trabajos(nombre: String) = WorkManager.getInstance(contexto).getWorkInfosForUniqueWork(nombre).get().filter { !it.state.isFinished }
        val s = SegundoPlanoDeAndroid(contexto)
        repeat(2) { // Pedirlo otra vez no lo duplica
            s.cadaRato()
            s.enviar()
        }
        assertEquals(TimeUnit.HOURS.toMillis(3), trabajos(SegundoPlanoDeAndroid.CADA_RATO).single().periodicityInfo!!.repeatIntervalMillis)
        for (n in listOf(SegundoPlanoDeAndroid.CADA_RATO, SegundoPlanoDeAndroid.ENVIAR)) assertEquals(n, NetworkType.CONNECTED, trabajos(n).single().constraints.requiredNetworkType)
        s.parar()
        assertTrue(trabajos(SegundoPlanoDeAndroid.CADA_RATO).isEmpty() && trabajos(SegundoPlanoDeAndroid.ENVIAR).isEmpty())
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

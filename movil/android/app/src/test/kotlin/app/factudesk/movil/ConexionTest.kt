package app.factudesk.movil

import android.content.ClipData
import android.content.ClipboardManager
import android.view.View
import androidx.compose.ui.semantics.SemanticsNode
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.semantics.getOrNull
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.isRoot
import androidx.compose.ui.test.performImeAction
import androidx.compose.ui.test.performTextInput
import androidx.core.content.getSystemService
import app.factudesk.movil.datos.CLAVE_EJEMPLO
import app.factudesk.movil.datos.RelojDePrueba
import app.factudesk.movil.datos.ServidorDePrueba
import app.factudesk.movil.datos.Viaje
import app.factudesk.movil.datos.almacen.Almacen
import app.factudesk.movil.datos.cifrado.Claves
import app.factudesk.movil.datos.cifrado.CodigoConexion
import app.factudesk.movil.datos.ejemplo.OrdenadorDeEjemplo
import app.factudesk.movil.datos.red.Buzon
import app.factudesk.movil.datos.red.BuzonHttp
import app.factudesk.movil.datos.red.Codigos
import app.factudesk.movil.datos.red.FalloBuzon
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.dominio.Importe
import app.factudesk.movil.dominio.Orden
import app.factudesk.movil.seguridad.Identificacion
import app.factudesk.movil.sesion.Aspecto
import app.factudesk.movil.sesion.Aviso
import app.factudesk.movil.sesion.Bloqueo
import app.factudesk.movil.sesion.EstadoSesion
import java.io.File
import java.io.IOException
import java.nio.file.Files
import java.util.Base64
import kotlinx.coroutines.MainScope
import kotlinx.coroutines.runBlocking
import org.junit.AfterClass
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.BeforeClass
import org.junit.Rule
import org.junit.Test
import org.junit.rules.RuleChain
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner

/** La app conectada de verdad: se escribe el código en la pantalla y habla con el servidor en marcha. */
@RunWith(RobolectricTestRunner::class)
class ConexionTest {
    private val app = regla()

    @get:Rule
    val reglas: RuleChain = reglas(app)

    private val clave = ByteArray(32) { (it * 7).toByte() }
    private val piezas = Piezas()

    private val cartera: Cartera get() = (piezas.sesion.estado.value as EstadoSesion.Abierta).cartera!!

    @Before
    fun publicar() {
        servidor.activar()
        runBlocking { servidor.publicar(OrdenadorDeEjemplo(Almacen(Files.createTempDirectory("pc").toFile()), "x", RelojDePrueba())) }
    }

    private fun texto(c: CodigoConexion) = "FACTUDESK1;${c.servidor};${c.codigo};${Base64.getUrlEncoder().withoutPadding().encodeToString(c.clave)}"

    private fun conectar(p: Piezas = piezas, con: String = texto(servidor.codigo(CLAVE_EJEMPLO))) {
        app.abrir(p)
        escribirCodigo(con)
    }

    private fun escribirCodigo(codigo: String) {
        app.tocar("Conectar con el ordenador")
        if (app.onAllNodes(hasSetTextAction()).fetchSemanticsNodes().isEmpty()) app.tocar("Pegar el código")
        app.onNode(hasSetTextAction()).performTextInput(codigo)
        app.tocar("Conectar")
    }

    /** Todo lo que se puede leer u oír en la pantalla. */
    private fun loQueSeVe(): String {
        fun de(n: SemanticsNode): String = (n.config.getOrNull(SemanticsProperties.Text).orEmpty().map { it.text } + n.config.getOrNull(SemanticsProperties.ContentDescription).orEmpty() + n.children.map(::de)).joinToString(" ")
        app.waitForIdle()
        return app.onAllNodes(isRoot()).fetchSemanticsNodes().joinToString(" ") { de(it) }
    }

    @Test
    fun `Conectar, ver las facturas, cobrar y que llegue al servidor`() {
        conectar()
        app.esperar("Pendiente de cobro")
        app.noEsta("Datos de ejemplo: nada de esto es real")
        assertEquals(1, piezas.identificador.preguntas)
        assertEquals(listOf("Samsung de prueba"), servidor.nombres(OrdenadorDeEjemplo.claves()))
        app.tocar("Facturas")
        app.tocar("Hotel Mar SA")
        app.tocar("Cobrada: ", parte = true)
        app.tocar("Apuntar cobro")
        app.esperar("Apuntado. Llegará al ordenador cuando se encienda")
        app.hasta { servidor.ordenes(OrdenadorDeEjemplo.claves()).size == 1 }
        assertEquals(Importe(85_648), (servidor.ordenes(OrdenadorDeEjemplo.claves()).single() as Orden.Cobrar).importe)
        assertTrue("También se pide en segundo plano, por si se cierra la app", "enviar" in piezas.segundoPlano.pedidos && "cada rato" in piezas.segundoPlano.pedidos)
        app.sinAviso()
        app.tocarIcono("Volver")
        app.tocar("Inicio")
        app.esperar("1 cobro por llegar al ordenador")
    }

    @Test
    fun `Bloqueada no ensena nada, y se abre al identificarse`() {
        conectar()
        app.esperar("Pendiente de cobro")
        app.tocar("Clientes")
        app.tocar("Hotel Mar SA")
        piezas.identificador.respuesta = Identificacion.Cancelada
        app.runOnUiThread { piezas.sesion.bloquear() }
        app.esperar("FactuDesk está bloqueado")
        for (no in listOf("Hotel", "856,48", "Ana Ejemplo", "F-2027")) assertFalse(no, no in loQueSeVe())
        assertEquals("Lo pregunta él solo, y no insiste si se cancela", 2, piezas.identificador.preguntas)
        piezas.identificador.respuesta = Identificacion.Imposible("Demasiados intentos")
        app.tocar("Desbloquear")
        app.esperar("Demasiados intentos")
        piezas.identificador.respuesta = Identificacion.Correcta
        piezas.datos.identificado = false // A Android no le ha valido esa cara
        app.tocar("Desbloquear")
        app.esperar("Con eso no basta para abrir tus datos", parte = true)
        piezas.datos.identificado = true
        app.tocar("Desbloquear")
        app.esperar("Hotel Mar SA") // Donde estaba
        app.esperar("facturas@hotelmar.example")
    }

    @Test
    fun `Al volver a abrir la app siguen los datos, y sin cobertura tambien`() {
        conectar()
        app.esperar("Pendiente de cobro")
        app.hasta { !(piezas.sesion.estado.value as EstadoSesion.Abierta).red.enCurso }
        val debia = cartera.pendiente
        // Otro proceso con los mismos archivos y un servidor que ya no está
        servidor.close()
        try {
            val otraVez = Piezas(piezas.carpeta)
            app.runOnUiThread { app.activity.setContentView(View(app.activity)) }
            runEnPrincipal { otraVez.sesion.abrir() }
            app.hasta { (otraVez.sesion.estado.value as? EstadoSesion.Abierta)?.red?.ultimo != null }
            val e = otraVez.sesion.estado.value as EstadoSesion.Abierta
            assertEquals(debia, e.cartera!!.pendiente)
            assertEquals(Viaje.SinConexion, e.red.ultimo)
            // Se puede cobrar igual, y queda apuntado para luego
            val f = e.cartera.pendientes().first()
            runEnPrincipal { otraVez.sesion.cobrar(f, f.pendiente, otraVez.sesion.reloj.hoy(), 1, null) }
            app.hasta { (otraVez.sesion.estado.value as EstadoSesion.Abierta).cartera!!.porLlegar == 1 }
        } finally {
            servidor = ServidorDePrueba()
        }
    }

    @Test
    fun `Desconectado desde el ordenador, se borra todo y se dice`() {
        conectar()
        app.esperar("Pendiente de cobro")
        servidor.desconectar(id())
        app.tocarIcono("Poner al día")
        app.esperar("Este móvil ya no está conectado y se han borrado sus datos.")
        assertTrue(File(piezas.carpeta, "datos").walk().none { it.isFile })
        assertTrue("parar" in piezas.segundoPlano.pedidos)
        assertTrue(piezas.datos.perdida && piezas.conexion.perdida)
        // Y se puede volver a conectar
        escribirCodigo(texto(servidor.codigo(CLAVE_EJEMPLO)))
        app.esperar("Pendiente de cobro")
        assertEquals(null, piezas.ajustes.aviso)
    }

    @Test
    fun `Si al desconectarlo quedaba algo sin salir, se dice`() {
        var hayRed = true
        val p = Piezas(nuevoBuzon = { s, c ->
            val deVerdad = BuzonHttp(s, c)
            object : Buzon by deVerdad {
                override suspend fun paquetes() = if (hayRed) deVerdad.paquetes() else throw FalloBuzon.SinConexion(IOException())

                override suspend fun dejarOrden(uid: String, sobre: ByteArray) = if (hayRed) deVerdad.dejarOrden(uid, sobre) else throw FalloBuzon.SinConexion(IOException())
            }
        })
        conectar(p)
        app.esperar("Pendiente de cobro")
        hayRed = false
        val c = (p.sesion.estado.value as EstadoSesion.Abierta).cartera!!
        for (f in c.pendientes().take(2)) runEnPrincipal { p.sesion.cobrar(f, Importe(100), p.sesion.reloj.hoy(), 1, null) }
        servidor.desconectar(id(p))
        hayRed = true
        app.tocarIcono("Poner al día")
        app.esperar("Este móvil ya no está conectado y se han borrado sus datos. Lo último que apuntaste (2 cambios) no había llegado al ordenador", parte = true)
    }

    @Test
    fun `Cuando el servidor gratuito no da mas de si se dice, y el cobro espera guardado`() {
        var agotado = false
        val p = Piezas(nuevoBuzon = { s, c ->
            val deVerdad = BuzonHttp(s, c)
            object : Buzon by deVerdad {
                override suspend fun paquetes() = if (agotado) throw FalloBuzon.LimiteDiario() else deVerdad.paquetes()

                override suspend fun dejarOrden(uid: String, sobre: ByteArray) = if (agotado) throw FalloBuzon.LimiteDiario() else deVerdad.dejarOrden(uid, sobre)
            }
        })
        conectar(p)
        app.esperar("Pendiente de cobro")
        agotado = true
        val f = (p.sesion.estado.value as EstadoSesion.Abierta).cartera!!.pendientes().first()
        runEnPrincipal { p.sesion.cobrar(f, Importe(100), p.sesion.reloj.hoy(), 1, null) }
        app.esperar("El servidor gratuito ha llegado a su límite de hoy. Vuelve solo a las ", parte = true)
        app.esperar("1 cobro por llegar al ordenador")
        assertTrue(servidor.ordenes(OrdenadorDeEjemplo.claves()).isEmpty())
        agotado = false
        app.tocarIcono("Poner al día")
        app.hasta { servidor.ordenes(OrdenadorDeEjemplo.claves()).size == 1 }
    }

    @Test
    fun `Con un ordenador nuevo se conserva lo apuntado y se le envia`() {
        conectar()
        app.esperar("Pendiente de cobro")
        val f = cartera.pendientes().first()
        runEnPrincipal { piezas.sesion.cobrar(f, Importe(1_234), piezas.sesion.reloj.hoy(), 1, null) }
        app.hasta { servidor.ordenes(OrdenadorDeEjemplo.claves()).size == 1 }
        // El anterior se rompió: otro toma su sitio, con otra clave y sin nada publicado todavía
        servidor.activar()
        app.tocarIcono("Poner al día")
        app.esperar(Aviso.Motivo.OTRO_ORDENADOR.texto)
        escribirCodigo(texto(servidor.codigo(clave)))
        app.esperar("Aún no hay datos. Se publican al sincronizar en el ordenador.")
        val llegadas = servidor.ordenes(Claves(clave))
        assertEquals(Importe(1_234), (llegadas.single() as Orden.Cobrar).importe)
    }

    @Test
    fun `Si el servidor no lo reconoce no se borra nada, y se puede volver a conectar`() {
        var loReconoce = false
        val p = Piezas(nuevoBuzon = { s, c ->
            val deVerdad = BuzonHttp(s, c)
            object : Buzon by deVerdad {
                override suspend fun paquetes() = if (loReconoce) deVerdad.paquetes() else throw FalloBuzon.Rechazo(Codigos.CREDENCIAL_NO_VALIDA, "")
            }
        })
        app.abrir(p)
        loReconoce = true
        escribirCodigo(texto(servidor.codigo(CLAVE_EJEMPLO)))
        app.esperar("Pendiente de cobro")
        loReconoce = false
        app.tocarIcono("Poner al día")
        app.tocar("El servidor no reconoce este móvil", parte = true)
        app.esperar("No reconoce este móvil")
        loReconoce = true
        app.tocar("Volver a conectar")
        if (app.onAllNodes(hasSetTextAction()).fetchSemanticsNodes().isEmpty()) app.tocar("Pegar el código")
        app.onNode(hasSetTextAction()).performTextInput(texto(servidor.codigo(CLAVE_EJEMPLO)))
        app.tocar("Conectar")
        app.esperar("Pendiente de cobro") // Y empieza por Inicio, no por Ajustes
        app.noEsta("El servidor no reconoce este móvil", parte = true)
    }

    @Test
    fun `Un codigo que no vale se explica, y no se queda nada a medias`() {
        val codigo = servidor.codigo(CLAVE_EJEMPLO)
        conectar(con = "https://www.ejemplo.example/carta")
        app.esperar("Ese código no es el de FactuDesk", parte = true)
        app.tocarIcono("Volver")
        piezas.identificador.respuesta = Identificacion.Cancelada
        piezas.identificador.tarda = 1_500 // Lo pegado sigue ahí después de la pregunta
        val portapapeles = app.activity.getSystemService<ClipboardManager>()!!
        portapapeles.setPrimaryClip(ClipData.newPlainText("", texto(codigo)))
        escribirCodigo(texto(codigo))
        app.esperar("Para conectar hace falta que confirmes que eres tú", parte = true)
        assertFalse("El código lleva la clave: no puede quedarse en el portapapeles", portapapeles.hasPrimaryClip())
        piezas.identificador.respuesta = Identificacion.Correcta
        app.tocar("Conectar") // Cancelar no había gastado el código
        app.esperar("Pendiente de cobro")

        val otro = Piezas()
        val gastado = runEnPrincipal { otro.sesion.conectar(codigo) }
        assertEquals("Este código ya no vale", gastado.mensaje!!.take(22))
        assertTrue(otro.sesion.estado.value is EstadoSesion.SinConectar)
        assertTrue(otro.carpeta.walk().none { it.isFile })
    }

    @Test
    fun `Un codigo copiado de una consola vale aunque venga partido en lineas, y se envia desde el teclado`() {
        app.abrir(piezas)
        app.tocar("Conectar con el ordenador")
        app.tocar("Pegar el código")
        val campo = app.onNode(hasSetTextAction())
        campo.performTextInput(texto(servidor.codigo(CLAVE_EJEMPLO)).chunked(40).joinToString("\r\n", prefix = "  "))
        campo.performImeAction()
        app.esperar("Pendiente de cobro")
    }

    @Test
    fun `Sin bloqueo de pantalla no se conecta`() {
        piezas.identificador.bloqueo = false
        conectar()
        app.esperar("Este móvil no tiene bloqueo de pantalla.", parte = true)
        assertEquals(0, piezas.identificador.preguntas)
    }

    @Test
    fun `Si se quita el bloqueo del telefono la clave se pierde, y se explica`() {
        conectar()
        app.esperar("Pendiente de cobro")
        piezas.identificador.respuesta = Identificacion.Cancelada
        app.runOnUiThread { piezas.sesion.bloquear() }
        app.esperar("FactuDesk está bloqueado")
        piezas.datos.perdida = true
        piezas.identificador.respuesta = Identificacion.Correcta
        app.tocar("Desbloquear")
        app.esperar(Aviso.Motivo.CLAVE_PERDIDA.texto)
    }

    @Test
    fun `Aunque se pierda la clave, lo apuntado sin conexion se entrega`() {
        var hayRed = true
        val p = Piezas(nuevoBuzon = { s, c ->
            val deVerdad = BuzonHttp(s, c)
            object : Buzon by deVerdad {
                override suspend fun dejarOrden(uid: String, sobre: ByteArray) = if (hayRed) deVerdad.dejarOrden(uid, sobre) else throw FalloBuzon.SinConexion(IOException())
            }
        })
        conectar(p)
        app.esperar("Pendiente de cobro")
        hayRed = false
        val f = (p.sesion.estado.value as EstadoSesion.Abierta).cartera!!.pendientes().first()
        runEnPrincipal { p.sesion.cobrar(f, Importe(777), p.sesion.reloj.hoy(), 1, null) }
        p.identificador.respuesta = Identificacion.Cancelada
        app.runOnUiThread { p.sesion.bloquear() }
        app.esperar("FactuDesk está bloqueado")
        hayRed = true
        p.datos.perdida = true
        p.identificador.respuesta = Identificacion.Correcta
        app.tocar("Desbloquear")
        app.esperar(Aviso.Motivo.CLAVE_PERDIDA.texto) // Sin «se ha perdido»: no se ha perdido nada
        assertEquals(Importe(777), (servidor.ordenes(OrdenadorDeEjemplo.claves()).single() as Orden.Cobrar).importe)
    }

    @Test
    fun `Si falla el almacen de claves del telefono no se borra nada`() {
        conectar()
        app.esperar("Pendiente de cobro")
        piezas.identificador.respuesta = Identificacion.Cancelada
        app.runOnUiThread { piezas.sesion.bloquear() }
        app.esperar("FactuDesk está bloqueado")
        piezas.identificador.respuesta = Identificacion.Correcta
        piezas.datos.averiado = true
        app.tocar("Desbloquear")
        app.esperar("El almacén de claves del teléfono no responde.", parte = true)
        piezas.conexion.averiado = true
        assertTrue("Se vuelve a intentar más tarde", runEnPrincipal { piezas.sesion.enviarEnSegundoPlano() })
        piezas.datos.averiado = false
        piezas.conexion.averiado = false
        app.tocar("Desbloquear")
        app.esperar("Pendiente de cobro")
    }

    @Test
    fun `Si no se arregla, se puede empezar de nuevo sin desinstalarla`() {
        conectar()
        app.esperar("Pendiente de cobro")
        piezas.identificador.respuesta = Identificacion.Cancelada
        app.runOnUiThread { piezas.sesion.bloquear() }
        app.esperar("FactuDesk está bloqueado")
        app.noEsta("Borrar los datos de este móvil")
        piezas.identificador.respuesta = Identificacion.Correcta
        piezas.datos.averiado = true
        app.tocar("Desbloquear")
        app.tocar("Borrar los datos de este móvil")
        app.tocar("Borrar")
        app.esperar("Probar con datos de ejemplo")
        assertTrue(piezas.carpeta.walk().none { it.isFile })
        assertTrue("También se ha despedido del servidor", servidor.nombres(OrdenadorDeEjemplo.claves()).isEmpty())
    }

    @Test
    fun `Borrar los datos de este movil lo desconecta tambien del servidor`() {
        conectar()
        app.esperar("Pendiente de cobro")
        app.tocarIcono("Ajustes")
        app.tocar("Al minuto")
        app.tocar("Nada más salir")
        app.tocar("Oscuro")
        assertEquals(Bloqueo.ENSEGUIDA to Aspecto.OSCURO, piezas.ajustes.preferencias.value.let { it.bloqueo to it.aspecto })
        app.tocar("Borrar los datos de este móvil")
        app.esperar("En el ordenador no cambia nada.", parte = true)
        app.tocar("Borrar")
        app.esperar("Probar con datos de ejemplo")
        assertTrue(servidor.nombres(OrdenadorDeEjemplo.claves()).isEmpty())
        assertTrue(piezas.carpeta.walk().none { it.isFile })
    }

    @Test
    fun `Con la app cerrada se envia sin poder leer nada`() {
        conectar()
        app.esperar("Pendiente de cobro")
        val f = cartera.pendientes().first()
        app.runOnUiThread { piezas.sesion.bloquear() }
        piezas.datos.identificado = false
        val otroProceso = Piezas(piezas.carpeta).apply { datos.identificado = false }
        assertFalse("No hay nada que repetir", runEnPrincipal { otroProceso.sesion.enviarEnSegundoPlano() })
        assertTrue(otroProceso.sesion.estado.value is EstadoSesion.Bloqueada)
        assertTrue(f.pendiente.esPositivo)
    }

    private fun id(p: Piezas = piezas): String = String(p.conexion.abrir(File(p.carpeta, "datos/conexion").readBytes())).substringAfter("\"id\":\"").substringBefore('"')

    private fun <T> runEnPrincipal(que: suspend () -> T): T {
        var hecho: Result<T>? = null
        MainScope().lanzar { hecho = runCatching { que() } }
        app.hasta { hecho != null }
        return hecho!!.getOrThrow()
    }

    companion object {
        private lateinit var servidor: ServidorDePrueba

        @BeforeClass
        @JvmStatic
        fun arrancar() {
            servidor = ServidorDePrueba()
        }

        @AfterClass
        @JvmStatic
        fun parar() = servidor.close()
    }
}

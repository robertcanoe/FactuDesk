package app.factudesk.movil

import android.content.ClipData
import android.content.ClipboardManager
import android.view.View
import androidx.compose.ui.semantics.SemanticsNode
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.semantics.getOrNull
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.isRoot
import androidx.compose.ui.test.onNodeWithText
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
import app.factudesk.movil.datos.red.PaqueteEnBuzon
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.dominio.Importe
import app.factudesk.movil.dominio.Orden
import app.factudesk.movil.pdf.ProveedorPdf
import app.factudesk.movil.seguridad.Identificacion
import app.factudesk.movil.sesion.Aspecto
import app.factudesk.movil.sesion.Aviso
import app.factudesk.movil.sesion.Bloqueo
import app.factudesk.movil.sesion.Conexion
import app.factudesk.movil.sesion.EstadoSesion
import java.io.File
import java.io.FileNotFoundException
import java.io.IOException
import java.nio.file.Files
import java.util.Base64
import java.util.concurrent.TimeUnit
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.MainScope
import kotlinx.coroutines.awaitCancellation
import kotlinx.coroutines.runBlocking
import org.junit.AfterClass
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.BeforeClass
import org.junit.Rule
import org.junit.Test
import org.junit.rules.RuleChain
import org.junit.runner.RunWith
import org.robolectric.Robolectric
import org.robolectric.RobolectricTestRunner
import org.robolectric.shadows.ShadowLooper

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
            app.enPantalla { otraVez.sesion.abrir() }
            app.hasta { (otraVez.sesion.estado.value as? EstadoSesion.Abierta)?.red?.ultimo != null }
            val e = otraVez.sesion.estado.value as EstadoSesion.Abierta
            assertEquals(debia, e.cartera!!.pendiente)
            assertEquals(Viaje.SinConexion, e.red.ultimo)
            // Se puede cobrar igual, y queda apuntado para luego
            val f = e.cartera.pendientes().first()
            app.enPantalla { otraVez.sesion.cobrar(f, f.pendiente, otraVez.sesion.reloj.hoy(), 1, null) }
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

    private var hayRed = true

    /** Con una red que se puede cortar. */
    private fun conCortes(carpeta: File = Files.createTempDirectory("app").toFile()) = Piezas(carpeta, nuevoBuzon = { s, c ->
        val deVerdad = BuzonHttp(s, c)
        object : Buzon by deVerdad {
            override suspend fun paquetes() = if (hayRed) deVerdad.paquetes() else throw FalloBuzon.SinConexion(IOException())

            override suspend fun dejarOrden(uid: String, sobre: ByteArray) = if (hayRed) deVerdad.dejarOrden(uid, sobre) else throw FalloBuzon.SinConexion(IOException())
        }
    })

    private fun Piezas.cobrar(centimos: Long) = app.enPantalla { sesion.cobrar((sesion.estado.value as EstadoSesion.Abierta).cartera!!.pendientes().first(), Importe(centimos), sesion.reloj.hoy(), 1, null) }

    private fun importesQueLlegan(clave: ByteArray) = servidor.ordenes(Claves(clave)).map { (it as Orden.Cobrar).importe.centimos }

    @Test
    fun `Si al desconectarlo quedaba algo sin salir, se dice, se conserva y se envia al volver a conectar`() {
        val p = conCortes()
        conectar(p)
        app.esperar("Pendiente de cobro")
        hayRed = false
        for (centimos in listOf(100L, 200L)) p.cobrar(centimos)
        servidor.desconectar(id(p))
        hayRed = true
        app.tocarIcono("Poner al día")
        val aviso = "Este móvil ya no está conectado y se han borrado sus datos. Lo último que apuntaste (2 cambios) no había llegado al ordenador. Se guarda aquí, cerrado, y se enviará si vuelves a conectar este móvil."
        app.esperar(aviso)
        assertEquals("De lo descargado no queda nada", listOf("clave", "conexion"), File(p.carpeta, "datos").walk().filter { it.isFile && it.parentFile!!.name != "ordenes" }.map { it.name }.sorted().toList())
        assertEquals("Y al abrir la app otra vez se sigue diciendo", aviso, (Piezas(p.carpeta).sesion.estado.value as EstadoSesion.SinConectar).aviso!!.texto)
        escribirCodigo(texto(servidor.codigo(clave))) // Al desconectar un móvil, el ordenador cambia la clave
        app.esperar("Aún no hay datos. Se publican al sincronizar en el ordenador.")
        app.hasta { servidor.ordenes(Claves(clave)).size == 2 }
        assertEquals(listOf(100L, 200L), importesQueLlegan(clave))
    }

    @Test
    fun `Si se corta al cambiar de ordenador, sea donde sea, el cobro llega al nuevo`() {
        app.abrir(piezas)
        for (donde in listOf("conexion.anterior", "clave.anterior", "clave", "conexion", "ordenes")) for (abreAntes in listOf(true, false)) {
            publicar()
            val carpeta = Files.createTempDirectory("app").toFile()
            val uno = Piezas(carpeta)
            assertEquals(Conexion.HECHA, app.enPantalla { uno.sesion.conectar(servidor.codigo(CLAVE_EJEMPLO)) })
            app.hasta { (uno.sesion.estado.value as EstadoSesion.Abierta).cartera != null }
            uno.cobrar(1_234)
            app.hasta { servidor.ordenes(OrdenadorDeEjemplo.claves()).size == 1 }
            servidor.activar()
            // Ese archivo no se puede escribir. Es como si se apagara el teléfono justo antes: lo anterior ya está, y lo siguiente no llega a hacerse
            val archivo = if (donde == "ordenes") "ordenes/" + File(carpeta, "datos/ordenes").list()!!.single().replace("ENVIADA", "PENDIENTE") else donde
            val estorbo = File(carpeta, "datos/$archivo.tmp").apply { mkdirs() }
            assertEquals(donde, Conexion.SIN_ESPACIO, app.enPantalla { uno.sesion.conectar(servidor.codigo(clave)) })
            estorbo.delete()
            if (abreAntes) app.enPantalla { Piezas(carpeta).sesion.abrir() }
            val otraVez = Piezas(carpeta)
            assertEquals(donde, Conexion.HECHA, app.enPantalla { otraVez.sesion.conectar(servidor.codigo(clave)) })
            app.hasta { servidor.ordenes(Claves(clave)).isNotEmpty() }
            assertEquals("$donde, $abreAntes", listOf(1_234L), importesQueLlegan(clave))
            assertEquals(0, otraVez.ajustes.perdidos)
            assertTrue(File(carpeta, "datos").list()!!.none { "anterior" in it })
        }
    }

    @Test
    fun `Lo que no se puede recuperar al cambiar de ordenador se dice hasta que se entera`() {
        val p = conCortes()
        conectar(p)
        app.esperar("Pendiente de cobro")
        hayRed = false
        p.cobrar(1_234)
        publicar() // Otro ordenador
        hayRed = true
        app.tocarIcono("Poner al día")
        app.esperar(Aviso.Motivo.OTRO_ORDENADOR.texto)
        p.datos.perdida = true // Y entretanto se quitó el bloqueo de pantalla
        escribirCodigo(texto(servidor.codigo(CLAVE_EJEMPLO)))
        app.esperar("1 cambio que apuntaste con el ordenador anterior no se ha podido recuperar", parte = true)
        assertEquals(1, Piezas(p.carpeta).ajustes.perdidos)
        app.tocar("1 cambio que apuntaste con el ordenador anterior no se ha podido recuperar", parte = true)
        app.noEsta("no se ha podido recuperar", parte = true)
        assertEquals(0, p.ajustes.perdidos)
    }

    @Test
    fun `Si se pierde la respuesta al conectar, el mismo codigo sigue valiendo`() {
        Intermediario(servidor.direccion).use { medio ->
            var tragadas = 0
            medio.tragar = { it.requestMethod == "POST" && tragadas++ == 0 }
            conectar(con = texto(servidor.codigo(CLAVE_EJEMPLO)).replace(servidor.direccion, medio.direccion))
            app.esperar(Conexion.SIN_CONEXION.mensaje!!)
            assertEquals("Al servidor sí le llegó", 1, servidor.nombres(OrdenadorDeEjemplo.claves()).size)
            app.tocar("Conectar")
            app.esperar("Pendiente de cobro")
            assertEquals(1, servidor.nombres(OrdenadorDeEjemplo.claves()).size)
        }
    }

    @Test
    fun `Un viaje a medias con la conexion anterior no estropea la nueva`() {
        val espera = CompletableDeferred<Unit>()
        var parado = false
        val p = Piezas(nuevoBuzon = { s, c ->
            val deVerdad = BuzonHttp(s, c)
            object : Buzon by deVerdad {
                override suspend fun paquetes(): List<PaqueteEnBuzon> {
                    if (parado) espera.also { parado = false }.await()
                    return deVerdad.paquetes()
                }
            }
        })
        conectar(p)
        app.esperar("Pendiente de cobro")
        app.hasta { !(p.sesion.estado.value as EstadoSesion.Abierta).red.enCurso }
        parado = true
        MainScope().lanzar { p.sesion.sincronizar() }
        app.hasta { !parado }
        servidor.desconectar(id(p))
        var hecha: Conexion? = null
        MainScope().lanzar { hecha = p.sesion.conectar(servidor.codigo(CLAVE_EJEMPLO)) }
        MainScope().lanzar { p.sesion.sincronizar() } // Este se pide con la conexión de antes, y le toca cuando ya está la nueva
        ShadowLooper.idleMainLooper(2, TimeUnit.SECONDS)
        espera.complete(Unit) // Y ahora le contestan que lo han echado
        app.hasta { hecha != null }
        assertEquals(Conexion.HECHA, hecha)
        app.esperar("Pendiente de cobro")
        val otraVez = Piezas(p.carpeta)
        app.enPantalla { otraVez.sesion.abrir() }
        app.hasta { (otraVez.sesion.estado.value as? EstadoSesion.Abierta)?.cartera != null }
    }

    @Test
    fun `El mismo cobro dos veces sin cobertura tambien se pregunta`() {
        val p = conCortes()
        conectar(p)
        app.esperar("Pendiente de cobro")
        hayRed = false
        app.tocar("Facturas")
        app.tocar("Hotel Mar SA")
        repeat(2) {
            app.tocar("Cobro parcial")
            app.onNodeWithText("¿Cuánto te han pagado?").performTextInput("100")
            app.tocar("Apuntar cobro")
            if (it == 0) app.sinAviso()
        }
        app.esperar("¿Este es otro?", parte = true)
        assertEquals(1, p.sesion.sinEnviar())
    }

    @Test
    fun `Borrar no espera a tener cobertura, y tampoco deja el PDF que se compartio`() {
        val p = Piezas(nuevoBuzon = { s, c ->
            object : Buzon by BuzonHttp(s, c) {
                override suspend fun despedirse() = awaitCancellation()
            }
        })
        conectar(p)
        app.esperar("Pendiente de cobro")
        val proveedor = Robolectric.buildContentProvider(ProveedorPdf::class.java).create("app.factudesk.movil.pdf").get()
        val direccion = ProveedorPdf.preparar(app.activity, "factura.pdf", "%PDF-1.7".encodeToByteArray())
        assertEquals(1, proveedor.query(direccion, null, null, null, null).count)
        app.tocarIcono("Ajustes")
        app.tocar("Borrar los datos de este móvil")
        app.tocar("Borrar")
        app.esperar("Probar con datos de ejemplo")
        assertTrue(p.carpeta.walk().none { it.isFile })
        assertThrows(FileNotFoundException::class.java) { proveedor.query(direccion, null, null, null, null) }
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
        app.enPantalla { p.sesion.cobrar(f, Importe(100), p.sesion.reloj.hoy(), 1, null) }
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
        app.enPantalla { piezas.sesion.cobrar(f, Importe(1_234), piezas.sesion.reloj.hoy(), 1, null) }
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
        val gastado = app.enPantalla { otro.sesion.conectar(codigo) }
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
        app.enPantalla { p.sesion.cobrar(f, Importe(777), p.sesion.reloj.hoy(), 1, null) }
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

    /** Se quita el bloqueo de pantalla con un cobro sin salir y sin cobertura, y se abre la app. */
    private fun perderLaClaveSinRed(): Piezas {
        val p = conCortes()
        conectar(p)
        app.esperar("Pendiente de cobro")
        hayRed = false
        p.cobrar(777)
        p.identificador.respuesta = Identificacion.Cancelada
        app.runOnUiThread { p.sesion.bloquear() }
        app.esperar("FactuDesk está bloqueado")
        p.datos.perdida = true
        p.identificador.respuesta = Identificacion.Correcta
        app.tocar("Desbloquear")
        app.esperar(Aviso.Motivo.CLAVE_PERDIDA.texto + " Lo último que apuntaste todavía no ha salido del móvil.", parte = true)
        assertEquals("Solo queda la conexión y el cobro, cerrado", listOf("conexion", "ordenes"), File(p.carpeta, "datos").list()!!.sorted())
        assertEquals("Lo último que se le pide a Android es que lo envíe", "enviar", p.segundoPlano.pedidos.last())
        assertTrue("Y se dice también al volver a abrirla", Piezas(p.carpeta).sesion.estado.value.let { it is EstadoSesion.SinConectar && it.aviso!!.motivo == Aviso.Motivo.CLAVE_PERDIDA_ENVIANDO })
        return p
    }

    @Test
    fun `Si se pierde la clave sin cobertura, lo apuntado sale solo cuando vuelve la red`() {
        val p = perderLaClaveSinRed()
        assertTrue("Sin red se vuelve a intentar", app.enPantalla { p.sesion.enviarEnSegundoPlano() })
        hayRed = true
        assertFalse(app.enPantalla { p.sesion.enviarEnSegundoPlano() })
        assertEquals(listOf(777L), importesQueLlegan(CLAVE_EJEMPLO))
        app.esperar(Aviso.Motivo.CLAVE_PERDIDA.texto) // Ya no queda nada por salir, ni se ha perdido nada
        assertTrue(p.carpeta.walk().none { it.isFile })
        assertFalse(app.enPantalla { p.sesion.enviarEnSegundoPlano() })
    }

    @Test
    fun `Y si antes se vuelve a conectar, tambien`() {
        val p = perderLaClaveSinRed()
        hayRed = true
        escribirCodigo(texto(servidor.codigo(CLAVE_EJEMPLO)))
        app.esperar("Pendiente de cobro")
        assertEquals(listOf(777L), importesQueLlegan(CLAVE_EJEMPLO))
        assertEquals(0, p.ajustes.perdidos)
    }

    @Test
    fun `Si el servidor ya no lo quiere, no se insiste y se dice que se ha perdido`() {
        val p = perderLaClaveSinRed()
        servidor.desconectar(id(p))
        hayRed = true
        assertFalse(app.enPantalla { p.sesion.enviarEnSegundoPlano() })
        app.esperar("y se ha perdido: repasa tus cobros en FactuDesk.", parte = true)
        assertTrue(p.carpeta.walk().none { it.isFile })
    }

    @Test
    fun `Lo que salio y nadie llego a recoger tambien se cuenta si ya no se puede leer`() {
        val p = conCortes()
        conectar(p)
        app.esperar("Pendiente de cobro")
        p.cobrar(1_234)
        app.hasta { importesQueLlegan(CLAVE_EJEMPLO) == listOf(1_234L) && p.sesion.sinEnviar() == 0 } // Está en el servidor, y el ordenador se rompe
        publicar() // El alta del nuevo lo vacía
        app.tocarIcono("Poner al día")
        app.esperar(Aviso.Motivo.OTRO_ORDENADOR.texto)
        p.datos.perdida = true
        escribirCodigo(texto(servidor.codigo(CLAVE_EJEMPLO)))
        app.esperar("1 cambio que apuntaste con el ordenador anterior no se ha podido recuperar", parte = true)
    }

    @Test
    fun `Al desconectarlo con algo sin salir se retira el PDF compartido, y mirar el ejemplo no hace olvidar el aviso`() {
        val p = conCortes()
        conectar(p)
        app.esperar("Pendiente de cobro")
        hayRed = false
        p.cobrar(100)
        val proveedor = Robolectric.buildContentProvider(ProveedorPdf::class.java).create("app.factudesk.movil.pdf").get()
        val direccion = ProveedorPdf.preparar(app.activity, "factura.pdf", "%PDF-1.7".encodeToByteArray())
        servidor.desconectar(id(p))
        hayRed = true
        app.tocarIcono("Poner al día")
        app.esperar("Se guarda aquí, cerrado", parte = true)
        assertThrows(FileNotFoundException::class.java) { proveedor.openFile(direccion, "r") }
        app.tocar("Probar con datos de ejemplo")
        app.esperar("Pendiente de cobro")
        app.enPantalla { p.sesion.borrarEsteMovil() } // «Salir de los datos de ejemplo»
        app.esperar("Se guarda aquí, cerrado", parte = true)
        assertEquals(1, p.sesion.sinEnviar())
    }

    @Test
    fun `Con el telefono lleno y un traspaso a medias se dice, y al hacer sitio sigue por donde iba`() {
        val p = Piezas()
        assertEquals(Conexion.HECHA, app.enPantalla { p.sesion.conectar(servidor.codigo(CLAVE_EJEMPLO)) })
        app.hasta { (p.sesion.estado.value as EstadoSesion.Abierta).cartera != null }
        p.cobrar(1_234)
        app.hasta { importesQueLlegan(CLAVE_EJEMPLO).size == 1 }
        servidor.activar() // Otro ordenador
        val ordenes = File(p.carpeta, "datos/ordenes")
        val estorbo = File(ordenes, ordenes.list()!!.single().replace("ENVIADA", "PENDIENTE") + ".tmp").apply { mkdirs() }
        assertEquals(Conexion.SIN_ESPACIO, app.enPantalla { p.sesion.conectar(servidor.codigo(clave)) })
        val otraVez = Piezas(p.carpeta)
        app.abrir(otraVez)
        app.esperar("El teléfono no tiene espacio libre.", parte = true)
        estorbo.delete()
        app.tocar("Desbloquear")
        app.hasta { otraVez.sesion.estado.value is EstadoSesion.Abierta && importesQueLlegan(clave) == listOf(1_234L) }
    }

    @Test
    fun `Si ademas lo habian desconectado, se dice que se ha perdido`() {
        val p = conCortes()
        conectar(p)
        app.esperar("Pendiente de cobro")
        hayRed = false
        p.cobrar(777)
        p.identificador.respuesta = Identificacion.Cancelada
        app.runOnUiThread { p.sesion.bloquear() }
        app.esperar("FactuDesk está bloqueado")
        servidor.desconectar(id(p))
        hayRed = true
        p.datos.perdida = true
        p.identificador.respuesta = Identificacion.Correcta
        app.tocar("Desbloquear")
        app.esperar(Aviso.Motivo.CLAVE_PERDIDA.texto + " Lo último que apuntaste no había llegado al ordenador y se ha perdido: repasa tus cobros en FactuDesk.")
        assertTrue(p.carpeta.walk().none { it.isFile })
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
        assertTrue("Se vuelve a intentar más tarde", app.enPantalla { piezas.sesion.enviarEnSegundoPlano() })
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
        assertFalse("No hay nada que repetir", app.enPantalla { otroProceso.sesion.enviarEnSegundoPlano() })
        assertTrue(otroProceso.sesion.estado.value is EstadoSesion.Bloqueada)
        assertTrue(f.pendiente.esPositivo)
    }

    private fun id(p: Piezas = piezas): String = String(p.conexion.abrir(File(p.carpeta, "datos/conexion").readBytes())).substringAfter("\"id\":\"").substringBefore('"')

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

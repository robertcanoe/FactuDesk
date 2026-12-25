package app.factudesk.movil.datos

import app.factudesk.movil.datos.almacen.Almacen
import app.factudesk.movil.datos.cifrado.Claves
import app.factudesk.movil.datos.cifrado.CodigoConexion
import app.factudesk.movil.datos.cifrado.Credencial
import app.factudesk.movil.datos.cifrado.alAzar
import app.factudesk.movil.datos.cifrado.base64url
import app.factudesk.movil.datos.ejemplo.OrdenadorDeEjemplo
import app.factudesk.movil.datos.red.BuzonHttp
import app.factudesk.movil.datos.red.Codigos
import app.factudesk.movil.datos.red.FalloBuzon
import app.factudesk.movil.dominio.Importe
import app.factudesk.movil.dominio.Orden
import com.sun.net.httpserver.HttpServer
import java.net.InetSocketAddress
import java.time.Instant
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.runBlocking
import org.junit.AfterClass
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertTrue
import org.junit.Assert.fail
import org.junit.Before
import org.junit.BeforeClass
import org.junit.Test

/** La app contra el servidor de verdad, por HTTP. */
class ServidorTest {
    private val clave = OrdenadorDeEjemplo.CLAVE
    private fun ejemplo() = OrdenadorDeEjemplo(Almacen(carpeta()), "x", RelojDePrueba())

    @Before
    fun activar() {
        servidor.activar()
    }

    private suspend inline fun rechazo(hacer: suspend () -> Unit): String = try {
        hacer()
        fail("Tenía que rechazarlo")
        ""
    } catch (e: FalloBuzon.Rechazo) {
        e.codigo
    }

    @Test
    fun `Conectar, descargar, cobrar y ver un PDF`() = runBlocking {
        val datos = ejemplo()
        val prueba = Telefono().also { it.cartero.viajar(datos) }.libro.abrir()!!
        val pdf = prueba.facturas.first { it.numero == "F-2027-0013" }.pdf!!
        servidor.publicar(datos, listOf(pdf.id))
        val (t, buzon) = ServidorDePrueba.conectar(servidor.codigo(clave))
        assertEquals(Viaje.Hecho(0, true), t.cartero.viajar(buzon))
        val c = t.libro.abrir()!!
        assertEquals(prueba.pendiente, c.pendiente)
        assertEquals(Viaje.Hecho(0, false), t.cartero.viajar(buzon))
        assertEquals(listOf("Samsung de Ana"), servidor.nombres(t.claves))

        val o = cobrar(c.pendientes().first(), reloj = t.reloj).copy(nota = "En mano · 100 € y el resto")
        t.libro.apuntar(o)
        t.libro.apuntar(deshacer(o, t.reloj))
        assertEquals(Viaje.Hecho(2, false), t.cartero.viajar(buzon))
        val llegadas = servidor.ordenes(t.claves)
        assertEquals(o, llegadas[0])
        assertEquals(o.uid, (llegadas[1] as Orden.Deshacer).cobro)
        assertEquals(pdf.tamano, t.libro.pdf(pdf, buzon).size)
        assertEquals(Codigos.NO_EXISTE, rechazo { t.libro.pdf(c.facturas.first { it.numero == "F-2027-0001" }.pdf!!, buzon) })
        assertTrue("F-2027" !in servidor.baseDatos.readBytes().toString(Charsets.ISO_8859_1))
    }

    @Test
    fun `Un codigo usado, caducado o inventado no vale, y repetirlo con la misma credencial si`() = runBlocking {
        val codigo = servidor.codigo(clave)
        val yo = Credencial.nueva()
        repeat(2) { BuzonHttp.registrar(codigo, yo, ByteArray(60)) } // Se cortó la conexión y se repite
        assertEquals(Codigos.CODIGO_NO_VALIDO, rechazo { BuzonHttp.registrar(codigo, Credencial.nueva(), ByteArray(60)) })
        val inventado = CodigoConexion.leer("FACTUDESK1;${servidor.direccion};${alAzar(16).base64url()};${clave.base64url()}")!!
        assertEquals(Codigos.CODIGO_NO_VALIDO, rechazo { BuzonHttp.registrar(inventado, Credencial.nueva(), ByteArray(60)) })
    }

    @Test
    fun `Al desconectarlo desde el ordenador se borra todo en el siguiente viaje`() = runBlocking {
        servidor.publicar(ejemplo())
        val (t, buzon) = ServidorDePrueba.conectar(servidor.codigo(clave))
        t.cartero.viajar(buzon)
        assertNotNull(t.libro.abrir())
        servidor.desconectar(t.dispositivo)
        assertEquals(Viaje.Desconectado(sinEnviar = 0), t.cartero.viajar(buzon))
        assertTrue(t.raiz.walk().none { it.isFile })
        val (otro, suBuzon) = ServidorDePrueba.conectar(servidor.codigo(clave))
        assertEquals(Viaje.NoMeConoce, otro.cartero.viajar(BuzonHttp(servidor.direccion, Credencial(otro.dispositivo, Credencial.nueva().secreto))))
        suBuzon.despedirse()
        assertEquals(Viaje.Desconectado(sinEnviar = 0), otro.cartero.viajar(suBuzon))
    }

    @Test
    fun `Con un ordenador nuevo se vuelven a enviar los cobros, con la clave nueva`() = runBlocking {
        servidor.publicar(ejemplo())
        val (t, buzon) = ServidorDePrueba.conectar(servidor.codigo(clave))
        t.cartero.viajar(buzon)
        val f = t.libro.abrir()!!.pendientes().first()
        val (a, b) = cobrar(f, Importe(100), reloj = t.reloj) to cobrar(f, Importe(200), reloj = t.reloj)
        listOf(a, deshacer(a, t.reloj), b, Orden.Responder("00000000-0000-0000-0000-000000000009", t.reloj.ahora(), a.uid, true)).forEach(t.libro::apuntar)
        t.cartero.viajar(buzon)

        servidor.activar() // El anterior se rompió
        assertEquals(Viaje.OtroOrdenador, t.cartero.viajar(buzon))
        val nueva = alAzar(32)
        val codigo = servidor.codigo(nueva)
        val yo = Credencial.nueva()
        BuzonHttp.registrar(codigo, yo, ByteArray(60))
        val (viejo, claves) = t.libro to Claves(nueva)
        t.claves = claves
        t.dispositivo = yo.id
        t.reiniciar().libro.heredar(viejo)
        assertEquals(Viaje.Hecho(3, false), t.cartero.viajar(BuzonHttp(servidor.direccion, yo)))
        assertEquals(listOf(a.uid, a.uid, b.uid), servidor.ordenes(claves).map { (it as? Orden.Deshacer)?.cobro ?: it.uid })
    }

    @Test
    fun `Al acabarse lo gratuito de hoy se sabe a que hora vuelve, y lo apuntado espera`() = runBlocking {
        // Lo que contesta Cloudflare, de las dos maneras en que se le ha visto contestar el 24-12-2026, y lo que contesta nuestro servidor
        val respuestas = listOf(
            429 to "error code: 1027\n",
            429 to """{"title":"Error 1027: This website has been temporarily rate limited","status":429,"error_code":1027,"error_name":"workers_daily_limit","cloudflare_error":true,"retryable":false}""",
            503 to """{"status":503,"codigo":"LIMITE_DIARIO","title":"El servidor ha llegado a su límite gratuito de hoy.","espera":21600}""",
        )
        var respuesta = respuestas.first()
        var espera: String? = null
        val cabeceras = mutableListOf<Pair<String?, String?>>()
        val http = HttpServer.create(InetSocketAddress("127.0.0.1", 0), 0)
        http.createContext("/") { x ->
            cabeceras += x.requestHeaders.getFirst("User-Agent") to x.requestHeaders.getFirst("Accept")
            x.responseHeaders["Content-Type"] = listOf(if (respuesta.second.startsWith("{")) "application/problem+json; charset=utf-8" else "text/plain; charset=UTF-8")
            espera?.let { x.responseHeaders["Retry-After"] = listOf(it) }
            val bytes = respuesta.second.encodeToByteArray()
            x.sendResponseHeaders(respuesta.first, bytes.size.toLong())
            x.responseBody.use { it.write(bytes) }
        }
        http.start()
        try {
            val t = Telefono()
            t.cartero.viajar(ejemplo())
            t.libro.apuntar(cobrar(t.libro.abrir()!!.pendientes().first(), reloj = t.reloj))
            t.reloj.instante = Instant.parse("2027-06-15T18:00:00Z")
            for (r in respuestas) {
                respuesta = r
                assertEquals(Viaje.LimiteDiario(Instant.parse("2027-06-16T00:00:00Z")), t.cartero.viajar(BuzonHttp("http://127.0.0.1:${http.address.port}", Credencial.nueva())))
            }
            assertEquals(1, t.reiniciar().libro.abrir()!!.porLlegar)
            // Si dice cuánto hay que esperar, se le hace caso. Y si acaban de dar las doce, no se espera hasta mañana
            espera = "300"
            assertEquals(Viaje.LimiteDiario(Instant.parse("2027-06-15T18:05:00Z")), t.cartero.viajar(BuzonHttp("http://127.0.0.1:${http.address.port}", Credencial.nueva())))
            t.reloj.instante = Instant.parse("2027-06-16T00:01:00Z")
            for (rara in listOf("mucho", "-5", "0", "999999999")) {
                espera = rara
                assertEquals(rara, Viaje.LimiteDiario(Instant.parse("2027-06-16T00:06:00Z")), t.cartero.viajar(BuzonHttp("http://127.0.0.1:${http.address.port}", Credencial.nueva())))
            }
        } finally {
            http.stop(0)
        }
        assertEquals("Cloudflare no deja pasar a quien no dice quién es", setOf("FactuDeskMovil"), cabeceras.map { it.first }.toSet())
        assertTrue(cabeceras.all { it.second!!.startsWith("application/problem+json") })
    }

    @Test
    fun `Lo que no es el servidor de FactuDesk no confunde ni borra nada`() = runBlocking {
        val respuestas = mapOf(
            "/web" to Triple(200, "text/html", "<html>Un wifi de hotel</html>"), "/no" to Triple(403, "text/html", "Prohibido"), "/caido" to Triple(503, "text/html", "Vuelve más tarde"),
            "/lejos" to Triple(302, "text/html", ""), "/1010" to Triple(403, "application/problem+json", """{"error_code":1010}"""), "/1102" to Triple(503, "application/problem+json", """{"error_code":1102}"""), "/401" to Triple(401, "application/json", """{"codigo":"DISPOSITIVO_REVOCADO"}"""),
        )
        val http = HttpServer.create(InetSocketAddress("127.0.0.1", 0), 0)
        var caso = "/web"
        http.createContext("/") { x ->
            val (estado, tipo, cuerpo) = respuestas.getValue(caso)
            x.responseHeaders["Content-Type"] = listOf(tipo)
            if (estado == 302) x.responseHeaders["Location"] = listOf("https://otro.example/")
            val bytes = cuerpo.encodeToByteArray()
            x.sendResponseHeaders(estado, if (bytes.isEmpty()) -1 else bytes.size.toLong())
            x.responseBody.use { if (bytes.isNotEmpty()) it.write(bytes) }
        }
        http.start()
        try {
            val t = Telefono()
            t.cartero.viajar(ejemplo())
            for (c in respuestas.keys) {
                caso = c
                assertTrue(c, t.cartero.viajar(BuzonHttp("http://127.0.0.1:${http.address.port}", Credencial.nueva())) is Viaje.MasTarde)
                assertNotNull(c, t.reiniciar().libro.abrir())
            }
        } finally {
            http.stop(0)
        }
        assertEquals(Viaje.SinConexion, Telefono().cartero.viajar(BuzonHttp("http://127.0.0.1:1", Credencial.nueva())))
        assertEquals("Sin cifrar no sale nada", Viaje.SinConexion, Telefono().cartero.viajar(BuzonHttp("http://buzon.ejemplo.example", Credencial.nueva())))
    }

    @Test
    fun `Dos viajes a la vez no envian dos veces`() = runBlocking {
        servidor.publicar(ejemplo())
        val (t, buzon) = ServidorDePrueba.conectar(servidor.codigo(clave))
        t.cartero.viajar(buzon)
        val f = t.libro.abrir()!!.pendientes().first()
        repeat(10) { t.libro.apuntar(cobrar(f, Importe(1L + it), reloj = t.reloj)) }
        val viajes = List(5) { async { t.cartero.viajar(buzon) } }.awaitAll()
        assertEquals(10, viajes.sumOf { (it as Viaje.Hecho).enviadas })
        assertEquals((1L..10L).toList(), servidor.ordenes(t.claves).map { (it as Orden.Cobrar).importe.centimos })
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

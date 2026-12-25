package app.factudesk.movil.datos

import app.factudesk.movil.datos.cifrado.Claves
import app.factudesk.movil.datos.cifrado.CodigoConexion
import app.factudesk.movil.datos.cifrado.Credencial
import app.factudesk.movil.datos.red.BuzonHttp
import app.factudesk.movil.dominio.EstadoApunte
import app.factudesk.movil.dominio.Importe
import app.factudesk.movil.dominio.Orden
import app.factudesk.movil.dominio.Respuesta
import java.io.File
import java.time.LocalDate
import java.time.LocalTime
import java.time.ZoneId
import java.util.UUID
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertEquals
import org.junit.Assume.assumeNotNull
import org.junit.Before
import org.junit.Test

/**
 * La mitad del móvil en la prueba de la cadena entera, sin teléfono; la otra mitad es PuntaAPunta.cs. Las lanza movil/punta-a-punta.sh, por turnos. El
 * móvil es siempre el mismo: entre un paso y otro solo queda lo que haya en su disco.
 */
class PuntaAPuntaTest {
    private val dia = LocalDate.of(2027, 4, 30)
    private val reloj = RelojDePrueba(dia.atTime(LocalTime.NOON).atZone(ZoneId.of("Europe/Madrid")).toInstant())
    private val carpeta get() = File(System.getenv("PUNTA_A_PUNTA"))
    private val credencial get() = File(carpeta, "movil.txt")

    @Before
    fun `Solo dentro de punta-a-punta`() = assumeNotNull("Se lanza con movil/punta-a-punta.sh", System.getenv("PUNTA_A_PUNTA"))

    private fun movil(): Pair<Telefono, BuzonHttp> {
        val codigo = CodigoConexion.leer(File(carpeta, "codigo.txt").readText())!!
        val (id, secreto) = credencial.readLines()
        return Telefono(reloj, File(carpeta, "movil"), id, Claves(codigo.clave)) to BuzonHttp(codigo.servidor, Credencial(id, secreto))
    }

    @Test
    fun `Uno - lee lo que publico FactuDesk y apunta dos cobros, uno sin conexion`() = runBlocking {
        val nueva = Credencial.nueva().also { credencial.writeText("${it.id}\n${it.secreto}") }
        ServidorDePrueba.registrar(CodigoConexion.leer(File(carpeta, "codigo.txt").readText())!!, nueva)
        val (t, buzon) = movil()
        assertEquals(Viaje.Hecho(0, true), t.cartero.viajar(buzon))
        val c = t.libro.abrir()!!
        // Las cifras de docs/TEST_CASES.md §2, que se calcularon a mano
        assertEquals(Importe(119_300), c.pendiente)
        assertEquals(10, c.facturas.size)
        assertEquals(Importe(315_000), c.foto.anios.single { it.anio == 2027 }.totalFacturado)
        assertEquals(listOf("F-2027-0003", "F-2027-0007"), c.vencidas(reloj.hoy()).map { it.numero }.sorted())
        val f = c.facturas.single { it.numero == "F-2027-0008" }
        assertEquals("%PDF-", t.libro.pdf(f.pdf!!, buzon).decodeToString(0, 5))
        t.libro.apuntar(cobrar(f, Importe(10_000), dia, reloj))
        assertEquals(Viaje.Hecho(1, false), t.cartero.viajar(buzon))
        t.libro.apuntar(cobrar(c.facturas.single { it.numero == "F-2027-0003" }, fecha = dia, reloj = reloj))
        assertEquals(Viaje.SinConexion, t.cartero.viajar(BuzonConCortes(buzon, corte = 1)))
        assertEquals(Viaje.Hecho(1, false), t.cartero.viajar(buzon))
        assertEquals(listOf(EstadoApunte.POR_LLEGAR, EstadoApunte.POR_LLEGAR), t.libro.abrir()!!.apuntes.map { it.estado })
        assertEquals(Importe(83_700), t.libro.abrir()!!.pendiente)
    }

    /** Lo del ordenador ya ha llegado. Se deshace uno, y se cobra otra factura que a la vez alguien está cobrando en el ordenador. */
    @Test
    fun `Dos - deshace un cobro y apunta otro`() = runBlocking {
        val (t, buzon) = movil()
        assertEquals(Viaje.Hecho(0, true), t.cartero.viajar(buzon))
        val c = t.libro.abrir()!!
        assertEquals(listOf(EstadoApunte.APUNTADO, EstadoApunte.APUNTADO), c.apuntes.map { it.estado })
        assertEquals(Importe(83_700), c.pendiente)
        t.libro.apuntar(deshacer(c.apuntes.single { it.orden.factura.numero == "F-2027-0008" }.orden, reloj))
        t.libro.apuntar(cobrar(c.facturas.single { it.numero == "F-2027-0007" }, fecha = dia, reloj = reloj))
        assertEquals(Viaje.Hecho(2, false), t.cartero.viajar(buzon))
        assertEquals(Importe(83_700 + 10_000 - 40_700), t.libro.abrir()!!.pendiente)
    }

    @Test
    fun `Tres - el ordenador pregunta y se le contesta`() = runBlocking {
        val (t, buzon) = movil()
        assertEquals(Viaje.Hecho(0, true), t.cartero.viajar(buzon))
        val c = t.libro.abrir()!!
        val duda = c.dudas.single()
        assertEquals("F-2027-0007" to Respuesta.Motivo.SUPERA_LO_PENDIENTE, duda.orden.factura.numero to duda.motivo)
        assertEquals("Mientras tanto no cambia ningún importe", Importe(53_000), c.pendiente)
        // La hora de la pregunta vuelve al Enlace tal como la puso: si cambiara algo por el camino, no haría caso de la respuesta
        t.libro.apuntar(Orden.Responder(UUID.randomUUID().toString(), reloj.ahora(), duda.uid, apuntar = false, duda.pregunta!!))
        assertEquals(Viaje.Hecho(1, false), t.cartero.viajar(buzon))
        assertEquals(emptyList<Any>(), t.libro.abrir()!!.dudas)
    }

    @Test
    fun `Cuatro - los dos acaban igual, y ya no queda nada por llevar`() = runBlocking {
        val (t, buzon) = movil()
        assertEquals(Viaje.Hecho(0, true), t.cartero.viajar(buzon))
        val c = t.libro.abrir()!!
        assertEquals(mapOf("F-2027-0003" to EstadoApunte.APUNTADO, "F-2027-0007" to EstadoApunte.DESCARTADO, "F-2027-0008" to EstadoApunte.DESCARTADO), c.apuntes.associate { it.orden.factura.numero to it.estado }.toSortedMap())
        assertEquals(Importe(53_000), c.pendiente)
        assertEquals(Viaje.Hecho(0, false), t.cartero.viajar(buzon))
    }
}

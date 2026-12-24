package app.factudesk.movil.datos

import app.factudesk.movil.datos.cifrado.CodigoConexion
import app.factudesk.movil.dominio.EstadoApunte
import app.factudesk.movil.dominio.Importe
import java.io.File
import java.time.LocalDate
import java.time.LocalTime
import java.time.ZoneId
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertEquals
import org.junit.Assume.assumeNotNull
import org.junit.Test

/** La mitad del móvil en la prueba de la cadena entera, sin teléfono. La lanza movil/punta-a-punta.sh. */
class PuntaAPuntaTest {
    private val carpeta = System.getenv("PUNTA_A_PUNTA")?.let(::File)
    private val reloj = RelojDePrueba(LocalDate.of(2027, 4, 30).atTime(LocalTime.of(12, 0)).atZone(ZoneId.of("Europe/Madrid")).toInstant())

    @Test
    fun `El movil lee lo que publico FactuDesk y apunta dos cobros, uno sin conexion`() = runBlocking {
        assumeNotNull("Solo dentro de punta-a-punta.sh", carpeta)
        val codigo = CodigoConexion.leer(File(carpeta, "codigo.txt").readText())!!
        val (t, buzon) = ServidorDePrueba.conectar(codigo, reloj)
        assertEquals(Viaje.Hecho(0, true), t.cartero.viajar(buzon))
        val c = t.libro.abrir()!!
        // Las cifras de docs/TEST_CASES.md §2, que se calcularon a mano
        assertEquals(Importe(119_300), c.pendiente)
        assertEquals(10, c.facturas.size)
        assertEquals(Importe(315_000), c.foto.anios.single { it.anio == 2027 }.totalFacturado)
        assertEquals(listOf("F-2027-0003", "F-2027-0007"), c.vencidas(reloj.hoy()).map { it.numero }.sorted())
        val f = c.facturas.single { it.numero == "F-2027-0008" }
        assertEquals("%PDF-", t.libro.pdf(f.pdf!!, buzon).decodeToString(0, 5))
        t.libro.apuntar(cobrar(f, Importe(10_000), LocalDate.of(2027, 4, 30), reloj))
        assertEquals(Viaje.Hecho(1, false), t.cartero.viajar(buzon))
        t.libro.apuntar(cobrar(c.facturas.single { it.numero == "F-2027-0003" }, fecha = LocalDate.of(2027, 4, 30), reloj = reloj))
        assertEquals(Viaje.SinConexion, t.cartero.viajar(BuzonConCortes(buzon, corte = 1)))
        assertEquals(Viaje.Hecho(1, false), t.cartero.viajar(buzon))
        assertEquals(listOf(EstadoApunte.POR_LLEGAR, EstadoApunte.POR_LLEGAR), t.libro.abrir()!!.apuntes.map { it.estado })
        assertEquals(Importe(83_700), t.libro.abrir()!!.pendiente)
    }
}

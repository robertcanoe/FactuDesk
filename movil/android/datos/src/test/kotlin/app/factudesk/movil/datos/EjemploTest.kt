package app.factudesk.movil.datos

import app.factudesk.movil.datos.almacen.Almacen
import app.factudesk.movil.datos.almacen.OrdenGuardada
import app.factudesk.movil.datos.ejemplo.OrdenadorDeEjemplo
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.dominio.ClaseCobro
import app.factudesk.movil.dominio.EstadoApunte
import app.factudesk.movil.dominio.Importe
import app.factudesk.movil.dominio.Orden
import app.factudesk.movil.dominio.Respuesta
import app.factudesk.movil.dominio.Situacion
import app.factudesk.movil.dominio.sumar
import java.time.Duration
import java.util.UUID
import kotlinx.coroutines.test.runTest
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertTrue
import org.junit.Test

/** La app entera sin pantallas: con los datos que hizo FactuDesk 1.0 y un ordenador imitado que contesta como el Enlace. */
class EjemploTest {
    private val reloj = RelojDePrueba()
    private val t = Telefono(reloj)
    private val archivosDelOrdenador = carpeta()
    private val ordenador = OrdenadorDeEjemplo(Almacen(archivosDelOrdenador), t.dispositivo, reloj)

    private suspend fun alDia(): Cartera {
        reloj.pasan(Duration.ofSeconds(5))
        t.cartero.viajar(ordenador)
        return t.libro.abrir()!!
    }

    private fun Cartera.numero(n: String) = facturas.single { it.numero == n }

    @Test
    fun `Lo que publico FactuDesk se lee entero y cuadra`() = runTest {
        val c = alDia()
        assertEquals("Ana Ejemplo · Diseño gráfico", c.foto.negocio)
        assertEquals(Importe(242_328), c.pendiente)
        assertEquals(6, c.pendientes().size)
        assertEquals(listOf("F-2027-0011", "F-2027-0014"), c.vencidas(reloj.hoy()).map { it.numero })
        for (f in c.facturas) {
            assertEquals(f.numero, f.total, f.base + f.iva + f.recargo)
            assertEquals(f.numero, f.aPagar, f.total - f.retencion + f.suplidos)
            assertEquals(f.numero, f.cobrado, f.cobros.filter { !it.anulado }.sumar { it.importe })
        }
        // Lo cobrado cada mes es lo que dicen los cobros, uno a uno
        for (a in c.foto.anios) for (mes in 1..12)
            assertEquals("$mes/${a.anio}", a.cobrado[mes - 1], c.facturas.flatMap { it.cobros }.filter { !it.anulado && it.clase != ClaseCobro.AJUSTE && it.fecha.year == a.anio && it.fecha.monthValue == mes }.sumar { it.importe })
        // Y lo facturado por clientes suma lo facturado por meses
        for (a in c.foto.anios) assertEquals(a.totalFacturado, a.clientes.sumar { it.facturado })
        assertEquals(2, c.foto.anios.size)
        assertEquals("R-2027-0001", c.numero("F-2027-0005").corregidaPor.single().numero)
        assertEquals(Situacion.A_DEVOLVER, c.numero("R-2027-0002").situacion(reloj.hoy()))
        assertEquals(c.foto.clientes.map { it.uid }.toSet().size, c.foto.clientes.size)
    }

    @Test
    fun `Un cobro entero va y vuelve`() = runTest {
        val f = alDia().numero("F-2027-0011")
        val o = cobrar(f, reloj = reloj)
        t.libro.apuntar(o)
        val enElMovil = t.libro.abrir()!!
        assertEquals(1, enElMovil.porLlegar)
        assertEquals(Situacion.COBRADA, enElMovil.numero("F-2027-0011").situacion(reloj.hoy()))
        val yaApuntado = alDia().let { alDia() }
        assertEquals(0, yaApuntado.porLlegar)
        assertEquals(EstadoApunte.APUNTADO, yaApuntado.apuntes.single().estado)
        assertEquals(enElMovil.pendiente, yaApuntado.pendiente)
        assertEquals(f.pendiente, yaApuntado.numero("F-2027-0011").cobrado)
        assertEquals(enElMovil.cobradoPorMeses(2027), yaApuntado.cobradoPorMeses(2027))
        assertTrue(yaApuntado.numero("F-2027-0011").cobros.single().delMovil)

        // Y deshacerlo, también
        t.libro.apuntar(deshacer(o, reloj))
        assertEquals(f.pendiente, t.libro.abrir()!!.numero("F-2027-0011").pendiente)
        val deshecho = alDia().let { alDia() }
        assertEquals(f.pendiente, deshecho.numero("F-2027-0011").pendiente)
        assertTrue(deshecho.numero("F-2027-0011").cobros.single().anulado)
        assertEquals(EstadoApunte.DESCARTADO, deshecho.apuntes.single().estado)
        assertEquals(alDia().foto.anios, Telefono(reloj).let { otro -> otro.cartero.viajar(OrdenadorDeEjemplo(Almacen(carpeta()), otro.dispositivo, reloj)).let { otro.libro.abrir()!!.foto.anios } })
    }

    @Test
    fun `Cerrar la app no pierde lo apuntado, ni en el movil ni en el ordenador imitado`() = runTest {
        t.libro.apuntar(cobrar(alDia().numero("F-2027-0015"), Importe(10_000), reloj = reloj))
        assertEquals(1, t.reiniciar().libro.abrir()!!.porLlegar)
        alDia()
        val otroProceso = OrdenadorDeEjemplo(Almacen(archivosDelOrdenador), t.dispositivo, RelojDePrueba())
        t.cartero.viajar(otroProceso)
        val c = t.reiniciar().libro.abrir()!!
        assertEquals(EstadoApunte.APUNTADO, c.apuntes.single().estado)
        assertEquals(Importe(10_000), c.numero("F-2027-0015").cobrado)
    }

    @Test
    fun `Una duda se contesta en el movil`() = runTest {
        val f = alDia().numero(OrdenadorDeEjemplo.LA_QUE_YA_ESTABA_COBRADA)
        t.libro.apuntar(cobrar(f, reloj = reloj))
        val duda = alDia().let { alDia() }
        assertEquals(Respuesta.Motivo.SUPERA_LO_PENDIENTE, duda.dudas.single().motivo)
        assertEquals("El ordenador ya la tenía cobrada", Importe.CERO, duda.numero(f.numero).pendiente)
        t.libro.apuntar(Orden.Responder(UUID.randomUUID().toString(), reloj.ahora(), duda.dudas.single().uid, apuntar = false))
        assertTrue(t.libro.abrir()!!.dudas.isEmpty())
        val c = alDia().let { alDia() }
        assertEquals(EstadoApunte.DESCARTADO, c.apuntes.single().estado)
        assertEquals(1, c.numero(f.numero).cobros.size)
        assertEquals(OrdenGuardada.Estado.CERRADA, t.almacen.ordenes().first().estado)
    }

    @Test
    fun `Las cuentas del ordenador imitado son las del Enlace`() = runTest {
        val c = alDia()
        val (a, b) = c.numero("F-2027-0015") to c.numero("F-2027-0013")
        t.libro.apuntar(cobrar(a, Importe(5_000), reloj = reloj))
        t.libro.apuntar(cobrar(a, Importe(5_000), reloj = reloj)) // Dos iguales del mismo móvil valen
        t.libro.apuntar(cobrar(b, reloj = reloj))
        t.libro.apuntar(cobrar(b, Importe(1), reloj = reloj)) // Ya no queda nada pendiente
        t.libro.apuntar(cobrar(a, Importe(100), fecha = reloj.hoy().plusDays(1), reloj = reloj))
        val r = alDia().let { alDia() }
        assertEquals(listOf(EstadoApunte.APUNTADO, EstadoApunte.APUNTADO, EstadoApunte.APUNTADO, EstadoApunte.DUDA, EstadoApunte.DUDA), r.apuntes.sortedBy { o -> t.almacen.ordenes().first { it.uid == o.uid }.numero }.map { it.estado })
        assertEquals(setOf(Respuesta.Motivo.SUPERA_LO_PENDIENTE, Respuesta.Motivo.FECHA_FUTURA), r.dudas.map { it.motivo }.toSet())
        assertEquals(c.pendiente - Importe(10_000) - b.pendiente, r.pendiente)
        assertEquals(c.foto.anios.last().cobrado[5] + Importe(10_000) + b.pendiente, r.foto.anios.last().cobrado[5])
    }

    @Test
    fun `El PDF es el original y se puede volver a ver sin conexion`() = runTest {
        val f = alDia().numero("F-2027-0013")
        val pdf = t.libro.pdf(f.pdf!!, ordenador)
        assertEquals("%PDF-", pdf.decodeToString(0, 5))
        assertEquals(f.pdf!!.tamano, pdf.size)
        val sinRed = BuzonConCortes(ordenador, corte = 1)
        assertTrue(pdf.contentEquals(t.reiniciar().libro.pdf(f.pdf!!, sinRed)))
        assertEquals(0, sinRed.peticiones)
        t.libro.abrir()
        t.libro.guardarPdf(ordenador)
        assertTrue(t.libro.abrir()!!.pendientes().all { t.almacen.tieneDocumento(assertNotNull(it.pdf).let { _ -> it.pdf!!.id }) })
    }
}

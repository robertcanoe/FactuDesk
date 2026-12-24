package app.factudesk.movil.dominio

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class ListasTest {
    private val cartera = Cartera(
        foto(
            factura("F-2026-0040", "50", vence = "2027-01-10", fecha = "2026-12-11", cliente = "Bar La Plaza SL"),
            factura("F-2027-0001", "100", vence = "2027-02-10", fecha = "2027-01-11", cobros = listOf(cobro("1", "100", "2027-02-01"))),
            factura("F-2027-0002", "1234,56", vence = "2027-05-10", fecha = "2027-04-10", cliente = "Librería Núñez SL"),
            factura("F-2027-0003", "80", vence = "2027-04-20", fecha = "2027-04-05", cliente = "Bar La Plaza SL"),
            factura("F-2027-0004", "80", vence = "2027-04-20", fecha = "2027-04-05", anulada = true),
            factura("R-2027-0001", "-20", vence = "2027-04-20", fecha = "2027-04-20", rectificativa = true),
            clientes = listOf(cliente("Zapatería Abad"), cliente("Ángel Ruiz"), cliente("Bar La Plaza SL", archivado = true), cliente("Librería Núñez SL"), cliente("andamios Gil")),
            anios = listOf(
                ResumenAnual.vacio(2026).copy(facturado = List(12) { euros("100") }),
                ResumenAnual.vacio(2027).copy(facturado = List(12) { if (it < 4) euros("150") else Importe.CERO }, clientes = List(7) { VentasCliente("C$it", euros("${(7 - it) * 10}"), "c$it") }),
            ),
        ),
        emptyList(),
    )

    private fun numeros(vista: VistaFacturas, texto: String = "", anio: Int? = null) = cartera.filtrar(FiltroFacturas(vista, texto, anio), HOY).map { it.numero.takeLast(9) }

    @Test
    fun `Lo mas atrasado va primero y el anio no esconde deudas`() {
        assertEquals(listOf("2026-0040", "2027-0003", "2027-0002"), numeros(VistaFacturas.PENDIENTES, anio = 2027))
        assertEquals(listOf("2026-0040", "2027-0003"), numeros(VistaFacturas.VENCIDAS))
        assertEquals(listOf("2027-0001"), numeros(VistaFacturas.COBRADAS))
        assertEquals(emptyList<String>(), numeros(VistaFacturas.COBRADAS, anio = 2026))
        assertEquals(listOf("2027-0001"), numeros(VistaFacturas.A_DEVOLVER))
        assertEquals(listOf("2027-0001", "2027-0002", "2027-0004", "2027-0003", "2027-0001"), numeros(VistaFacturas.TODAS, anio = 2027))
        assertEquals(6, numeros(VistaFacturas.TODAS).size)
        assertEquals(listOf(2027, 2026), cartera.aniosConFacturas())
    }

    @Test
    fun `Busca por numero, cliente, NIF e importe`() {
        assertEquals(listOf("2027-0002"), numeros(VistaFacturas.TODAS, "nunez libreria"))
        assertEquals(listOf("2027-0002"), numeros(VistaFacturas.TODAS, "1.234,56"))
        assertEquals(listOf("2027-0002"), numeros(VistaFacturas.TODAS, "1234,56 €"))
        assertEquals(listOf("2027-0003", "2026-0040"), numeros(VistaFacturas.TODAS, "PLAZA"))
        assertEquals(6, numeros(VistaFacturas.TODAS, "b12345674").size)
        assertEquals(listOf("2027-0003"), numeros(VistaFacturas.TODAS, "f-2027-0003"))
        assertEquals(emptyList<String>(), numeros(VistaFacturas.TODAS, "no existe"))
    }

    @Test
    fun `Los clientes van por orden alfabetico espanol y los que deben, por lo que deben`() {
        assertEquals(listOf("andamios Gil", "Ángel Ruiz", "Librería Núñez SL", "Zapatería Abad"), cartera.clientes(VistaClientes.TODOS, "", HOY).map { it.cliente.nombre })
        val deben = cartera.clientes(VistaClientes.DEBEN, "", HOY)
        assertEquals(listOf("Librería Núñez SL" to euros("1234,56"), "Bar La Plaza SL" to euros("130")), deben.map { it.cliente.nombre to it.debe })
        assertEquals(listOf(false, true), deben.map { it.vencido })
        assertEquals(listOf("Ángel Ruiz"), cartera.clientes(VistaClientes.TODOS, "angel", HOY).map { it.cliente.nombre })
        assertEquals(4, cartera.clientes(VistaClientes.TODOS, "000000001", HOY).size)
        assertEquals("14001 Córdoba", cartera.foto.clientes[0].direccionCompleta)
    }

    @Test
    fun `Compara solo los meses terminados`() {
        val e = Estadisticas(cartera, HOY)
        assertEquals(Comparacion(3, euros("450"), euros("300")), e.comparacion(2027))
        assertEquals("+50\u00A0%", e.comparacion(2027)!!.variacion)
        assertNull("De 2025 no hay nada", e.comparacion(2026))
        assertNull("En enero aún no hay ningún mes terminado", Estadisticas(cartera, dia("2027-01-20")).comparacion(2027))
        assertEquals(listOf(2028, 2027, 2026), Estadisticas(cartera, dia("2028-01-02")).anios)
        assertEquals(Importe.CERO, e.anio(1999).totalFacturado)
        assertEquals(1, e.mejorMes(2027))
        assertNull(e.mejorMes(1999))
    }

    @Test
    fun `Los mejores clientes y los demas juntos suman el total`() {
        val e = Estadisticas(cartera, HOY)
        val partes = e.mejoresClientes(2027)
        assertEquals(listOf("C0", "C1", "C2", "C3", "C4", "Otros 2"), partes.map { it.nombre })
        assertEquals(euros("280"), partes.sumar { it.facturado })
        assertEquals(listOf(25, 21, 18, 14, 11, 11), partes.map { it.parte })
        assertEquals("Un «Otros 1» no ahorra nada", 7, e.mejoresClientes(2027, 6).size)
        assertEquals(emptyList<ParteCliente>(), e.mejoresClientes(2026))
    }

    @Test
    fun `El plazo medio pesa mas las facturas grandes`() {
        val c = Cartera(
            foto(
                factura("A", "900", fecha = "2027-01-01", cobros = listOf(cobro("1", "900", "2027-01-31"))),
                factura("B", "100", fecha = "2027-01-01", cobros = listOf(cobro("2", "50", "2027-01-01"), cobro("3", "50", "2027-01-21"))),
                factura("C", "100", fecha = "2027-01-01", cobros = listOf(cobro("4", "50", "2027-04-01"))), // Sin terminar de cobrar: no cuenta
                factura("D", "100", fecha = "2027-01-01", cobros = listOf(cobro("5", "100", "2027-04-01", ClaseCobro.AJUSTE))), // No es dinero
            ),
            emptyList(),
        )
        assertEquals(28, Estadisticas(c, HOY).plazoMedio(2027)) // (900·30 + 50·0 + 50·20) / 1000
        assertNull(Estadisticas(c, HOY).plazoMedio(2026))
    }
}

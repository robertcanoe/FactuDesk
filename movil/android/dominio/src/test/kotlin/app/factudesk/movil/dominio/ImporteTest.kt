package app.factudesk.movil.dominio

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertThrows
import org.junit.Test

class ImporteTest {
    @Test
    fun `Se escribe como en el escritorio`() {
        val casos = mapOf(0L to "0,00", 5L to "0,05", 40L to "0,40", 40_700L to "407,00", 123_456L to "1.234,56", 100_000_000L to "1.000.000,00", -24_200L to "−242,00", -5L to "−0,05", 99_999L to "999,99")
        for ((centimos, texto) in casos) {
            assertEquals(texto, Importe(centimos).cifras)
            assertEquals("Sin partirse entre dos líneas", "$texto\u00A0€", Importe(centimos).texto)
        }
    }

    @Test
    fun `En los graficos va sin centimos`() {
        assertEquals(listOf("0", "1", "1.235", "−242", "0").map { "$it\u00A0€" }, listOf(49L, 50L, 123_456L, -24_200L, -20L).map { Importe(it).redondeado })
    }

    @Test
    fun `Entiende lo que se teclea en el movil`() {
        val casos = mapOf(
            "100" to 10_000L, "100," to 10_000L, "100.5" to 10_050L, "100,5" to 10_050L, "100,05" to 10_005L, "0,01" to 1L, "1.234,56" to 123_456L, "1.234" to 123_400L, "1234.56" to 123_456L,
            "12.345.678,9" to 1_234_567_890L, " 407,00 € " to 40_700L, "407,00\u00A0€" to 40_700L, "0" to 0L,
        )
        for ((texto, centimos) in casos) assertEquals(texto, Importe(centimos), Importe.leer(texto))
        for (no in listOf("", ",", "-5", "1,234", "12a", "1.2.3", "100,555", "1..2", "€", "9999999999", "1 2 3x")) assertNull("«$no»", Importe.leer(no))
    }

    @Test
    fun `Lo que se escribe se vuelve a leer igual`() {
        for (c in 0L..200_000L step 37) assertEquals(Importe(c), Importe.leer(Importe(c).texto))
    }

    @Test
    fun `No pierde centimos ni se desborda en silencio`() {
        assertEquals(Importe(30), Importe(10) + Importe(20))
        assertEquals(Importe(100_000), List(10_000) { Importe(10) }.sumar { it })
        assertThrows(ArithmeticException::class.java) { Importe(Long.MAX_VALUE) + Importe(1) }
    }
}

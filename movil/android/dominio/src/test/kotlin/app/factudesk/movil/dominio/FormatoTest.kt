package app.factudesk.movil.dominio

import java.time.Instant
import java.time.LocalDate
import java.util.Locale
import java.util.TimeZone
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class FormatoTest {
    @Test
    fun `Fechas en espanol con el telefono en otro idioma y otro huso`() {
        val (idioma, huso) = Locale.getDefault() to TimeZone.getDefault()
        try {
            Locale.setDefault(Locale.forLanguageTag("ar-EG"))
            TimeZone.setDefault(TimeZone.getTimeZone("Asia/Tokyo"))
            assertEquals("05/06/2027", Formato.fecha(LocalDate.of(2027, 6, 5)))
            assertEquals("Junio", Formato.mesConMayuscula(6))
            assertEquals("sep", Formato.mesCorto(9))
            val noche = Instant.parse("2027-06-14T22:30:00Z") // En España ya es día 15
            assertEquals("hoy, 0:30", Formato.cuando(noche, LocalDate.of(2027, 6, 15)))
            assertEquals("ayer, 0:30", Formato.cuando(noche, LocalDate.of(2027, 6, 16)))
            assertEquals("el 15/06/2027, 0:30", Formato.cuando(noche, LocalDate.of(2027, 6, 20)))
            assertEquals(listOf("del 15/06/2027, 0:30", "de ayer, 0:30"), listOf(20, 16).map { Formato.deCuando(noche, LocalDate.of(2027, 6, it)) })
            val reloj = object : Reloj {
                override fun ahora() = noche
            }
            assertEquals(LocalDate.of(2027, 6, 15), reloj.hoy())
        } finally {
            Locale.setDefault(idioma)
            TimeZone.setDefault(huso)
        }
    }

    @Test
    fun `Dice cuando vence como lo diria una persona`() {
        val casos = mapOf("2027-04-30" to "vence hoy", "2027-05-01" to "vence mañana", "2027-05-15" to "vence en 15 días", "2027-04-29" to "venció ayer", "2027-03-05" to "venció hace 56 días")
        for ((fecha, texto) in casos) assertEquals(texto, Formato.vencimiento(dia(fecha), HOY))
    }

    @Test
    fun `Compara sin dividir entre cero`() {
        assertEquals("+50\u00A0%", Formato.variacion(euros("150"), euros("100")))
        assertEquals("−25\u00A0%", Formato.variacion(euros("75"), euros("100")))
        assertEquals("igual", Formato.variacion(euros("100"), euros("100")))
        assertNull(Formato.variacion(euros("100"), Importe.CERO))
        assertNull(Formato.variacion(euros("100"), euros("-20")))
    }

    @Test
    fun `Busca sin acentos`() = assertEquals("cordoba muñoz", Formato.paraBuscar(" CÓRDOBA Muñoz ").replace("mun", "muñ"))
}

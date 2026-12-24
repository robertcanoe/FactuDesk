package app.factudesk.movil.dominio

import java.text.Normalizer
import java.time.Duration
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.time.temporal.ChronoUnit

/** La hora de la app. En los datos de ejemplo y en las pruebas es otra. */
interface Reloj {
    fun ahora(): Instant

    /** Siempre el día de la península, que es el del domicilio fiscal, aunque el móvil esté de viaje. */
    fun hoy(): LocalDate = ahora().atZone(MADRID).toLocalDate()

    companion object {
        val MADRID: ZoneId = ZoneId.of("Europe/Madrid")
        val SISTEMA = object : Reloj {
            override fun ahora(): Instant = Instant.now()
        }
    }
}

/** Fechas y textos como los escribe el escritorio, en español tenga el idioma que tenga el teléfono. */
object Formato {
    private val MESES = listOf("enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre")

    /** «15/06/2027». */
    fun fecha(f: LocalDate) = "${dos(f.dayOfMonth)}/${dos(f.monthValue)}/${f.year}"

    fun hora(t: Instant): String = t.atZone(Reloj.MADRID).let { "${it.hour}:${dos(it.minute)}" }

    fun mes(numero: Int) = MESES[numero - 1]

    /** «ene», «feb»… */
    fun mesCorto(numero: Int) = MESES[numero - 1].take(3)

    fun mesConMayuscula(numero: Int) = mes(numero).replaceFirstChar { it.uppercaseChar() }

    /** «hoy, 18:40», «ayer, 20:30» o «el 12/06/2027, 9:05». */
    fun cuando(t: Instant, hoy: LocalDate): String {
        val dia = t.atZone(Reloj.MADRID).toLocalDate()
        return when (dia) {
            hoy -> "hoy"
            hoy.minusDays(1) -> "ayer"
            else -> "el ${fecha(dia)}"
        } + ", ${hora(t)}"
    }

    /** «de ayer, 20:30» o «del 12/06/2027, 9:05». */
    fun deCuando(t: Instant, hoy: LocalDate) = "de ${cuando(t, hoy)}".replace("de el ", "del ")

    /** «vence hoy», «venció hace 11 días», «vence en 3 días». */
    fun vencimiento(vence: LocalDate, hoy: LocalDate): String {
        val dias = ChronoUnit.DAYS.between(hoy, vence).toInt()
        return when {
            dias == 0 -> "vence hoy"
            dias == 1 -> "vence mañana"
            dias > 1 -> "vence en $dias días"
            dias == -1 -> "venció ayer"
            else -> "venció hace ${-dias} días"
        }
    }

    fun dias(d: Duration) = plural(d.toDays().toInt(), "día", "días")

    /** «1 factura», «3 facturas». */
    fun plural(n: Int, uno: String, varios: String) = "$n ${if (n == 1) uno else varios}"

    /** «12,5 %» a partir de «12.5». */
    fun porcentaje(texto: String) = texto.replace('.', ',') + "\u00A0%"

    /** «+12 %», «−3 %» o nulo si no hay con qué comparar. */
    fun variacion(ahora: Importe, antes: Importe): String? {
        if (!antes.esPositivo) return null
        val p = Math.round((ahora - antes).centimos * 100.0 / antes.centimos)
        return if (p > 0) "+$p\u00A0%" else if (p < 0) "−${-p}\u00A0%" else "igual"
    }

    /** Sin acentos ni mayúsculas, para buscar «cordoba» y encontrar «Córdoba». */
    fun paraBuscar(texto: String): String = Normalizer.normalize(texto, Normalizer.Form.NFD).replace(TILDES, "").lowercase().trim()

    // Sin «format»: con el teléfono en árabe escribiría otras cifras
    private fun dos(n: Int) = n.toString().padStart(2, '0')

    private val TILDES = Regex("\\p{Mn}+")
}

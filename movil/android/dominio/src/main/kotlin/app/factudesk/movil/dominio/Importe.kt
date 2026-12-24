package app.factudesk.movil.dominio

/** Dinero, en céntimos enteros. Nunca en decimales de coma flotante: 0,1 + 0,2 tiene que dar 0,3. */
@JvmInline
value class Importe(val centimos: Long) : Comparable<Importe> {
    operator fun plus(otro: Importe) = Importe(Math.addExact(centimos, otro.centimos))

    operator fun minus(otro: Importe) = Importe(Math.subtractExact(centimos, otro.centimos))

    operator fun unaryMinus() = Importe(-centimos)

    override fun compareTo(other: Importe) = centimos.compareTo(other.centimos)

    /** Sin signo. A mano, porque la función de Java no existe en los Android antiguos. */
    val absoluto: Importe get() = if (centimos < 0) Importe(Math.negateExact(centimos)) else this

    val esCero get() = centimos == 0L
    val esPositivo get() = centimos > 0
    val esNegativo get() = centimos < 0

    /** «1.234,56 €», siempre con el punto de los miles y sin partirse entre dos líneas. */
    val texto: String get() = "$cifras\u00A0€"

    /** «1.234,56». */
    val cifras: String
        get() {
            val c = absoluto.centimos
            return (if (centimos < 0) "−" else "") + miles(c / 100) + "," + (c % 100).toString().padStart(2, '0')
        }

    /** «1.235 €», para gráficos y cifras grandes. */
    val redondeado: String get() = "${euros()}\u00A0€"

    private fun euros(): String {
        val enteros = (absoluto.centimos + 50) / 100
        return (if (centimos < 0 && enteros != 0L) "−" else "") + miles(enteros)
    }

    override fun toString() = texto

    companion object {
        val CERO = Importe(0)
        private val ESCRITO = Regex("""(\d{1,9})(?:[.,](\d{0,2}))?""")

        /**
         * Lo que se escribe en el teclado del móvil: «100», «100,5», «100.50» o «1.234,56». Nulo si no es un importe.
         * El último separador, si le siguen una o dos cifras, son los decimales.
         */
        fun leer(texto: String): Importe? {
            val limpio = texto.filterNot { it == '€' || it.isWhitespace() || it == '\u00A0' }
            val conMiles = Regex("""\d{1,3}(\.\d{3})+(,\d{0,2})?""").matches(limpio)
            val (euros, decimales) = ESCRITO.matchEntire(if (conMiles) limpio.replace(".", "") else limpio)?.destructured ?: return null
            return Importe(euros.toLong() * 100 + decimales.padEnd(2, '0').toLong())
        }

        private fun miles(n: Long) = n.toString().reversed().chunked(3).joinToString(".").reversed()
    }
}

inline fun <T> Iterable<T>.sumar(de: (T) -> Importe): Importe = Importe(sumOf { de(it).centimos })

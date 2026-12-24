package app.factudesk.movil.dominio

import java.time.LocalDate

/** Lo facturado en los meses ya terminados, frente a los mismos meses del año anterior. */
data class Comparacion(val hastaMes: Int, val ahora: Importe, val antes: Importe) {
    val variacion get() = Formato.variacion(ahora, antes)
}

/** @property parte Cuánto representa del total del año, de 0 a 100. */
data class ParteCliente(val nombre: String, val facturado: Importe, val parte: Int, val cliente: String?)

/** Resúmenes para la pantalla de estadísticas. Las cifras son las del ordenador; aquí solo se comparan y se ordenan. */
class Estadisticas(private val cartera: Cartera, private val hoy: LocalDate) {
    /** Del más reciente al más antiguo, y siempre con el actual. */
    val anios: List<Int> = (cartera.foto.anios.map { it.anio } + hoy.year).distinct().sortedDescending()

    fun anio(anio: Int): ResumenAnual = cartera.foto.anios.firstOrNull { it.anio == anio } ?: ResumenAnual.vacio(anio)

    /** Del año en curso solo cuentan los meses terminados: medio mes contra uno entero no dice nada. */
    fun comparacion(anio: Int): Comparacion? {
        val hasta = if (anio == hoy.year) hoy.monthValue - 1 else 12
        val antes = cartera.foto.anios.firstOrNull { it.anio == anio - 1 } ?: return null
        if (hasta == 0) return null
        return Comparacion(hasta, anio(anio).facturado.take(hasta).sumar { it }, antes.facturado.take(hasta).sumar { it }).takeIf { it.antes.esPositivo }
    }

    /** Los que más facturan y, juntos, los demás. */
    fun mejoresClientes(anio: Int, cuantos: Int = 5): List<ParteCliente> {
        val todos = anio(anio).clientes.filter { it.facturado.esPositivo }.sortedByDescending { it.facturado }
        val total = todos.sumar { it.facturado }
        if (!total.esPositivo) return emptyList()
        fun parte(i: Importe) = Math.round(i.centimos * 100.0 / total.centimos).toInt()
        val primeros = todos.take(if (todos.size == cuantos + 1) cuantos + 1 else cuantos)
        val resto = todos.drop(primeros.size)
        return primeros.map { ParteCliente(it.nombre, it.facturado, parte(it.facturado), it.cliente) } +
            if (resto.isEmpty()) emptyList() else listOf(resto.sumar { it.facturado }.let { ParteCliente("Otros ${resto.size}", it, parte(it), null) })
    }

    /** Días que se tarda en cobrar, de media y según el importe. Solo con facturas de ese año ya cobradas del todo. */
    fun plazoMedio(anio: Int): Int? {
        val cobros = cartera.foto.facturas.filter { it.fecha.year == anio && !it.rectificativa && it.aPagar.esPositivo && it.situacion(hoy) == Situacion.COBRADA }
            .flatMap { f -> f.cobros.filter { !it.anulado && it.clase == ClaseCobro.COBRO }.map { it.importe.centimos to it.fecha.toEpochDay() - f.fecha.toEpochDay() } }
        val total = cobros.sumOf { it.first }
        return if (total == 0L) null else Math.round(cobros.sumOf { (importe, dias) -> importe.toDouble() * dias } / total).toInt()
    }

    /** El mejor mes del año, o nulo si no se ha facturado nada. */
    fun mejorMes(anio: Int): Int? = anio(anio).facturado.withIndex().maxBy { it.value }.takeIf { it.value.esPositivo }?.let { it.index + 1 }
}

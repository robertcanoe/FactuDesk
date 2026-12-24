package app.factudesk.movil.dominio

import java.time.Instant
import java.time.LocalDate

/** A qué factura se refiere una orden. El ordenador comprueba que coinciden los tres datos. */
data class FacturaCitada(val uid: String, val numero: String, val fecha: LocalDate)

/** Lo que el móvil le pide al ordenador. Son las únicas tres cosas que puede pedir: ninguna crea ni cambia una factura. */
sealed interface Orden {
    val uid: String
    val creadaEn: Instant

    data class Cobrar(
        override val uid: String,
        override val creadaEn: Instant,
        val factura: FacturaCitada,
        val importe: Importe,
        val fecha: LocalDate,
        val formaPago: Long?,
        val nota: String?,
    ) : Orden

    data class Deshacer(override val uid: String, override val creadaEn: Instant, val cobro: String, val factura: FacturaCitada) : Orden

    /** Contesta a una duda del ordenador: «sí, apúntalo» o «no, descártalo». */
    data class Responder(override val uid: String, override val creadaEn: Instant, val cobro: String, val apuntar: Boolean) : Orden
}

/** Qué ha sido de un cobro hecho en este móvil. */
enum class EstadoApunte {
    /** Guardado en el móvil. El ordenador aún no lo ha recogido. */
    POR_LLEGAR,
    APUNTADO,

    /** El ordenador no lo tiene claro y pregunta. No ha cambiado ningún importe. */
    DUDA,
    DESCARTADO,
}

data class Apunte(val orden: Orden.Cobrar, val estado: EstadoApunte, val motivo: Respuesta.Motivo?, val clienteNombre: String?, val facturaNueva: Referencia?) {
    val uid get() = orden.uid
}

/** Los datos del ordenador con lo que se ha apuntado en este móvil encima. Es lo que se ve en pantalla. */
class Cartera(val foto: Foto, ordenes: List<Orden>) {
    val facturas: List<Factura>
    val apuntes: List<Apunte>

    /** Cobros que en el ordenador todavía constan, pero que ya se han deshecho en este móvil. */
    val deshaciendo: Set<String>
    private val porUid: Map<String, Factura>
    private val porCliente: Map<String?, List<Factura>>

    init {
        val cobros = ordenes.filterIsInstance<Orden.Cobrar>()
        val deshechos = ordenes.filterIsInstance<Orden.Deshacer>()
        val respondidas = ordenes.filterIsInstance<Orden.Responder>().associateBy { it.cobro }
        val enOrdenador = foto.facturas.flatMap { it.cobros }.associateBy { it.uid }

        fun estado(o: Orden.Cobrar): EstadoApunte {
            val deshecho = deshechos.any { it.cobro == o.uid }
            enOrdenador[o.uid]?.let { return if (it.anulado || deshecho) EstadoApunte.DESCARTADO else EstadoApunte.APUNTADO }
            if (deshecho) return EstadoApunte.DESCARTADO
            return when (foto.respuestas[o.uid]?.estado) {
                Respuesta.Estado.DESCARTADA -> EstadoApunte.DESCARTADO
                // Ya se ha contestado, pero el ordenador aún no ha leído la respuesta
                Respuesta.Estado.POR_REVISAR -> respondidas[o.uid].let { if (it == null || respondidaAntes(it, foto.respuestas)) EstadoApunte.DUDA else if (it.apuntar) EstadoApunte.POR_LLEGAR else EstadoApunte.DESCARTADO }
                // Aplicada y fuera de las facturas no puede ser: van en la misma foto. Si pasara, se sigue contando
                else -> EstadoApunte.POR_LLEGAR
            }
        }

        val estados = cobros.map { it to estado(it) }
        val porLlegar = HashMap<String, Importe>()
        fun sumar(factura: String, importe: Importe) = porLlegar.merge(factura, importe, Importe::plus)
        estados.filter { it.second == EstadoApunte.POR_LLEGAR }.forEach { (o, _) -> sumar(o.factura.uid, o.importe) }
        // Deshecho en el móvil, pero en el ordenador todavía consta
        val porDeshacer = deshechos.distinctBy { it.cobro }.filter { enOrdenador[it.cobro]?.anulado == false }
        porDeshacer.forEach { d -> sumar(d.factura.uid, -enOrdenador.getValue(d.cobro).importe) }
        deshaciendo = porDeshacer.mapTo(HashSet()) { it.cobro }

        facturas = foto.facturas.map { f -> porLlegar[f.uid]?.let { f.copy(porLlegar = it) } ?: f }
        porUid = facturas.associateBy { it.uid }
        porCliente = facturas.groupBy { it.cliente }
        apuntes = estados.map { (o, e) ->
            val f = porUid[o.factura.uid]
            val nueva = f?.corregidaPor?.firstOrNull { r -> porUid[r.uid]?.pendiente?.esPositivo == true }
            Apunte(o, e, foto.respuestas[o.uid]?.motivo?.takeIf { e == EstadoApunte.DUDA || e == EstadoApunte.DESCARTADO }, f?.clienteNombre, nueva)
        }.sortedByDescending { it.orden.creadaEn }
    }

    fun factura(uid: String): Factura? = porUid[uid]

    fun deCliente(uid: String): List<Factura> = porCliente[uid].orEmpty()

    fun pendientes(): List<Factura> = facturas.filter { it.pendiente.esPositivo }

    val pendiente: Importe get() = pendientes().sumar { it.pendiente }

    fun vencidas(hoy: LocalDate): List<Factura> = facturas.filter { it.estaVencida(hoy) }

    fun debe(cliente: String): Importe = deCliente(cliente).filter { it.pendiente.esPositivo }.sumar { it.pendiente }

    /** Cobros hechos en este móvil que el ordenador aún no ha apuntado, y los que ha dejado por revisar. */
    val porLlegar get() = apuntes.count { it.estado == EstadoApunte.POR_LLEGAR }
    val dudas get() = apuntes.filter { it.estado == EstadoApunte.DUDA }

    /** Lo cobrado cada mes del año, contando lo que está por llegar. */
    fun cobradoPorMeses(anio: Int): List<Importe> {
        val delOrdenador = foto.anios.firstOrNull { it.anio == anio }?.cobrado ?: List(12) { Importe.CERO }
        val mios = apuntes.filter { it.estado == EstadoApunte.POR_LLEGAR && it.orden.fecha.year == anio }
        return delOrdenador.mapIndexed { i, importe -> importe + mios.filter { it.orden.fecha.monthValue == i + 1 }.sumar { it.orden.importe } }
    }

    private companion object {
        /** El ordenador leyó esta respuesta y aun así tiene una duda: es otra, y hay que volver a preguntar. */
        fun respondidaAntes(r: Orden.Responder, respuestas: Map<String, Respuesta>) = r.uid in respuestas
    }
}

/** Lo que se comprueba en el móvil antes de guardar un cobro. El ordenador lo vuelve a comprobar todo. */
object ReglasCobro {
    /** Límite legal de los pagos en efectivo en los que interviene un empresario o profesional (Ley 7/2012, art. 7). */
    val LIMITE_EFECTIVO = Importe(100_000)

    /** Por qué no se puede apuntar, o nulo si se puede. */
    fun impedimento(factura: Factura, importe: Importe?, fecha: LocalDate, hoy: LocalDate): String? = when {
        !factura.pendiente.esPositivo -> "Esta factura no tiene nada pendiente."
        importe == null || !importe.esPositivo -> "Escribe el importe."
        importe > factura.pendiente -> "Es más de lo que se debe: quedan ${factura.pendiente.texto}. Si te han pagado de más, apúntalo en el ordenador."
        fecha > hoy -> "La fecha no puede ser posterior a hoy."
        fecha < hoy.minusYears(10) -> "Revisa la fecha."
        else -> null
    }

    /** «Quedará cobrada del todo» o «Quedarán pendientes 184,00 €». */
    fun efecto(factura: Factura, importe: Importe): String = (factura.pendiente - importe).let { if (it.esPositivo) "Quedarán pendientes ${it.texto}." else "Quedará cobrada del todo." }

    /** Hay que preguntarlo: la ley mira el importe de la factura, aunque se pague en varias veces. */
    fun superaLimiteEfectivo(factura: Factura, forma: FormaPago?): Boolean = forma?.efectivo == true && factura.total.absoluto >= LIMITE_EFECTIVO

    /** Un cobro reciente e igual en la misma factura: quizá ya se apuntó. */
    fun parecido(factura: Factura, importe: Importe, fecha: LocalDate): Cobro? = factura.cobros.firstOrNull {
        !it.anulado && it.clase == ClaseCobro.COBRO && it.importe == importe && Math.abs(it.fecha.toEpochDay() - fecha.toEpochDay()) <= 3
    }
}

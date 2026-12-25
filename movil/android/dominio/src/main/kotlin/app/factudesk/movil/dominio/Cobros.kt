package app.factudesk.movil.dominio

import java.time.Instant
import java.time.LocalDate
import java.util.UUID

/** El mismo identificador para lo mismo, por muchas veces que se pida. */
fun unoSolo(vararg de: Any?): String = UUID.nameUUIDFromBytes(de.joinToString("|").encodeToByteArray()).toString()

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

    /**
     * Contesta a una duda del ordenador: «sí, apúntalo» o «no, descártalo».
     * @property pregunta Cuándo la hizo. Si después ha preguntado otra cosa, esta respuesta no vale para ella.
     */
    data class Responder(override val uid: String, override val creadaEn: Instant, val cobro: String, val apuntar: Boolean, val pregunta: Instant? = null) : Orden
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

/** @property pregunta En una duda, cuándo la preguntó el ordenador. Hay que decírselo al contestar. */
data class Apunte(val orden: Orden.Cobrar, val estado: EstadoApunte, val motivo: Respuesta.Motivo?, val clienteNombre: String?, val facturaNueva: Referencia?, val pregunta: Instant? = null) {
    val uid get() = orden.uid
}

/**
 * Los datos del ordenador con lo que se ha apuntado en este móvil encima. Es lo que se ve en pantalla.
 * @param cerradas Las órdenes que el ordenador ya descartó. Siguen descartadas aunque él deje de recordarlo.
 */
class Cartera(val foto: Foto, ordenes: List<Orden>, cerradas: Set<String> = emptySet()) {
    val facturas: List<Factura>

    /** Los cobros de este móvil, y los de otro que esperan una respuesta: quien lo apuntó puede haberlo perdido. */
    val apuntes: List<Apunte>

    /** Cobros que en el ordenador todavía constan, pero que ya se han deshecho en este móvil. */
    val deshaciendo: Set<String>
    private val cobrosPorDeshacer: List<Cobro>

    /** De cada cobro por llegar, lo que va a contar: lo que el ordenador no tiene ya cobrado por otro lado. Si se ha dicho que se apunte de todas formas, entero. */
    private val contaran: Map<String, Importe>
    private val porUid: Map<String, Factura>
    private val porCliente: Map<String?, List<Factura>>

    init {
        val mios = ordenes.filterIsInstance<Orden.Cobrar>()
        val cobros = mios + mios.mapTo(HashSet()) { it.uid }.let { ya -> foto.respuestas.values.mapNotNull { it.cobro }.filter { it.uid !in ya } }
        val deshechos = ordenes.filterIsInstance<Orden.Deshacer>()
        val respondidas = ordenes.filterIsInstance<Orden.Responder>().associateBy { it.cobro }
        val enOrdenador = foto.facturas.flatMap { it.cobros }.associateBy { it.uid }

        fun estado(o: Orden.Cobrar): EstadoApunte {
            val deshecho = deshechos.any { it.cobro == o.uid }
            enOrdenador[o.uid]?.let { return if (it.anulado || deshecho) EstadoApunte.DESCARTADO else EstadoApunte.APUNTADO }
            if (deshecho || o.uid in cerradas) return EstadoApunte.DESCARTADO
            val respuesta = foto.respuestas[o.uid]
            return when (respuesta?.estado) {
                Respuesta.Estado.DESCARTADA -> EstadoApunte.DESCARTADO
                // Ya se ha contestado, pero el ordenador aún no ha leído la respuesta
                Respuesta.Estado.POR_REVISAR -> respondidas[o.uid]?.takeIf { it.sirveAhora(respuesta) }.let { if (it == null) EstadoApunte.DUDA else if (it.apuntar) EstadoApunte.POR_LLEGAR else EstadoApunte.DESCARTADO }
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
        cobrosPorDeshacer = porDeshacer.map { enOrdenador.getValue(it.cobro) }
        val falta = foto.facturas.associateTo(HashMap()) { it.uid to it.aPagar - it.cobrado }
        porDeshacer.forEach { d -> falta.computeIfPresent(d.factura.uid) { _, f -> f + enOrdenador.getValue(d.cobro).importe } }
        contaran = estados.filter { it.second == EstadoApunte.POR_LLEGAR }.associate { (o, _) ->
            val cabe = maxOf(falta[o.factura.uid] ?: o.importe, Importe.CERO)
            falta.computeIfPresent(o.factura.uid) { _, f -> f - o.importe }
            o.uid to if (respondidas[o.uid]?.apuntar == true) o.importe else minOf(o.importe, cabe)
        }

        facturas = foto.facturas.map { f -> porLlegar[f.uid]?.let { f.copy(porLlegar = it) } ?: f }
        porUid = facturas.associateBy { it.uid }
        porCliente = facturas.groupBy { it.cliente }
        apuntes = estados.map { (o, e) ->
            val f = porUid[o.factura.uid]
            val nueva = f?.let(::laQueDebe)
            val respuesta = foto.respuestas[o.uid]
            Apunte(o, e, respuesta?.motivo?.takeIf { e == EstadoApunte.DUDA || e == EstadoApunte.DESCARTADO }, f?.clienteNombre, nueva, respuesta?.en?.takeIf { e == EstadoApunte.DUDA })
        }.sortedByDescending { it.orden.creadaEn }
    }

    fun factura(uid: String): Factura? = porUid[uid]

    /** La que la corrige y aún debe algo. Puede que se haya corregido más de una vez. */
    private fun laQueDebe(f: Factura): Referencia? {
        val vistas = hashSetOf(f.uid)
        var siguientes = f.corregidaPor
        while (siguientes.isNotEmpty()) {
            siguientes.firstOrNull { porUid[it.uid]?.pendiente?.esPositivo == true }?.let { return it }
            siguientes = siguientes.filter { vistas.add(it.uid) }.flatMap { porUid[it.uid]?.corregidaPor.orEmpty() }
        }
        return null
    }

    fun deCliente(uid: String): List<Factura> = porCliente[uid].orEmpty()

    fun pendientes(): List<Factura> = facturas.filter { it.pendiente.esPositivo }

    val pendiente: Importe get() = pendientes().sumar { it.pendiente }

    fun vencidas(hoy: LocalDate): List<Factura> = facturas.filter { it.estaVencida(hoy) }

    fun debe(cliente: String): Importe = deCliente(cliente).filter { it.pendiente.esPositivo }.sumar { it.pendiente }

    /** Cobros hechos en este móvil que el ordenador aún no ha apuntado, y los que ha dejado por revisar. */
    val porLlegar get() = apuntes.count { it.estado == EstadoApunte.POR_LLEGAR }
    val dudas get() = apuntes.filter { it.estado == EstadoApunte.DUDA }

    /**
     * A cada pregunta, una respuesta: su identificador sale de ella. Si no, tocar dos veces contestaría también a la siguiente, que no ha visto nadie, y
     * podría apuntar un cobro repetido. Solo hay otra si el ordenador ya leyó la primera y sigue esperando: una duda nunca puede quedarse sin salida.
     */
    fun contestar(duda: Apunte, apuntar: Boolean, ahora: Instant): Orden.Responder {
        val espera = foto.respuestas[duda.uid]?.estado == Respuesta.Estado.POR_REVISAR
        val uid = generateSequence(1) { it + 1 }.map { unoSolo(duda.uid, duda.pregunta, it) }.first { !espera || it !in foto.respuestas }
        return Orden.Responder(uid, ahora, duda.uid, apuntar, duda.pregunta)
    }

    /** Un cobro reciente e igual en la misma factura, lo tenga ya el ordenador o esté por llegar: quizá ya se apuntó. */
    fun parecido(factura: Factura, importe: Importe, fecha: LocalDate): Cobro? {
        val mios = apuntes.filter { it.estado == EstadoApunte.POR_LLEGAR && it.orden.factura.uid == factura.uid }.map { it.orden }
        return ReglasCobro.parecido(factura.copy(cobros = factura.cobros + mios.map { Cobro(it.uid, ClaseCobro.COBRO, it.fecha, it.importe, null, it.nota, anulado = false, motivoAnulacion = null, delMovil = true) }), importe, fecha)
    }

    /** Lo cobrado cada mes del año, contando lo que está por llegar y sin lo que se ha deshecho aquí. */
    fun cobradoPorMeses(anio: Int): List<Importe> {
        val delOrdenador = foto.anios.firstOrNull { it.anio == anio }?.cobrado ?: List(12) { Importe.CERO }
        val mios = apuntes.filter { it.estado == EstadoApunte.POR_LLEGAR && it.orden.fecha.year == anio }
        val deshechos = cobrosPorDeshacer.filter { it.fecha.year == anio }
        return delOrdenador.mapIndexed { i, importe -> importe + mios.filter { it.orden.fecha.monthValue == i + 1 }.sumar { contaran.getValue(it.uid) } - deshechos.filter { it.fecha.monthValue == i + 1 }.sumar { it.importe } }
    }

    /** Si el ordenador ya la leyó y aun así tiene una duda, o si después ha preguntado otra cosa, hay que volver a contestar. */
    private fun Orden.Responder.sirveAhora(duda: Respuesta) = uid !in foto.respuestas && (pregunta == null || pregunta == duda.en)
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

package app.factudesk.movil.datos.contrato

import app.factudesk.movil.dominio.FacturaCitada
import app.factudesk.movil.dominio.Importe
import app.factudesk.movil.dominio.Orden
import java.io.ByteArrayInputStream
import java.io.ByteArrayOutputStream
import java.io.IOException
import java.util.zip.GZIPInputStream
import java.util.zip.GZIPOutputStream
import kotlinx.serialization.ExperimentalSerializationApi
import kotlinx.serialization.KSerializer
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json

/** Lo que el móvil pide al ordenador. */
@Serializable
internal data class Operacion(
    val formato: Int,
    val tipo: Tipo,
    val uid: String,
    val creadaEn: Momento,
    val factura: String? = null,
    val numero: String? = null,
    val fechaFactura: Dia? = null,
    val importe: Long? = null,
    val fecha: Dia? = null,
    val formaPago: Long? = null,
    val nota: String? = null,
    val sobre: String? = null,
    val decision: Decision? = null,

    /** A qué pregunta contesta: el momento en que se hizo. */
    val pregunta: Momento? = null,

    /** De qué datos era. Los cobros de prueba no llegan nunca a los de verdad. */
    val edicion: PaqueteResumen.Edicion? = null,
) {
    enum class Tipo { COBRO, ANULAR_COBRO, RESOLVER }

    enum class Decision { APLICAR, DESCARTAR }

    fun aOrden(): Orden = when (tipo) {
        Tipo.COBRO -> Orden.Cobrar(uid, creadaEn, citada(), Importe(importe!!), fecha!!, formaPago, nota)
        Tipo.ANULAR_COBRO -> Orden.Deshacer(uid, creadaEn, sobre!!, citada())
        Tipo.RESOLVER -> Orden.Responder(uid, creadaEn, sobre!!, decision == Decision.APLICAR, pregunta)
    }

    private fun citada() = FacturaCitada(factura!!, numero!!, fechaFactura!!)

    companion object {
        fun de(o: Orden, edicion: PaqueteResumen.Edicion?): Operacion = when (o) {
            is Orden.Cobrar -> Operacion(FORMATO, Tipo.COBRO, o.uid, o.creadaEn, o.factura.uid, o.factura.numero, o.factura.fecha, o.importe.centimos, o.fecha, o.formaPago, o.nota)
            is Orden.Deshacer -> Operacion(FORMATO, Tipo.ANULAR_COBRO, o.uid, o.creadaEn, o.factura.uid, o.factura.numero, o.factura.fecha, sobre = o.cobro)
            is Orden.Responder -> Operacion(FORMATO, Tipo.RESOLVER, o.uid, o.creadaEn, sobre = o.cobro, decision = if (o.apuntar) Decision.APLICAR else Decision.DESCARTAR, pregunta = o.pregunta)
        }.copy(edicion = edicion)
    }
}

internal const val FORMATO = 1

/** JSON comprimido, como en el Enlace. */
internal object Empaquetado {
    private const val MAXIMO = 32 * 1024 * 1024

    @OptIn(ExperimentalSerializationApi::class)
    private val json = Json {
        ignoreUnknownKeys = true
        explicitNulls = false
    }

    fun <T> cerrar(serializador: KSerializer<T>, dato: T): ByteArray = ByteArrayOutputStream().also { salida ->
        GZIPOutputStream(salida).use { it.write(json.encodeToString(serializador, dato).encodeToByteArray()) }
    }.toByteArray()

    fun <T> abrir(serializador: KSerializer<T>, comprimido: ByteArray): T = json.decodeFromString(serializador, descomprimir(comprimido).decodeToString())

    /** Con un límite: unos pocos bytes comprimidos podrían llenar la memoria del teléfono. */
    private fun descomprimir(comprimido: ByteArray): ByteArray = GZIPInputStream(ByteArrayInputStream(comprimido)).use { entrada ->
        val salida = ByteArrayOutputStream(comprimido.size * 4)
        val trozo = ByteArray(16 * 1024)
        var leidos = entrada.read(trozo)
        while (leidos >= 0) {
            if (salida.size() + leidos > MAXIMO) throw IOException("Ocupa demasiado al descomprimirlo")
            salida.write(trozo, 0, leidos)
            leidos = entrada.read(trozo)
        }
        salida.toByteArray()
    }
}

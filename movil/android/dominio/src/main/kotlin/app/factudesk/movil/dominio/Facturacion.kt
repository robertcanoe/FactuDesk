package app.factudesk.movil.dominio

import java.time.Instant
import java.time.LocalDate

/** Cómo va el cobro de una factura. Las mismas etiquetas que en el escritorio. */
enum class Situacion { PENDIENTE, PARCIAL, VENCIDA, COBRADA, A_DEVOLVER, ANULADA }

data class Linea(val descripcion: String, val cantidad: String?, val unidad: String?, val precio: String?, val descuento: String?, val importe: Importe?, val iva: String?)

data class Referencia(val uid: String, val numero: String)

/** Un PDF que se puede pedir. [suma] es el SHA-256 del original: se comprueba que es exactamente ese. */
data class Documento(val id: String, val nombre: String, val tamano: Int, val suma: String)

enum class ClaseCobro {
    COBRO,
    DEVOLUCION,

    /** Saldo que el programa pasa de una factura a otra al corregirla. No es dinero. */
    AJUSTE,
}

data class Cobro(
    val uid: String,
    val clase: ClaseCobro,
    val fecha: LocalDate,
    val importe: Importe,
    val forma: String?,
    val nota: String?,
    val anulado: Boolean,
    val motivoAnulacion: String?,

    /** Se apuntó desde un móvil: se puede deshacer desde él. */
    val delMovil: Boolean,
)

data class Factura(
    val uid: String,
    val numero: String,
    val anulada: Boolean,
    val rectificativa: Boolean,
    val fecha: LocalDate,
    val fechaTrabajo: LocalDate?,
    val vence: LocalDate?,
    val cliente: String?,
    val clienteNombre: String,
    val clienteNif: String?,
    val base: Importe,
    val iva: Importe,
    val recargo: Importe,
    val total: Importe,
    val porcentajeRetencion: String?,
    val retencion: Importe,
    val suplidos: Importe,

    /** Lo que paga el cliente: el total, menos la retención, más los suplidos. */
    val aPagar: Importe,

    /** Lo cobrado según el ordenador. */
    val cobrado: Importe,
    val formaPago: String?,
    val observaciones: String?,
    val lineas: List<Linea>,
    val cobros: List<Cobro>,
    val corrige: List<Referencia>,
    val corregidaPor: List<Referencia>,
    val pdf: Documento?,

    /** Lo que se ha apuntado en este móvil y el ordenador aún no ha recogido. Negativo si se ha deshecho un cobro. */
    val porLlegar: Importe = Importe.CERO,
) {
    /**
     * Lo que falta por cobrar, contando ya lo apuntado en el móvil. Negativo si hay que devolver. Lo que está por llegar no hace devolver nada: puede
     * ser el mismo cobro que ya consta en el ordenador, y hasta que él lo diga no se sabe.
     */
    val pendiente: Importe
        get() {
            if (anulada) return Importe.CERO
            val enOrdenador = aPagar - cobrado
            return maxOf(enOrdenador - porLlegar, minOf(enOrdenador, Importe.CERO))
        }

    val yaCobrado: Importe get() = cobrado + porLlegar

    fun situacion(hoy: LocalDate): Situacion = when {
        anulada -> Situacion.ANULADA
        pendiente.esCero -> Situacion.COBRADA
        pendiente.esNegativo -> Situacion.A_DEVOLVER
        vence != null && vence < hoy -> Situacion.VENCIDA
        !yaCobrado.esCero -> Situacion.PARCIAL
        else -> Situacion.PENDIENTE
    }

    fun estaVencida(hoy: LocalDate) = situacion(hoy) == Situacion.VENCIDA
}

enum class TipoCliente(val nombre: String) { EMPRESA("Empresa o profesional"), PARTICULAR("Particular"), ENTIDAD("Comunidad o asociación"), ADMINISTRACION("Administración pública") }

data class Cliente(
    val uid: String,
    val nombre: String,
    val tipo: TipoCliente,
    val nif: String?,
    val direccion: String?,
    val codigoPostal: String?,
    val localidad: String?,
    val provincia: String?,
    val pais: String?,
    val email: String?,
    val telefono: String?,

    /** Cuándo aceptó recibir las facturas en formato electrónico. Nulo si no consta. */
    val aceptaElectronica: LocalDate?,
    val archivado: Boolean,
    val facturadoTotal: Importe,
) {
    val direccionCompleta: String?
        get() = listOfNotNull(direccion, listOfNotNull(codigoPostal, localidad).joinToString(" ").ifEmpty { null }, provincia?.takeIf { it != localidad }, pais).joinToString(", ").ifEmpty { null }
}

enum class EstadoPresupuesto(val nombre: String) { ENTREGADO("Esperando respuesta"), ACEPTADO("Aceptado"), RECHAZADO("Rechazado"), FACTURADO("Facturado") }

data class Presupuesto(
    val uid: String,
    val numero: String,
    val revision: Int,
    val estado: EstadoPresupuesto,
    val fecha: LocalDate,
    val validoHasta: LocalDate?,
    val cliente: String?,
    val clienteNombre: String,
    val titulo: String?,
    val base: Importe,
    val iva: Importe,
    val recargo: Importe,
    val total: Importe,
    val retencion: Importe,
    val aPagar: Importe,
    val observaciones: String?,
    val lineas: List<Linea>,
    val factura: String?,
    val pdf: Documento?,
) {
    /** Entregado y con la validez pasada. */
    fun caducado(hoy: LocalDate) = estado == EstadoPresupuesto.ENTREGADO && validoHasta != null && validoHasta < hoy
}

data class FormaPago(val id: Long, val nombre: String, val efectivo: Boolean)

data class VentasCliente(val nombre: String, val facturado: Importe, val cliente: String?)

data class Trimestre(val base: Importe, val iva: Importe, val recargo: Importe, val retenciones: Importe)

/** Las cifras de un año, tal como las da el ordenador. Doce meses y cuatro trimestres. */
data class ResumenAnual(
    val anio: Int,
    val facturado: List<Importe>,
    val facturas: List<Int>,
    val cobrado: List<Importe>,
    val clientes: List<VentasCliente>,
    val trimestres: List<Trimestre>,
) {
    val totalFacturado get() = facturado.sumar { it }
    val totalCobrado get() = cobrado.sumar { it }
    val totalFacturas get() = facturas.sum()

    companion object {
        fun vacio(anio: Int) = ResumenAnual(
            anio, List(12) { Importe.CERO }, List(12) { 0 }, List(12) { Importe.CERO }, emptyList(), List(4) { Trimestre(Importe.CERO, Importe.CERO, Importe.CERO, Importe.CERO) },
        )
    }
}

/**
 * Qué ha hecho el ordenador con lo que se apuntó en el móvil.
 * @property cobro El cobro entero, solo si espera una respuesta: así la puede dar un móvil que no sea el que lo apuntó.
 */
data class Respuesta(val estado: Estado, val motivo: Motivo?, val en: Instant, val cobro: Orden.Cobrar? = null) {
    enum class Estado { APLICADA, POR_REVISAR, DESCARTADA }

    enum class Motivo { SUPERA_LO_PENDIENTE, POSIBLE_REPETIDO, FACTURA_NO_COBRABLE, FECHA_FUTURA, RETIRADA, NO_VALIDA }
}

/** Todo lo que publicó el ordenador en un mismo instante. */
data class Foto(
    val generadaEn: Instant,
    val esDePruebas: Boolean,
    val negocio: String,
    val formasPago: List<FormaPago>,
    val anios: List<ResumenAnual>,
    val clientes: List<Cliente>,
    val facturas: List<Factura>,
    val presupuestos: List<Presupuesto>,
    val respuestas: Map<String, Respuesta>,
)

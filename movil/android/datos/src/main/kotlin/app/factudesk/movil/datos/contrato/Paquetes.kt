package app.factudesk.movil.datos.contrato

import app.factudesk.movil.dominio.ClaseCobro
import app.factudesk.movil.dominio.Cliente
import app.factudesk.movil.dominio.Cobro
import app.factudesk.movil.dominio.Documento
import app.factudesk.movil.dominio.EstadoPresupuesto
import app.factudesk.movil.dominio.Factura
import app.factudesk.movil.dominio.FormaPago
import app.factudesk.movil.dominio.Foto
import app.factudesk.movil.dominio.Importe
import app.factudesk.movil.dominio.Linea
import app.factudesk.movil.dominio.Orden
import app.factudesk.movil.dominio.Presupuesto
import app.factudesk.movil.dominio.Referencia
import app.factudesk.movil.dominio.Respuesta
import app.factudesk.movil.dominio.ResumenAnual
import app.factudesk.movil.dominio.TipoCliente
import app.factudesk.movil.dominio.Trimestre
import app.factudesk.movil.dominio.VentasCliente
import java.time.Instant
import java.time.LocalDate
import java.time.OffsetDateTime
import kotlinx.serialization.KSerializer
import kotlinx.serialization.Serializable
import kotlinx.serialization.descriptors.PrimitiveKind
import kotlinx.serialization.descriptors.PrimitiveSerialDescriptor
import kotlinx.serialization.encoding.Decoder
import kotlinx.serialization.encoding.Encoder

// Lo que publica el ordenador, con los mismos nombres que en movil/contrato/datos.schema.json.
// Un campo que falte es un error; uno que sobre, de un Enlace más nuevo, se ignora.

internal typealias Dia = @Serializable(DiaIso::class) LocalDate
internal typealias Momento = @Serializable(MomentoIso::class) Instant

internal object DiaIso : KSerializer<LocalDate> {
    override val descriptor = PrimitiveSerialDescriptor("Dia", PrimitiveKind.STRING)

    override fun serialize(encoder: Encoder, value: LocalDate) = encoder.encodeString(value.toString())

    override fun deserialize(decoder: Decoder): LocalDate = LocalDate.parse(decoder.decodeString())
}

internal object MomentoIso : KSerializer<Instant> {
    override val descriptor = PrimitiveSerialDescriptor("Momento", PrimitiveKind.STRING)

    override fun serialize(encoder: Encoder, value: Instant) = encoder.encodeString(value.toString())

    override fun deserialize(decoder: Decoder): Instant = OffsetDateTime.parse(decoder.decodeString()).toInstant()
}

@Serializable
internal data class ReferenciaPaquete(val version: Int, val suma: String)

@Serializable
internal data class PaqueteResumen(
    val formato: Int,
    val generadoEn: Momento,
    val edicion: Edicion,
    val negocio: String,
    val formasPago: List<Forma>,
    val anios: List<Anio>,
    val pendiente: Pendiente,
    val paquetes: Map<String, ReferenciaPaquete>,
) {
    enum class Edicion { PRUEBAS, REAL }

    @Serializable
    data class Forma(val id: Long, val nombre: String, val efectivo: Boolean)

    @Serializable
    data class Pendiente(val importe: Long, val facturas: Int)

    @Serializable
    data class Anio(val anio: Int, val facturado: List<Long>, val facturas: List<Int>, val cobrado: List<Long>, val clientes: List<Ventas>, val trimestres: List<PorTrimestre>)

    @Serializable
    data class Ventas(val nombre: String, val facturado: Long, val cliente: String? = null)

    @Serializable
    data class PorTrimestre(val base: Long, val iva: Long, val recargo: Long, val retenciones: Long)
}

@Serializable
internal data class PaqueteClientes(val formato: Int, val clientes: List<Ficha>) {
    @Serializable
    data class Ficha(
        val uid: String,
        val nombre: String,
        val tipo: TipoCliente,
        val nif: String? = null,
        val direccion: String? = null,
        val codigoPostal: String? = null,
        val localidad: String? = null,
        val provincia: String? = null,
        val pais: String? = null,
        val email: String? = null,
        val telefono: String? = null,
        val aceptaElectronica: Dia? = null,
        val archivado: Boolean,
        val facturadoTotal: Long,
    )
}

@Serializable
internal data class PaqueteFacturas(val formato: Int, val anio: Int, val facturas: List<Publicada>) {
    enum class Estado { EMITIDA, ANULADA }

    @Serializable
    data class Publicada(
        val uid: String,
        val numero: String,
        val estado: Estado,
        val rectificativa: Boolean,
        val fecha: Dia,
        val fechaTrabajo: Dia? = null,
        val vence: Dia? = null,
        val cliente: String? = null,
        val clienteNombre: String,
        val clienteNif: String? = null,
        val base: Long,
        val iva: Long,
        val recargo: Long,
        val total: Long,
        val porcentajeRetencion: String? = null,
        val retencion: Long,
        val suplidos: Long,
        val aPagar: Long,
        val cobrado: Long,
        val formaPago: String? = null,
        val observaciones: String? = null,
        val lineas: List<LineaPublicada>,
        val cobros: List<CobroPublicado>,
        val corrige: List<Cita>? = null,
        val corregidaPor: List<Cita>? = null,
        val pdf: Pdf? = null,
    )

    @Serializable
    data class Cita(val uid: String, val numero: String)

    @Serializable
    data class CobroPublicado(
        val uid: String,
        val clase: ClaseCobro,
        val fecha: Dia,
        val importe: Long,
        val forma: String? = null,
        val nota: String? = null,
        val anulado: Boolean,
        val motivoAnulacion: String? = null,
        val delMovil: Boolean,
    )
}

@Serializable
internal data class Pdf(val id: String, val nombre: String, val tamano: Int, val suma: String)

@Serializable
internal data class LineaPublicada(
    val descripcion: String,
    val cantidad: String? = null,
    val unidad: String? = null,
    val precio: String? = null,
    val descuento: String? = null,
    val importe: Long? = null,
    val iva: String? = null,
)

@Serializable
internal data class PaquetePresupuestos(val formato: Int, val anio: Int, val presupuestos: List<Publicado>) {
    @Serializable
    data class Publicado(
        val uid: String,
        val numero: String,
        val revision: Int,
        val estado: EstadoPresupuesto,
        val fecha: Dia,
        val validoHasta: Dia? = null,
        val cliente: String? = null,
        val clienteNombre: String,
        val titulo: String? = null,
        val base: Long,
        val iva: Long,
        val recargo: Long,
        val total: Long,
        val retencion: Long,
        val aPagar: Long,
        val observaciones: String? = null,
        val lineas: List<LineaPublicada>,
        val factura: String? = null,
        val pdf: Pdf? = null,
    )
}

@Serializable
internal data class PaqueteCobrosMovil(val formato: Int, val operaciones: List<Resuelta>) {
    @Serializable
    data class Resuelta(val uid: String, val estado: Respuesta.Estado, val en: Momento, val motivo: Respuesta.Motivo? = null, val cobro: Operacion? = null)
}

/** Del formato que viaja a lo que entiende la app. */
internal fun componer(resumen: PaqueteResumen, clientes: PaqueteClientes, facturas: List<PaqueteFacturas>, presupuestos: List<PaquetePresupuestos>, cobros: PaqueteCobrosMovil?) = Foto(
    generadaEn = resumen.generadoEn,
    esDePruebas = resumen.edicion == PaqueteResumen.Edicion.PRUEBAS,
    negocio = resumen.negocio,
    formasPago = resumen.formasPago.map { FormaPago(it.id, it.nombre, it.efectivo) },
    anios = resumen.anios.map { a ->
        ResumenAnual(
            a.anio, a.facturado.map(::Importe), a.facturas, a.cobrado.map(::Importe), a.clientes.map { VentasCliente(it.nombre, Importe(it.facturado), it.cliente) },
            a.trimestres.map { Trimestre(Importe(it.base), Importe(it.iva), Importe(it.recargo), Importe(it.retenciones)) },
        )
    },
    clientes = clientes.clientes.map {
        Cliente(it.uid, it.nombre, it.tipo, it.nif, it.direccion, it.codigoPostal, it.localidad, it.provincia, it.pais, it.email, it.telefono, it.aceptaElectronica, it.archivado, Importe(it.facturadoTotal))
    },
    facturas = facturas.flatMap { it.facturas }.map(::factura),
    presupuestos = presupuestos.flatMap { it.presupuestos }.map { p ->
        Presupuesto(
            p.uid, p.numero, p.revision, p.estado, p.fecha, p.validoHasta, p.cliente, p.clienteNombre, p.titulo, Importe(p.base), Importe(p.iva), Importe(p.recargo), Importe(p.total), Importe(p.retencion),
            Importe(p.aPagar), p.observaciones, p.lineas.map(::linea), p.factura, p.pdf?.let(::documento),
        )
    },
    respuestas = cobros?.operaciones.orEmpty().associate { it.uid to Respuesta(it.estado, it.motivo, it.en, it.cobro?.aOrden() as? Orden.Cobrar) },
)

private fun factura(f: PaqueteFacturas.Publicada) = Factura(
    uid = f.uid, numero = f.numero, anulada = f.estado == PaqueteFacturas.Estado.ANULADA, rectificativa = f.rectificativa, fecha = f.fecha, fechaTrabajo = f.fechaTrabajo, vence = f.vence, cliente = f.cliente,
    clienteNombre = f.clienteNombre, clienteNif = f.clienteNif, base = Importe(f.base), iva = Importe(f.iva), recargo = Importe(f.recargo), total = Importe(f.total), porcentajeRetencion = f.porcentajeRetencion,
    retencion = Importe(f.retencion), suplidos = Importe(f.suplidos), aPagar = Importe(f.aPagar), cobrado = Importe(f.cobrado), formaPago = f.formaPago, observaciones = f.observaciones,
    lineas = f.lineas.map(::linea), cobros = f.cobros.map { Cobro(it.uid, it.clase, it.fecha, Importe(it.importe), it.forma, it.nota, it.anulado, it.motivoAnulacion, it.delMovil) },
    corrige = f.corrige.orEmpty().map { Referencia(it.uid, it.numero) }, corregidaPor = f.corregidaPor.orEmpty().map { Referencia(it.uid, it.numero) }, pdf = f.pdf?.let(::documento),
)

private fun linea(l: LineaPublicada) = Linea(l.descripcion, l.cantidad, l.unidad, l.precio, l.descuento, l.importe?.let(::Importe), l.iva)

private fun documento(p: Pdf) = Documento(p.id, p.nombre, p.tamano, p.suma)

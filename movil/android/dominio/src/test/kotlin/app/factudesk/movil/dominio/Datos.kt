package app.factudesk.movil.dominio

import java.time.Instant
import java.time.LocalDate

internal val HOY: LocalDate = LocalDate.of(2027, 4, 30)
internal val AHORA: Instant = Instant.parse("2027-04-30T08:00:00Z")

internal fun euros(t: String) = Importe.leer(t.removePrefix("-"))!!.let { if (t.startsWith("-")) -it else it }

internal fun dia(t: String): LocalDate = LocalDate.parse(t)

internal fun cobro(uid: String, importe: String, fecha: String, clase: ClaseCobro = ClaseCobro.COBRO, anulado: Boolean = false, delMovil: Boolean = false) =
    Cobro(uid, clase, dia(fecha), euros(importe), "Transferencia", null, anulado, null, delMovil)

internal fun factura(
    numero: String,
    aPagar: String,
    vence: String? = "2027-05-15",
    cobros: List<Cobro> = emptyList(),
    fecha: String = "2027-04-01",
    cliente: String = "Estudio Norte SL",
    anulada: Boolean = false,
    corregidaPor: List<Referencia> = emptyList(),
    rectificativa: Boolean = false,
) = Factura(
    uid = "u-$numero", numero = numero, anulada = anulada, rectificativa = rectificativa, fecha = dia(fecha), fechaTrabajo = null, vence = vence?.let(::dia), cliente = "c-$cliente", clienteNombre = cliente,
    clienteNif = "B12345674", base = euros(aPagar), iva = Importe.CERO, recargo = Importe.CERO, total = euros(aPagar), porcentajeRetencion = null, retencion = Importe.CERO, suplidos = Importe.CERO,
    aPagar = euros(aPagar), cobrado = cobros.filter { !it.anulado }.sumar { it.importe }, formaPago = null, observaciones = null, lineas = emptyList(), cobros = cobros, corrige = emptyList(),
    corregidaPor = corregidaPor, pdf = null,
)

internal fun cliente(nombre: String, archivado: Boolean = false) =
    Cliente("c-$nombre", nombre, TipoCliente.EMPRESA, "B12345674", null, "14001", "Córdoba", "Córdoba", null, null, "000 000 001", null, archivado, Importe.CERO)

internal fun foto(vararg facturas: Factura, respuestas: Map<String, Respuesta> = emptyMap(), anios: List<ResumenAnual> = emptyList(), clientes: List<Cliente> = emptyList()) =
    Foto(AHORA, true, "Ana Ejemplo", emptyList(), anios, clientes, facturas.toList(), emptyList(), respuestas)

internal fun Factura.citada() = FacturaCitada(uid, numero, fecha)

internal fun cobrar(uid: String, f: Factura, importe: String, fecha: String = "2027-04-30") = Orden.Cobrar(uid, AHORA, f.citada(), euros(importe), dia(fecha), 1, null)

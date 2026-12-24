package app.factudesk.movil.dominio

import java.text.Collator
import java.time.LocalDate
import java.util.Locale

enum class VistaFacturas(val nombre: String) { PENDIENTES("Pendientes"), VENCIDAS("Vencidas"), COBRADAS("Cobradas"), A_DEVOLVER("A devolver"), TODAS("Todas") }

/** @property anio Solo cuenta en «Cobradas» y «Todas»: lo que se debe se debe, sea del año que sea. */
data class FiltroFacturas(val vista: VistaFacturas = VistaFacturas.PENDIENTES, val texto: String = "", val anio: Int? = null)

private val ALFABETO = Collator.getInstance(Locale.forLanguageTag("es-ES")).apply { strength = Collator.SECONDARY }

/** Todas las palabras tienen que estar en alguno de los campos, sin mirar acentos ni mayúsculas. */
private fun coincide(texto: String, vararg campos: String?): Boolean {
    val donde = Formato.paraBuscar(campos.filterNotNull().joinToString(" "))
    return Formato.paraBuscar(texto).split(' ').all { it in donde }
}

fun Cartera.filtrar(filtro: FiltroFacturas, hoy: LocalDate): List<Factura> {
    val importe = Importe.leer(filtro.texto)
    val elegidas = facturas.filter { f ->
        val enVista = when (filtro.vista) {
            VistaFacturas.PENDIENTES -> f.pendiente.esPositivo
            VistaFacturas.VENCIDAS -> f.estaVencida(hoy)
            VistaFacturas.A_DEVOLVER -> f.situacion(hoy) == Situacion.A_DEVOLVER
            VistaFacturas.COBRADAS -> f.situacion(hoy) == Situacion.COBRADA && (filtro.anio == null || f.fecha.year == filtro.anio)
            VistaFacturas.TODAS -> filtro.anio == null || f.fecha.year == filtro.anio
        }
        enVista && (coincide(filtro.texto, f.numero, f.clienteNombre, f.clienteNif) || (importe != null && importe in listOf(f.total, f.aPagar, f.pendiente)))
    }
    return when (filtro.vista) {
        // Primero lo que lleva más tiempo sin pagarse
        VistaFacturas.PENDIENTES, VistaFacturas.VENCIDAS -> elegidas.sortedWith(compareBy<Factura> { it.vence ?: it.fecha }.thenBy { it.numero })
        else -> elegidas.sortedWith(compareByDescending<Factura> { it.fecha }.thenByDescending { it.numero })
    }
}

fun Cartera.aniosConFacturas(): List<Int> = facturas.map { it.fecha.year }.distinct().sortedDescending()

enum class VistaClientes(val nombre: String) { TODOS("Todos"), DEBEN("Deben"), ARCHIVADOS("Archivados") }

data class ClienteEnLista(val cliente: Cliente, val debe: Importe, val vencido: Boolean)

fun Cartera.clientes(vista: VistaClientes, texto: String, hoy: LocalDate): List<ClienteEnLista> {
    val lista = foto.clientes.map { c -> ClienteEnLista(c, debe(c.uid), deCliente(c.uid).any { it.estaVencida(hoy) }) }.filter {
        when (vista) {
            // Una deuda no se pierde de vista porque se archive al cliente
            VistaClientes.DEBEN -> it.debe.esPositivo
            VistaClientes.ARCHIVADOS -> it.cliente.archivado
            VistaClientes.TODOS -> !it.cliente.archivado
        } && coincide(texto, it.cliente.nombre, it.cliente.nif, it.cliente.localidad, it.cliente.telefono?.replace(" ", ""), it.cliente.email)
    }
    val porNombre = Comparator<ClienteEnLista> { a, b -> ALFABETO.compare(a.cliente.nombre, b.cliente.nombre) }
    return if (vista == VistaClientes.DEBEN) lista.sortedWith(compareByDescending<ClienteEnLista> { it.debe }.then(porNombre)) else lista.sortedWith(porNombre)
}

enum class VistaPresupuestos(val nombre: String, val estado: EstadoPresupuesto?) {
    ESPERANDO("Esperando", EstadoPresupuesto.ENTREGADO),
    ACEPTADOS("Aceptados", EstadoPresupuesto.ACEPTADO),
    FACTURADOS("Facturados", EstadoPresupuesto.FACTURADO),
    RECHAZADOS("Rechazados", EstadoPresupuesto.RECHAZADO),
    TODOS("Todos", null),
}

fun Cartera.presupuestos(vista: VistaPresupuestos, texto: String): List<Presupuesto> {
    val importe = Importe.leer(texto)
    return foto.presupuestos.filter { p ->
        (vista.estado == null || p.estado == vista.estado) && (coincide(texto, p.numero, p.clienteNombre, p.titulo) || (importe != null && importe in listOf(p.total, p.aPagar)))
    }.sortedWith(compareByDescending<Presupuesto> { it.fecha }.thenByDescending { it.numero })
}

package app.factudesk.movil.ui

import app.factudesk.movil.dominio.VistaFacturas
import kotlinx.serialization.Serializable

/** A dónde se puede ir. */
@Serializable
sealed interface Destino {
    @Serializable
    data object Inicio : Destino

    /** @property vista El nombre de una [VistaFacturas], si se llega desde un sitio que pide una en concreto. */
    @Serializable
    data class Facturas(val vista: String? = null) : Destino

    @Serializable
    data object Clientes : Destino

    @Serializable
    data object Presupuestos : Destino

    @Serializable
    data class UnaFactura(val uid: String) : Destino

    @Serializable
    data class UnCliente(val uid: String) : Destino

    @Serializable
    data class UnPresupuesto(val uid: String) : Destino

    @Serializable
    data class CobroParcial(val factura: String) : Destino

    /** El PDF de una factura o de un presupuesto. */
    @Serializable
    data class VerPdf(val uid: String) : Destino

    @Serializable
    data object Estadisticas : Destino

    @Serializable
    data object CobrosDelMovil : Destino

    @Serializable
    data object Ajustes : Destino

    @Serializable
    data object Conectar : Destino
}

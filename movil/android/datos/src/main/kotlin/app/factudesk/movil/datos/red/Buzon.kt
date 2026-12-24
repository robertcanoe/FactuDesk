package app.factudesk.movil.datos.red

import java.time.Duration

data class PaqueteEnBuzon(val nombre: String, val version: Int, val suma: String)

class Descarga(val version: Int, val sobre: ByteArray)

/** El servidor, visto desde el móvil. No sabe qué hay dentro de los sobres. Está en movil/contrato/openapi.yaml. */
interface Buzon {
    suspend fun paquetes(): List<PaqueteEnBuzon>

    suspend fun paquete(nombre: String): Descarga

    suspend fun documento(id: String): ByteArray

    /** Se puede repetir: la misma orden no llega dos veces. */
    suspend fun dejarOrden(uid: String, sobre: ByteArray)

    /** Este móvil se desconecta solo. */
    suspend fun despedirse()
}

/** Por qué no se ha podido hablar con el servidor. */
sealed class FalloBuzon(mensaje: String, causa: Throwable? = null) : Exception(mensaje, causa) {
    class SinConexion(causa: Throwable) : FalloBuzon("Sin conexión", causa)

    /** El servidor ha contestado que no. */
    class Rechazo(val codigo: String, titulo: String) : FalloBuzon("$codigo: $titulo")

    /** El servidor falla o está ocupado: hay que probar más tarde. */
    class MasTarde(val codigo: String) : FalloBuzon("Más tarde: $codigo")

    /**
     * Se ha gastado lo gratuito de hoy: vuelve a funcionar a las 00:00 UTC.
     * @property espera Cuánto falta, si el servidor lo dice.
     */
    class LimiteDiario(val espera: Duration? = null) : FalloBuzon("El servidor ha llegado a su límite de hoy")

    class NoEsElBuzon(detalle: String) : FalloBuzon("No es el servidor de FactuDesk Mobile: $detalle")
}

object Codigos {
    const val DISPOSITIVO_REVOCADO = "DISPOSITIVO_REVOCADO"
    const val ORDENADOR_SUSTITUIDO = "ORDENADOR_SUSTITUIDO"
    const val CREDENCIAL_NO_VALIDA = "CREDENCIAL_NO_VALIDA"
    const val CODIGO_NO_VALIDO = "CODIGO_NO_VALIDO"
    const val DEMASIADOS_MOVILES = "DEMASIADOS_MOVILES"
    const val NO_EXISTE = "NO_EXISTE"
    const val CONTENIDO_DISTINTO = "CONTENIDO_DISTINTO"
    const val LIMITE_DIARIO = "LIMITE_DIARIO"
}

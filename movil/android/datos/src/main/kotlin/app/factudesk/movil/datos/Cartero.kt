package app.factudesk.movil.datos

import app.factudesk.movil.datos.almacen.Almacen
import app.factudesk.movil.datos.almacen.OrdenGuardada
import app.factudesk.movil.datos.cifrado.sha256
import app.factudesk.movil.datos.red.Buzon
import app.factudesk.movil.datos.red.Codigos
import app.factudesk.movil.datos.red.FalloBuzon
import app.factudesk.movil.dominio.Reloj
import java.io.IOException
import java.time.Duration
import java.time.Instant
import java.time.temporal.ChronoUnit
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock

/** Cómo ha ido un viaje al servidor. */
sealed interface Viaje {
    /** @property nuevos Si ha traído algún paquete. */
    data class Hecho(val enviadas: Int, val nuevos: Boolean) : Viaje

    data object SinConexion : Viaje

    /** El servidor falla: hay que probar más tarde. */
    data class MasTarde(val motivo: String) : Viaje

    /** El servidor ha gastado lo gratuito de hoy. Lo apuntado espera en el teléfono. */
    data class LimiteDiario(val vuelve: Instant) : Viaje

    /** No se ha podido guardar en el teléfono. */
    data object SinEspacio : Viaje

    /** El servidor no reconoce a este móvil, sin decir que lo hayan echado. No se borra nada: puede ser un fallo suyo. */
    data object NoMeConoce : Viaje

    /**
     * Lo han desconectado. Ya se ha borrado todo, salvo lo que se apuntó aquí y no había llegado a salir.
     * @property sinEnviar Cuánto queda. No está en ningún otro sitio: se conserva cerrado, por si se vuelve a conectar.
     */
    data class Desconectado(val sinEnviar: Int) : Viaje

    /** Hay otro ordenador. Se ha borrado lo descargado; los cobros apuntados se conservan para enviárselos al nuevo. */
    data object OtroOrdenador : Viaje

    /** No ha podido ser ahora, pero más tarde puede que sí. */
    val hayQueRepetirlo get() = this == SinConexion || this is MasTarde || this is LimiteDiario
}

/**
 * Lleva y trae sobres cerrados. **No tiene la clave**: por eso puede trabajar con la app cerrada y el teléfono bloqueado. Solo sabe nombres,
 * versiones y si algo se ha enviado ya.
 */
class Cartero(private val almacen: Almacen, private val reloj: Reloj) {
    private val turno = Mutex()

    suspend fun viajar(buzon: Buzon): Viaje = ir { Viaje.Hecho(enviar(buzon), traer(buzon)) }

    /** Solo lleva lo que haya: quien lo pide ya no podría abrir lo que trajera. */
    suspend fun entregar(buzon: Buzon): Viaje = ir { Viaje.Hecho(enviar(buzon), nuevos = false) }

    private suspend fun ir(hacer: suspend () -> Viaje): Viaje = turno.withLock {
        try {
            hacer()
        } catch (_: FalloBuzon.SinConexion) {
            Viaje.SinConexion
        } catch (e: FalloBuzon.LimiteDiario) {
            Viaje.LimiteDiario(reloj.ahora().let { it + (e.espera ?: hastaMedianoche(it)) })
        } catch (e: FalloBuzon.MasTarde) {
            Viaje.MasTarde(e.codigo)
        } catch (e: FalloBuzon.NoEsElBuzon) {
            Viaje.MasTarde(e.message.orEmpty())
        } catch (e: FalloBuzon.Rechazo) {
            alRechazo(e)
        } catch (_: IOException) { // El teléfono no tiene sitio. Lo que hubiera guardado sigue entero
            Viaje.SinEspacio
        }
    }

    /** Una a una y por orden. Si falla una, las demás esperan: deshacer un cobro no puede llegar antes que él. */
    private suspend fun enviar(buzon: Buzon): Int {
        val pendientes = almacen.ordenes().filter { it.estado == OrdenGuardada.Estado.PENDIENTE }
        for (o in pendientes) {
            try {
                buzon.dejarOrden(o.uid, o.sobre)
            } catch (e: FalloBuzon.Rechazo) {
                if (e.codigo != Codigos.CONTENIDO_DISTINTO) throw e // Ya la tiene: el ordenador dirá qué hace con ella
            }
            almacen.cambiarOrden(o, OrdenGuardada.Estado.ENVIADA, reloj.ahora())
        }
        return pendientes.size
    }

    /**
     * Baja lo que no tiene, tenga la versión que tenga: si el servidor se ha recreado o ha vuelto atrás, empieza otra vez por la uno. Cuál es más nueva
     * lo decide quien puede leerlas. Si el ordenador está publicando justo ahora, vuelve a mirar para no quedarse con una foto a medias.
     */
    private suspend fun traer(buzon: Buzon): Boolean {
        var algo = false
        repeat(VUELTAS) {
            val faltan = buzon.paquetes().filter { p -> NOMBRE.matches(p.nombre) && almacen.paquete(p.nombre, p.version, p.suma) == null }
            if (faltan.isEmpty()) return algo
            for (p in faltan) {
                val d = buzon.paquete(p.nombre)
                if (d.version == p.version && d.sobre.sha256() != p.suma) throw FalloBuzon.MasTarde("Un paquete no es el que se anunció")
                almacen.guardarPaquete(p.nombre, d.version, d.sobre)
                algo = true
            }
        }
        return algo
    }

    /** Hasta las 00:00 UTC, cuando Cloudflare pone a cero lo gastado. Si acaban de dar, es que se está retrasando, o que este reloj va adelantado: unos minutos. */
    private fun hastaMedianoche(ahora: Instant): Duration {
        val van = Duration.between(ahora.truncatedTo(ChronoUnit.DAYS), ahora)
        return if (van < Duration.ofMinutes(15)) Duration.ofMinutes(5) else Duration.ofDays(1) - van
    }

    private fun alRechazo(e: FalloBuzon.Rechazo): Viaje = when (e.codigo) {
        Codigos.DISPOSITIVO_REVOCADO -> Viaje.Desconectado(almacen.borrarLoYaEntregado())
        Codigos.ORDENADOR_SUSTITUIDO -> {
            almacen.borrarDescargado()
            Viaje.OtroOrdenador
        }
        Codigos.CREDENCIAL_NO_VALIDA -> Viaje.NoMeConoce
        else -> Viaje.MasTarde(e.codigo)
    }

    private companion object {
        const val VUELTAS = 4

        /** Los que publica el Enlace. Va a ser el nombre de un archivo, y un servidor que mintiera podría llenar el teléfono con otros. */
        val NOMBRE = Regex("resumen|clientes|cobros-movil|(facturas|presupuestos)-[0-9]{4}")
    }
}

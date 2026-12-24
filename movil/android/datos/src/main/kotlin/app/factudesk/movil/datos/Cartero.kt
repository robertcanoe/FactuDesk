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
     * Lo han desconectado desde el ordenador. Ya se ha borrado todo.
     * @property sinEnviar Lo apuntado aquí que no había llegado a salir, y se ha perdido.
     */
    data class Desconectado(val sinEnviar: Int) : Viaje

    /** Hay otro ordenador. Se ha borrado lo descargado; los cobros apuntados se conservan para enviárselos al nuevo. */
    data object OtroOrdenador : Viaje
}

/**
 * Lleva y trae sobres cerrados. **No tiene la clave**: por eso puede trabajar con la app cerrada y el teléfono bloqueado. Solo sabe nombres,
 * versiones y si algo se ha enviado ya.
 */
class Cartero(private val almacen: Almacen, private val reloj: Reloj) {
    private val turno = Mutex()

    suspend fun viajar(buzon: Buzon): Viaje = turno.withLock {
        try {
            val enviadas = enviar(buzon)
            Viaje.Hecho(enviadas, traer(buzon))
        } catch (_: FalloBuzon.SinConexion) {
            Viaje.SinConexion
        } catch (_: FalloBuzon.LimiteDiario) {
            Viaje.LimiteDiario(reloj.ahora().truncatedTo(ChronoUnit.DAYS) + Duration.ofDays(1)) // Las 00:00 UTC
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

    /** Baja los paquetes que no tiene. Si el ordenador está publicando justo ahora, vuelve a mirar para no quedarse con una foto a medias. */
    private suspend fun traer(buzon: Buzon): Boolean {
        var algo = false
        repeat(VUELTAS) {
            val faltan = buzon.paquetes().filter { p -> NOMBRE.matches(p.nombre) && almacen.versiones(p.nombre).none { it >= p.version } }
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

    private fun alRechazo(e: FalloBuzon.Rechazo): Viaje = when (e.codigo) {
        Codigos.DISPOSITIVO_REVOCADO -> {
            val sinEnviar = almacen.sinEnviar()
            almacen.borrarTodo()
            Viaje.Desconectado(sinEnviar)
        }
        Codigos.ORDENADOR_SUSTITUIDO -> {
            almacen.borrarDescargado()
            Viaje.OtroOrdenador
        }
        Codigos.CREDENCIAL_NO_VALIDA -> Viaje.NoMeConoce
        else -> Viaje.MasTarde(e.codigo)
    }

    private companion object {
        const val VUELTAS = 4

        /** Va a ser el nombre de un archivo: no se acepta cualquier cosa. */
        val NOMBRE = Regex("[a-z][a-z0-9-]{0,39}")
    }
}

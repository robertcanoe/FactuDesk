package app.factudesk.movil.datos

import app.factudesk.movil.datos.almacen.Almacen
import app.factudesk.movil.datos.almacen.OrdenGuardada
import app.factudesk.movil.datos.cifrado.Claves
import app.factudesk.movil.datos.cifrado.Uso
import app.factudesk.movil.datos.cifrado.sha256
import app.factudesk.movil.datos.contrato.Empaquetado
import app.factudesk.movil.datos.contrato.FORMATO
import app.factudesk.movil.datos.contrato.Operacion
import app.factudesk.movil.datos.contrato.PaqueteClientes
import app.factudesk.movil.datos.contrato.PaqueteCobrosMovil
import app.factudesk.movil.datos.contrato.PaqueteFacturas
import app.factudesk.movil.datos.contrato.PaquetePresupuestos
import app.factudesk.movil.datos.contrato.PaqueteResumen
import app.factudesk.movil.datos.contrato.componer
import app.factudesk.movil.datos.red.Buzon
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.dominio.Documento
import app.factudesk.movil.dominio.Foto
import app.factudesk.movil.dominio.Orden
import app.factudesk.movil.dominio.Reloj
import app.factudesk.movil.dominio.Respuesta
import java.io.IOException
import java.security.GeneralSecurityException
import java.time.Duration
import kotlinx.serialization.KSerializer
import kotlinx.serialization.SerializationException

/** El Enlace es más nuevo que la app y ha cambiado el formato de los datos. */
class HayQueActualizarException : Exception("Los datos son de una versión más nueva: actualiza la app")

/** Los datos, abiertos. Solo existe mientras la app está desbloqueada, y nada de lo que devuelve se escribe en el disco sin cifrar. */
class Libro(private val almacen: Almacen, private val claves: Claves, private val dispositivo: String, private val reloj: Reloj) {
    private var foto: Pair<Int, Foto>? = null

    /**
     * La foto más nueva que esté completa, con lo apuntado en este móvil encima. Si se ha cortado una descarga, sigue valiendo la anterior.
     * Nulo si aún no se ha descargado ninguna.
     */
    @Synchronized
    fun abrir(): Cartera? {
        for (version in almacen.versiones(RESUMEN)) {
            if (version <= (foto?.first ?: 0)) break
            val nueva = completa(version) ?: continue
            foto = version to nueva
            almacen.conservarDocumentos((nueva.facturas.mapNotNull { it.pdf } + nueva.presupuestos.mapNotNull { it.pdf }).map { it.id }.toSet())
            try {
                repasarOrdenes(nueva)
            } catch (_: IOException) {
                // El teléfono no tiene sitio. No impide ver los datos, y se repasará con la próxima foto
            }
            break
        }
        return foto?.let { Cartera(it.second, ordenes()) }
    }

    /** Todo lo que se ha apuntado en este móvil, por orden. */
    fun ordenes(): List<Orden> = almacen.ordenes().mapNotNull(::leer)

    /** Queda guardado, y cifrado, antes de que nadie intente enviarlo. */
    fun apuntar(o: Orden) = almacen.anadirOrden(o.uid, cerrar(o), reloj.ahora())

    /** El PDF original, del teléfono o del servidor. Se comprueba que es exactamente el que emitió el ordenador. */
    suspend fun pdf(documento: Documento, buzon: Buzon): ByteArray {
        almacen.documento(documento.id)?.let { sobre -> abrirPdf(documento, sobre)?.let { return it } }
        val sobre = buzon.documento(documento.id)
        val contenido = abrirPdf(documento, sobre) ?: throw IOException("El PDF que ha llegado no es el original")
        almacen.guardarDocumento(documento.id, sobre)
        return contenido
    }

    /** Baja los PDF que más se van a pedir, para tenerlos sin conexión: los de lo que se debe y los últimos. */
    suspend fun guardarPdf(buzon: Buzon) {
        val f = foto?.second ?: return
        val (debidas, demas) = f.facturas.sortedByDescending { it.fecha }.partition { it.pendiente.esPositivo }
        val pedidos = (debidas + demas.take(PDF_RECIENTES)).mapNotNull { it.pdf } + f.presupuestos.sortedByDescending { it.fecha }.take(PDF_RECIENTES / 2).mapNotNull { it.pdf }
        for (d in pedidos) if (!almacen.tieneDocumento(d.id)) pdf(d, buzon)
    }

    /**
     * Se ha cambiado de ordenador: lo que se apuntó con la clave del anterior se cierra con la del nuevo y se vuelve a enviar. El nuevo ya tendrá
     * casi todo, por la copia de seguridad, y lo que ya tiene no lo apunta otra vez.
     */
    fun heredar(anterior: Libro) {
        for (o in almacen.ordenes()) {
            val orden = if (o.estado == OrdenGuardada.Estado.CERRADA) null else anterior.leer(o)
            // Las respuestas eran a preguntas del ordenador anterior
            if (orden == null || orden is Orden.Responder) almacen.olvidarOrden(o) else almacen.sustituirOrden(o, cerrar(orden), reloj.ahora())
        }
    }

    private fun completa(version: Int): Foto? {
        val resumen = abrir(RESUMEN, version, null, PaqueteResumen.serializer()) ?: return null
        if (resumen.formato != FORMATO) throw HayQueActualizarException()
        fun <T> uno(nombre: String, s: KSerializer<T>): T? = resumen.paquetes[nombre]?.let { abrir(nombre, it.version, it.suma, s) }
        fun <T> porAnios(prefijo: String, s: KSerializer<T>): List<T>? {
            val nombres = resumen.paquetes.keys.filter { it.startsWith(prefijo) }.sorted()
            return nombres.mapNotNull { uno(it, s) }.takeIf { it.size == nombres.size }
        }
        val nueva = componer(
            resumen,
            uno("clientes", PaqueteClientes.serializer()) ?: return null,
            porAnios("facturas-", PaqueteFacturas.serializer()) ?: return null,
            porAnios("presupuestos-", PaquetePresupuestos.serializer()) ?: return null,
            uno("cobros-movil", PaqueteCobrosMovil.serializer()) ?: return null,
        )
        almacen.conservar(RESUMEN, resumen.paquetes.mapValues { it.value.version } + (RESUMEN to version))
        return nueva
    }

    /** Nulo si no está, no es el que dice el resumen o no se puede abrir. */
    private fun <T> abrir(nombre: String, version: Int, suma: String?, s: KSerializer<T>): T? {
        val sobre = almacen.paquete(nombre, version)?.takeIf { suma == null || it.sha256() == suma } ?: return null
        return try {
            Empaquetado.abrir(s, claves.abrir(Uso.PAQUETES, Claves.dePaquete(nombre, version), sobre))
        } catch (_: GeneralSecurityException) {
            null
        } catch (_: IOException) {
            null
        } catch (_: SerializationException) {
            throw HayQueActualizarException()
        }
    }

    private fun abrirPdf(d: Documento, sobre: ByteArray): ByteArray? = try {
        claves.abrir(Uso.DOCUMENTOS, Claves.deDocumento(d.id), sobre).takeIf { it.sha256() == d.suma }
    } catch (_: GeneralSecurityException) {
        null
    }

    /** Con lo que ha contestado el ordenador: cierra lo descartado, vuelve a enviar lo que no parece haberle llegado y olvida lo de hace más de un año. */
    private fun repasarOrdenes(f: Foto) {
        val ahora = reloj.ahora()
        val constan = f.facturas.flatMap { it.cobros }.mapTo(HashSet()) { it.uid }
        for (o in almacen.ordenes()) {
            val respuesta = f.respuestas[o.uid]
            when {
                Duration.between(o.desde, ahora) > SE_RECUERDA && o.estado != OrdenGuardada.Estado.PENDIENTE -> almacen.olvidarOrden(o)
                respuesta?.estado == Respuesta.Estado.DESCARTADA -> almacen.cambiarOrden(o, OrdenGuardada.Estado.CERRADA, ahora)
                // El ordenador ha publicado después de que se le enviara, y no dice nada de ella: el servidor se vació o se cambió
                o.estado == OrdenGuardada.Estado.ENVIADA && respuesta == null && o.uid !in constan && Duration.between(o.desde, f.generadaEn) > MARGEN ->
                    almacen.cambiarOrden(o, OrdenGuardada.Estado.PENDIENTE, ahora)
            }
        }
    }

    private fun cerrar(o: Orden) = claves.cerrar(Uso.OPERACIONES, Claves.deOperacion(o.uid, dispositivo), Empaquetado.cerrar(Operacion.serializer(), Operacion.de(o)))

    private fun leer(o: OrdenGuardada): Orden? = try {
        Empaquetado.abrir(Operacion.serializer(), claves.abrir(Uso.OPERACIONES, Claves.deOperacion(o.uid, dispositivo), o.sobre)).aOrden()
    } catch (_: GeneralSecurityException) {
        null
    }

    private companion object {
        const val RESUMEN = "resumen"
        const val PDF_RECIENTES = 30
        val SE_RECUERDA: Duration = Duration.ofDays(366)
        val MARGEN: Duration = Duration.ofMinutes(5)
    }
}

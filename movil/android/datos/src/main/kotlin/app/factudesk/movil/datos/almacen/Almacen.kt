package app.factudesk.movil.datos.almacen

import java.io.File
import java.io.FileOutputStream
import java.io.IOException
import java.time.Instant

/** Una orden de este móvil, cerrada. [numero] es su turno: se envían por orden. */
class OrdenGuardada(val uid: String, val numero: Long, val estado: Estado, val sobre: ByteArray, val desde: Instant) {
    enum class Estado {
        PENDIENTE,

        /** El servidor la tiene. El ordenador aún no ha contestado. */
        ENVIADA,

        /** El ordenador la descartó. Se conserva para enseñarla, pero no se vuelve a enviar nunca. */
        CERRADA,
    }
}

/**
 * Los archivos de la app. Los sobres se guardan tal como llegaron, cifrados: aquí no se escribe nunca un dato que se pueda leer.
 * Cada archivo queda entero o como estaba, aunque el teléfono se apague a mitad.
 */
class Almacen(private val raiz: File) {
    private val paquetes = File(raiz, "paquetes")
    private val documentos = File(raiz, "documentos")
    private val ordenes = File(raiz, "ordenes")

    // ── Lo que publica el ordenador ─────────────────────────────────────────

    @Synchronized
    fun guardarPaquete(nombre: String, version: Int, sobre: ByteArray) = escribir(File(paquetes, "$nombre.$version"), sobre)

    @Synchronized
    fun paquete(nombre: String, version: Int): ByteArray? = File(paquetes, "$nombre.$version").leer()

    @Synchronized
    fun versiones(nombre: String): List<Int> = paquetes.nombres().filter { it.substringBeforeLast('.') == nombre }.mapNotNull { it.substringAfterLast('.').toIntOrNull() }.sortedDescending()

    /** Se queda solo con los paquetes que forman la foto que se está viendo, y con los más nuevos, que pueden ser parte de la siguiente. */
    @Synchronized
    fun conservar(resumen: String, vigentes: Map<String, Int>) {
        val descargado = File(paquetes, "$resumen.${vigentes.getValue(resumen)}").lastModified()
        for (archivo in paquetes.nombres()) {
            val vigente = vigentes[archivo.substringBeforeLast('.')]
            val sobra = if (vigente == null) File(paquetes, archivo).lastModified() < descargado else (archivo.substringAfterLast('.').toIntOrNull() ?: 0) < vigente
            if (sobra) File(paquetes, archivo).delete()
        }
    }

    // ── Los PDF ─────────────────────────────────────────────────────────────

    @Synchronized
    fun guardarDocumento(id: String, sobre: ByteArray) = escribir(File(documentos, id), sobre)

    @Synchronized
    fun documento(id: String): ByteArray? = File(documentos, id).leer()

    @Synchronized
    fun tieneDocumento(id: String) = File(documentos, id).exists()

    @Synchronized
    fun conservarDocumentos(ids: Set<String>) = documentos.nombres().filter { it !in ids }.forEach { File(documentos, it).delete() }

    // ── Los cobros de este móvil ────────────────────────────────────────────

    /** Se guarda antes de intentar enviarla. */
    @Synchronized
    fun anadirOrden(uid: String, sobre: ByteArray, ahora: Instant) {
        if (ordenes().any { it.uid == uid }) return
        val numero = (ordenes().maxOfOrNull { it.numero } ?: 0) + 1
        val archivo = File(ordenes, "$numero-$uid.${OrdenGuardada.Estado.PENDIENTE}")
        escribir(archivo, sobre)
        archivo.setLastModified(ahora.toEpochMilli())
    }

    @Synchronized
    fun ordenes(): List<OrdenGuardada> = ordenes.nombres().mapNotNull { nombre ->
        val (numero, uid, estado) = ORDEN.matchEntire(nombre)?.destructured ?: return@mapNotNull null
        val archivo = File(ordenes, nombre)
        OrdenGuardada(uid, numero.toLong(), OrdenGuardada.Estado.valueOf(estado), archivo.leer() ?: return@mapNotNull null, Instant.ofEpochMilli(archivo.lastModified()))
    }.sortedBy { it.numero }

    /** Cuántas no han llegado a salir. Se sabe sin poder leerlas. */
    fun sinEnviar(): Int = ordenes().count { it.estado == OrdenGuardada.Estado.PENDIENTE }

    @Synchronized
    fun cambiarOrden(o: OrdenGuardada, estado: OrdenGuardada.Estado, ahora: Instant) {
        val archivo = File(ordenes, "${o.numero}-${o.uid}.${o.estado}")
        if (o.estado == estado || !archivo.exists()) return
        val nuevo = File(ordenes, "${o.numero}-${o.uid}.$estado")
        if (!archivo.renameTo(nuevo)) throw IOException("No se ha podido cambiar una orden de estado")
        nuevo.setLastModified(ahora.toEpochMilli())
    }

    /** La misma orden cerrada con otra clave, para el ordenador nuevo. */
    @Synchronized
    fun sustituirOrden(o: OrdenGuardada, sobre: ByteArray, ahora: Instant) {
        val archivo = File(ordenes, "${o.numero}-${o.uid}.${OrdenGuardada.Estado.PENDIENTE}")
        escribir(archivo, sobre)
        archivo.setLastModified(ahora.toEpochMilli())
        if (o.estado != OrdenGuardada.Estado.PENDIENTE) File(ordenes, "${o.numero}-${o.uid}.${o.estado}").delete()
    }

    @Synchronized
    fun olvidarOrden(o: OrdenGuardada) = File(ordenes, "${o.numero}-${o.uid}.${o.estado}").delete()

    // ── Lo demás ────────────────────────────────────────────────────────────

    /** Archivos sueltos: la conexión y las claves, ya protegidas por el teléfono, y anotaciones sin datos. */
    @Synchronized
    fun guardar(nombre: String, contenido: ByteArray) = escribir(File(raiz, nombre), contenido)

    @Synchronized
    fun leer(nombre: String): ByteArray? = File(raiz, nombre).leer()

    @Synchronized
    fun borrar(nombre: String) {
        File(raiz, nombre).delete()
    }

    /** Lo descargado, pero no los cobros apuntados. */
    @Synchronized
    fun borrarDescargado() {
        paquetes.deleteRecursively()
        documentos.deleteRecursively()
    }

    @Synchronized
    fun borrarTodo() {
        raiz.deleteRecursively()
    }

    private fun escribir(destino: File, contenido: ByteArray) {
        val carpeta = destino.parentFile!!
        if (!carpeta.isDirectory && !carpeta.mkdirs() && !carpeta.isDirectory) throw IOException("No se ha podido crear la carpeta")
        val temporal = File(carpeta, destino.name + TEMPORAL)
        FileOutputStream(temporal).use {
            it.write(contenido)
            it.fd.sync()
        }
        if (!temporal.renameTo(destino)) throw IOException("No se ha podido guardar")
    }

    private fun File.leer(): ByteArray? = if (isFile) readBytes() else null

    private fun File.nombres(): List<String> = list().orEmpty().filter { !it.endsWith(TEMPORAL) }

    private companion object {
        const val TEMPORAL = ".tmp"
        val ORDEN = Regex("""(\d{1,18})-([0-9a-f-]{36})\.([A-Z]+)""")
    }
}

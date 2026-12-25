package app.factudesk.movil.datos.almacen

import java.io.File
import java.io.FileOutputStream
import java.io.IOException
import java.nio.channels.FileChannel
import java.nio.file.StandardOpenOption
import java.time.Instant

/** Una orden de este móvil, cerrada. [numero] es su turno: se envían por orden. */
class OrdenGuardada(val uid: String, val numero: Long, val estado: Estado, val sobre: ByteArray, val desde: Instant) {
    val porEnviar get() = estado == Estado.PENDIENTE || estado == Estado.APARTADA

    enum class Estado {
        PENDIENTE,

        /** El servidor la tiene. El ordenador aún no ha contestado. */
        ENVIADA,

        /** El ordenador la descartó. Se conserva para enseñarla, pero no se vuelve a enviar nunca. */
        CERRADA,

        /** Es de los datos de verdad, y el móvil está conectado con los de prueba. No se envía ni se enseña hasta que vuelva con los suyos. */
        APARTADA,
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

    /** Se queda solo con los paquetes que forman la foto que se está viendo, y con los que han llegado después, que pueden ser parte de la siguiente. */
    @Synchronized
    fun conservar(resumen: String, vigentes: Map<String, Int>) {
        val descargado = File(paquetes, "$resumen.${vigentes.getValue(resumen)}").lastModified()
        val forman = vigentes.mapTo(HashSet()) { (nombre, version) -> "$nombre.$version" }
        for (archivo in paquetes.nombres()) {
            val cuando = File(paquetes, archivo).lastModified()
            // En Android 9 las fechas no llevan milésimas: si empatan, decide la versión
            val esAnterior = cuando < descargado || (cuando == descargado && (archivo.substringAfterLast('.').toIntOrNull() ?: 0) < (vigentes[archivo.substringBeforeLast('.')] ?: 0))
            if (archivo !in forman && esAnterior) File(paquetes, archivo).delete()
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

    /** Cuántas no han llegado a su ordenador. Se sabe sin poder leerlas. */
    fun sinEnviar(): Int = ordenes().count { it.porEnviar }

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

    /** Todo menos lo que se apuntó y no ha llegado a salir, que no está en ningún otro sitio. Devuelve cuánto queda. */
    @Synchronized
    fun borrarLoYaEntregado(): Int {
        borrarDescargado()
        ordenes().filterNot { it.porEnviar }.forEach(::olvidarOrden)
        return sinEnviar()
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
        asegurar(carpeta)
    }

    /** El nombre también tiene que llegar al disco: si el teléfono se apaga ahora, el archivo estaría entero, pero con el provisional. */
    private fun asegurar(carpeta: File) = try {
        FileChannel.open(carpeta.toPath(), StandardOpenOption.READ).use { it.force(true) }
    } catch (_: IOException) {
        // Hay discos que no lo admiten. El contenido está a salvo, y el nombre llegará en unos segundos
    }

    private fun File.leer(): ByteArray? = if (isFile) readBytes() else null

    private fun File.nombres(): List<String> = list().orEmpty().filter { !it.endsWith(TEMPORAL) }

    private companion object {
        const val TEMPORAL = ".tmp"
        val ORDEN = Regex("""(\d{1,18})-([0-9a-f-]{36})\.([A-Z]+)""")
    }
}

package app.factudesk.movil.datos.almacen

import app.factudesk.movil.datos.cifrado.sha256
import java.io.File
import java.io.FileOutputStream
import java.io.IOException
import java.nio.channels.FileChannel
import java.nio.file.StandardOpenOption
import java.time.Instant

/** Una orden de este móvil, cerrada. [numero] es su turno: se envían por orden. */
class OrdenGuardada(val uid: String, val numero: Long, val estado: Estado, val sobre: ByteArray, val desde: Instant) {
    val porEnviar get() = estado == Estado.PENDIENTE || estado == Estado.APARTADA

    /** No consta que haya llegado al ordenador. Si estaba solo en el servidor, puede que tampoco esté ya allí. */
    val sinConfirmar get() = porEnviar || estado == Estado.ENVIADA

    enum class Estado {
        PENDIENTE,

        /** El servidor la tiene. El ordenador aún no ha contestado. */
        ENVIADA,

        /** El ordenador ha dicho qué ha hecho con ella. */
        CONFIRMADA,

        /** El ordenador la descartó. Se conserva para enseñarla, pero no se vuelve a enviar nunca. */
        CERRADA,

        /** Es de los datos de verdad, y el móvil está conectado con los de prueba. No se envía ni se enseña hasta que vuelva con los suyos. */
        APARTADA,
    }
}

/** Un paquete tal como llegó, cerrado. [archivo] es su nombre en el teléfono. */
class PaqueteGuardado(val archivo: String, val version: Int, val suma: String, val sobre: ByteArray)

/** La última foto que se dio por buena, y los archivos que la forman. */
class Vigente(val version: Int, val generadaEn: Instant, val archivos: Set<String>)

/**
 * Los archivos de la app. Los sobres se guardan tal como llegaron, cifrados: aquí no se escribe nunca un dato que se pueda leer.
 * Cada archivo queda entero o como estaba, aunque el teléfono se apague a mitad.
 */
class Almacen(private val raiz: File) {
    private val paquetes = File(raiz, "paquetes")
    private val documentos = File(raiz, "documentos")
    private val ordenes = File(raiz, "ordenes")

    // ── Lo que publica el ordenador ─────────────────────────────────────────

    /**
     * Dos con el mismo número y distinto contenido son dos archivos: quien lleve el servidor no puede pisar uno bueno. De cada nombre quedan el de la
     * última foto buena y los últimos en llegar, así que tampoco puede llenar el teléfono.
     */
    @Synchronized
    fun guardarPaquete(nombre: String, version: Int, sobre: ByteArray) {
        escribir(File(paquetes, archivoDe(nombre, version, sobre.sha256())), sobre)
        val vigentes = vigente()?.archivos.orEmpty()
        archivos(nombre).filter { it !in vigentes }.sortedWith(compareByDescending<String> { File(paquetes, it).lastModified() }.thenByDescending(::versionDe)).drop(ULTIMOS).forEach { File(paquetes, it).delete() }
    }

    /** Nulo si no está, o si se ha estropeado en el teléfono. */
    @Synchronized
    fun paquete(nombre: String, version: Int, suma: String): PaqueteGuardado? =
        listOf(archivoDe(nombre, version, suma), "$nombre.$version").firstNotNullOfOrNull { a -> guardado(a)?.takeIf { it.suma == suma } } // El segundo nombre es el que les ponía la 0.9.1

    /** Todos los que hay con ese nombre, por su número: primero el más alto. */
    @Synchronized
    fun paquetes(nombre: String): List<PaqueteGuardado> = archivos(nombre).sortedByDescending(::versionDe).mapNotNull(::guardado)

    /** La última foto que se dio por buena. No lleva ningún dato: su número, su momento y nombres de archivos. */
    @Synchronized
    fun vigente(): Vigente? {
        val lineas = File(raiz, VIGENTE).leer()?.decodeToString()?.lines() ?: return null
        return Vigente(lineas[0].toInt(), Instant.parse(lineas[1]), lineas.drop(2).toSet())
    }

    /** Se queda solo con los paquetes que forman esta foto, y con los que han llegado después, que pueden ser parte de la siguiente. */
    @Synchronized
    fun conservar(resumen: String, foto: Vigente) {
        escribir(File(raiz, VIGENTE), (listOf(foto.version, foto.generadaEn) + foto.archivos).joinToString("\n").encodeToByteArray())
        val descargado = File(paquetes, foto.archivos.first { it.substringBefore('.') == resumen }).lastModified()
        val versiones = foto.archivos.associate { it.substringBefore('.') to versionDe(it) }
        for (archivo in paquetes.nombres()) {
            val cuando = File(paquetes, archivo).lastModified()
            // En Android 9 las fechas no llevan milésimas: si empatan, decide la versión
            val esAnterior = cuando < descargado || (cuando == descargado && versionDe(archivo) < (versiones[archivo.substringBefore('.')] ?: 0))
            if (archivo !in foto.archivos && esAnterior) File(paquetes, archivo).delete()
        }
    }

    private fun archivoDe(nombre: String, version: Int, suma: String) = "$nombre.$version.${suma.take(16)}"

    private fun versionDe(archivo: String) = archivo.split('.').getOrNull(1)?.toIntOrNull() ?: 0

    private fun archivos(nombre: String) = paquetes.nombres().filter { it.substringBefore('.') == nombre }

    private fun guardado(archivo: String): PaqueteGuardado? = File(paquetes, archivo).leer()?.let { PaqueteGuardado(archivo, versionDe(archivo), it.sha256(), it) }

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

    fun cuantas(estado: OrdenGuardada.Estado): Int = ordenes().count { it.estado == estado }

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
        File(raiz, VIGENTE).delete()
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
        const val VIGENTE = "vigente"

        /** Un viaje puede cruzarse con una publicación: hacen falta el de antes y el de después. Lo demás es margen. */
        const val ULTIMOS = 4
        val ORDEN = Regex("""(\d{1,18})-([0-9a-f-]{36})\.([A-Z]+)""")
    }
}

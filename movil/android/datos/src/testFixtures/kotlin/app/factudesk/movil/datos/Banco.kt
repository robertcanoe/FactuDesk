package app.factudesk.movil.datos

import app.factudesk.movil.datos.almacen.Almacen
import app.factudesk.movil.datos.cifrado.Claves
import app.factudesk.movil.datos.cifrado.CodigoConexion
import app.factudesk.movil.datos.cifrado.Credencial
import app.factudesk.movil.datos.cifrado.Uso
import app.factudesk.movil.datos.cifrado.alAzar
import app.factudesk.movil.datos.cifrado.base64url
import app.factudesk.movil.datos.contrato.Empaquetado
import app.factudesk.movil.datos.contrato.Operacion
import app.factudesk.movil.datos.ejemplo.OrdenadorDeEjemplo
import app.factudesk.movil.datos.red.Buzon
import app.factudesk.movil.datos.red.BuzonHttp
import app.factudesk.movil.datos.red.Descarga
import app.factudesk.movil.datos.red.FalloBuzon
import app.factudesk.movil.datos.red.PaqueteEnBuzon
import app.factudesk.movil.dominio.Factura
import app.factudesk.movil.dominio.FacturaCitada
import app.factudesk.movil.dominio.Importe
import app.factudesk.movil.dominio.Orden
import app.factudesk.movil.dominio.Reloj
import java.io.File
import java.io.IOException
import java.net.HttpURLConnection
import java.net.URI
import java.nio.file.Files
import java.time.Duration
import java.time.Instant
import java.time.LocalDate
import java.util.Base64
import java.util.UUID
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonNull
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive

val MOVIL = File(System.getProperty("movil"))

/** Con la que van cerrados los datos de ejemplo. */
val CLAVE_EJEMPLO: ByteArray get() = OrdenadorDeEjemplo.CLAVE

class RelojDePrueba(var instante: Instant = OrdenadorDeEjemplo.DIA.atTime(19, 0).atZone(Reloj.MADRID).toInstant()) : Reloj {
    override fun ahora() = instante

    fun pasan(d: Duration) {
        instante += d
    }
}

fun carpeta(): File = Files.createTempDirectory("movil").toFile().also { it.deleteOnExit() }

fun Factura.citada() = FacturaCitada(uid, numero, fecha)

fun cobrar(f: Factura, importe: Importe = f.pendiente, fecha: LocalDate = OrdenadorDeEjemplo.DIA, reloj: Reloj) = Orden.Cobrar(UUID.randomUUID().toString(), reloj.ahora(), f.citada(), importe, fecha, 1, null)

fun deshacer(o: Orden.Cobrar, reloj: Reloj) = Orden.Deshacer(UUID.randomUUID().toString(), reloj.ahora(), o.uid, o.factura)

/** Un buzón al que se le corta la red en el punto que se le diga: la petición número [corte], antes o después de hacerse. */
class BuzonConCortes(private val dentro: Buzon, var corte: Int = Int.MAX_VALUE, private val despues: Boolean = false) : Buzon {
    var peticiones = 0
        private set

    private suspend fun <T> pasar(hacer: suspend () -> T): T {
        val cae = ++peticiones == corte
        if (cae && !despues) throw FalloBuzon.SinConexion(IOException("Corte"))
        return hacer().also { if (cae) throw FalloBuzon.SinConexion(IOException("Corte")) }
    }

    override suspend fun paquetes(): List<PaqueteEnBuzon> = pasar { dentro.paquetes() }

    override suspend fun paquete(nombre: String): Descarga = pasar { dentro.paquete(nombre) }

    override suspend fun documento(id: String): ByteArray = pasar { dentro.documento(id) }

    override suspend fun dejarOrden(uid: String, sobre: ByteArray) = pasar { dentro.dejarOrden(uid, sobre) }

    override suspend fun despedirse() = pasar { dentro.despedirse() }
}

/** Un móvil con sus archivos. */
class Telefono(val reloj: RelojDePrueba = RelojDePrueba(), val raiz: File = carpeta(), var dispositivo: String = Credencial.nueva().id, var claves: Claves = OrdenadorDeEjemplo.claves()) {
    val almacen = Almacen(raiz)
    val cartero = Cartero(almacen, reloj)
    var libro = Libro(almacen, claves, dispositivo, reloj)

    /** Se cierra la app y se vuelve a abrir: solo queda lo que estuviera en el disco. */
    fun reiniciar() = apply { libro = Libro(Almacen(raiz), claves, dispositivo, reloj) }
}

/** El servidor de verdad, en marcha en este ordenador, y un ordenador que publica en él los datos de ejemplo. */
class ServidorDePrueba : AutoCloseable {
    private val carpeta = carpeta()
    val baseDatos = File(carpeta, "buzon.db")
    private val proceso: Process = ProcessBuilder("node", File(MOVIL, "servidor/src/node.ts").path).apply {
        environment() += mapOf("CLAVE_INSTALACION" to INSTALACION, "DATOS" to baseDatos.path, "PUERTO" to "0", "TRAS_PROXY" to "si")
        redirectError(ProcessBuilder.Redirect.INHERIT)
    }.start()
    val direccion: String = proceso.inputReader().readLine()?.substringAfter("en marcha en ") ?: error("El servidor no arranca. Hace falta Node 24 o posterior")
    private var ordenador = Credencial.nueva()

    fun activar() = apply {
        ordenador = Credencial.nueva()
        pedir("POST", "v1/alta", """{"id":"${ordenador.id}","huella":"${ordenador.huella}","sustituir":true}""".encodeToByteArray(), "Bearer $INSTALACION")
    }

    /** Publica lo que tenga [de], como lo haría el Enlace: el resumen, al final. */
    suspend fun publicar(de: Buzon, documentos: List<String> = emptyList()) {
        documentos.forEach { pedir("PUT", "v1/documentos/$it", de.documento(it)) }
        for (p in de.paquetes().sortedBy { it.nombre == "resumen" }) de.paquete(p.nombre).let { pedir("PUT", "v1/paquetes/${p.nombre}", it.sobre, version = it.version, admite = setOf(409)) }
    }

    fun codigo(clave: ByteArray): CodigoConexion {
        val codigo = alAzar(16).base64url()
        pedir("POST", "v1/emparejamientos", """{"huella":"${Credencial("", codigo).huella}"}""".encodeToByteArray())
        return CodigoConexion.leer("FACTUDESK1;$direccion;$codigo;${clave.base64url()}")!!
    }

    fun ordenes(claves: Claves): List<Orden> = Json.parseToJsonElement(pedir("GET", "v1/operaciones").decodeToString()).jsonObject.getValue("operaciones").jsonArray.map { it.jsonObject }.map { o ->
        fun campo(n: String) = o.getValue(n).jsonPrimitive.content
        Empaquetado.abrir(Operacion.serializer(), claves.abrir(Uso.OPERACIONES, Claves.deOperacion(campo("uid"), campo("dispositivo")), Base64.getDecoder().decode(campo("contenido")))).aOrden()
    }

    fun nombres(claves: Claves): List<String> = Json.parseToJsonElement(pedir("GET", "v1/dispositivos").decodeToString()).jsonObject.getValue("dispositivos").jsonArray.map { it.jsonObject }
        .filter { it.getValue("papel").jsonPrimitive.content == "MOVIL" && it["revocadoEn"] is JsonNull }
        .map { claves.abrir(Uso.NOMBRES, Claves.deNombre(it.getValue("id").jsonPrimitive.content), Base64.getDecoder().decode(it.getValue("nombre").jsonPrimitive.content)).decodeToString() }

    fun desconectar(id: String) = pedir("DELETE", "v1/dispositivos/$id")

    fun pedir(metodo: String, ruta: String, cuerpo: ByteArray? = null, autorizacion: String = "Bearer ${ordenador.id}.${ordenador.secreto}", version: Int? = null, admite: Set<Int> = emptySet()): ByteArray =
        (URI("$direccion/$ruta").toURL().openConnection() as HttpURLConnection).run {
            requestMethod = metodo
            setRequestProperty("Authorization", autorizacion)
            version?.let { setRequestProperty("X-Version", "$it") }
            cuerpo?.let {
                doOutput = true
                outputStream.use { s -> s.write(it) }
            }
            check(responseCode < 300 || responseCode in admite) { "$metodo $ruta: $responseCode ${errorStream?.readBytes()?.decodeToString()}" }
            (errorStream ?: inputStream).use { it.readBytes() }
        }

    override fun close() {
        proceso.destroy()
        proceso.waitFor()
    }

    companion object {
        const val INSTALACION = "clave-de-instalacion-inventada-para-pruebas"

        suspend fun registrar(codigo: CodigoConexion, credencial: Credencial, nombre: String = "Samsung de Ana") =
            BuzonHttp.registrar(codigo, credencial, Claves(codigo.clave).cerrar(Uso.NOMBRES, Claves.deNombre(credencial.id), nombre.encodeToByteArray()))

        suspend fun conectar(codigo: CodigoConexion, reloj: RelojDePrueba = RelojDePrueba()): Pair<Telefono, BuzonHttp> {
            val credencial = Credencial.nueva()
            registrar(codigo, credencial)
            return Telefono(reloj, dispositivo = credencial.id, claves = Claves(codigo.clave)) to BuzonHttp(codigo.servidor, credencial)
        }
    }
}

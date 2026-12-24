package app.factudesk.movil.datos.red

import app.factudesk.movil.datos.cifrado.CodigoConexion
import app.factudesk.movil.datos.cifrado.Credencial
import app.factudesk.movil.datos.cifrado.sha256
import java.io.IOException
import java.time.Duration
import java.util.Base64
import kotlin.coroutines.resume
import kotlin.coroutines.resumeWithException
import kotlinx.coroutines.suspendCancellableCoroutine
import kotlinx.serialization.Serializable
import kotlinx.serialization.SerializationException
import kotlinx.serialization.json.Json
import okhttp3.Call
import okhttp3.Callback
import okhttp3.ConnectionSpec
import okhttp3.HttpUrl.Companion.toHttpUrl
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody
import okhttp3.RequestBody.Companion.toRequestBody
import okhttp3.Response

/** Habla con el servidor de verdad. */
class BuzonHttp(servidor: String, private val credencial: Credencial, private val http: OkHttpClient = cliente()) : Buzon {
    private val base = servidor.toHttpUrl()

    override suspend fun paquetes(): List<PaqueteEnBuzon> = leer<Lista>(pedir("GET", "v1/paquetes").cuerpo).paquetes.map { PaqueteEnBuzon(it.nombre, it.version, it.suma) }

    override suspend fun paquete(nombre: String): Descarga = pedir("GET", "v1/paquetes/$nombre").let {
        Descarga(it.version ?: throw FalloBuzon.NoEsElBuzon("falta la versión"), it.entero())
    }

    override suspend fun documento(id: String): ByteArray = pedir("GET", "v1/documentos/$id").entero()

    override suspend fun dejarOrden(uid: String, sobre: ByteArray) {
        pedir("PUT", "v1/operaciones/$uid", sobre.toRequestBody(BYTES), sobre.sha256())
    }

    override suspend fun despedirse() {
        pedir("DELETE", "v1/dispositivos/yo")
    }

    private suspend fun pedir(metodo: String, ruta: String, cuerpo: RequestBody? = null, suma: String? = null): Respuesta {
        val peticion = Request.Builder().url(base.resolve(ruta)!!).method(metodo, cuerpo).header("Authorization", "Bearer ${credencial.id}.${credencial.secreto}")
        suma?.let { peticion.header("X-Suma", it) }
        return http.pedir(peticion.build())
    }

    @Serializable
    private data class Lista(val paquetes: List<Uno>) {
        @Serializable
        data class Uno(val nombre: String, val version: Int, val suma: String)
    }

    companion object {
        private val BYTES = "application/octet-stream".toMediaType()

        /** Sin redirecciones, para que la credencial no acabe en otro sitio. Los sitios sin cifrar solo valen si son este mismo aparato. */
        fun cliente(): OkHttpClient = OkHttpClient.Builder().followRedirects(false).followSslRedirects(false).connectionSpecs(listOf(ConnectionSpec.MODERN_TLS, ConnectionSpec.CLEARTEXT))
            .connectTimeout(Duration.ofSeconds(15)).readTimeout(Duration.ofSeconds(30)).callTimeout(Duration.ofSeconds(90))
            .addInterceptor { c ->
                val url = c.request().url
                if (!url.isHttps && url.host !in CodigoConexion.EN_ESTE_APARATO) throw IOException("Sin cifrar no se envía nada")
                c.proceed(c.request().newBuilder().header("User-Agent", "FactuDeskMovil").build())
            }.build()

        /** Registra este móvil con el código del QR. Repetirlo con la misma credencial vale, por si se cortó la conexión. */
        suspend fun registrar(codigo: CodigoConexion, credencial: Credencial, nombreCifrado: ByteArray, http: OkHttpClient = cliente()) {
            val cuerpo = Json.encodeToString(Alta(codigo.codigo, credencial.id, credencial.huella, Base64.getEncoder().encodeToString(nombreCifrado)))
            http.pedir(Request.Builder().url(codigo.servidor.toHttpUrl().resolve("v1/dispositivos")!!).post(cuerpo.toRequestBody("application/json".toMediaType())).build())
        }
    }
}

@Serializable
private data class Alta(val codigo: String, val id: String, val huella: String, val nombre: String)

@Serializable
private data class Problema(val codigo: String, val title: String = "")

private class Respuesta(val cuerpo: ByteArray, val version: Int?, private val suma: String?) {
    /** El cuerpo, después de comprobar que ha llegado entero. */
    fun entero(): ByteArray = if (suma == null || suma == cuerpo.sha256()) cuerpo else throw FalloBuzon.SinConexion(IOException("Ha llegado incompleto"))
}

private val tolerante = Json { ignoreUnknownKeys = true }
private const val MAXIMO = 2L * 1024 * 1024

private inline fun <reified T> leer(cuerpo: ByteArray): T = try {
    tolerante.decodeFromString(cuerpo.decodeToString())
} catch (e: SerializationException) {
    throw FalloBuzon.NoEsElBuzon(e::class.java.simpleName)
}

private suspend fun OkHttpClient.pedir(peticion: Request): Respuesta = suspendCancellableCoroutine { sigue ->
    val llamada = newCall(peticion)
    sigue.invokeOnCancellation { llamada.cancel() }
    llamada.enqueue(object : Callback {
        override fun onFailure(call: Call, e: IOException) = sigue.resumeWithException(FalloBuzon.SinConexion(e))

        override fun onResponse(call: Call, response: Response) {
            val resultado = try {
                response.use { Result.success(entender(it)) }
            } catch (e: FalloBuzon) {
                Result.failure(e)
            } catch (e: IOException) {
                Result.failure(FalloBuzon.SinConexion(e))
            }
            resultado.fold({ sigue.resume(it) }, { sigue.resumeWithException(it) })
        }
    })
}

private fun entender(r: Response): Respuesta {
    val fuente = r.body.source()
    if (fuente.request(MAXIMO + 1)) throw FalloBuzon.NoEsElBuzon("respuesta demasiado grande")
    val cuerpo = fuente.readByteArray()
    if (r.isSuccessful) return Respuesta(cuerpo, r.header("X-Version")?.toIntOrNull(), r.header("X-Suma"))
    if (r.body.contentType()?.subtype != "problem+json") {
        // Un proveedor caído contesta con su propia página: no es que el servidor diga que no
        throw if (r.code >= 500 || r.code == 429) FalloBuzon.MasTarde("HTTP ${r.code}") else FalloBuzon.NoEsElBuzon("HTTP ${r.code}")
    }
    val problema = leer<Problema>(cuerpo)
    throw if (r.code >= 500 || r.code == 429) FalloBuzon.MasTarde(problema.codigo) else FalloBuzon.Rechazo(problema.codigo, problema.title)
}

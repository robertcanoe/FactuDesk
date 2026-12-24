package app.factudesk.movil.datos.cifrado

import java.net.URI
import java.security.GeneralSecurityException
import java.security.MessageDigest
import java.security.SecureRandom
import java.util.Base64
import javax.crypto.Cipher
import javax.crypto.Mac
import javax.crypto.spec.GCMParameterSpec
import javax.crypto.spec.SecretKeySpec

private val AZAR = SecureRandom()

internal fun alAzar(bytes: Int) = ByteArray(bytes).also(AZAR::nextBytes)

internal fun ByteArray.base64url(): String = Base64.getUrlEncoder().withoutPadding().encodeToString(this)

internal fun ByteArray.sha256(): String = MessageDigest.getInstance("SHA-256").digest(this).joinToString("") { "%02x".format(null, it) }

/** Para qué es cada clave derivada. Un sobre de un uso no se puede abrir con la de otro. */
enum class Uso(val nombre: String) { PAQUETES("paquetes"), DOCUMENTOS("documentos"), OPERACIONES("operaciones"), NOMBRES("nombres") }

/**
 * Cifrado de extremo a extremo con el ordenador. El servidor no tiene la clave. El formato está en movil/docs/SEGURIDAD.md §3 y lo cumple igual el
 * Enlace: movil/contrato/vectores.json lo comprueba en los dos lados.
 */
class Claves(raiz: ByteArray) {
    private val derivadas: Map<Uso, SecretKeySpec>

    init {
        require(raiz.size == LONGITUD) { "La clave debe tener 256 bits" }
        val intermedia = hmac(ByteArray(LONGITUD), raiz) // HKDF sin sal (RFC 5869)
        derivadas = Uso.entries.associateWith { SecretKeySpec(hmac(intermedia, "FactuDesk movil/1/${it.nombre}".encodeToByteArray() + 1), "AES") }
    }

    /** @param contexto Qué es: nombre y versión. Va autenticado: si no coincide al abrir, el sobre no se abre. */
    fun cerrar(uso: Uso, contexto: String, contenido: ByteArray): ByteArray = cerrar(uso, contexto, contenido, alAzar(NONCE))

    fun abrir(uso: Uso, contexto: String, sobre: ByteArray): ByteArray {
        if (sobre.size < MARCA.size + NONCE + ETIQUETA || !sobre.copyOf(MARCA.size).contentEquals(MARCA)) throw GeneralSecurityException("No es un sobre cifrado")
        return cifrador(Cipher.DECRYPT_MODE, uso, contexto, sobre.copyOfRange(MARCA.size, MARCA.size + NONCE)).doFinal(sobre, MARCA.size + NONCE, sobre.size - MARCA.size - NONCE)
    }

    /** Con el nonce fijado, solo para los vectores de prueba: repetirlo con la misma clave rompería el cifrado. */
    internal fun cerrar(uso: Uso, contexto: String, contenido: ByteArray, nonce: ByteArray): ByteArray = MARCA + nonce + cifrador(Cipher.ENCRYPT_MODE, uso, contexto, nonce).doFinal(contenido)

    private fun cifrador(modo: Int, uso: Uso, contexto: String, nonce: ByteArray) = Cipher.getInstance("AES/GCM/NoPadding").apply {
        init(modo, derivadas.getValue(uso), GCMParameterSpec(ETIQUETA * 8, nonce))
        updateAAD("FDM1|${uso.nombre}|$contexto".encodeToByteArray())
    }

    companion object {
        const val LONGITUD = 32
        private const val NONCE = 12
        private const val ETIQUETA = 16
        private val MARCA = "FDM1".encodeToByteArray()

        fun dePaquete(nombre: String, version: Int) = "$nombre|$version"

        fun deDocumento(id: String) = "$id|1"

        fun deOperacion(uid: String, dispositivo: String) = "$uid|$dispositivo"

        fun deNombre(dispositivo: String) = "$dispositivo|1"

        private fun hmac(clave: ByteArray, datos: ByteArray): ByteArray = Mac.getInstance("HmacSHA256").run {
            init(SecretKeySpec(clave, "HmacSHA256"))
            doFinal(datos)
        }
    }
}

/** Quién es este móvil para el servidor. El secreto no se guarda allí: solo su huella. */
data class Credencial(val id: String, val secreto: String) {
    val huella: String get() = MessageDigest.getInstance("SHA-256").digest(secreto.encodeToByteArray()).base64url()

    override fun toString() = "Credencial($id)" // Para que el secreto no acabe en un registro

    companion object {
        fun nueva() = Credencial(alAzar(16).base64url(), alAzar(32).base64url())
    }
}

/** Lo que lleva el QR que enseña el ordenador: dónde está el servidor, un código de un solo uso y la clave. */
class CodigoConexion private constructor(val servidor: String, val codigo: String, val clave: ByteArray) {
    companion object {
        private val FORMA = Regex("""FACTUDESK1;(https?://[^;\s]+);([A-Za-z0-9_-]{22});([A-Za-z0-9_-]{43})""")

        /** Nulo si no es un código de conexión de FactuDesk. */
        fun leer(texto: String): CodigoConexion? {
            val (servidor, codigo, clave) = FORMA.matchEntire(texto.trim())?.destructured ?: return null
            val direccion = runCatching { URI(servidor) }.getOrNull()?.takeIf { it.host != null && it.userInfo == null && it.query == null && it.fragment == null && it.path.isNullOrEmpty() } ?: return null
            // Solo cifrado. Sin cifrar, únicamente un servidor de pruebas en el mismo aparato
            if (direccion.scheme != "https" && direccion.host !in EN_ESTE_APARATO) return null
            return CodigoConexion(servidor, codigo, Base64.getUrlDecoder().decode(clave).takeIf { it.size == Claves.LONGITUD } ?: return null)
        }

        /** 10.0.2.2 es, desde el emulador de Android, el ordenador en el que corre. La app instalada no admite nada sin cifrar: lo impide Android. */
        internal val EN_ESTE_APARATO = setOf("127.0.0.1", "localhost", "10.0.2.2")
    }
}

package app.factudesk.movil.seguridad

import android.content.Context
import android.content.pm.PackageManager
import android.os.Build
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyPermanentlyInvalidatedException
import android.security.keystore.KeyProperties
import android.security.keystore.UserNotAuthenticatedException
import java.security.GeneralSecurityException
import java.security.KeyStore
import java.security.KeyStoreException
import java.security.ProviderException
import javax.crypto.AEADBadTagException
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

/** Hay que identificarse otra vez: ha pasado demasiado tiempo desde la última. */
class HayQueIdentificarseException : Exception()

/** Android ha destruido la clave, porque se quitó el bloqueo de pantalla. Lo que protegía ya no se puede leer. */
class ClavePerdidaException : Exception()

/** El almacén de claves del teléfono ha fallado. Suele arreglarse solo o al reiniciar: no hay que borrar nada. */
class CofreAveriadoException(causa: Exception) : Exception(causa)

/** Protege unos pocos bytes con una clave que no sale del teléfono. */
interface Cofre {
    fun cerrar(contenido: ByteArray): ByteArray

    fun abrir(cerrado: ByteArray): ByteArray

    fun destruir()
}

/**
 * La clave vive en el chip de seguridad del teléfono, si lo tiene. Copiar los archivos de la app a otro aparato no sirve de nada.
 * @param pideIdentificarse Solo se puede usar en los segundos siguientes a la huella, la cara o el PIN.
 */
class CofreDelTelefono(private val contexto: Context, private val alias: String, private val pideIdentificarse: Boolean) : Cofre {
    private val almacen = KeyStore.getInstance(PROVEEDOR).apply { load(null) }

    override fun cerrar(contenido: ByteArray): ByteArray = traducir {
        try {
            clave()?.let { cifrar(it, contenido) }
        } catch (_: KeyPermanentlyInvalidatedException) { // La de antes ya no vale para nada
            almacen.deleteEntry(alias)
            null
        } ?: estrenar(contenido)
    }

    /** La primera vez. En un chip aparte, si lo hay; si no, en el almacén seguro del procesador, que tienen todos. */
    private fun estrenar(contenido: ByteArray): ByteArray {
        if (contexto.packageManager.hasSystemFeature(PackageManager.FEATURE_STRONGBOX_KEYSTORE)) {
            try {
                return cifrar(generar(chipAparte = true), contenido)
            } catch (e: UserNotAuthenticatedException) {
                throw e
            } catch (_: GeneralSecurityException) {
                almacen.deleteEntry(alias) // Lo anuncia, pero no puede con esta clave
            } catch (_: ProviderException) {
                almacen.deleteEntry(alias) // Cada fabricante falla a su manera
            }
        }
        return cifrar(generar(chipAparte = false), contenido)
    }

    private fun cifrar(clave: SecretKey, contenido: ByteArray): ByteArray = Cipher.getInstance(TRANSFORMACION).run {
        init(Cipher.ENCRYPT_MODE, clave)
        iv + doFinal(contenido)
    }

    override fun abrir(cerrado: ByteArray): ByteArray = traducir {
        val cifrador = Cipher.getInstance(TRANSFORMACION)
        cifrador.init(Cipher.DECRYPT_MODE, clave() ?: throw ClavePerdidaException(), GCMParameterSpec(128, cerrado, 0, NONCE))
        cifrador.doFinal(cerrado, NONCE, cerrado.size - NONCE)
    }

    override fun destruir() = try {
        almacen.deleteEntry(alias)
    } catch (_: KeyStoreException) {
        // Lo que protegía ya se ha borrado: sola no sirve para nada
    }

    private inline fun <T> traducir(hacer: () -> T): T = try {
        hacer()
    } catch (_: UserNotAuthenticatedException) {
        throw HayQueIdentificarseException()
    } catch (_: KeyPermanentlyInvalidatedException) {
        destruir()
        throw ClavePerdidaException()
    } catch (_: AEADBadTagException) { // Lo cerró otra clave, o el archivo está estropeado: tampoco se podrá abrir nunca
        throw ClavePerdidaException()
    } catch (e: GeneralSecurityException) {
        throw CofreAveriadoException(e)
    } catch (e: ProviderException) {
        throw CofreAveriadoException(e)
    }

    private fun clave() = almacen.getKey(alias, null) as SecretKey?

    private fun generar(chipAparte: Boolean): SecretKey {
        val forma = KeyGenParameterSpec.Builder(alias, KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT).setBlockModes(KeyProperties.BLOCK_MODE_GCM)
            .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).setKeySize(256).setIsStrongBoxBacked(chipAparte)
        if (pideIdentificarse) {
            forma.setUserAuthenticationRequired(true)
            // De Android 12 a 14 falla si el teléfono se ha desbloqueado con la cara (lo avisa su documentación). Identificarse se exige siempre
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.VANILLA_ICE_CREAM) forma.setUnlockedDeviceRequired(true)
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
                forma.setUserAuthenticationParameters(SEGUNDOS, KeyProperties.AUTH_BIOMETRIC_STRONG or KeyProperties.AUTH_DEVICE_CREDENTIAL)
            } else {
                @Suppress("DEPRECATION")
                forma.setUserAuthenticationValidityDurationSeconds(SEGUNDOS)
            }
        }
        return KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, PROVEEDOR).apply { init(forma.build()) }.generateKey()
    }

    private companion object {
        const val PROVEEDOR = "AndroidKeyStore"
        const val TRANSFORMACION = "AES/GCM/NoPadding"
        const val NONCE = 12

        /** Lo justo para abrir la clave después de identificarse. */
        const val SEGUNDOS = 30
    }
}

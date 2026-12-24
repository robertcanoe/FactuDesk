package app.factudesk.movil.seguridad

import android.app.KeyguardManager
import android.content.Context
import android.os.Build
import android.os.SystemClock
import androidx.biometric.BiometricManager.Authenticators.BIOMETRIC_STRONG
import androidx.biometric.BiometricManager.Authenticators.BIOMETRIC_WEAK
import androidx.biometric.BiometricManager.Authenticators.DEVICE_CREDENTIAL
import androidx.biometric.BiometricPrompt
import androidx.core.content.ContextCompat
import androidx.core.content.getSystemService
import androidx.fragment.app.FragmentActivity
import kotlin.coroutines.resume
import kotlinx.coroutines.suspendCancellableCoroutine

sealed interface Identificacion {
    data object Correcta : Identificacion

    /** La persona ha cerrado la pregunta. */
    data object Cancelada : Identificacion

    /** Android no ha podido. El texto es suyo y está en el idioma del teléfono. */
    data class Imposible(val motivo: String) : Identificacion
}

/** Pregunta quién es: la huella o el PIN del propio teléfono, o la cara si es de las que Android da por seguras. La app no ve ninguna de las tres. */
interface Identificador {
    /** Sin bloqueo de pantalla no hay forma de proteger los datos. */
    fun hayBloqueoDePantalla(): Boolean

    /** Está la pregunta delante. En algunos teléfonos es otra pantalla, y parece que se ha salido de la app. */
    val preguntando: Boolean

    /** Cuándo se identificó por última vez, según [SystemClock.elapsedRealtime]. */
    val ultimaVez: Long?

    suspend fun identificar(actividad: FragmentActivity, titulo: String): Identificacion
}

class IdentificadorDelTelefono(private val contexto: Context) : Identificador {
    override fun hayBloqueoDePantalla() = contexto.getSystemService<KeyguardManager>()?.isDeviceSecure == true

    override var preguntando = false
        private set

    override var ultimaVez: Long? = null
        private set

    override suspend fun identificar(actividad: FragmentActivity, titulo: String): Identificacion {
        preguntando = true
        try {
            return preguntar(actividad, titulo).also { if (it == Identificacion.Correcta) ultimaVez = SystemClock.elapsedRealtime() }
        } finally {
            preguntando = false
        }
    }

    private suspend fun preguntar(actividad: FragmentActivity, titulo: String): Identificacion = suspendCancellableCoroutine { sigue ->
        val pregunta = BiometricPrompt(actividad, ContextCompat.getMainExecutor(actividad), object : BiometricPrompt.AuthenticationCallback() {
            override fun onAuthenticationSucceeded(result: BiometricPrompt.AuthenticationResult) = contestar(Identificacion.Correcta)

            override fun onAuthenticationError(errorCode: Int, errString: CharSequence) = contestar(if (errorCode in CANCELADA) Identificacion.Cancelada else Identificacion.Imposible(errString.toString()))

            private fun contestar(r: Identificacion) {
                if (sigue.isActive) sigue.resume(r)
            }
        })
        sigue.invokeOnCancellation { pregunta.cancelAuthentication() }
        // Antes de Android 11 no se puede pedir a la vez biometría fuerte y PIN; allí la clave exige igualmente una de las dos
        val formas = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) BIOMETRIC_STRONG or DEVICE_CREDENTIAL else BIOMETRIC_WEAK or DEVICE_CREDENTIAL
        pregunta.authenticate(BiometricPrompt.PromptInfo.Builder().setTitle(titulo).setAllowedAuthenticators(formas).setConfirmationRequired(false).build())
    }

    private companion object {
        val CANCELADA = setOf(BiometricPrompt.ERROR_USER_CANCELED, BiometricPrompt.ERROR_CANCELED, BiometricPrompt.ERROR_NEGATIVE_BUTTON)
    }
}

package app.factudesk.movil.sesion

import android.os.SystemClock
import androidx.lifecycle.DefaultLifecycleObserver
import androidx.lifecycle.LifecycleOwner
import androidx.lifecycle.lifecycleScope
import app.factudesk.movil.seguridad.Identificador
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

/** Cierra los datos cuando la app lleva un rato sin verse, y los pone al día cuando vuelve y mientras se está mirando. */
class Cerrojo(private val sesion: Sesion, private val ajustes: Ajustes, private val identificador: Identificador, private val milisegundos: () -> Long = SystemClock::elapsedRealtime) : DefaultLifecycleObserver {
    private var cuentaAtras: Job? = null
    private var salio: Long? = null
    private var alDia: Job? = null

    override fun onStop(owner: LifecycleOwner) {
        alDia?.cancel()
        salio = milisegundos()
        val espera = ajustes.preferencias.value.bloqueo.segundos * 1_000
        cuentaAtras = owner.lifecycleScope.launch {
            delay(espera)
            while (identificador.preguntando) delay(1_000) // No se ha ido: está poniendo el PIN en una pantalla de Android
            sesion.bloquear()
        }
    }

    override fun onStart(owner: LifecycleOwner) {
        cuentaAtras?.cancel()
        // Con el teléfono dormido la cuenta atrás se para: se mira también cuánto ha pasado de verdad
        val fuera = salio?.takeUnless { s -> identificador.ultimaVez?.let { it >= s } == true }?.let { milisegundos() - it }
        salio = null
        if (fuera != null && fuera >= ajustes.preferencias.value.bloqueo.segundos * 1_000) sesion.bloquear()
        alDia = owner.lifecycleScope.launch {
            if (fuera != null) sesion.sincronizarSola()
            while (true) {
                delay(CADA)
                sesion.sincronizarSola()
            }
        }
    }

    private companion object {
        const val CADA = 60_000L
    }
}

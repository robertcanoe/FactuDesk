package app.factudesk.movil.sesion

import android.content.Context
import androidx.work.BackoffPolicy
import androidx.work.Constraints
import androidx.work.CoroutineWorker
import androidx.work.ExistingPeriodicWorkPolicy
import androidx.work.ExistingWorkPolicy
import androidx.work.NetworkType
import androidx.work.OneTimeWorkRequestBuilder
import androidx.work.PeriodicWorkRequestBuilder
import androidx.work.WorkManager
import androidx.work.WorkerParameters
import app.factudesk.movil.FactuDeskApp
import java.util.concurrent.TimeUnit

/** Lleva los cobros al servidor cuando vuelve la conexión, aunque la app esté cerrada y el teléfono bloqueado. No puede leerlos. */
class EnvioEnSegundoPlano(contexto: Context, parametros: WorkerParameters) : CoroutineWorker(contexto, parametros) {
    override suspend fun doWork(): Result = if ((applicationContext as FactuDeskApp).contenedor.sesion.enviarEnSegundoPlano()) Result.retry() else Result.success()
}

class SegundoPlanoDeAndroid(private val contexto: Context) : SegundoPlano {
    private val trabajos get() = WorkManager.getInstance(contexto)

    override fun enviar() {
        val trabajo = OneTimeWorkRequestBuilder<EnvioEnSegundoPlano>().setConstraints(CON_RED).setBackoffCriteria(BackoffPolicy.EXPONENTIAL, 1, TimeUnit.MINUTES).build()
        // El nuevo envía también lo que llevara el anterior, y no hereda la espera que se le haya acumulado
        trabajos.enqueueUniqueWork(ENVIAR, ExistingWorkPolicy.REPLACE, trabajo)
    }

    override fun cadaRato() {
        val trabajo = PeriodicWorkRequestBuilder<EnvioEnSegundoPlano>(3, TimeUnit.HOURS).setConstraints(CON_RED).build()
        trabajos.enqueueUniquePeriodicWork(CADA_RATO, ExistingPeriodicWorkPolicy.KEEP, trabajo)
    }

    override fun parar() {
        trabajos.cancelUniqueWork(ENVIAR)
        trabajos.cancelUniqueWork(CADA_RATO)
    }

    companion object {
        const val ENVIAR = "enviar"
        const val CADA_RATO = "poner-al-dia"
        private val CON_RED = Constraints.Builder().setRequiredNetworkType(NetworkType.CONNECTED).build()
    }
}

package app.factudesk.movil

import android.app.Application
import android.content.Context
import android.os.Build
import android.os.SystemClock
import androidx.lifecycle.ProcessLifecycleOwner
import app.factudesk.movil.pdf.DibujantePdf
import app.factudesk.movil.pdf.DibujantePdfDeAndroid
import app.factudesk.movil.seguridad.CofreDelTelefono
import app.factudesk.movil.seguridad.Identificador
import app.factudesk.movil.seguridad.IdentificadorDelTelefono
import app.factudesk.movil.sesion.Ajustes
import app.factudesk.movil.sesion.Cerrojo
import app.factudesk.movil.sesion.SegundoPlanoDeAndroid
import app.factudesk.movil.sesion.Sesion
import java.time.Duration
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob

/** Las piezas de la app, unidas en un solo sitio. Las pruebas ponen otras. */
interface Contenedor {
    val sesion: Sesion
    val ajustes: Ajustes
    val identificador: Identificador
    val dibujante: DibujantePdf
}

class ContenedorDeAndroid(contexto: Context) : Contenedor {
    override val ajustes = Ajustes(contexto)
    override val identificador = IdentificadorDelTelefono(contexto)
    override val dibujante = DibujantePdfDeAndroid(contexto)
    private val arranque = SystemClock.elapsedRealtime()

    override val sesion = Sesion(
        carpeta = contexto.noBackupFilesDir,
        ajustes = ajustes,
        datos = CofreDelTelefono(contexto, "datos", pideIdentificarse = true),
        conexion = CofreDelTelefono(contexto, "conexion", pideIdentificarse = false),
        ambito = CoroutineScope(SupervisorJob() + Dispatchers.Main.immediate),
        fondo = Dispatchers.IO,
        nombreDelMovil = "${Build.MANUFACTURER.replaceFirstChar { it.uppercaseChar() }} ${Build.MODEL}",
        transcurrido = { Duration.ofMillis(SystemClock.elapsedRealtime() - arranque) },
        segundoPlano = SegundoPlanoDeAndroid(contexto),
    )
}

open class FactuDeskApp : Application() {
    open val contenedor: Contenedor by lazy { ContenedorDeAndroid(this) }

    override fun onCreate() {
        super.onCreate()
        ProcessLifecycleOwner.get().lifecycle.addObserver(Cerrojo(contenedor.sesion, contenedor.ajustes, contenedor.identificador))
    }
}

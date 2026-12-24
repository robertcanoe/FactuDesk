package app.factudesk.movil.sesion

import android.content.Context
import androidx.core.content.edit
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow

enum class Aspecto(val nombre: String) { TELEFONO("El del teléfono"), CLARO("Claro"), OSCURO("Oscuro") }

/** Cuánto puede estar la app en segundo plano sin volver a pedir la huella. */
enum class Bloqueo(val nombre: String, val segundos: Long) { ENSEGUIDA("Nada más salir", 0), UN_MINUTO("Al minuto", 60), CINCO_MINUTOS("A los 5 minutos", 300) }

data class Preferencias(val aspecto: Aspecto = Aspecto.TELEFONO, val bloqueo: Bloqueo = Bloqueo.UN_MINUTO)

/** Lo que se queda aunque se cierre la app. No hay ningún dato del negocio. */
class Ajustes(contexto: Context) {
    private val guardados = contexto.getSharedPreferences("ajustes", Context.MODE_PRIVATE)
    private val estado = MutableStateFlow(Preferencias(leer("aspecto", Aspecto.TELEFONO), leer("bloqueo", Bloqueo.UN_MINUTO)))
    val preferencias: StateFlow<Preferencias> = estado.asStateFlow()

    fun cambiar(nuevas: Preferencias) {
        guardados.edit {
            putString("aspecto", nuevas.aspecto.name)
            putString("bloqueo", nuevas.bloqueo.name)
        }
        estado.value = nuevas
    }

    /** Lo que hay que contar al abrir la app: que la han desconectado, por ejemplo. Nulo si nada. */
    var aviso: Aviso?
        get() = guardados.getString("aviso", null)?.let { n -> Aviso.entries.firstOrNull { it.name == n } }
        set(nuevo) = guardados.edit { if (nuevo == null) remove("aviso") else putString("aviso", nuevo.name) }

    private inline fun <reified T : Enum<T>> leer(clave: String, porDefecto: T): T = guardados.getString(clave, null)?.let { n -> enumValues<T>().firstOrNull { it.name == n } } ?: porDefecto
}

/** Por qué ya no hay datos en este móvil. */
enum class Aviso(val texto: String) {
    DESCONECTADO("Este móvil ya no está conectado y se han borrado sus datos."),
    OTRO_ORDENADOR("Hay un ordenador nuevo en lugar del anterior. Conecta el móvil con él y le llegarán los cobros que apuntaste aquí."),
    CLAVE_PERDIDA("Se ha quitado el bloqueo de pantalla del teléfono, y Android ha destruido la clave que protegía tus datos. Conéctalo de nuevo."),
}

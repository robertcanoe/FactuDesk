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
        get() = guardados.getString("aviso", null)?.let { n -> Aviso.Motivo.entries.firstOrNull { it.name == n } }?.let { Aviso(it, guardados.getInt("perdidos", 0)) }
        set(nuevo) = guardados.edit {
            putString("aviso", nuevo?.motivo?.name)
            putInt("perdidos", nuevo?.sinEnviar ?: 0)
        }

    /** Cobros apuntados con otro ordenador que no se han podido recuperar, y que aún hay que contar. */
    var perdidos: Int
        get() = guardados.getInt("sin-recuperar", 0)
        set(n) = guardados.edit { putInt("sin-recuperar", n) }

    private inline fun <reified T : Enum<T>> leer(clave: String, porDefecto: T): T = guardados.getString(clave, null)?.let { n -> enumValues<T>().firstOrNull { it.name == n } } ?: porDefecto
}

/**
 * Por qué ya no hay datos en este móvil.
 * @property sinEnviar Lo que se había apuntado aquí y no llegó a salir. Se dice siempre: con dinero de por medio, callarlo sería mentir.
 */
data class Aviso(val motivo: Motivo, val sinEnviar: Int = 0) {
    enum class Motivo(val texto: String) {
        DESCONECTADO("Este móvil ya no está conectado y se han borrado sus datos."),
        OTRO_ORDENADOR("Hay un ordenador nuevo en lugar del anterior. Conecta el móvil con él y le llegarán los cobros que apuntaste aquí."),
        CLAVE_PERDIDA("Se ha quitado el bloqueo de pantalla del teléfono, y Android ha destruido la clave que protegía tus datos. Conéctalo de nuevo."),

        /** Lo mismo, con algo que aún puede llegar. */
        CLAVE_PERDIDA_ENVIANDO(CLAVE_PERDIDA.texto),
    }

    val texto: String
        get() {
            if (sinEnviar == 0) return motivo.texto
            val cuanto = if (sinEnviar == 1) "Lo último que apuntaste" else "Lo último que apuntaste ($sinEnviar cambios)"
            return motivo.texto + when (motivo) {
                Motivo.CLAVE_PERDIDA -> " $cuanto no había llegado al ordenador y se ha perdido: repasa tus cobros en FactuDesk."
                Motivo.CLAVE_PERDIDA_ENVIANDO -> " $cuanto todavía no ha salido del móvil. Va cerrado y saldrá solo en cuanto haya conexión: hasta entonces no desinstales la app."
                else -> " $cuanto no había llegado al ordenador. Se guarda aquí, cerrado, y se enviará si vuelves a conectar este móvil."
            }
        }
}

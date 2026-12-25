package app.factudesk.movil.ui.pantallas

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalResources
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import app.factudesk.movil.BuildConfig
import app.factudesk.movil.R
import app.factudesk.movil.datos.Viaje
import app.factudesk.movil.dominio.Formato
import app.factudesk.movil.sesion.Aspecto
import app.factudesk.movil.sesion.Bloqueo
import app.factudesk.movil.sesion.EstadoSesion
import app.factudesk.movil.sesion.Sesion
import app.factudesk.movil.ui.Destino
import app.factudesk.movil.ui.Mando
import app.factudesk.movil.ui.comunes.Barra
import app.factudesk.movil.ui.comunes.BotonGrande
import app.factudesk.movil.ui.comunes.BotonSecundario
import app.factudesk.movil.ui.comunes.Cuerpo
import app.factudesk.movil.ui.comunes.Dato
import app.factudesk.movil.ui.comunes.MARGEN
import app.factudesk.movil.ui.comunes.Opciones
import app.factudesk.movil.ui.comunes.Raya
import app.factudesk.movil.ui.comunes.Tarjeta
import app.factudesk.movil.ui.comunes.Titulo
import app.factudesk.movil.ui.tema.Iconos
import app.factudesk.movil.ui.tema.Tema
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.launch

private val PREGUNTAS = listOf(
    "¿Cómo hago una factura?" to "En el ordenador, con FactuDesk. El móvil consulta y apunta cobros, pero no emite, corrige ni numera facturas: así solo hay un sitio donde se hacen.",
    "¿Funciona con el ordenador apagado?" to "Sí. Ves lo último que publicó, y los cobros que apuntes le llegarán cuando se encienda. Arriba, en Inicio, siempre pone de cuándo son los datos.",
    "¿Y sin conexión?" to "También. Lo que apuntes se queda guardado en el móvil y se envía solo al volver la conexión, aunque cierres la app.",
    "Me he equivocado al apuntar un cobro" to "Abre la factura y toca «Deshacer» junto al cobro. Lo que se apuntó en el ordenador se corrige allí.",
    "¿Qué hago si pierdo el móvil?" to "En el ordenador, usa «desconectar» en el Enlace: el móvil deja de poder entrar, se cambia la clave y sus datos se borran en cuanto se conecte. Mientras tanto siguen cifrados y solo se abren con tu huella o tu PIN.",
)

private const val PRIVACIDAD = "Tus datos van cifrados del ordenador a este móvil: ni quien aloja el servidor puede leerlos. En el teléfono se guardan cifrados, y la clave está en su chip de seguridad. La app no lleva " +
    "publicidad ni estadísticas de uso, no avisa de nada a terceros y no se copia a la nube de Google. Solo usa la cámara para leer el código de conexión."

@Composable
fun PantallaAjustes(e: EstadoSesion.Abierta, mando: Mando) {
    val ajustes = mando.piezas.ajustes
    val p by ajustes.preferencias.collectAsStateWithLifecycle()
    var licencias by rememberSaveable { mutableStateOf(false) }
    Column(Modifier.fillMaxSize()) {
        Barra("Ajustes", mando::volver)
        Cuerpo(Modifier.verticalScroll(rememberScrollState())) {
            Tarjeta {
                Titulo("Conexión")
                Dato("Datos del ordenador", e.cartera?.let { Formato.cuando(it.foto.generadaEn, e.hoy) } ?: "Aún no hay")
                Dato("Servidor", if (e.esEjemplo) "De ejemplo" else when (e.red.ultimo) {
                    is Viaje.Hecho -> "Conectado"
                    Viaje.SinConexion -> "Sin conexión"
                    Viaje.NoMeConoce -> "No reconoce este móvil"
                    Viaje.SinEspacio -> "El teléfono no tiene espacio"
                    is Viaje.LimiteDiario -> "Ha llegado a su límite de hoy"
                    null -> "Conectando…"
                    else -> "No contesta bien"
                })
                BotonSecundario("Cobros del móvil", { mando.ir(Destino.CobrosDelMovil) }, Modifier.padding(top = 8.dp), Iconos.Cobro)
                if (e.esEjemplo || e.red.ultimo == Viaje.NoMeConoce)
                    BotonGrande(if (e.esEjemplo) "Conectar con tu ordenador" else "Volver a conectar", { mando.ir(Destino.Conectar) }, Modifier.padding(top = 10.dp), Iconos.Qr)
            }
            Tarjeta {
                Titulo("Aspecto")
                Opciones(Aspecto.entries, p.aspecto, { it.nombre }, { ajustes.cambiar(p.copy(aspecto = it)) }, Modifier.padding(top = 6.dp), margen = false)
                if (!e.esEjemplo) {
                    Titulo("Volver a pedir la huella", Modifier.padding(top = 14.dp))
                    Opciones(Bloqueo.entries, p.bloqueo, { it.nombre }, { ajustes.cambiar(p.copy(bloqueo = it)) }, Modifier.padding(top = 6.dp), margen = false)
                }
            }
            Tarjeta(relleno = false) {
                Titulo("Ayuda", Modifier.padding(MARGEN, 14.dp, MARGEN, 4.dp))
                for ((pregunta, respuesta) in PREGUNTAS) Pregunta(pregunta, respuesta)
                Pregunta("Privacidad", PRIVACIDAD)
            }
            BorrarDatos(e.esEjemplo, mando.sesion, mando.ambito)
            TextButton({ licencias = true }, Modifier.fillMaxWidth()) { Text("FactuDesk Mobile ${BuildConfig.VERSION_NAME} · Licencias") }
        }
    }
    if (licencias) Licencias { licencias = false }
}

/** El botón para dejarlo todo como antes de conectar, con su pregunta. */
@Composable
fun BorrarDatos(esEjemplo: Boolean, sesion: Sesion, ambito: CoroutineScope) {
    var preguntando by rememberSaveable { mutableStateOf(false) }
    BotonSecundario(if (esEjemplo) "Salir de los datos de ejemplo" else "Borrar los datos de este móvil", { preguntando = true }, icono = Iconos.Borrar)
    if (preguntando) AlertDialog(
        { preguntando = false },
        {
            TextButton({
                preguntando = false
                ambito.launch { sesion.borrarEsteMovil() }
            }) { Text(if (esEjemplo) "Salir" else "Borrar") }
        },
        dismissButton = { TextButton({ preguntando = false }) { Text("Cancelar") } }, containerColor = Tema.colores.papel,
        text = {
            val (sinEnviar, apartados) = remember { sesion.sinEnviar() to sesion.apartados() }
            Text(
                if (esEjemplo) "Se borrará lo que hayas apuntado en los datos de ejemplo."
                else "Este móvil se desconectará y se borrarán sus datos. En el ordenador no cambia nada." +
                    (if (sinEnviar > 0) " Ojo: ${Formato.plural(sinEnviar, "cambio que apuntaste aún no ha salido del móvil y se perderá", "cambios que apuntaste aún no han salido del móvil y se perderán")}." else "") +
                    if (apartados > 0) " Se borrarán también ${Formato.plural(apartados, "cambio que hiciste con tus datos reales y que espera a que vuelvas a conectar con ellos", "cambios que hiciste con tus datos reales y que esperan a que vuelvas a conectar con ellos")}." else "",
            )
        },
    )
}

@Composable
private fun Pregunta(pregunta: String, respuesta: String) {
    var abierta by rememberSaveable { mutableStateOf(false) }
    Column(Modifier.fillMaxWidth().clickable(role = Role.Button) { abierta = !abierta }.semantics { stateDescription = if (abierta) "Abierta" else "Cerrada" }.padding(MARGEN, 14.dp), Arrangement.spacedBy(8.dp)) {
        Row(Modifier.fillMaxWidth().heightIn(min = 24.dp), Arrangement.spacedBy(12.dp), Alignment.CenterVertically) {
            Text(pregunta, Modifier.weight(1f), style = MaterialTheme.typography.bodyLarge)
            Icon(if (abierta) Iconos.Abajo else Iconos.Derecha, null, Modifier.size(18.dp), tint = Tema.colores.suave)
        }
        if (abierta) Text(respuesta, style = MaterialTheme.typography.bodyMedium, color = Tema.colores.suave)
    }
    Raya(Modifier.padding(horizontal = MARGEN))
}

@Composable
private fun Licencias(cerrar: () -> Unit) {
    val recursos = LocalResources.current
    val texto = remember { recursos.openRawResource(R.raw.licencias).bufferedReader().use { it.readText() } }
    AlertDialog(cerrar, { TextButton(cerrar) { Text("Cerrar") } }, title = { Text("Licencias") }, containerColor = Tema.colores.papel, text = {
        Text(texto, Modifier.verticalScroll(rememberScrollState()), style = MaterialTheme.typography.bodySmall)
    })
}

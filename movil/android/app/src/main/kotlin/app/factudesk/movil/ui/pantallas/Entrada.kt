package app.factudesk.movil.ui.pantallas

import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import app.factudesk.movil.Contenedor
import app.factudesk.movil.R
import app.factudesk.movil.seguridad.CofreAveriadoException
import app.factudesk.movil.seguridad.HayQueIdentificarseException
import app.factudesk.movil.seguridad.Identificacion
import app.factudesk.movil.sesion.Aviso
import app.factudesk.movil.ui.actividad
import app.factudesk.movil.ui.comunes.ANCHO_MAXIMO
import app.factudesk.movil.ui.comunes.BotonGrande
import app.factudesk.movil.ui.comunes.BotonSecundario
import app.factudesk.movil.ui.comunes.Recuadro
import app.factudesk.movil.ui.tema.Iconos
import app.factudesk.movil.ui.tema.Tema
import java.io.IOException
import kotlinx.coroutines.launch

@Composable
fun Bienvenida(aviso: Aviso?, alConectar: () -> Unit, alProbar: () -> Unit) {
    Column(Modifier.fillMaxSize().safeDrawingPadding().verticalScroll(rememberScrollState()).padding(24.dp), Arrangement.Center, Alignment.CenterHorizontally) {
        Column(Modifier.widthIn(max = ANCHO_MAXIMO).fillMaxWidth(), Arrangement.spacedBy(18.dp), Alignment.CenterHorizontally) {
            if (aviso != null) Recuadro(aviso.texto, Iconos.Info, Tema.colores.ojo)
            Image(painterResource(R.drawable.ic_marca), null, Modifier.size(104.dp))
            Text("FactuDesk en tu móvil", Modifier.semantics { heading() }, style = MaterialTheme.typography.headlineSmall, textAlign = TextAlign.Center)
            Column(Modifier.padding(vertical = 8.dp), Arrangement.spacedBy(16.dp)) {
                Ventaja(Iconos.Euro, "Quién te debe y cuánto, aunque el ordenador esté apagado.")
                Ventaja(Iconos.Cobro, "Apunta un cobro en el momento: llega solo al ordenador.")
                Ventaja(Iconos.Factura, "Vuelve a enviar una factura con su PDF original.")
                Ventaja(Iconos.Candado, "Tus datos viajan cifrados. Ni el servidor puede leerlos.")
            }
            BotonGrande("Conectar con el ordenador", alConectar, icono = Iconos.Qr)
            BotonSecundario("Probar con datos de ejemplo", alProbar)
            Text("Las facturas se hacen en el ordenador, con FactuDesk.", style = MaterialTheme.typography.bodyMedium, color = Tema.colores.suave, textAlign = TextAlign.Center)
        }
    }
}

@Composable
private fun Ventaja(icono: ImageVector, texto: String) {
    Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(14.dp), Alignment.CenterVertically) {
        Icon(icono, null, Modifier.size(24.dp), tint = Tema.colores.acento)
        Text(texto, style = MaterialTheme.typography.bodyLarge)
    }
}

internal const val COFRE_AVERIADO = "El almacén de claves del teléfono no responde. Inténtalo otra vez y, si sigue igual, reinicia el teléfono. Si ni así, borra los datos de este móvil y vuelve a conectarlo."

/** Hay datos, pero están cerrados. Pregunta nada más aparecer; si se cancela, espera a que se toque el botón. */
@Composable
fun PantallaBloqueo(piezas: Contenedor) {
    val ventana = actividad()
    val ambito = rememberCoroutineScope()
    var problema by remember { mutableStateOf<String?>(null) }
    var preguntando by remember { mutableStateOf(false) }
    suspend fun desbloquear() {
        if (preguntando) return
        preguntando = true
        problema = when (val r = piezas.identificador.identificar(ventana, "Abrir FactuDesk")) {
            Identificacion.Correcta -> try {
                piezas.sesion.abrir()
                null
            } catch (_: HayQueIdentificarseException) {
                "Con eso no basta para abrir tus datos. Usa la huella, o el PIN, el patrón o la contraseña del teléfono."
            } catch (_: CofreAveriadoException) {
                COFRE_AVERIADO
            } catch (_: IOException) {
                "El teléfono no tiene espacio libre. Haz sitio y vuelve a intentarlo: tus datos siguen aquí."
            }
            Identificacion.Cancelada -> null
            is Identificacion.Imposible -> r.motivo
        }
        preguntando = false
    }
    LaunchedEffect(Unit) { desbloquear() }
    Column(Modifier.fillMaxSize().safeDrawingPadding().verticalScroll(rememberScrollState()).padding(32.dp), Arrangement.spacedBy(18.dp, Alignment.CenterVertically), Alignment.CenterHorizontally) {
        Image(painterResource(R.drawable.ic_marca), null, Modifier.size(96.dp))
        Text("FactuDesk está bloqueado", Modifier.semantics { heading() }, style = MaterialTheme.typography.titleLarge, textAlign = TextAlign.Center)
        problema?.let { Recuadro(it, Iconos.Aviso, Tema.colores.ojo, Modifier.widthIn(max = ANCHO_MAXIMO)) }
        BotonGrande("Desbloquear", { ambito.launch { desbloquear() } }, Modifier.widthIn(max = 320.dp), Iconos.Candado, activo = !preguntando)
        // Si no se arregla, que no haga falta desinstalar la app para salir de aquí
        if (problema == COFRE_AVERIADO) BorrarDatos(esEjemplo = false, piezas.sesion, ambito)
    }
}

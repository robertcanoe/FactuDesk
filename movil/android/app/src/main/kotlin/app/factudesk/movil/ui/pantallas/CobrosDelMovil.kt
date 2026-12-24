package app.factudesk.movil.ui.pantallas

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.unit.dp
import app.factudesk.movil.dominio.Apunte
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.dominio.EstadoApunte
import app.factudesk.movil.dominio.Formato
import app.factudesk.movil.dominio.Respuesta.Motivo
import app.factudesk.movil.ui.Destino
import app.factudesk.movil.ui.Mando
import app.factudesk.movil.ui.comunes.Barra
import app.factudesk.movil.ui.comunes.BotonGrande
import app.factudesk.movil.ui.comunes.BotonSecundario
import app.factudesk.movil.ui.comunes.Cuerpo
import app.factudesk.movil.ui.comunes.Etiqueta
import app.factudesk.movil.ui.comunes.Tarjeta
import app.factudesk.movil.ui.comunes.Titulo
import app.factudesk.movil.ui.comunes.Vacio
import app.factudesk.movil.ui.tema.Iconos
import app.factudesk.movil.ui.tema.Tema
import java.time.LocalDate
import kotlinx.coroutines.launch

/** Lo que se ha apuntado en este móvil y qué ha sido de ello. */
@Composable
fun PantallaCobrosDelMovil(cartera: Cartera, hoy: LocalDate, mando: Mando) {
    Column(Modifier.fillMaxSize()) {
        Barra("Cobros del móvil", mando::volver)
        Cuerpo(Modifier.verticalScroll(rememberScrollState())) {
            if (cartera.apuntes.isEmpty()) {
                Vacio(Iconos.Cobro, "Aún no has apuntado ninguno aquí", "Los cobros que apuntes en el móvil salen en esta lista hasta que pasa un año.")
                return@Cuerpo
            }
            for (a in cartera.dudas) Duda(a, cartera, mando)
            Grupo("Por llegar al ordenador", cartera, EstadoApunte.POR_LLEGAR, hoy, mando)
            Grupo("Apuntados", cartera, EstadoApunte.APUNTADO, hoy, mando)
            Grupo("Descartados", cartera, EstadoApunte.DESCARTADO, hoy, mando)
        }
    }
}

/** Qué ha pasado, en una frase, y qué se puede contestar. */
@Composable
private fun Duda(a: Apunte, cartera: Cartera, mando: Mando) {
    val f = cartera.factura(a.orden.factura.uid)
    val nueva = a.facturaNueva?.let { cartera.factura(it.uid) }
    fun contestar(apuntarlo: Boolean) = mando.ambito.launch { mando.sesion.responder(a.uid, apuntarlo) }
    Tarjeta {
        Etiqueta("Por revisar", Iconos.Aviso, Tema.colores.ojo)
        Text("${a.orden.importe.texto} · ${a.orden.factura.numero}", Modifier.padding(top = 8.dp), style = MaterialTheme.typography.titleMedium)
        Text("${a.clienteNombre.orEmpty()} · ${Formato.fecha(a.orden.fecha)}", style = MaterialTheme.typography.bodyMedium, color = Tema.colores.suave)
        val cobrada = f != null && !f.anulada && !f.pendiente.esPositivo
        val (explicacion, si, no) = when (a.motivo) {
            Motivo.SUPERA_LO_PENDIENTE -> when {
                nueva != null -> Triple("Esta factura se cambió por la ${nueva.numero}, que debe ${nueva.pendiente.texto}. ¿Lo apunto en ella?", null, "No, descartarlo")
                cobrada -> Triple("Esta factura ya consta cobrada en el ordenador. ¿Es el mismo cobro?", "No, me han pagado dos veces", "Sí, es el mismo")
                else -> Triple("Es más de lo que se debe: quedan ${f?.pendiente?.texto.orEmpty()}. ¿Es correcto?", "Sí, apuntarlo", "No, descartarlo")
            }
            Motivo.POSIBLE_REPETIDO -> Triple("Ya hay un cobro igual, de fechas parecidas, apuntado en otro sitio. ¿Es el mismo?", "No, es otro", "Sí, es el mismo")
            Motivo.FECHA_FUTURA -> Triple("La fecha es posterior a la del ordenador. Comprueba que los dos están en hora.", "Volver a intentarlo", "Descartarlo")
            else -> Triple("Esa factura ya no se puede cobrar: se anuló o cambió en el ordenador. No se ha apuntado nada.", null, "Entendido")
        }
        Text(explicacion, Modifier.padding(vertical = 10.dp), style = MaterialTheme.typography.bodyLarge)
        Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
            if (nueva != null) BotonGrande("Sí, en la ${nueva.numero}", { mando.ambito.launch { mando.sesion.pasarA(nueva, a.orden) } })
            // La respuesta más probable, primero: casi siempre es el mismo cobro apuntado en los dos sitios
            if (nueva == null && (cobrada || a.motivo == Motivo.POSIBLE_REPETIDO || si == null)) {
                BotonGrande(no, { contestar(false) })
                if (si != null) BotonSecundario(si, { contestar(true) })
            } else {
                if (si != null) BotonGrande(si, { contestar(true) })
                BotonSecundario(no, { contestar(false) })
            }
        }
    }
}

@Composable
private fun Grupo(titulo: String, cartera: Cartera, estado: EstadoApunte, hoy: LocalDate, mando: Mando) {
    val lista = cartera.apuntes.filter { it.estado == estado }
    if (lista.isEmpty()) return
    Tarjeta(relleno = false) {
        Titulo(titulo, Modifier.padding(16.dp, 14.dp, 16.dp, 4.dp))
        for (a in lista) Row(
            Modifier.fillMaxWidth().clickable(onClickLabel = "Ver la factura") { mando.ir(Destino.UnaFactura(a.orden.factura.uid)) }.padding(16.dp, 12.dp), Arrangement.spacedBy(12.dp),
            Alignment.CenterVertically,
        ) {
            Column(Modifier.weight(1f)) {
                Text(a.clienteNombre ?: a.orden.factura.numero, style = MaterialTheme.typography.titleMedium)
                Text("${a.orden.factura.numero} · ${Formato.fecha(a.orden.fecha)}", style = MaterialTheme.typography.bodyMedium, color = Tema.colores.suave)
                if (estado == EstadoApunte.DESCARTADO) Text(if (a.motivo == Motivo.NO_VALIDA) "El ordenador no lo pudo leer" else "Deshecho o descartado", style = MaterialTheme.typography.bodySmall, color = Tema.colores.suave)
                if (estado == EstadoApunte.POR_LLEGAR) Text("Guardado ${Formato.cuando(a.orden.creadaEn, hoy)}", style = MaterialTheme.typography.bodySmall, color = Tema.colores.suave)
            }
            Text(a.orden.importe.texto, style = MaterialTheme.typography.titleMedium.merge(Tema.cifra))
        }
    }
}

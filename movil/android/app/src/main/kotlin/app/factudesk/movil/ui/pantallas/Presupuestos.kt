package app.factudesk.movil.ui.pantallas

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.dominio.EstadoPresupuesto
import app.factudesk.movil.dominio.Formato
import app.factudesk.movil.dominio.Presupuesto
import app.factudesk.movil.dominio.VistaPresupuestos
import app.factudesk.movil.dominio.presupuestos
import app.factudesk.movil.ui.Destino
import app.factudesk.movil.ui.Mando
import app.factudesk.movil.ui.comunes.ANCHO_MAXIMO
import app.factudesk.movil.ui.comunes.Barra
import app.factudesk.movil.ui.comunes.BotonSecundario
import app.factudesk.movil.ui.comunes.Buscador
import app.factudesk.movil.ui.comunes.Cuerpo
import app.factudesk.movil.ui.comunes.Dato
import app.factudesk.movil.ui.comunes.Etiqueta
import app.factudesk.movil.ui.comunes.MARGEN
import app.factudesk.movil.ui.comunes.Opciones
import app.factudesk.movil.ui.comunes.Pareja
import app.factudesk.movil.ui.comunes.Raya
import app.factudesk.movil.ui.comunes.Recuadro
import app.factudesk.movil.ui.comunes.Tarjeta
import app.factudesk.movil.ui.comunes.Titulo
import app.factudesk.movil.ui.comunes.Vacio
import app.factudesk.movil.ui.tema.Iconos
import app.factudesk.movil.ui.tema.Tema
import java.time.LocalDate

@Composable
fun PantallaPresupuestos(cartera: Cartera, hoy: LocalDate, mando: Mando) {
    var vista by rememberSaveable { mutableStateOf(VistaPresupuestos.ESPERANDO) }
    var texto by rememberSaveable { mutableStateOf("") }
    val lista = remember(cartera, vista, texto) { cartera.presupuestos(vista, texto) }
    Column(Modifier.fillMaxSize(), horizontalAlignment = Alignment.CenterHorizontally) {
        Barra("Presupuestos")
        Column(Modifier.widthIn(max = ANCHO_MAXIMO)) {
            Buscador(texto, "Número, cliente, título o importe", { texto = it }, Modifier.padding(horizontal = MARGEN))
            Opciones(VistaPresupuestos.entries, vista, { it.nombre }, { vista = it }, Modifier.padding(vertical = 8.dp))
            val posicion = rememberLazyListState()
            LaunchedEffect(vista, texto) { posicion.scrollToItem(0) }
            LazyColumn(Modifier.weight(1f).fillMaxWidth(), posicion) {
                if (lista.isEmpty()) item {
                    if (texto.isNotEmpty()) Vacio(Iconos.Buscar, "Ninguno coincide con «$texto»")
                    else Vacio(Iconos.Presupuesto, if (vista == VistaPresupuestos.ESPERANDO) "Ninguno espera respuesta" else "No hay ninguno", "Los presupuestos se hacen en el ordenador.")
                }
                items(lista, { it.uid }) { p ->
                    FilaPresupuesto(p, hoy) { mando.ir(Destino.UnPresupuesto(p.uid)) }
                    Raya(Modifier.padding(horizontal = MARGEN))
                }
            }
        }
    }
}

@Composable
private fun EtiquetaPresupuesto(p: Presupuesto, hoy: LocalDate) = when {
    p.caducado(hoy) -> Etiqueta("Caducado", Iconos.Reloj, Tema.colores.ojo)
    p.estado == EstadoPresupuesto.ENTREGADO -> Etiqueta("Esperando", Iconos.Reloj, Tema.colores.dato)
    p.estado == EstadoPresupuesto.ACEPTADO -> Etiqueta("Aceptado", Iconos.Hecho, Tema.colores.bien)
    p.estado == EstadoPresupuesto.FACTURADO -> Etiqueta("Facturado", Iconos.Factura, Tema.colores.bien)
    else -> Etiqueta("Rechazado", Iconos.Cerrar, Tema.colores.neutro)
}

@Composable
fun FilaPresupuesto(p: Presupuesto, hoy: LocalDate, conCliente: Boolean = true, alTocar: () -> Unit) {
    Column(Modifier.fillMaxWidth().clickable(role = Role.Button, onClick = alTocar).padding(MARGEN, 12.dp).semantics(mergeDescendants = true) {}, Arrangement.spacedBy(4.dp)) {
        Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            Text(if (conCliente) p.clienteNombre else p.titulo ?: p.numero, Modifier.weight(1f), style = MaterialTheme.typography.titleMedium, maxLines = 2, overflow = TextOverflow.Ellipsis)
            Text(p.aPagar.texto, style = MaterialTheme.typography.titleMedium.merge(Tema.cifra))
        }
        if (conCliente && p.titulo != null) Text(p.titulo!!, style = MaterialTheme.typography.bodyMedium, maxLines = 2, overflow = TextOverflow.Ellipsis)
        Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(12.dp), Alignment.CenterVertically) {
            Text("${p.numero} · ${Formato.fecha(p.fecha)}", Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium, color = Tema.colores.suave)
            EtiquetaPresupuesto(p, hoy)
        }
    }
}

@Composable
fun PantallaPresupuesto(cartera: Cartera, uid: String, hoy: LocalDate, mando: Mando) {
    val p = remember(cartera, uid) { cartera.foto.presupuestos.firstOrNull { it.uid == uid } }
    Column(Modifier.fillMaxSize()) {
        Barra(p?.numero ?: "Presupuesto", mando::volver, p?.titulo)
        if (p == null) return Vacio(Iconos.Presupuesto, "Este presupuesto ya no está")
        Cuerpo(Modifier.verticalScroll(rememberScrollState())) {
            Tarjeta {
                Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                    val cliente = p.cliente
                    Text(
                        p.clienteNombre, Modifier.weight(1f).then(if (cliente != null) Modifier.clickable(onClickLabel = "Ver el cliente", role = Role.Button) { mando.ir(Destino.UnCliente(cliente)) } else Modifier).padding(vertical = 10.dp),
                        style = MaterialTheme.typography.titleLarge, color = if (cliente != null) Tema.colores.acento else Tema.colores.tinta,
                    )
                    EtiquetaPresupuesto(p, hoy)
                }
                Dato("Fecha", Formato.fecha(p.fecha))
                p.validoHasta?.let { Dato("Válido hasta", Formato.fecha(it)) }
                if (p.revision > 1) Dato("Revisión", "${p.revision}")
            }
            p.factura?.let { n -> cartera.facturas.firstOrNull { it.numero == n }?.let { f -> Recuadro("Facturado en la $n", Iconos.Factura, Tema.colores.bien, alTocar = { mando.ir(Destino.UnaFactura(f.uid)) }) } }
            if (p.pdf != null) {
                val compartir = rememberCompartir(mando)
                Pareja({ BotonSecundario("Ver PDF", { mando.ir(Destino.VerPdf(p.uid)) }, it, Iconos.Ver) }, { BotonSecundario("Compartir", { compartir(p.pdf!!, null) }, it, Iconos.Compartir) })
            } else Recuadro("El PDF de este presupuesto está en el ordenador.", Iconos.Info, Tema.colores.neutro)
            Tarjeta {
                Titulo("Conceptos")
                for (l in p.lineas) FilaConcepto(l)
                Raya(Modifier.padding(vertical = 6.dp))
                Totales(p.base, p.iva, p.recargo, p.total, "Total", null, p.retencion, p.aPagar - p.total + p.retencion, p.aPagar)
                p.observaciones?.let { Text(it, Modifier.padding(top = 8.dp), style = MaterialTheme.typography.bodyMedium, color = Tema.colores.suave) }
            }
        }
    }
}

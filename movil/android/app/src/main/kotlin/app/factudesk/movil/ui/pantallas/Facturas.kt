package app.factudesk.movil.ui.pantallas

import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.dominio.FiltroFacturas
import app.factudesk.movil.dominio.Formato
import app.factudesk.movil.dominio.VistaFacturas
import app.factudesk.movil.dominio.aniosConFacturas
import app.factudesk.movil.dominio.filtrar
import app.factudesk.movil.dominio.sumar
import app.factudesk.movil.ui.Destino
import app.factudesk.movil.ui.Mando
import app.factudesk.movil.ui.comunes.ANCHO_MAXIMO
import app.factudesk.movil.ui.comunes.Barra
import app.factudesk.movil.ui.comunes.Buscador
import app.factudesk.movil.ui.comunes.FilaFactura
import app.factudesk.movil.ui.comunes.MARGEN
import app.factudesk.movil.ui.comunes.Opciones
import app.factudesk.movil.ui.comunes.Raya
import app.factudesk.movil.ui.comunes.Vacio
import app.factudesk.movil.ui.tema.Iconos
import app.factudesk.movil.ui.tema.Tema
import java.time.LocalDate

@Composable
fun PantallaFacturas(cartera: Cartera, hoy: LocalDate, pedida: VistaFacturas?, mando: Mando) {
    var vista by rememberSaveable { mutableStateOf(pedida ?: VistaFacturas.PENDIENTES) }
    var texto by rememberSaveable { mutableStateOf("") }
    var anio by rememberSaveable { mutableStateOf<Int?>(null) }
    val lista = remember(cartera, hoy, vista, texto, anio) { cartera.filtrar(FiltroFacturas(vista, texto, anio), hoy) }
    val hayQueDevolver = remember(cartera, hoy) { cartera.facturas.any { it.pendiente.esNegativo } }
    val vistas = VistaFacturas.entries.filter { it != VistaFacturas.A_DEVOLVER || hayQueDevolver || vista == it }
    val conAnio = vista == VistaFacturas.COBRADAS || vista == VistaFacturas.TODAS
    val deLoQueFalta = vista == VistaFacturas.PENDIENTES || vista == VistaFacturas.VENCIDAS || vista == VistaFacturas.A_DEVOLVER

    Column(Modifier.fillMaxSize(), horizontalAlignment = Alignment.CenterHorizontally) {
        Barra("Facturas") { if (conAnio) ElegirAnio(cartera.aniosConFacturas(), anio) { anio = it } }
        Column(Modifier.widthIn(max = ANCHO_MAXIMO)) {
            Buscador(texto, "Número, cliente, NIF o importe", { texto = it }, Modifier.padding(horizontal = MARGEN))
            Opciones(vistas, vista, { it.nombre }, { vista = it }, Modifier.padding(vertical = 8.dp))
            val posicion = rememberLazyListState()
            LaunchedEffect(vista, texto, anio) { posicion.scrollToItem(0) }
            LazyColumn(Modifier.weight(1f).fillMaxWidth(), posicion) {
                if (lista.isEmpty()) item { Vacio(if (texto.isEmpty()) Iconos.Correcto else Iconos.Buscar, sinFacturas(vista, texto), if (texto.isEmpty() && vista == VistaFacturas.PENDIENTES) "Las facturas se hacen en el ordenador." else null) }
                items(lista, { it.uid }) { f ->
                    FilaFactura(f, hoy) { mando.ir(Destino.UnaFactura(f.uid)) }
                    Raya(Modifier.padding(horizontal = MARGEN))
                }
            }
            if (lista.isNotEmpty()) Raya()
            if (lista.isNotEmpty()) Row(Modifier.fillMaxWidth().background(Tema.colores.papel).padding(MARGEN, 12.dp).semantics(mergeDescendants = true) {}, Arrangement.spacedBy(12.dp)) {
                Text(Formato.plural(lista.size, "factura", "facturas"), Modifier.weight(1f), style = MaterialTheme.typography.titleSmall, color = Tema.colores.suave)
                val vigentes = lista.filter { !it.anulada }
                Text((if (deLoQueFalta) vigentes.sumar { it.pendiente } else vigentes.sumar { it.aPagar }).texto, style = MaterialTheme.typography.titleMedium.merge(Tema.cifra))
            }
        }
    }
}

private fun sinFacturas(vista: VistaFacturas, texto: String) = if (texto.isNotEmpty()) "Ninguna coincide con «$texto»" else when (vista) {
    VistaFacturas.PENDIENTES -> "Nadie te debe nada"
    VistaFacturas.VENCIDAS -> "No hay ninguna vencida"
    VistaFacturas.A_DEVOLVER -> "No tienes que devolver nada"
    VistaFacturas.COBRADAS -> "Aún no hay ninguna cobrada"
    VistaFacturas.TODAS -> "Aún no hay facturas"
}

@Composable
fun ElegirAnio(anios: List<Int>, elegido: Int?, conTodos: Boolean = true, alElegir: (Int?) -> Unit) {
    var abierto by remember { mutableStateOf(false) }
    Box {
        TextButton({ abierto = true }) {
            Text(elegido?.toString() ?: "Todos los años", style = MaterialTheme.typography.labelLarge)
            Icon(Iconos.Abajo, null, Modifier.padding(start = 4.dp))
        }
        DropdownMenu(abierto, { abierto = false }, containerColor = Tema.colores.papel) {
            for (a in (if (conTodos) listOf<Int?>(null) else emptyList()) + anios) DropdownMenuItem(
                { Text(a?.toString() ?: "Todos los años") },
                {
                    abierto = false
                    alElegir(a)
                },
                trailingIcon = if (a == elegido) ({ Icon(Iconos.Hecho, "Elegido") }) else null,
            )
        }
    }
}

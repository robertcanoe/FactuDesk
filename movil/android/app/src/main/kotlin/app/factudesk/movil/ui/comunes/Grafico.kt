package app.factudesk.movil.ui.comunes

import androidx.compose.foundation.background
import androidx.compose.foundation.interaction.MutableInteractionSource
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.drawBehind
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.onClick
import androidx.compose.ui.semantics.role
import androidx.compose.ui.semantics.selected
import androidx.compose.ui.text.drawText
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.rememberTextMeasurer
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import app.factudesk.movil.dominio.Formato
import app.factudesk.movil.dominio.Importe
import app.factudesk.movil.ui.tema.Paleta
import app.factudesk.movil.ui.tema.Tema

/** Hasta dónde llega el eje: un número redondo, en dos o tres pasos. */
internal fun escala(maximo: Long): Pair<Long, Long> {
    if (maximo <= 0) return 100_00L to 50_00L
    var paso = 100_00L // Cien euros
    while (true) {
        for (m in longArrayOf(1, 2, 5)) if (maximo <= paso * m * 3) return ((maximo + paso * m - 1) / (paso * m)) * (paso * m) to paso * m
        paso *= 10
    }
}

/**
 * Los doce meses de un año y, detrás y en gris, los del anterior. Tocar un mes escribe sus cifras arriba. Un mes negativo no tiene barra: se ve
 * en la cifra y en la tabla.
 */
@OptIn(ExperimentalLayoutApi::class)
@Composable
fun GraficoMeses(anio: Int, meses: List<Importe>, anteriores: List<Importe>?, mesInicial: Int, modifier: Modifier = Modifier) {
    var elegido by rememberSaveable(anio) { mutableIntStateOf(mesInicial) }
    val (tope, paso) = remember(meses, anteriores) { escala((meses + anteriores.orEmpty()).maxOf { it.centimos }) }
    val colores = Tema.colores
    Column(modifier.fillMaxWidth(), Arrangement.spacedBy(10.dp)) {
        // Lo elegido, en palabras. Hace también de leyenda: cada cifra lleva el color de su barra
        FlowRow(horizontalArrangement = Arrangement.spacedBy(16.dp), verticalArrangement = Arrangement.spacedBy(2.dp), itemVerticalAlignment = Alignment.CenterVertically) {
            Text(Formato.mesConMayuscula(elegido), style = MaterialTheme.typography.titleMedium)
            Leyenda("$anio", meses[elegido - 1], colores.barra)
            if (anteriores != null) Leyenda("${anio - 1}", anteriores[elegido - 1], colores.barraAnterior)
        }
        val medidor = rememberTextMeasurer()
        val letra = MaterialTheme.typography.labelSmall.copy(color = colores.suave)
        // El hueco del eje crece con la letra: si no, los números se montarían sobre las barras
        val eje = with(LocalDensity.current) { medidor.measure(Importe(tope).redondeado, letra).size.width.toDp() } + 6.dp
        Box(
            Modifier.fillMaxWidth().height(150.dp).drawBehind {
                var v = 0L
                while (v <= tope) {
                    val y = size.height * (1 - v.toFloat() / tope)
                    drawLine(colores.linea, Offset(0f, y), Offset(size.width, y), 1.dp.toPx())
                    if (v > 0) drawText(medidor, Importe(v).redondeado, Offset(0f, y + 1.dp.toPx()), letra)
                    v += paso
                }
            }.padding(start = eje),
        ) {
            Row(Modifier.fillMaxSize()) {
                for (m in 1..12) Mes(m, anio, meses[m - 1], anteriores?.get(m - 1), tope, m == elegido, colores) { elegido = m }
            }
        }
        Row(Modifier.fillMaxWidth().padding(start = eje).clearAndSetSemantics {}) {
            for (m in 1..12) Text(
                Formato.mesConMayuscula(m).take(1), Modifier.weight(1f), textAlign = TextAlign.Center, style = MaterialTheme.typography.labelMedium,
                color = if (m == elegido) colores.tinta else colores.suave, fontWeight = if (m == elegido) FontWeight.Bold else null,
            )
        }
    }
}

@Composable
private fun RowScope.Mes(mes: Int, anio: Int, ahora: Importe, antes: Importe?, tope: Long, elegido: Boolean, colores: Paleta, alElegir: () -> Unit) {
    val dicho = "${Formato.mesConMayuscula(mes)}: ${ahora.texto} en $anio" + if (antes != null) ", ${antes.texto} en ${anio - 1}" else ""
    // Se puede tocar toda la columna, no solo la barra
    Row(
        Modifier.weight(1f).fillMaxHeight().clip(RoundedCornerShape(4.dp)).background(if (elegido) colores.dato.fondo.copy(alpha = 0.6f) else Color.Transparent)
            .selectable(elegido, remember { MutableInteractionSource() }, null, role = Role.Tab, onClick = alElegir)
            .clearAndSetSemantics {
                contentDescription = dicho
                selected = elegido
                role = Role.Tab
                onClick {
                    alElegir()
                    true
                }
            },
        Arrangement.spacedBy(2.dp, Alignment.CenterHorizontally), Alignment.Bottom,
    ) {
        if (antes != null) Barra(antes, tope, colores.barraAnterior)
        Barra(ahora, tope, colores.barra)
    }
}

@Composable
private fun Barra(valor: Importe, tope: Long, color: Color) {
    if (valor.esPositivo) Box(Modifier.width(7.dp).fillMaxHeight((valor.centimos.toFloat() / tope).coerceIn(0.012f, 1f)).background(color, RoundedCornerShape(topStart = 3.5.dp, topEnd = 3.5.dp)))
    else Box(Modifier.width(7.dp))
}

@Composable
private fun Leyenda(nombre: String, valor: Importe, color: Color) {
    Row(horizontalArrangement = Arrangement.spacedBy(6.dp), verticalAlignment = Alignment.CenterVertically) {
        Box(Modifier.size(10.dp).background(color, RoundedCornerShape(3.dp)))
        Text(nombre, style = MaterialTheme.typography.bodyMedium, color = Tema.colores.suave)
        Text(valor.texto, style = MaterialTheme.typography.bodyMedium.merge(Tema.cifra))
    }
}

/** Una barra tumbada para comparar partes de un total. */
@Composable
fun BarraDeParte(parte: Int, modifier: Modifier = Modifier) {
    val c = Tema.colores
    Box(modifier.fillMaxWidth().height(8.dp).background(c.neutro.fondo, RoundedCornerShape(4.dp))) {
        if (parte > 0) Box(Modifier.fillMaxWidth(parte / 100f).fillMaxHeight().background(c.barra, RoundedCornerShape(4.dp)))
    }
}

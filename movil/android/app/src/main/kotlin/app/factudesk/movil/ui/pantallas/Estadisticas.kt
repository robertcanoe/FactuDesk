package app.factudesk.movil.ui.pantallas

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
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.dominio.Estadisticas
import app.factudesk.movil.dominio.Formato
import app.factudesk.movil.dominio.Importe
import app.factudesk.movil.dominio.sumar
import app.factudesk.movil.ui.Mando
import app.factudesk.movil.ui.comunes.Barra
import app.factudesk.movil.ui.comunes.BarraDeParte
import app.factudesk.movil.ui.comunes.Cifra
import app.factudesk.movil.ui.comunes.Cuerpo
import app.factudesk.movil.ui.comunes.Dato
import app.factudesk.movil.ui.comunes.GraficoMeses
import app.factudesk.movil.ui.comunes.Raya
import app.factudesk.movil.ui.comunes.Tarjeta
import app.factudesk.movil.ui.comunes.Titulo
import app.factudesk.movil.ui.comunes.Vacio
import app.factudesk.movil.ui.tema.Iconos
import app.factudesk.movil.ui.tema.Tema
import java.time.LocalDate

@Composable
fun PantallaEstadisticas(cartera: Cartera, hoy: LocalDate, mando: Mando) {
    val e = remember(cartera, hoy) { Estadisticas(cartera, hoy) }
    var anio by rememberSaveable { mutableIntStateOf(hoy.year) }
    val datos = e.anio(anio)
    val anterior = cartera.foto.anios.firstOrNull { it.anio == anio - 1 }
    val cobrado = remember(cartera, anio) { cartera.cobradoPorMeses(anio) }
    Column(Modifier.fillMaxSize()) {
        Barra("Estadísticas", mando::volver) { ElegirAnio(e.anios, anio, conTodos = false) { anio = it!! } }
        Cuerpo(Modifier.verticalScroll(rememberScrollState())) {
            if (datos.totalFacturas == 0 && cobrado.all { it.esCero }) {
                Vacio(Iconos.Informes, "En $anio no hay nada", "Elige otro año arriba.")
                return@Cuerpo
            }
            Tarjeta {
                Titulo("Facturado en $anio, sin IVA")
                Cifra(datos.totalFacturado.texto, MaterialTheme.typography.displaySmall)
                e.comparacion(anio)?.let { c ->
                    val meses = if (c.hastaMes == 12) "$anio entero" else if (c.hastaMes == 1) "Enero" else "De enero a ${Formato.mes(c.hastaMes)}"
                    Text("$meses: ${c.ahora.texto}, ${c.variacion} que en ${anio - 1}", style = MaterialTheme.typography.bodyMedium, color = Tema.colores.suave)
                }
                GraficoMeses(anio, datos.facturado, anterior?.facturado, if (anio == hoy.year) hoy.monthValue else e.mejorMes(anio) ?: 1, Modifier.padding(top = 14.dp))
            }
            Tarjeta {
                Dato("Facturas", "${datos.totalFacturas}")
                if (datos.totalFacturas > 0) Dato("Media por factura", Importe(datos.totalFacturado.centimos / datos.totalFacturas).texto)
                e.mejorMes(anio)?.let { Dato("Mejor mes", "${Formato.mesConMayuscula(it)}, ${datos.facturado[it - 1].texto}") }
                Dato("Cobrado, por fecha de cobro", cobrado.sumar { it }.texto)
                e.plazoMedio(anio)?.let { Dato("Tardas en cobrar, de media", Formato.plural(it, "día", "días")) }
            }
            Clientes(e, anio)
            Meses(datos.facturado, cobrado, anio, hoy)
            Trimestres(datos.trimestres, anio, hoy)
        }
    }
}

@Composable
private fun Clientes(e: Estadisticas, anio: Int) {
    val mejores = e.mejoresClientes(anio)
    if (mejores.isEmpty()) return
    Tarjeta {
        Titulo("Mejores clientes")
        for (c in mejores) Column(Modifier.fillMaxWidth().padding(vertical = 7.dp).semantics(mergeDescendants = true) { }, Arrangement.spacedBy(5.dp)) {
            Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                Text(c.nombre, Modifier.weight(1f), style = MaterialTheme.typography.bodyLarge)
                Text(c.facturado.texto, style = MaterialTheme.typography.bodyLarge.merge(Tema.cifra))
                Text("${c.parte} %", style = MaterialTheme.typography.bodyLarge.merge(Tema.cifra), color = Tema.colores.suave)
            }
            BarraDeParte(c.parte)
        }
    }
}

/** Lo mismo que el gráfico, en una tabla que se puede leer entera y escuchar. */
@Composable
private fun Meses(facturado: List<Importe>, cobrado: List<Importe>, anio: Int, hoy: LocalDate) {
    Tarjeta {
        Titulo("Mes a mes")
        Fila("", "Facturado", "Cobrado", cabecera = true)
        val hasta = if (anio == hoy.year) hoy.monthValue else 12
        for (m in 1..hasta) Fila(Formato.mesConMayuscula(m), facturado[m - 1].cifras, cobrado[m - 1].cifras, dicho = "${Formato.mesConMayuscula(m)}: facturado ${facturado[m - 1].texto}, cobrado ${cobrado[m - 1].texto}")
        Raya(Modifier.padding(vertical = 4.dp))
        Fila("Total", facturado.sumar { it }.cifras, cobrado.sumar { it }.cifras, fuerte = true)
        Text("Lo facturado va sin IVA y por fecha de factura. Lo cobrado, con IVA y sin retención, por fecha de cobro.", Modifier.padding(top = 8.dp), style = MaterialTheme.typography.bodySmall, color = Tema.colores.suave)
    }
}

@Composable
private fun Trimestres(t: List<app.factudesk.movil.dominio.Trimestre>, anio: Int, hoy: LocalDate) {
    Tarjeta {
        Titulo("IVA y retenciones por trimestre")
        Fila("", "IVA repercutido", "Retenciones", cabecera = true)
        val hasta = if (anio == hoy.year) (hoy.monthValue + 2) / 3 else 4
        for (n in 1..hasta) t[n - 1].let { Fila("$n.º", (it.iva + it.recargo).cifras, it.retenciones.cifras, dicho = "Trimestre $n: IVA ${(it.iva + it.recargo).texto}, retenciones ${it.retenciones.texto}") }
        Raya(Modifier.padding(vertical = 4.dp))
        Fila("Total", t.sumar { it.iva + it.recargo }.cifras, t.sumar { it.retenciones }.cifras, fuerte = true)
        Text("El IVA cuenta cuando se hizo el trabajo, que puede no ser el trimestre de la factura. Solo están tus ventas: faltan tus gastos para saber qué sale a pagar.", Modifier.padding(top = 8.dp), style = MaterialTheme.typography.bodySmall, color = Tema.colores.suave)
    }
}

@Composable
private fun Fila(nombre: String, una: String, otra: String, cabecera: Boolean = false, fuerte: Boolean = false, dicho: String? = null) {
    val estilo = (if (cabecera) MaterialTheme.typography.labelMedium else MaterialTheme.typography.bodyLarge).merge(Tema.cifra)
    val color = if (cabecera) Tema.colores.suave else Tema.colores.tinta
    val peso = if (fuerte) FontWeight.SemiBold else null
    Row(Modifier.fillMaxWidth().padding(vertical = 6.dp).semantics(mergeDescendants = true) { if (dicho != null) contentDescription = dicho }, Arrangement.spacedBy(10.dp)) {
        Text(nombre, Modifier.weight(1f), style = estilo, color = color, fontWeight = peso)
        Text(una, Modifier.weight(1f), style = estilo, color = color, fontWeight = peso, textAlign = TextAlign.End)
        Text(otra, Modifier.weight(1f), style = estilo, color = color, fontWeight = peso, textAlign = TextAlign.End)
    }
}

package app.factudesk.movil.ui.comunes

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.text.TextAutoSize
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilterChip
import androidx.compose.material3.FilterChipDefaults
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.OutlinedTextFieldDefaults
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.platform.LocalWindowInfo
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import app.factudesk.movil.dominio.Factura
import app.factudesk.movil.dominio.Formato
import app.factudesk.movil.dominio.Situacion
import app.factudesk.movil.ui.tema.Iconos
import app.factudesk.movil.ui.tema.Par
import app.factudesk.movil.ui.tema.Tema
import java.time.LocalDate

/** Ancho cómodo de leer también en una tableta o con el móvil tumbado. */
val ANCHO_MAXIMO = 640.dp
val MARGEN = 16.dp

/** Con un móvil estrecho, o con la letra grande, lo que iba en dos columnas va en una. */
val estrecho: Boolean
    @Composable get() = with(LocalDensity.current) { LocalWindowInfo.current.containerSize.width.toDp() } / LocalDensity.current.fontScale < 340.dp

/** Con el móvil tumbado, o a pantalla partida, queda poca altura: lo de encima de una lista no la dejaría ver. */
val bajo: Boolean
    @Composable get() = with(LocalDensity.current) { LocalWindowInfo.current.containerSize.height.toDp() } < 480.dp

/** Bajo y ancho: lo que sobra es sitio a los lados. */
val tumbado: Boolean
    @Composable get() = bajo && LocalWindowInfo.current.containerSize.run { width > height }

/** Una cifra que se hace un poco más pequeña antes que partirse en dos líneas. */
@Composable
fun Cifra(texto: String, estilo: TextStyle, modifier: Modifier = Modifier) =
    Text(texto, modifier, style = estilo, maxLines = 1, softWrap = false, autoSize = TextAutoSize.StepBased(estilo.fontSize * 0.55f, estilo.fontSize, 1.sp))

/** Dos botones, uno al lado del otro si caben. */
@Composable
fun Pareja(uno: @Composable (Modifier) -> Unit, otro: @Composable (Modifier) -> Unit) {
    if (estrecho) {
        uno(Modifier)
        otro(Modifier)
    } else Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(12.dp)) {
        uno(Modifier.weight(1f))
        otro(Modifier.weight(1f))
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun Barra(titulo: String, volver: (() -> Unit)? = null, subtitulo: String? = null, acciones: @Composable RowScope.() -> Unit = {}) {
    TopAppBar(
        title = {
            Column {
                Text(titulo, maxLines = 1, overflow = TextOverflow.Ellipsis, style = MaterialTheme.typography.titleLarge, modifier = Modifier.semantics { heading() })
                if (subtitulo != null) Text(subtitulo, maxLines = 1, overflow = TextOverflow.Ellipsis, style = MaterialTheme.typography.bodySmall, color = Tema.colores.suave)
            }
        },
        navigationIcon = { if (volver != null) BotonIcono(Iconos.Atras, "Volver", volver) },
        actions = acciones,
        colors = TopAppBarDefaults.topAppBarColors(containerColor = Tema.colores.fondo, scrolledContainerColor = Tema.colores.fondo),
    )
}

@Composable
fun BotonIcono(icono: ImageVector, descripcion: String, alTocar: () -> Unit, activo: Boolean = true) {
    IconButton(onClick = alTocar, enabled = activo) { Icon(icono, descripcion, Modifier.size(22.dp)) }
}

@Composable
fun Tarjeta(modifier: Modifier = Modifier, alTocar: (() -> Unit)? = null, relleno: Boolean = true, contenido: @Composable ColumnScope.() -> Unit) {
    val dentro: @Composable () -> Unit = { Column(if (relleno) Modifier.padding(MARGEN) else Modifier, content = contenido) }
    val forma = MaterialTheme.shapes.medium
    if (alTocar == null) Surface(modifier.fillMaxWidth(), forma, Tema.colores.papel, content = dentro) else Surface(alTocar, modifier.fillMaxWidth(), shape = forma, color = Tema.colores.papel, content = dentro)
}

@Composable
fun Titulo(texto: String, modifier: Modifier = Modifier) {
    Text(texto, modifier.semantics { heading() }, style = MaterialTheme.typography.titleSmall, color = Tema.colores.suave)
}

/** Un dato con su nombre: «Vence · 15/05/2027». */
@Composable
fun Dato(nombre: String, valor: String, modifier: Modifier = Modifier, fuerte: Boolean = false, color: Color = Color.Unspecified) {
    Row(modifier.fillMaxWidth().padding(vertical = 5.dp).semantics(mergeDescendants = true) {}, Arrangement.spacedBy(12.dp)) {
        val estilo = if (fuerte) MaterialTheme.typography.titleMedium else MaterialTheme.typography.bodyLarge
        Text(nombre, Modifier.weight(1f), style = estilo, color = if (fuerte) Tema.colores.tinta else Tema.colores.suave)
        Text(valor, style = estilo.merge(Tema.cifra), color = color, textAlign = TextAlign.End)
    }
}

@Composable
fun Raya(modifier: Modifier = Modifier) = HorizontalDivider(modifier, color = Tema.colores.linea)

/** La situación se entiende sin el color: lleva su icono y su palabra. */
@Composable
fun Etiqueta(texto: String, icono: ImageVector, colores: Par, modifier: Modifier = Modifier) {
    Row(modifier.clip(CircleShape).background(colores.fondo).padding(horizontal = 9.dp, vertical = 3.dp), Arrangement.spacedBy(5.dp), Alignment.CenterVertically) {
        Icon(icono, null, Modifier.size(13.dp), tint = colores.texto)
        Text(texto, style = MaterialTheme.typography.labelMedium, color = colores.texto, fontWeight = FontWeight.SemiBold)
    }
}

@Composable
fun EtiquetaSituacion(s: Situacion, modifier: Modifier = Modifier) = when (s) {
    Situacion.PENDIENTE -> Etiqueta("Pendiente", Iconos.Circulo, Tema.colores.neutro, modifier)
    Situacion.PARCIAL -> Etiqueta("Parcial", Iconos.Parcial, Tema.colores.dato, modifier)
    Situacion.VENCIDA -> Etiqueta("Vencida", Iconos.Aviso, Tema.colores.mal, modifier)
    Situacion.COBRADA -> Etiqueta("Cobrada", Iconos.Hecho, Tema.colores.bien, modifier)
    Situacion.A_DEVOLVER -> Etiqueta("A devolver", Iconos.Deshacer, Tema.colores.ojo, modifier)
    Situacion.ANULADA -> Etiqueta("Anulada", Iconos.Anulada, Tema.colores.neutro, modifier)
}

@Composable
fun FilaFactura(f: Factura, hoy: LocalDate, conCliente: Boolean = true, loQueFalta: Boolean = true, alTocar: () -> Unit) {
    val s = f.situacion(hoy)
    Column(Modifier.fillMaxWidth().clickable(role = Role.Button, onClick = alTocar).padding(MARGEN, 12.dp).semantics(mergeDescendants = true) {}, Arrangement.spacedBy(4.dp)) {
        Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            Text(if (conCliente) f.clienteNombre else f.numero, Modifier.weight(1f), style = MaterialTheme.typography.titleMedium, maxLines = 2, overflow = TextOverflow.Ellipsis)
            Text((if (loQueFalta && f.pendiente.esPositivo) f.pendiente else f.aPagar).texto, style = MaterialTheme.typography.titleMedium.merge(Tema.cifra))
        }
        Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(12.dp), Alignment.CenterVertically) {
            Text(
                (if (conCliente) "${f.numero} · " else "") + if (s == Situacion.VENCIDA) Formato.vencimiento(f.vence!!, hoy) else Formato.fecha(f.fecha),
                Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium, color = Tema.colores.suave,
            )
            EtiquetaSituacion(s)
        }
        if (!f.porLlegar.esCero) Text(if (f.porLlegar.esPositivo) "Cobro por llegar al ordenador" else "Cobro deshecho, por llegar al ordenador", style = MaterialTheme.typography.bodySmall, color = Tema.colores.acento)
    }
}

/** Lo que hay que saber o hacer. El icono y el texto dicen lo mismo que el color. */
@Composable
fun Recuadro(texto: String, icono: ImageVector, colores: Par, modifier: Modifier = Modifier, alTocar: (() -> Unit)? = null) {
    val forma = MaterialTheme.shapes.medium
    Row(
        modifier.fillMaxWidth().clip(forma).background(colores.fondo).then(if (alTocar != null) Modifier.clickable(role = Role.Button, onClick = alTocar) else Modifier).heightIn(min = 48.dp).padding(14.dp, 12.dp),
        Arrangement.spacedBy(12.dp), Alignment.CenterVertically,
    ) {
        Icon(icono, null, Modifier.size(20.dp), tint = colores.texto)
        Text(texto, Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium, color = colores.texto)
        if (alTocar != null) Icon(Iconos.Derecha, null, Modifier.size(18.dp), tint = colores.texto)
    }
}

@Composable
fun Vacio(icono: ImageVector, titulo: String, detalle: String? = null) {
    Column(Modifier.fillMaxWidth().padding(32.dp, 48.dp).semantics(mergeDescendants = true) {}, Arrangement.spacedBy(10.dp), Alignment.CenterHorizontally) {
        Icon(icono, null, Modifier.size(36.dp), tint = Tema.colores.suave)
        Text(titulo, style = MaterialTheme.typography.titleMedium, textAlign = TextAlign.Center)
        if (detalle != null) Text(detalle, style = MaterialTheme.typography.bodyMedium, color = Tema.colores.suave, textAlign = TextAlign.Center)
    }
}

/**
 * Una lista con lo que la filtra encima, que se queda quieto. Si hay poca altura, se va con la lista.
 * @param filtro Lo que se ha elegido. Al cambiar, se vuelve arriba.
 */
@Composable
fun <T> Lista(
    elementos: List<T>, clave: (T) -> String, filtro: Any, cabecera: @Composable () -> Unit, vacia: @Composable () -> Unit, pie: @Composable () -> Unit = {}, fila: @Composable (T) -> Unit,
) {
    val posicion = rememberLazyListState()
    LaunchedEffect(filtro) { posicion.scrollToItem(0) }
    val seVa = bajo
    Column(Modifier.widthIn(max = ANCHO_MAXIMO)) {
        if (!seVa) cabecera()
        LazyColumn(Modifier.weight(1f).fillMaxWidth(), posicion) {
            if (seVa) item { Column { cabecera() } }
            if (elementos.isEmpty()) item { vacia() }
            items(elementos, clave) {
                fila(it)
                Raya(Modifier.padding(horizontal = MARGEN))
            }
        }
        pie()
    }
}

@Composable
fun Buscador(texto: String, pista: String, alCambiar: (String) -> Unit, modifier: Modifier = Modifier) {
    val foco = LocalFocusManager.current
    OutlinedTextField(
        texto, alCambiar, modifier.fillMaxWidth(), singleLine = true, placeholder = { Text(pista, color = Tema.colores.suave) }, leadingIcon = { Icon(Iconos.Buscar, null, Modifier.size(20.dp)) },
        trailingIcon = { if (texto.isNotEmpty()) BotonIcono(Iconos.Cerrar, "Borrar la búsqueda", { alCambiar("") }) }, shape = RoundedCornerShape(24.dp),
        keyboardOptions = KeyboardOptions(imeAction = ImeAction.Search), keyboardActions = KeyboardActions(onSearch = { foco.clearFocus() }),
        colors = OutlinedTextFieldDefaults.colors(unfocusedContainerColor = Tema.colores.papel, focusedContainerColor = Tema.colores.papel, unfocusedBorderColor = Tema.colores.linea),
    )
}

/** Una fila de opciones de las que se elige una. */
@Composable
fun <T> Opciones(todas: List<T>, elegida: T, nombre: (T) -> String, alElegir: (T) -> Unit, modifier: Modifier = Modifier, margen: Boolean = true) {
    Row(modifier.fillMaxWidth().horizontalScroll(rememberScrollState()).padding(horizontal = if (margen) MARGEN else 0.dp), Arrangement.spacedBy(8.dp)) {
        for (o in todas) FilterChip(
            o == elegida, { alElegir(o) }, { Text(nombre(o)) }, Modifier.heightIn(min = 40.dp), shape = CircleShape,
            leadingIcon = if (o == elegida) ({ Icon(Iconos.Hecho, null, Modifier.size(16.dp)) }) else null,
            colors = FilterChipDefaults.filterChipColors(containerColor = Tema.colores.papel, selectedLeadingIconColor = Tema.colores.dato.texto),
        )
    }
}

@Composable
fun BotonGrande(texto: String, alTocar: () -> Unit, modifier: Modifier = Modifier, icono: ImageVector? = null, activo: Boolean = true) {
    Button(alTocar, modifier.fillMaxWidth().heightIn(min = 52.dp), enabled = activo, shape = MaterialTheme.shapes.medium) { Interior(texto, icono) }
}

@Composable
fun BotonSecundario(texto: String, alTocar: () -> Unit, modifier: Modifier = Modifier, icono: ImageVector? = null, activo: Boolean = true) {
    OutlinedButton(
        alTocar, modifier.fillMaxWidth().heightIn(min = 52.dp), enabled = activo, shape = MaterialTheme.shapes.medium, border = BorderStroke(1.dp, Tema.colores.acento.copy(alpha = if (activo) 0.45f else 0.2f)),
        colors = ButtonDefaults.outlinedButtonColors(contentColor = Tema.colores.acento),
    ) { Interior(texto, icono) }
}

@Composable
private fun Interior(texto: String, icono: ImageVector?) {
    if (icono != null) {
        Icon(icono, null, Modifier.size(20.dp))
        Spacer(Modifier.width(10.dp))
    }
    Text(texto, style = MaterialTheme.typography.labelLarge, textAlign = TextAlign.Center)
}

/** El cuerpo de una pantalla que no es una lista: se desplaza, no se estira en pantallas anchas y acaba por encima de los botones del teléfono. */
@Composable
fun Cuerpo(modifier: Modifier = Modifier, contenido: @Composable ColumnScope.() -> Unit) {
    Column(Modifier.navigationBarsPadding().then(modifier).fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally) {
        Column(Modifier.widthIn(max = ANCHO_MAXIMO).fillMaxWidth().padding(horizontal = MARGEN), Arrangement.spacedBy(12.dp)) {
            contenido()
            Spacer(Modifier.height(12.dp))
        }
    }
}

package app.factudesk.movil.ui.pantallas

import android.content.ClipData
import android.content.Context
import android.content.Intent
import androidx.compose.foundation.Image
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.gestures.rememberTransformableState
import androidx.compose.foundation.gestures.transformable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableFloatStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import app.factudesk.movil.datos.red.Codigos
import app.factudesk.movil.datos.red.FalloBuzon
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.dominio.Cliente
import app.factudesk.movil.dominio.Documento
import app.factudesk.movil.dominio.Factura
import app.factudesk.movil.dominio.TipoCliente
import app.factudesk.movil.pdf.Paginas
import app.factudesk.movil.pdf.ProveedorPdf
import app.factudesk.movil.ui.Mando
import app.factudesk.movil.ui.comunes.Barra
import app.factudesk.movil.ui.comunes.BotonIcono
import app.factudesk.movil.ui.comunes.MARGEN
import app.factudesk.movil.ui.comunes.Vacio
import app.factudesk.movil.ui.tema.Iconos
import app.factudesk.movil.ui.tema.Tema
import kotlinx.coroutines.launch

/** Por qué no se puede ver un PDF, dicho para una persona. */
internal fun explicar(e: Throwable) = when {
    e is FalloBuzon.Rechazo && e.codigo == Codigos.NO_EXISTE -> "Este PDF está en el ordenador, pero aún no se ha subido."
    e is FalloBuzon.SinConexion -> "Sin conexión. Este PDF todavía no está guardado en el móvil."
    e is FalloBuzon.LimiteDiario -> "El servidor ha llegado a su límite gratuito de hoy. Mañana podrás ver este PDF."
    else -> "No se ha podido abrir el PDF. Inténtalo dentro de un rato."
}

private sealed interface EstadoPdf {
    data object Cargando : EstadoPdf

    data class Fallo(val motivo: String) : EstadoPdf

    data class Listo(val paginas: Paginas) : EstadoPdf
}

@Composable
fun PantallaPdf(cartera: Cartera, uid: String, mando: Mando) {
    val factura = cartera.factura(uid)
    val presupuesto = cartera.foto.presupuestos.firstOrNull { it.uid == uid }
    val documento = factura?.pdf ?: presupuesto?.pdf
    val compartir = rememberCompartir(mando)
    Column(Modifier.fillMaxSize()) {
        Barra(factura?.numero ?: presupuesto?.numero ?: "PDF", mando::volver, factura?.clienteNombre ?: presupuesto?.clienteNombre) {
            if (documento != null) BotonIcono(Iconos.Compartir, "Compartir", { compartir(documento, factura, cartera) })
        }
        if (documento == null) return Vacio(Iconos.Factura, "Este PDF está en el ordenador")
        BoxWithConstraints(Modifier.fillMaxSize(), Alignment.Center) {
            val estado by produceState<EstadoPdf>(EstadoPdf.Cargando, documento.id) {
                value = mando.sesion.pdf(documento).mapCatching { mando.piezas.dibujante.paginas(it, minOf(constraints.maxWidth * 2, ANCHO_NITIDO)) }.fold({ EstadoPdf.Listo(it) }, { EstadoPdf.Fallo(explicar(it)) })
            }
            when (val e = estado) {
                EstadoPdf.Cargando -> CircularProgressIndicator()
                is EstadoPdf.Fallo -> Vacio(Iconos.SinConexion, e.motivo)
                is EstadoPdf.Listo -> Hojas(e.paginas, documento.nombre)
            }
        }
    }
}

private const val ANCHO_NITIDO = 2_160
private const val AMPLIADO = 2.2f

/** Se amplía con dos dedos o tocando dos veces, y se arrastra con uno. */
@Composable
private fun Hojas(paginas: Paginas, nombre: String) = BoxWithConstraints(Modifier.fillMaxSize()) {
    var escala by remember { mutableFloatStateOf(1f) }
    val zoom = rememberTransformableState { _, cambio, _, _ -> escala = (escala * cambio).coerceIn(1f, 4f) }
    val ancho = maxWidth
    Box(
        Modifier.fillMaxSize().navigationBarsPadding().transformable(zoom, canPan = { false }).pointerInput(Unit) { detectTapGestures(onDoubleTap = { escala = if (escala > 1.1f) 1f else AMPLIADO }) }
            .verticalScroll(rememberScrollState()).horizontalScroll(rememberScrollState()),
    ) {
        Column(Modifier.width(ancho * escala).padding(8.dp), Arrangement.spacedBy(8.dp)) {
            paginas.dibujadas.forEachIndexed { i, p ->
                Image(remember(p) { p.asImageBitmap() }, if (paginas.total == 1) nombre else "$nombre, página ${i + 1} de ${paginas.total}", Modifier.width(ancho * escala), contentScale = ContentScale.FillWidth)
            }
            val faltan = paginas.total - paginas.dibujadas.size
            if (faltan > 0) Text("Faltan $faltan páginas. Para verlo entero, compártelo con una app de documentos.", Modifier.width(ancho).padding(MARGEN))
        }
    }
}

/** Lo que se pregunta antes de compartir un PDF, y lo que hay que contestar para seguir. */
private data class Pregunta(val documento: Documento, val texto: String, val seguir: String = "Compartir")

/**
 * Nulo si no hay nada que preguntar. Una factura anulada, porque su PDF no lo dice. Y si no consta que el cliente la acepte en formato electrónico (Reglamento
 * de facturación, art. 9.2): a un particular la ley le pide que lo haga de forma expresa (Ley de Consumidores, art. 63.3), igual que en el ordenador.
 */
private fun antesDeCompartir(d: Documento, f: Factura?, cliente: Cliente?): Pregunta? = when {
    f == null -> null // Un presupuesto no es una factura
    f.anulada -> Pregunta(d, "Esta factura está anulada, y el PDF no lo dice: quien lo reciba puede creer que vale. ¿La compartes de todas formas?")
    cliente == null || cliente.aceptaElectronica != null -> null
    cliente.tipo == TipoCliente.PARTICULAR -> Pregunta(
        d, "Es un particular: la ley exige que acepte expresamente recibir las facturas en formato electrónico, y no consta que lo haya hecho. Si ya te ha dicho que sí, apúntalo también en su ficha, en el ordenador.", "Ha dicho que sí",
    )
    else -> Pregunta(d, "No consta que este cliente acepte recibir las facturas en formato electrónico. ¿La compartes de todas formas?")
}

/** Abre el menú de compartir de Android con el PDF original. Si es una factura, antes puede preguntar. */
@Composable
fun rememberCompartir(mando: Mando): (Documento, Factura?, Cartera) -> Unit {
    val contexto = LocalContext.current
    var pregunta by remember { mutableStateOf<Pregunta?>(null) }
    fun compartir(d: Documento) = mando.ambito.launch {
        mando.sesion.pdf(d).fold({ enviar(contexto, d.nombre, it) }, { mando.avisar(explicar(it)) })
    }
    pregunta?.let { p ->
        AlertDialog(
            { pregunta = null },
            {
                TextButton({
                    pregunta = null
                    compartir(p.documento)
                }) { Text(p.seguir) }
            },
            dismissButton = { TextButton({ pregunta = null }) { Text("Cancelar") } }, containerColor = Tema.colores.papel,
            text = { Text(p.texto) },
        )
    }
    return { d, f, cartera ->
        pregunta = antesDeCompartir(d, f, cartera.foto.clientes.firstOrNull { it.uid == f?.cliente })
        if (pregunta == null) compartir(d)
    }
}

private fun enviar(contexto: Context, nombre: String, pdf: ByteArray) {
    val direccion = ProveedorPdf.preparar(contexto, nombre, pdf)
    val envio = Intent(Intent.ACTION_SEND).setType(ProveedorPdf.TIPO).putExtra(Intent.EXTRA_STREAM, direccion).putExtra(Intent.EXTRA_SUBJECT, nombre.removeSuffix(".pdf")).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
    envio.clipData = ClipData.newRawUri(nombre, direccion) // Sin esto, el menú no puede dar permiso a la app que se elija
    contexto.startActivity(Intent.createChooser(envio, null))
}

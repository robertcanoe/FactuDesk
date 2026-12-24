package app.factudesk.movil.ui.pantallas

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.DatePicker
import androidx.compose.material3.DatePickerDialog
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.SelectableDates
import androidx.compose.material3.SheetValue
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.rememberBottomSheetState
import androidx.compose.material3.rememberDatePickerState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableLongStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.dominio.Factura
import app.factudesk.movil.dominio.FormaPago
import app.factudesk.movil.dominio.Formato
import app.factudesk.movil.dominio.Importe
import app.factudesk.movil.dominio.ReglasCobro
import app.factudesk.movil.sesion.citada
import app.factudesk.movil.ui.Mando
import app.factudesk.movil.ui.comunes.Barra
import app.factudesk.movil.ui.comunes.BotonGrande
import app.factudesk.movil.ui.comunes.BotonSecundario
import app.factudesk.movil.ui.comunes.Cuerpo
import app.factudesk.movil.ui.comunes.Dato
import app.factudesk.movil.ui.comunes.Opciones
import app.factudesk.movil.ui.comunes.Recuadro
import app.factudesk.movil.ui.comunes.Titulo
import app.factudesk.movil.ui.comunes.Vacio
import app.factudesk.movil.ui.tema.Iconos
import app.factudesk.movil.ui.tema.Tema
import java.io.IOException
import java.time.LocalDate
import java.time.ZoneOffset

internal const val AVISO_EFECTIVO = "La ley no permite pagos en efectivo de 1.000 € o más cuando interviene un profesional, aunque se haga en varias veces."

/** La que figura en la factura, si se reconoce; si no, la primera. */
private fun habitual(f: Factura, formas: List<FormaPago>): FormaPago? = formas.firstOrNull { f.formaPago?.startsWith(it.nombre, ignoreCase = true) == true } ?: formas.firstOrNull()

/** El segundo de los dos toques: enseña qué se va a apuntar y lo apunta. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun ConfirmarCobro(f: Factura, formas: List<FormaPago>, esEjemplo: Boolean, mando: Mando, cerrar: () -> Unit) {
    val hoja = rememberBottomSheetState(SheetValue.Hidden, setOf(SheetValue.Hidden, SheetValue.Expanded))
    var forma by remember { mutableStateOf(habitual(f, formas)) }
    var guardando by remember { mutableStateOf(false) }
    val importe = remember { f.pendiente } // El de cuando se tocó: si llegan datos nuevos, no cambia bajo el dedo
    val hoy = mando.sesion.reloj.hoy()
    ModalBottomSheet(cerrar, sheetState = hoja, containerColor = Tema.colores.papel) {
        Column(Modifier.fillMaxWidth().verticalScroll(rememberScrollState()).padding(20.dp, 0.dp, 20.dp, 20.dp).navigationBarsPadding(), Arrangement.spacedBy(14.dp)) {
            Text("Cobrar ${importe.texto}", Modifier.semantics { heading() }, style = MaterialTheme.typography.headlineSmall)
            Text("${f.clienteNombre} · ${f.numero} · hoy, ${Formato.fecha(hoy)}", color = Tema.colores.suave)
            Opciones(formas, forma, { it?.nombre.orEmpty() }, { forma = it }, margen = false)
            val efectivo = ReglasCobro.superaLimiteEfectivo(f, forma)
            if (efectivo) Recuadro(AVISO_EFECTIVO, Iconos.Aviso, Tema.colores.ojo)
            BotonGrande(if (efectivo) "Apuntarlo de todas formas" else "Apuntar cobro", {
                if (!guardando) mando.hacer {
                    cerrar()
                    mando.avisarCobro(mando.sesion.cobrar(f, importe, hoy, forma?.id, null), f.citada(), esEjemplo)
                }
                guardando = true // Dos toques seguidos no son dos cobros
            }, icono = Iconos.Hecho, activo = f.pendiente == importe)
        }
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun PantallaCobroParcial(cartera: Cartera, uid: String, hoy: LocalDate, esEjemplo: Boolean, mando: Mando) {
    val f = cartera.factura(uid)
    Column(Modifier.fillMaxSize().imePadding()) {
        Barra("Cobro parcial", mando::volver, f?.let { "${it.numero} · ${it.clienteNombre}" })
        if (f == null) return Vacio(Iconos.Factura, "Esta factura ya no está")
        var texto by rememberSaveable { mutableStateOf("") }
        var dia by rememberSaveable { mutableLongStateOf(hoy.toEpochDay()) }
        var forma by rememberSaveable { mutableStateOf(habitual(f, cartera.foto.formasPago)?.id) }
        var nota by rememberSaveable { mutableStateOf("") }
        var intentado by rememberSaveable { mutableStateOf(false) }
        var eligiendoDia by remember { mutableStateOf(false) }
        var pregunta by remember { mutableStateOf<String?>(null) }
        var guardando by remember { mutableStateOf(false) }
        val fecha = LocalDate.ofEpochDay(dia)
        val importe = Importe.leer(texto)
        val impedimento = ReglasCobro.impedimento(f, importe, fecha, hoy)
        // Mientras se escribe no se regaña por lo que aún falta; pasarse, sí se dice enseguida
        val error = impedimento.takeIf { intentado || (importe != null && importe > f.pendiente) }
        val laForma = cartera.foto.formasPago.firstOrNull { it.id == forma }

        fun apuntar() {
            if (guardando) return
            guardando = true // Dos toques seguidos no son dos cobros
            mando.hacer {
                try {
                    val cobro = mando.sesion.cobrar(f, importe!!, fecha, forma, nota)
                    mando.volver()
                    mando.avisarCobro(cobro, f.citada(), esEjemplo)
                } catch (e: IOException) {
                    guardando = false // Solo si no se ha guardado: si no, otro toque antes de que se vaya la pantalla sería otro cobro
                    throw e
                }
            }
        }
        Cuerpo(Modifier.verticalScroll(rememberScrollState())) {
            Dato("Pendiente", f.pendiente.texto, fuerte = true)
            val foco = remember { FocusRequester() }
            LaunchedEffect(Unit) { foco.requestFocus() }
            OutlinedTextField(
                texto, { texto = it.take(16) }, Modifier.fillMaxWidth().focusRequester(foco), label = { Text("¿Cuánto te han pagado?") }, suffix = { Text("€") }, singleLine = true, isError = error != null,
                supportingText = { Text(error ?: importe?.takeIf { impedimento == null }?.let { ReglasCobro.efecto(f, it) }.orEmpty(), Modifier.semantics { liveRegion = LiveRegionMode.Polite }) },
                keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Decimal), textStyle = MaterialTheme.typography.headlineSmall,
            )
            Titulo("¿Cuándo?")
            BotonSecundario(if (fecha == hoy) "Hoy, ${Formato.fecha(fecha)}" else Formato.fecha(fecha), { eligiendoDia = true }, icono = Iconos.Calendario)
            Titulo("¿Cómo?")
            Opciones(cartera.foto.formasPago, laForma, { it?.nombre.orEmpty() }, { forma = it?.id }, margen = false)
            OutlinedTextField(nota, { nota = it.take(200) }, Modifier.fillMaxWidth(), label = { Text("Nota (si quieres)") }, keyboardOptions = KeyboardOptions(KeyboardCapitalization.Sentences))
            BotonGrande("Apuntar cobro", {
                intentado = true
                if (impedimento == null) {
                    val parecido = cartera.parecido(f, importe!!, fecha)
                    pregunta = when {
                        ReglasCobro.superaLimiteEfectivo(f, laForma) -> "$AVISO_EFECTIVO ¿Lo apuntas de todas formas?"
                        parecido != null -> "El ${Formato.fecha(parecido.fecha)} ya hay un cobro de ${parecido.importe.texto} en esta factura. ¿Este es otro?"
                        else -> null
                    }
                    if (pregunta == null) apuntar()
                }
            }, icono = Iconos.Hecho, activo = !guardando)
        }

        pregunta?.let { p ->
            AlertDialog(
                { pregunta = null },
                {
                    TextButton({
                        pregunta = null
                        apuntar()
                    }) { Text("Sí, apuntarlo") }
                },
                dismissButton = { TextButton({ pregunta = null }) { Text("No") } }, icon = { Icon(Iconos.Aviso, null) }, text = { Text(p) }, containerColor = Tema.colores.papel,
            )
        }
        if (eligiendoDia) ElegirDia(fecha, hoy, { eligiendoDia = false }) { dia = it.toEpochDay() }
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun ElegirDia(actual: LocalDate, hoy: LocalDate, cerrar: () -> Unit, alElegir: (LocalDate) -> Unit) {
    fun milis(d: LocalDate) = d.atStartOfDay(ZoneOffset.UTC).toInstant().toEpochMilli()
    val estado = rememberDatePickerState(
        milis(actual), yearRange = hoy.year - 10..hoy.year,
        selectableDates = object : SelectableDates {
            override fun isSelectableDate(utcTimeMillis: Long) = utcTimeMillis <= milis(hoy)

            override fun isSelectableYear(year: Int) = year <= hoy.year
        },
    )
    DatePickerDialog(cerrar, {
        TextButton({
            estado.selectedDateMillis?.let { alElegir(LocalDate.ofEpochDay(it / 86_400_000)) }
            cerrar()
        }) { Text("Aceptar") }
    }, dismissButton = { TextButton(cerrar) { Text("Cancelar") } }) { DatePicker(estado) }
}

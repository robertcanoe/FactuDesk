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
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.style.TextDecoration
import androidx.compose.ui.unit.dp
import app.factudesk.movil.dominio.Apunte
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.dominio.ClaseCobro
import app.factudesk.movil.dominio.Cobro
import app.factudesk.movil.dominio.EstadoApunte
import app.factudesk.movil.dominio.Factura
import app.factudesk.movil.dominio.Formato
import app.factudesk.movil.dominio.Importe
import app.factudesk.movil.dominio.Linea
import app.factudesk.movil.dominio.Situacion
import app.factudesk.movil.sesion.citada
import app.factudesk.movil.ui.Destino
import app.factudesk.movil.ui.Mando
import app.factudesk.movil.ui.comunes.Barra
import app.factudesk.movil.ui.comunes.BotonGrande
import app.factudesk.movil.ui.comunes.BotonSecundario
import app.factudesk.movil.ui.comunes.Cuerpo
import app.factudesk.movil.ui.comunes.Dato
import app.factudesk.movil.ui.comunes.EtiquetaSituacion
import app.factudesk.movil.ui.comunes.Pareja
import app.factudesk.movil.ui.comunes.Raya
import app.factudesk.movil.ui.comunes.Recuadro
import app.factudesk.movil.ui.comunes.Tarjeta
import app.factudesk.movil.ui.comunes.Titulo
import app.factudesk.movil.ui.comunes.Vacio
import app.factudesk.movil.ui.tema.Iconos
import app.factudesk.movil.ui.tema.Tema
import java.time.LocalDate
import kotlinx.coroutines.launch

@Composable
fun PantallaFactura(cartera: Cartera, uid: String, hoy: LocalDate, esEjemplo: Boolean, mando: Mando) {
    val f = cartera.factura(uid)
    Column(Modifier.fillMaxSize()) {
        Barra(f?.numero ?: "Factura", mando::volver)
        if (f == null) return Vacio(Iconos.Factura, "Esta factura ya no está", "Puede que se haya restaurado una copia en el ordenador.")
        var cobrando by rememberSaveable { mutableStateOf(false) }
        Cuerpo(Modifier.verticalScroll(rememberScrollState())) {
            Cabecera(f, hoy, mando)
            for (r in f.corregidaPor) Recuadro("La corrige la ${r.numero}", Iconos.Info, Tema.colores.ojo, alTocar = { mando.ir(Destino.UnaFactura(r.uid)) })
            for (r in f.corrige) Recuadro("Corrige la ${r.numero}", Iconos.Info, Tema.colores.dato, alTocar = { mando.ir(Destino.UnaFactura(r.uid)) })
            if (f.anulada) Recuadro("Está anulada: no cuenta en ninguna cifra ni se puede cobrar.", Iconos.Anulada, Tema.colores.neutro)

            if (f.pendiente.esPositivo) {
                BotonGrande("Cobrada: ${f.pendiente.texto}", { cobrando = true }, icono = Iconos.Cobro)
                BotonSecundario("Cobro parcial", { mando.ir(Destino.CobroParcial(uid)) })
            }
            BotonesPdf(f, cartera, mando)
            Conceptos(f)
            Cobros(f, cartera, mando)
        }
        if (cobrando) ConfirmarCobro(f, cartera.foto.formasPago, esEjemplo, mando) { cobrando = false }
    }
}

@Composable
private fun Cabecera(f: Factura, hoy: LocalDate, mando: Mando) {
    Tarjeta {
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            val cliente = f.cliente
            Text(
                f.clienteNombre, Modifier.weight(1f).then(if (cliente != null) Modifier.clickable(onClickLabel = "Ver el cliente", role = Role.Button) { mando.ir(Destino.UnCliente(cliente)) } else Modifier).heightIn(min = 48.dp).padding(vertical = 10.dp),
                style = MaterialTheme.typography.titleLarge, color = if (cliente != null) Tema.colores.acento else Tema.colores.tinta,
            )
            EtiquetaSituacion(f.situacion(hoy))
        }
        Dato("Emitida", Formato.fecha(f.fecha))
        f.fechaTrabajo?.let { Dato("Trabajo hecho", Formato.fecha(it)) }
        f.vence?.let { Dato(if (f.situacion(hoy) == Situacion.VENCIDA) "Venció" else "Vence", Formato.fecha(it) + if (f.pendiente.esPositivo && it <= hoy) " (${Formato.vencimiento(it, hoy).removePrefix("venció ").removePrefix("vence ")})" else "") }
        Raya(Modifier.padding(vertical = 6.dp))
        Dato(if (f.rectificativa && f.aPagar.esNegativo) "Total a devolver" else "Total a pagar", f.aPagar.texto)
        Dato("Cobrado", f.cobrado.texto)
        if (!f.porLlegar.esCero) Dato(if (f.porLlegar.esPositivo) "Cobrado, por llegar al ordenador" else "Deshecho, por llegar al ordenador", f.porLlegar.texto, color = Tema.colores.acento)
        if (!f.anulada) Dato(if (f.pendiente.esNegativo) "Hay que devolver" else "Pendiente", f.pendiente.absoluto.texto, fuerte = true)
    }
}

@Composable
private fun BotonesPdf(f: Factura, cartera: Cartera, mando: Mando) {
    if (f.pdf == null) return Recuadro("El PDF de esta factura está en el ordenador. En el móvil solo se guardan los de los dos últimos años y los de lo que está sin cobrar.", Iconos.Info, Tema.colores.neutro)
    val compartir = rememberCompartir(mando)
    Pareja(
        { BotonSecundario("Ver PDF", { mando.ir(Destino.VerPdf(f.uid)) }, it, Iconos.Ver) },
        { BotonSecundario("Compartir", { compartir(f.pdf!!, cartera.foto.clientes.firstOrNull { c -> c.uid == f.cliente }) }, it, Iconos.Compartir) },
    )
}

@Composable
private fun Conceptos(f: Factura) {
    Tarjeta {
        Titulo("Conceptos")
        for (l in f.lineas) FilaConcepto(l)
        Raya(Modifier.padding(vertical = 6.dp))
        Totales(f.base, f.iva, f.recargo, f.total, "Total factura", f.porcentajeRetencion, f.retencion, f.suplidos, f.aPagar)
        f.formaPago?.let { Dato("Forma de pago", it) }
        f.observaciones?.let { Text(it, Modifier.padding(top = 8.dp), style = MaterialTheme.typography.bodyMedium, color = Tema.colores.suave) }
    }
}

@Composable
fun FilaConcepto(l: Linea) {
    Row(Modifier.fillMaxWidth().padding(vertical = 8.dp), Arrangement.spacedBy(12.dp)) {
        Column(Modifier.weight(1f)) {
            Text(l.descripcion, style = MaterialTheme.typography.bodyLarge)
            val detalle = listOfNotNull(
                l.cantidad?.let { c -> "${c.replace('.', ',')} ${l.unidad.orEmpty()} × ${l.precio.orEmpty().replace('.', ',')} €".replace("  ", " ") }, l.descuento?.let { "−${Formato.porcentaje(it)}" }, l.iva,
            ).joinToString(" · ")
            if (detalle.isNotEmpty()) Text(detalle, style = MaterialTheme.typography.bodySmall, color = Tema.colores.suave)
        }
        l.importe?.let { Text(it.texto, style = MaterialTheme.typography.bodyLarge.merge(Tema.cifra)) }
    }
}

@Composable
fun Totales(base: Importe, iva: Importe, recargo: Importe, total: Importe, nombreTotal: String, porcentajeRetencion: String?, retencion: Importe, suplidos: Importe, aPagar: Importe) {
    Dato("Base", base.texto)
    Dato("IVA", iva.texto)
    if (!recargo.esCero) Dato("Recargo de equivalencia", recargo.texto)
    if (total != aPagar) Dato(nombreTotal, total.texto)
    if (!retencion.esCero) Dato("Retención de IRPF" + porcentajeRetencion?.let { " (${Formato.porcentaje(it)})" }.orEmpty(), (-retencion).texto)
    if (!suplidos.esCero) Dato("Suplidos", suplidos.texto)
    Dato("Total a pagar", aPagar.texto, fuerte = true)
}

@Composable
private fun Cobros(f: Factura, cartera: Cartera, mando: Mando) {
    val porLlegar = cartera.apuntes.filter { it.orden.factura.uid == f.uid && it.estado == EstadoApunte.POR_LLEGAR }
    val duda = cartera.dudas.filter { it.orden.factura.uid == f.uid }
    if (f.cobros.isEmpty() && porLlegar.isEmpty() && duda.isEmpty()) return
    Tarjeta {
        Titulo("Cobros")
        for (a in duda) Recuadro("El ordenador tiene una duda con un cobro de ${a.orden.importe.texto}", Iconos.Aviso, Tema.colores.ojo, Modifier.padding(top = 8.dp), alTocar = { mando.ir(Destino.CobrosDelMovil) })
        for (a in porLlegar) FilaApunte(a, f, cartera, mando)
        val deshaciendo = cartera.deshaciendo
        for (c in f.cobros.sortedByDescending { it.fecha }) FilaCobro(c, f, c.uid in deshaciendo, mando)
    }
}

@Composable
private fun FilaApunte(a: Apunte, f: Factura, cartera: Cartera, mando: Mando) = Movimiento(
    a.orden.importe.texto, listOfNotNull(Formato.fecha(a.orden.fecha), cartera.foto.formasPago.firstOrNull { it.id == a.orden.formaPago }?.nombre, a.orden.nota).joinToString(" · "), "Por llegar al ordenador", anulado = false,
) { mando.ambito.launch { mando.sesion.deshacer(a.uid, f.citada()) } }

@Composable
private fun FilaCobro(c: Cobro, f: Factura, deshaciendo: Boolean, mando: Mando) {
    val clase = when (c.clase) {
        ClaseCobro.AJUSTE -> "Ajuste entre facturas"
        ClaseCobro.DEVOLUCION -> "Devolución"
        ClaseCobro.COBRO -> null
    }
    val estado = when {
        c.anulado -> "Anulado" + c.motivoAnulacion?.let { ": ${it.replaceFirstChar(Char::lowercaseChar)}" }.orEmpty()
        deshaciendo -> "Deshecho, por llegar al ordenador"
        c.delMovil -> "Apuntado desde el móvil"
        else -> null
    }
    Movimiento(c.importe.texto, listOfNotNull(Formato.fecha(c.fecha), clase ?: c.forma, c.nota).joinToString(" · "), estado, c.anulado || deshaciendo, if (c.delMovil && !c.anulado && !deshaciendo) ({ mando.ambito.launch { mando.sesion.deshacer(c.uid, f.citada()) } }) else null)
}

@Composable
private fun Movimiento(importe: String, detalle: String, estado: String?, anulado: Boolean, deshacer: (() -> Unit)?) {
    Row(Modifier.fillMaxWidth().padding(vertical = 8.dp), Arrangement.spacedBy(12.dp), Alignment.CenterVertically) {
        Column(Modifier.weight(1f)) {
            Text(importe, style = MaterialTheme.typography.titleMedium.merge(Tema.cifra), textDecoration = if (anulado) TextDecoration.LineThrough else null, color = if (anulado) Tema.colores.suave else Tema.colores.tinta)
            Text(detalle, style = MaterialTheme.typography.bodyMedium, color = Tema.colores.suave)
            if (estado != null) Text(estado, style = MaterialTheme.typography.bodySmall, color = if (anulado) Tema.colores.suave else Tema.colores.acento)
        }
        if (deshacer != null) TextButton(deshacer) {
            Icon(Iconos.Deshacer, null, Modifier.size(18.dp))
            Text("Deshacer", Modifier.padding(start = 6.dp))
        }
    }
}

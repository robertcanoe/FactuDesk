package app.factudesk.movil.ui.pantallas

import android.content.ActivityNotFoundException
import android.content.Intent
import android.net.Uri
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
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
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.core.net.toUri
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.dominio.ClienteEnLista
import app.factudesk.movil.dominio.Formato
import app.factudesk.movil.dominio.VistaClientes
import app.factudesk.movil.dominio.clientes
import app.factudesk.movil.dominio.sumar
import app.factudesk.movil.ui.Destino
import app.factudesk.movil.ui.Mando
import app.factudesk.movil.ui.comunes.ANCHO_MAXIMO
import app.factudesk.movil.ui.comunes.Barra
import app.factudesk.movil.ui.comunes.Buscador
import app.factudesk.movil.ui.comunes.Cuerpo
import app.factudesk.movil.ui.comunes.Dato
import app.factudesk.movil.ui.comunes.Etiqueta
import app.factudesk.movil.ui.comunes.FilaFactura
import app.factudesk.movil.ui.comunes.MARGEN
import app.factudesk.movil.ui.comunes.Opciones
import app.factudesk.movil.ui.comunes.Raya
import app.factudesk.movil.ui.comunes.Tarjeta
import app.factudesk.movil.ui.comunes.Titulo
import app.factudesk.movil.ui.comunes.Vacio
import app.factudesk.movil.ui.tema.Iconos
import app.factudesk.movil.ui.tema.Tema
import java.time.LocalDate

@Composable
fun PantallaClientes(cartera: Cartera, hoy: LocalDate, mando: Mando) {
    var vista by rememberSaveable { mutableStateOf(VistaClientes.TODOS) }
    var texto by rememberSaveable { mutableStateOf("") }
    val lista = remember(cartera, hoy, vista, texto) { cartera.clientes(vista, texto, hoy) }
    val hayArchivados = cartera.foto.clientes.any { it.archivado }
    Column(Modifier.fillMaxSize(), horizontalAlignment = Alignment.CenterHorizontally) {
        Barra("Clientes")
        Column(Modifier.widthIn(max = ANCHO_MAXIMO)) {
            Buscador(texto, "Nombre, NIF, localidad o teléfono", { texto = it }, Modifier.padding(horizontal = MARGEN))
            Opciones(VistaClientes.entries.filter { it != VistaClientes.ARCHIVADOS || hayArchivados }, vista, { it.nombre }, { vista = it }, Modifier.padding(vertical = 8.dp))
            val posicion = rememberLazyListState()
            LaunchedEffect(vista, texto) { posicion.scrollToItem(0) }
            LazyColumn(Modifier.weight(1f).fillMaxWidth(), posicion) {
                if (lista.isEmpty()) item { Vacio(if (texto.isEmpty()) Iconos.Clientes else Iconos.Buscar, if (texto.isNotEmpty()) "Ninguno coincide con «$texto»" else if (vista == VistaClientes.DEBEN) "Nadie te debe nada" else "Aún no hay clientes") }
                items(lista, { it.cliente.uid }) { c ->
                    FilaCliente(c) { mando.ir(Destino.UnCliente(c.cliente.uid)) }
                    Raya(Modifier.padding(horizontal = MARGEN))
                }
            }
        }
    }
}

@Composable
private fun FilaCliente(c: ClienteEnLista, alTocar: () -> Unit) {
    Row(
        Modifier.fillMaxWidth().clickable(role = Role.Button, onClick = alTocar).heightIn(min = 64.dp).padding(MARGEN, 12.dp).semantics(mergeDescendants = true) {}, Arrangement.spacedBy(12.dp),
        Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f)) {
            Text(c.cliente.nombre, style = MaterialTheme.typography.titleMedium, maxLines = 2, overflow = TextOverflow.Ellipsis)
            Text(listOfNotNull(c.cliente.nif, c.cliente.localidad).joinToString(" · ").ifEmpty { c.cliente.tipo.nombre }, style = MaterialTheme.typography.bodyMedium, color = Tema.colores.suave)
        }
        if (c.debe.esPositivo) Column(horizontalAlignment = Alignment.End, verticalArrangement = Arrangement.spacedBy(4.dp)) {
            Text("Debe ${c.debe.texto}", style = MaterialTheme.typography.titleSmall.merge(Tema.cifra))
            if (c.vencido) Etiqueta("Vencido", Iconos.Aviso, Tema.colores.mal)
        }
    }
}

@Composable
fun PantallaCliente(cartera: Cartera, uid: String, hoy: LocalDate, mando: Mando) {
    val c = remember(cartera, uid) { cartera.foto.clientes.firstOrNull { it.uid == uid } }
    Column(Modifier.fillMaxSize()) {
        Barra(c?.nombre ?: "Cliente", mando::volver, c?.let { it.nif ?: it.tipo.nombre })
        if (c == null) return Vacio(Iconos.Clientes, "Este cliente ya no está", "Puede que lo hayas borrado en el ordenador.")
        val facturas = remember(cartera, uid) { cartera.deCliente(uid).sortedWith(compareByDescending<app.factudesk.movil.dominio.Factura> { it.fecha }.thenByDescending { it.numero }) }
        val presupuestos = remember(cartera, uid) { cartera.foto.presupuestos.filter { it.cliente == uid }.sortedByDescending { it.fecha } }
        Cuerpo(Modifier.verticalScroll(rememberScrollState())) {
            if (c.archivado) Etiqueta("Archivado", Iconos.Info, Tema.colores.neutro)
            Tarjeta {
                Dato("Debe", cartera.debe(uid).texto, fuerte = true)
                val vencidas = facturas.filter { it.estaVencida(hoy) }
                if (vencidas.isNotEmpty()) Dato("De ello, vencido", vencidas.sumar { it.pendiente }.texto, color = Tema.colores.mal.texto)
                Dato("Facturado desde siempre, sin IVA", c.facturadoTotal.texto)
            }
            Tarjeta(relleno = false) {
                val contexto = LocalContext.current
                fun abrir(accion: String, direccion: Uri, siNo: String) = try {
                    contexto.startActivity(Intent(accion, direccion))
                } catch (_: ActivityNotFoundException) {
                    mando.avisar(siNo)
                }
                c.telefono?.let { t -> Contacto(Iconos.Telefono, t, "Llamar") { abrir(Intent.ACTION_DIAL, Uri.fromParts("tel", t, null), "Este aparato no puede llamar") } }
                c.email?.let { m -> Contacto(Iconos.Correo, m, "Escribir un correo") { abrir(Intent.ACTION_SENDTO, Uri.fromParts("mailto", m, null), "No hay ninguna app de correo") } }
                c.direccionCompleta?.let { d -> Contacto(Iconos.Mapa, d, "Ver en el mapa") { abrir(Intent.ACTION_VIEW, "geo:0,0?q=${Uri.encode(d)}".toUri(), "No hay ninguna app de mapas") } }
                Column(Modifier.padding(MARGEN)) {
                    Dato("Tipo", c.tipo.nombre)
                    Dato("Facturas en formato electrónico", c.aceptaElectronica?.let { "Las acepta" } ?: "No consta que las acepte")
                }
            }
            Seccion("Facturas", facturas.isEmpty(), "Aún no se le ha facturado nada") { for (f in facturas) FilaFactura(f, hoy, conCliente = false) { mando.ir(Destino.UnaFactura(f.uid)) } }
            if (presupuestos.isNotEmpty()) Seccion("Presupuestos", false, "") { for (p in presupuestos) FilaPresupuesto(p, hoy, conCliente = false) { mando.ir(Destino.UnPresupuesto(p.uid)) } }
        }
    }
}

@Composable
private fun Seccion(titulo: String, vacia: Boolean, siVacia: String, contenido: @Composable () -> Unit) {
    Tarjeta(relleno = false) {
        Titulo(titulo, Modifier.padding(MARGEN, 14.dp, MARGEN, 4.dp))
        if (vacia) Text(siVacia, Modifier.padding(MARGEN, 4.dp, MARGEN, 16.dp), color = Tema.colores.suave) else contenido()
    }
}

@Composable
private fun Contacto(icono: ImageVector, texto: String, que: String, alTocar: () -> Unit) {
    Row(Modifier.fillMaxWidth().clickable(onClickLabel = que, role = Role.Button, onClick = alTocar).heightIn(min = 52.dp).padding(MARGEN, 10.dp), Arrangement.spacedBy(14.dp), Alignment.CenterVertically) {
        Icon(icono, que, Modifier.size(20.dp), tint = Tema.colores.acento)
        Text(texto, Modifier.weight(1f), style = MaterialTheme.typography.bodyLarge)
    }
    Raya(Modifier.padding(horizontal = MARGEN))
}

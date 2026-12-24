package app.factudesk.movil.ui.pantallas

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.IntrinsicSize
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.pulltorefresh.PullToRefreshBox
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import app.factudesk.movil.datos.Viaje
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.dominio.Estadisticas
import app.factudesk.movil.dominio.Formato
import app.factudesk.movil.dominio.Importe
import app.factudesk.movil.dominio.VistaFacturas
import app.factudesk.movil.dominio.sumar
import app.factudesk.movil.sesion.EstadoSesion
import app.factudesk.movil.ui.Destino
import app.factudesk.movil.ui.Mando
import app.factudesk.movil.ui.comunes.Barra
import app.factudesk.movil.ui.comunes.BotonIcono
import app.factudesk.movil.ui.comunes.Cifra
import app.factudesk.movil.ui.comunes.Cuerpo
import app.factudesk.movil.ui.comunes.GraficoMeses
import app.factudesk.movil.ui.comunes.Recuadro
import app.factudesk.movil.ui.comunes.Tarjeta
import app.factudesk.movil.ui.comunes.Titulo
import app.factudesk.movil.ui.comunes.estrecho
import app.factudesk.movil.ui.tema.Iconos
import app.factudesk.movil.ui.tema.Tema
import java.time.Duration
import kotlinx.coroutines.launch

private val ORDENADOR_CALLADO: Duration = Duration.ofDays(3)

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun PantallaInicio(e: EstadoSesion.Abierta, cartera: Cartera, mando: Mando) {
    val hoy = e.hoy
    val estadisticas = remember(cartera, hoy) { Estadisticas(cartera, hoy) }
    val anio = estadisticas.anio(hoy.year)
    val cobrado = remember(cartera, hoy) { cartera.cobradoPorMeses(hoy.year) }
    val mes = hoy.monthValue
    Column(Modifier.fillMaxSize()) {
        val deCuando = "Datos del ordenador: ${Formato.cuando(cartera.foto.generadaEn, hoy)}"
        val letraGrande = LocalDensity.current.fontScale > 1.3f
        Barra(cartera.foto.negocio, subtitulo = deCuando.takeUnless { letraGrande }) {
            if (e.red.enCurso) CircularProgressIndicator(Modifier.size(22.dp).semantics { contentDescription = "Poniendo al día" }, strokeWidth = 2.dp)
            else BotonIcono(Iconos.Actualizar, "Poner al día", { mando.ambito.launch { mando.sesion.sincronizar() } })
            BotonIcono(Iconos.Ajustes, "Ajustes", { mando.ir(Destino.Ajustes) })
        }
        PullToRefreshBox(false, { mando.ambito.launch { mando.sesion.sincronizar() } }, Modifier.fillMaxSize()) {
            Cuerpo(Modifier.verticalScroll(rememberScrollState())) {
                if (letraGrande) Text(deCuando, color = Tema.colores.suave) // Arriba no cabría entero, y es lo primero que hay que saber
                Avisos(e, cartera, mando)

                val pendientes = cartera.pendientes()
                val vencidas = cartera.vencidas(hoy)
                Tarjeta(alTocar = { mando.irASeccion(Destino.Facturas(VistaFacturas.PENDIENTES.name), nueva = true) }) {
                    Titulo("Pendiente de cobro")
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Cifra(cartera.pendiente.texto, MaterialTheme.typography.displaySmall, Modifier.weight(1f))
                        Icon(Iconos.Derecha, null, Modifier.size(22.dp), tint = Tema.colores.suave)
                    }
                    Text(if (pendientes.isEmpty()) "Nadie te debe nada" else Formato.plural(pendientes.size, "factura", "facturas"), style = MaterialTheme.typography.bodyMedium, color = Tema.colores.suave)
                }
                if (vencidas.isNotEmpty()) Recuadro(
                    "${Formato.plural(vencidas.size, "vencida", "vencidas")}: ${vencidas.sumar { it.pendiente }.texto}", Iconos.Aviso, Tema.colores.mal,
                    alTocar = { mando.irASeccion(Destino.Facturas(VistaFacturas.VENCIDAS.name), nueva = true) },
                )

                Cifras(
                    "Facturado en ${Formato.mes(mes)}" to anio.facturado[mes - 1], "Facturado en ${hoy.year}" to anio.totalFacturado, "Sin IVA",
                    estadisticas.comparacion(hoy.year)?.variacion?.let { "Hasta ${Formato.mes(mes - 1)}, $it que en ${hoy.year - 1}" } ?: "Sin IVA",
                )
                Tarjeta(alTocar = null) {
                    Titulo("Facturado por meses, sin IVA")
                    GraficoMeses(hoy.year, anio.facturado, cartera.foto.anios.firstOrNull { it.anio == hoy.year - 1 }?.facturado, mes, Modifier)
                }
                Cifras("Cobrado en ${Formato.mes(mes)}" to cobrado[mes - 1], "Cobrado en ${hoy.year}" to cobrado.sumar { it }, "Por fecha de cobro", "Con IVA y sin retención")
                Tarjeta(alTocar = { mando.ir(Destino.Estadisticas) }) {
                    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(14.dp)) {
                        Icon(Iconos.Informes, null, Modifier.size(22.dp), tint = Tema.colores.acento)
                        Column(Modifier.weight(1f)) {
                            Text("Estadísticas", style = MaterialTheme.typography.titleMedium)
                            Text("Año contra año, mejores clientes, IVA y retenciones", style = MaterialTheme.typography.bodyMedium, color = Tema.colores.suave)
                        }
                        Icon(Iconos.Derecha, null, Modifier.size(20.dp), tint = Tema.colores.suave)
                    }
                }
            }
        }
    }
}

/** Dos cifras juntas. Con la letra grande no caben una al lado de otra, y van una debajo de otra. */
@Composable
private fun Cifras(una: Pair<String, Importe>, otra: Pair<String, Importe>, detalleUna: String, detalleOtra: String) {
    if (estrecho) {
        Dato(una, detalleUna)
        Dato(otra, detalleOtra)
    } else Row(Modifier.fillMaxWidth().height(IntrinsicSize.Max), Arrangement.spacedBy(12.dp)) {
        Dato(una, detalleUna, Modifier.weight(1f).fillMaxHeight())
        Dato(otra, detalleOtra, Modifier.weight(1f).fillMaxHeight())
    }
}

@Composable
private fun Dato(dato: Pair<String, Importe>, detalle: String, modifier: Modifier = Modifier) = Tarjeta(modifier.semantics(mergeDescendants = true) {}) {
    Titulo(dato.first)
    Cifra(dato.second.texto, MaterialTheme.typography.headlineSmall)
    Text(detalle, style = MaterialTheme.typography.bodySmall, color = Tema.colores.suave)
}

/** Lo que necesita atención, de más a menos importante. */
@Composable
private fun Avisos(e: EstadoSesion.Abierta, cartera: Cartera, mando: Mando) {
    val dudas = cartera.dudas.size
    if (dudas > 0) Recuadro(
        if (dudas == 1) "El ordenador tiene una duda con un cobro" else "El ordenador tiene dudas con $dudas cobros", Iconos.Aviso, Tema.colores.ojo, alTocar = { mando.ir(Destino.CobrosDelMovil) },
    )
    if (e.perdidos > 0) Recuadro(
        Formato.plural(e.perdidos, "cambio que apuntaste con el ordenador anterior no se ha podido recuperar", "cambios que apuntaste con el ordenador anterior no se han podido recuperar") +
            ". Suele ser porque se quitó el bloqueo de pantalla del teléfono. Repasa tus cobros en FactuDesk y toca aquí para quitar este aviso.",
        Iconos.Aviso, Tema.colores.ojo, alTocar = { mando.ambito.launch { mando.sesion.enterado() } },
    )
    if (cartera.porLlegar > 0) Recuadro(Formato.plural(cartera.porLlegar, "cobro por llegar al ordenador", "cobros por llegar al ordenador"), Iconos.Reloj, Tema.colores.dato, alTocar = { mando.ir(Destino.CobrosDelMovil) })
    val callado = Duration.between(cartera.foto.generadaEn, mando.sesion.reloj.ahora())
    when (val v = e.red.ultimo) {
        Viaje.SinConexion -> Recuadro("Sin conexión. Estos datos son ${Formato.deCuando(cartera.foto.generadaEn, e.hoy)}", Iconos.SinConexion, Tema.colores.neutro)
        is Viaje.MasTarde -> Recuadro("El servidor no contesta bien. Se volverá a intentar solo.", Iconos.SinConexion, Tema.colores.neutro)
        is Viaje.LimiteDiario -> Recuadro("El servidor gratuito ha llegado a su límite de hoy. Vuelve solo a las ${Formato.hora(v.vuelve)}. Lo que apuntes se guarda y se enviará entonces.", Iconos.Reloj, Tema.colores.neutro)
        Viaje.SinEspacio -> Recuadro("El teléfono no tiene espacio libre: no se puede guardar lo último.", Iconos.Aviso, Tema.colores.ojo)
        Viaje.NoMeConoce -> Recuadro("El servidor no reconoce este móvil. Si no se arregla solo, vuelve a conectarlo desde Ajustes.", Iconos.Aviso, Tema.colores.ojo, alTocar = { mando.ir(Destino.Ajustes) })
        else -> if (v != null && callado > ORDENADOR_CALLADO) Recuadro("El ordenador lleva ${Formato.dias(callado)} sin conectarse. Puede faltar lo último.", Iconos.Ordenador, Tema.colores.neutro)
    }
    val aDevolver = cartera.facturas.filter { it.pendiente.esNegativo }
    if (aDevolver.isNotEmpty()) Recuadro(
        aDevolver.singleOrNull()?.let { "Tienes que devolver ${(-it.pendiente).texto} a ${it.clienteNombre}" } ?: "Tienes que devolver ${(-aDevolver.sumar { it.pendiente }).texto} de ${aDevolver.size} facturas",
        Iconos.Deshacer, Tema.colores.ojo,
        alTocar = { aDevolver.singleOrNull()?.let { mando.ir(Destino.UnaFactura(it.uid)) } ?: mando.irASeccion(Destino.Facturas(VistaFacturas.A_DEVOLVER.name), nueva = true) },
    )
}

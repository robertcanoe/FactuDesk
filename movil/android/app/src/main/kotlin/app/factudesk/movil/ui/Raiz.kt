package app.factudesk.movil.ui

import android.view.inputmethod.EditorInfo
import androidx.activity.compose.LocalActivity
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.WindowInsetsSides
import androidx.compose.foundation.layout.consumeWindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.only
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.layout.windowInsetsPadding
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.NavigationRail
import androidx.compose.material3.NavigationRailItem
import androidx.compose.material3.Scaffold
import androidx.compose.material3.SnackbarDuration
import androidx.compose.material3.SnackbarHost
import androidx.compose.material3.SnackbarHostState
import androidx.compose.material3.SnackbarResult
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.Stable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.ExperimentalComposeUiApi
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.platform.InterceptPlatformTextInput
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.Density
import androidx.compose.ui.unit.dp
import androidx.fragment.app.FragmentActivity
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.navigation.NavDestination.Companion.hasRoute
import androidx.navigation.NavDestination.Companion.hierarchy
import androidx.navigation.NavGraph.Companion.findStartDestination
import androidx.navigation.NavHostController
import androidx.navigation.compose.NavHost
import androidx.navigation.compose.composable
import androidx.navigation.compose.currentBackStackEntryAsState
import androidx.navigation.compose.rememberNavController
import androidx.navigation.toRoute
import app.factudesk.movil.Contenedor
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.dominio.FacturaCitada
import app.factudesk.movil.dominio.VistaFacturas
import app.factudesk.movil.sesion.EstadoSesion
import app.factudesk.movil.ui.comunes.BotonSecundario
import app.factudesk.movil.ui.comunes.Cifra
import app.factudesk.movil.ui.comunes.tumbado
import app.factudesk.movil.ui.pantallas.Bienvenida
import app.factudesk.movil.ui.pantallas.BorrarDatos
import app.factudesk.movil.ui.pantallas.PantallaAjustes
import app.factudesk.movil.ui.pantallas.PantallaBloqueo
import app.factudesk.movil.ui.pantallas.PantallaCliente
import app.factudesk.movil.ui.pantallas.PantallaClientes
import app.factudesk.movil.ui.pantallas.PantallaCobroParcial
import app.factudesk.movil.ui.pantallas.PantallaCobrosDelMovil
import app.factudesk.movil.ui.pantallas.PantallaConectar
import app.factudesk.movil.ui.pantallas.PantallaEstadisticas
import app.factudesk.movil.ui.pantallas.PantallaFactura
import app.factudesk.movil.ui.pantallas.PantallaFacturas
import app.factudesk.movil.ui.pantallas.PantallaInicio
import app.factudesk.movil.ui.pantallas.PantallaPdf
import app.factudesk.movil.ui.pantallas.PantallaPresupuesto
import app.factudesk.movil.ui.pantallas.PantallaPresupuestos
import app.factudesk.movil.ui.tema.Iconos
import app.factudesk.movil.ui.tema.Tema
import app.factudesk.movil.ui.tema.TemaFactuDesk
import java.io.IOException
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.launch

/** Lo que una pantalla puede pedir, además de lo que enseña. */
@Stable
class Mando(val piezas: Contenedor, val ambito: CoroutineScope, private val navegador: NavHostController, private val avisos: SnackbarHostState) {
    val sesion get() = piezas.sesion

    fun ir(a: Destino) {
        quitarAviso()
        navegador.navigate(a) { launchSingleTop = true }
    }

    fun volver() {
        quitarAviso()
        navegador.popBackStack()
    }

    /** Al cambiar de pantalla estorba más que ayuda: lo que se acaba de apuntar también se deshace desde su factura. */
    private fun quitarAviso() = avisos.currentSnackbarData?.dismiss()

    /** Cambia de sección conservando dónde estaba cada una. */
    fun irASeccion(a: Destino, nueva: Boolean = false) {
        quitarAviso()
        navegador.navigate(a) {
            popUpTo(navegador.graph.findStartDestination().id) { saveState = true }
            launchSingleTop = true
            restoreState = !nueva
        }
    }

    /** Hace algo que se guarda en el teléfono. Si no se puede, se dice: dar por apuntado un cobro que no lo está sería lo peor. */
    fun hacer(que: suspend () -> Unit) {
        ambito.launch {
            try {
                que()
            } catch (_: IOException) {
                avisar("No se ha podido guardar. Mira si el teléfono tiene espacio libre e inténtalo otra vez.")
            }
        }
    }

    /** Un mensaje que se va solo, con algo que hacer si hace falta. */
    fun avisar(mensaje: String, accion: String? = null, alTocar: suspend () -> Unit = {}) {
        ambito.launch {
            avisos.currentSnackbarData?.dismiss()
            if (avisos.showSnackbar(mensaje, accion, duration = if (accion != null) SnackbarDuration.Long else SnackbarDuration.Short) == SnackbarResult.ActionPerformed) hacer(alTocar)
        }
    }

    /** El mensaje de siempre después de cobrar, con la vuelta atrás a mano. */
    fun avisarCobro(uid: String, factura: FacturaCitada, esEjemplo: Boolean) = avisar(if (esEjemplo) "Apuntado. El ordenador de ejemplo lo recogerá enseguida" else "Apuntado. Llegará al ordenador cuando se encienda", "Deshacer") {
        sesion.deshacer(uid, factura)
    }
}

private class Seccion(val destino: Destino, val nombre: String, val icono: ImageVector)

private val SECCIONES = listOf(
    Seccion(Destino.Inicio, "Inicio", Iconos.Casa), Seccion(Destino.Facturas(), "Facturas", Iconos.Factura), Seccion(Destino.Clientes, "Clientes", Iconos.Clientes),
    Seccion(Destino.Presupuestos, "Presupuestos", Iconos.Presupuesto),
)

@Composable
fun Raiz(piezas: Contenedor) {
    val preferencias by piezas.ajustes.preferencias.collectAsStateWithLifecycle()
    val estado by piezas.sesion.estado.collectAsStateWithLifecycle()
    val estreno by piezas.sesion.estreno.collectAsStateWithLifecycle()
    TemaFactuDesk(preferencias.aspecto) {
        // Arriba del todo, para que al desbloquear se vuelva a donde se estaba. Con otros datos se empieza por Inicio
        val navegador = key(estreno) { rememberNavController() }
        SinQueElTecladoAprenda {
            Surface(Modifier.fillMaxSize(), color = Tema.colores.fondo) {
                when (val e = estado) {
                    is EstadoSesion.SinConectar -> SinDatos(piezas, e)
                    EstadoSesion.Bloqueada -> if (piezas.sesion.pideIdentificarse) PantallaBloqueo(piezas) else {
                        LaunchedEffect(Unit) { piezas.sesion.abrir() }
                        Esperando(null)
                    }
                    is EstadoSesion.Abierta -> Abierta(piezas, e, navegador)
                }
            }
        }
    }
}

/** Lo que se escribe aquí no pasa al diccionario del teclado, que a veces se guarda en la nube: ni los clientes, ni las notas, ni la clave. */
@OptIn(ExperimentalComposeUiApi::class)
@Composable
private fun SinQueElTecladoAprenda(contenido: @Composable () -> Unit) = InterceptPlatformTextInput(
    { pedido, sigue ->
        sigue.startInputMethod { como -> pedido.createInputConnection(como).also { como.imeOptions = como.imeOptions or EditorInfo.IME_FLAG_NO_PERSONALIZED_LEARNING } }
    },
    contenido,
)

@Composable
private fun SinDatos(piezas: Contenedor, e: EstadoSesion.SinConectar) {
    var conectando by rememberSaveable { mutableStateOf(false) }
    val ambito = rememberCoroutineScope()
    if (conectando) PantallaConectar(piezas, volver = { conectando = false }) else Bienvenida(e.aviso, alConectar = { conectando = true }, alProbar = { ambito.launch { piezas.sesion.empezarEjemplo() } })
}

@Composable
private fun Abierta(piezas: Contenedor, e: EstadoSesion.Abierta, navegador: NavHostController) {
    val avisos = remember { SnackbarHostState() }
    val ambito = rememberCoroutineScope()
    val mando = remember(navegador) { Mando(piezas, ambito, navegador, avisos) }
    val entrada by navegador.currentBackStackEntryAsState()
    val enSeccion = entrada?.destination?.let { d -> SECCIONES.firstOrNull { s -> d.hierarchy.any { it.hasRoute(s.destino::class) } } }
    val alLado = enSeccion != null && tumbado // Las secciones, a la izquierda: abajo dejarían la mitad de la altura
    Column {
        if (e.esEjemplo) BandaEjemplo { if (e.cartera != null) mando.ir(Destino.Conectar) }
        Row(if (e.esEjemplo) Modifier.consumeWindowInsets(WindowInsets.safeDrawing.only(WindowInsetsSides.Top)) else Modifier) {
            if (alLado) NavigationRail(containerColor = Tema.colores.papel) {
                ConLetraContenida {
                    for (s in SECCIONES) NavigationRailItem(s === enSeccion, { mando.irASeccion(s.destino) }, { Icon(s.icono, null) }, label = { Cifra(s.nombre, MaterialTheme.typography.labelMedium) })
                }
            }
            Scaffold(
                modifier = if (alLado) Modifier.consumeWindowInsets(WindowInsets.safeDrawing.only(WindowInsetsSides.Start)) else Modifier,
                containerColor = Tema.colores.fondo,
                contentWindowInsets = WindowInsets.safeDrawing.only(WindowInsetsSides.Horizontal),
                snackbarHost = { SnackbarHost(avisos, if (enSeccion == null || alLado) Modifier.navigationBarsPadding() else Modifier) }, // Encima de los botones del teléfono, o de la barra de secciones
                bottomBar = {
                    if (enSeccion != null && !alLado) NavigationBar(containerColor = Tema.colores.papel) {
                        ConLetraContenida {
                            for (s in SECCIONES) NavigationBarItem(s === enSeccion, { mando.irASeccion(s.destino) }, { Icon(s.icono, null) }, label = { Cifra(s.nombre, MaterialTheme.typography.labelMedium) })
                        }
                    }
                },
            ) { margenes ->
                Box(Modifier.padding(margenes).consumeWindowInsets(margenes)) {
                    when {
                        e.hayQueActualizar -> Esperando("El programa del ordenador es más nuevo que esta app. Actualízala para ver los datos.", girando = false, mando = mando)
                        e.cartera == null -> Esperando(if (e.red.enCurso) "Descargando tus datos…" else "Aún no hay datos. Se publican al sincronizar en el ordenador.", girando = e.red.enCurso, mando = mando)
                        else -> Pantallas(navegador, mando, e, e.cartera)
                    }
                }
            }
        }
    }
}

/** Los nombres de las cuatro secciones tienen que caber: ahí la letra crece menos. TalkBack los lee igual. */
@Composable
private fun ConLetraContenida(contenido: @Composable () -> Unit) {
    val densidad = LocalDensity.current
    CompositionLocalProvider(LocalDensity provides Density(densidad.density, minOf(densidad.fontScale, 1.15f)), content = contenido)
}

@Composable
private fun Pantallas(navegador: NavHostController, mando: Mando, e: EstadoSesion.Abierta, cartera: Cartera) {
    NavHost(navegador, Destino.Inicio) {
        composable<Destino.Inicio> { PantallaInicio(e, cartera, mando) }
        composable<Destino.Facturas> { x -> PantallaFacturas(cartera, e.hoy, x.toRoute<Destino.Facturas>().vista?.let(VistaFacturas::valueOf), mando) }
        composable<Destino.Clientes> { PantallaClientes(cartera, e.hoy, mando) }
        composable<Destino.Presupuestos> { PantallaPresupuestos(cartera, e.hoy, mando) }
        composable<Destino.UnaFactura> { x -> PantallaFactura(cartera, x.toRoute<Destino.UnaFactura>().uid, e.hoy, e.esEjemplo, mando) }
        composable<Destino.UnCliente> { x -> PantallaCliente(cartera, x.toRoute<Destino.UnCliente>().uid, e.hoy, mando) }
        composable<Destino.UnPresupuesto> { x -> PantallaPresupuesto(cartera, x.toRoute<Destino.UnPresupuesto>().uid, e.hoy, mando) }
        composable<Destino.CobroParcial> { x -> PantallaCobroParcial(cartera, x.toRoute<Destino.CobroParcial>().factura, e.hoy, e.esEjemplo, mando) }
        composable<Destino.VerPdf> { x -> PantallaPdf(cartera, x.toRoute<Destino.VerPdf>().uid, mando) }
        composable<Destino.Estadisticas> { PantallaEstadisticas(cartera, e.hoy, mando) }
        composable<Destino.CobrosDelMovil> { PantallaCobrosDelMovil(cartera, e.hoy, mando) }
        composable<Destino.Ajustes> { PantallaAjustes(e, mando) }
        composable<Destino.Conectar> { PantallaConectar(mando.piezas, mando::volver) }
    }
}

/** Fija y a la vista: con dinero de por medio, nadie puede confundir estos datos con los suyos. */
@Composable
private fun BandaEjemplo(alTocar: () -> Unit) {
    Text(
        "Datos de ejemplo: nada de esto es real",
        Modifier.fillMaxWidth().background(Tema.colores.ojo.fondo).clickable(role = Role.Button, onClickLabel = "Conectar con tu ordenador", onClick = alTocar)
            .windowInsetsPadding(WindowInsets.safeDrawing.only(WindowInsetsSides.Top + WindowInsetsSides.Horizontal)).heightIn(min = 32.dp).padding(12.dp, 6.dp),
        color = Tema.colores.ojo.texto, style = MaterialTheme.typography.labelLarge, textAlign = TextAlign.Center,
    )
}

@Composable
private fun Esperando(texto: String?, girando: Boolean = true, mando: Mando? = null) {
    Column(Modifier.fillMaxSize().padding(32.dp), Arrangement.spacedBy(20.dp, Alignment.CenterVertically), Alignment.CenterHorizontally) {
        if (girando) CircularProgressIndicator()
        if (texto != null) Text(texto, textAlign = TextAlign.Center, color = Tema.colores.suave)
        if (!girando && mando != null) {
            BotonSecundario("Volver a mirar", { mando.ambito.launch { mando.sesion.sincronizar() } }, icono = Iconos.Actualizar)
            BorrarDatos(esEjemplo = false, mando.sesion.sinEnviar()) { mando.ambito.launch { mando.sesion.borrarEsteMovil() } }
        }
    }
}

/** La pregunta de la huella necesita saber sobre qué ventana aparece. */
@Composable
internal fun actividad(): FragmentActivity = LocalActivity.current as FragmentActivity

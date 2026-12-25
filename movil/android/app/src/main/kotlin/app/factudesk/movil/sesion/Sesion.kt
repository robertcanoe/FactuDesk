package app.factudesk.movil.sesion

import app.factudesk.movil.datos.Cartero
import app.factudesk.movil.datos.HayQueActualizarException
import app.factudesk.movil.datos.Libro
import app.factudesk.movil.datos.Viaje
import app.factudesk.movil.datos.almacen.Almacen
import app.factudesk.movil.datos.almacen.OrdenGuardada
import app.factudesk.movil.datos.cifrado.Claves
import app.factudesk.movil.datos.cifrado.CodigoConexion
import app.factudesk.movil.datos.cifrado.Credencial
import app.factudesk.movil.datos.cifrado.Uso
import app.factudesk.movil.datos.ejemplo.OrdenadorDeEjemplo
import app.factudesk.movil.datos.red.Buzon
import app.factudesk.movil.datos.red.BuzonHttp
import app.factudesk.movil.datos.red.Codigos
import app.factudesk.movil.datos.red.FalloBuzon
import app.factudesk.movil.dominio.Apunte
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.dominio.Documento
import app.factudesk.movil.dominio.Factura
import app.factudesk.movil.dominio.FacturaCitada
import app.factudesk.movil.dominio.Importe
import app.factudesk.movil.dominio.Orden
import app.factudesk.movil.dominio.Reloj
import app.factudesk.movil.pdf.ProveedorPdf
import app.factudesk.movil.seguridad.ClavePerdidaException
import app.factudesk.movil.seguridad.Cofre
import app.factudesk.movil.seguridad.CofreAveriadoException
import java.io.File
import java.io.IOException
import java.time.Duration
import java.time.Instant
import java.time.LocalDate
import java.util.UUID
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.async
import kotlinx.coroutines.cancelAndJoin
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json

/** Cómo va la conversación con el servidor. */
data class EstadoRed(val enCurso: Boolean = false, val ultimo: Viaje? = null)

sealed interface EstadoSesion {
    /** No hay ningún dato en el móvil. */
    data class SinConectar(val aviso: Aviso? = null) : EstadoSesion

    /** Hay datos, pero están cerrados. */
    data object Bloqueada : EstadoSesion

    /**
     * @property cartera Nula mientras no se ha terminado la primera descarga.
     * @property perdidos Cobros que se apuntaron con otro ordenador y que al cambiar no se han podido recuperar. Hay que decirlo hasta que se dé por enterado.
     */
    data class Abierta(val cartera: Cartera?, val red: EstadoRed, val esEjemplo: Boolean, val hoy: LocalDate, val hayQueActualizar: Boolean = false, val perdidos: Int = 0) : EstadoSesion
}

/** Lo que sigue pasando con la app cerrada. */
interface SegundoPlano {
    /** Hay algo que enviar: en cuanto haya conexión. */
    fun enviar()

    /** De vez en cuando, para tener datos recientes donde no haya cobertura. */
    fun cadaRato()

    fun parar()
}

/** Cómo ha acabado el intento de conectar con el ordenador. */
enum class Conexion(val mensaje: String?) {
    HECHA(null),
    CODIGO_GASTADO("Este código ya no vale: dura diez minutos y sirve para un solo móvil. Pide otro en el ordenador."),
    DEMASIADOS("Ya hay cinco móviles conectados. Desconecta alguno en el ordenador."),
    SIN_CONEXION("No se ha podido conectar. Comprueba que el móvil tiene internet."),
    MAS_TARDE("El servidor no contesta bien. Inténtalo dentro de un rato."),
    LIMITE_DIARIO("El servidor ha llegado a su límite gratuito de hoy. Vuelve a intentarlo mañana, con otro código."),
    SIN_ESPACIO("El teléfono no tiene espacio libre. Haz sitio y pide otro código en el ordenador."),
}

/**
 * Lo que la app sabe hacer, sin saber cómo se dibuja. Guarda en el teléfono solo cosas cerradas, y abre los datos en memoria mientras está desbloqueada.
 * @param datos Protege la clave de los datos: exige haberse identificado.
 * @param conexion Protege la credencial del servidor: se puede usar con la app cerrada, para enviar cobros.
 */
class Sesion(
    carpeta: File,
    private val ajustes: Ajustes,
    private val datos: Cofre,
    private val conexion: Cofre,
    private val ambito: CoroutineScope,
    private val fondo: CoroutineDispatcher,
    private val relojReal: Reloj = Reloj.SISTEMA,
    private val nombreDelMovil: String = "Mi móvil",
    private val nuevoBuzon: (String, Credencial) -> Buzon = ::BuzonHttp,
    private val esperaEjemplo: Duration = Duration.ofSeconds(4),
    private val transcurrido: () -> Duration,
    private val segundoPlano: SegundoPlano,
) {
    @Serializable
    private data class Enlace(val servidor: String, val id: String, val secreto: String)

    private val real = Almacen(File(carpeta, "datos"))
    private val ejemplo = File(carpeta, "ejemplo")
    private val movilEjemplo = Almacen(File(ejemplo, "movil"))
    private val cartero = Cartero(real, relojReal)
    private val turno = Mutex()
    private val publicando = Mutex()

    /** Lo que solo existe mientras está abierta. */
    private class Abierto(val libro: Libro, val buzon: Buzon, val cartero: Cartero, val reloj: Reloj, val esEjemplo: Boolean)

    @Volatile
    private var abierto: Abierto? = null
    private var pdf: Job? = null

    /** La credencial del último intento de conectar. Si se cortó, el servidor puede haberla registrado ya: con el mismo código solo vale repetir esa. */
    private var intento: Pair<String, Credencial>? = null
    private val estadoInterno = MutableStateFlow(inicial())
    val estado: StateFlow<EstadoSesion> = estadoInterno.asStateFlow()

    val reloj: Reloj get() = abierto?.reloj ?: relojReal

    private val estrenos = MutableStateFlow(0)

    /** Cambia al estrenar datos, no al desbloquear: sirve para empezar por Inicio o para volver a donde se estaba. */
    val estreno: StateFlow<Int> = estrenos.asStateFlow()

    private fun inicial(): EstadoSesion = when {
        real.leer(CLAVE) != null && conectado() && ajustes.aviso == null -> EstadoSesion.Bloqueada
        ejemplo.isDirectory -> EstadoSesion.Bloqueada
        else -> EstadoSesion.SinConectar(ajustes.aviso)
    }

    /** Los datos de ejemplo no son de nadie: no hace falta identificarse para verlos. */
    val pideIdentificarse get() = !ejemplo.isDirectory

    /**
     * Lo que se empieza se termina. La pantalla que lo pidió puede desaparecer por el camino, y precisamente por eso: al conectar, la de conectar se
     * quita. Si el trabajo fuera suyo, se cortaría a mitad.
     */
    private suspend fun <T> sinCortes(hacer: suspend () -> T): T = ambito.async { hacer() }.await()

    // ── Abrir y cerrar ──────────────────────────────────────────────────────

    suspend fun empezarEjemplo() = sinCortes {
        abrirEjemplo()
        ponerAlDia()
    }

    /**
     * Justo después de identificarse.
     * @throws app.factudesk.movil.seguridad.HayQueIdentificarseException si a Android no le basta con cómo se ha identificado.
     * @throws CofreAveriadoException si el almacén de claves del teléfono falla. Los datos siguen ahí.
     */
    suspend fun abrir() = sinCortes {
        if (!pideIdentificarse) return@sinCortes empezarEjemplo()
        val abiertoAhora = withContext(fondo) {
            try {
                terminarTraspaso()
                val e = enlace() ?: return@withContext null
                Abierto(libro()!!, nuevoBuzon(e.servidor, Credencial(e.id, e.secreto)), cartero, relojReal, esEjemplo = false)
            } catch (_: ClavePerdidaException) {
                alPerderLaClave()
                null
            }
        }
        if (abiertoAhora == null) return@sinCortes cerrarDelTodo()
        abierto = abiertoAhora
        publicar(EstadoRed(enCurso = true))
        ponerAlDia()
    }

    /**
     * Los datos ya no se pueden abrir, y lo apuntado tampoco. Pero va cerrado para el ordenador desde el principio, y la conexión sigue valiendo: se entrega
     * ahora o, si no se puede, en cuanto haya red. Hasta entonces se queda solo eso.
     */
    private suspend fun alPerderLaClave() {
        if (entregarCerrado()) {
            ajustes.aviso = Aviso(Aviso.Motivo.CLAVE_PERDIDA_ENVIANDO, real.sinEnviar())
            real.borrar(CLAVE)
            olvidarAnterior()
            real.borrarDescargado()
            datos.destruir()
            ProveedorPdf.olvidar()
        } else {
            ajustes.aviso = Aviso(Aviso.Motivo.CLAVE_PERDIDA, real.sinEnviar())
            borrarReal()
        }
    }

    /** Lleva lo apuntado sin poder leerlo. Devuelve si aún queda algo que se pueda entregar más tarde. */
    private suspend fun entregarCerrado(): Boolean {
        val e = try {
            enlace()
        } catch (_: ClavePerdidaException) {
            null
        }
        if (e == null || real.cuantas(OrdenGuardada.Estado.PENDIENTE) == 0) return false
        val viaje = cartero.entregar(nuevoBuzon(e.servidor, Credencial(e.id, e.secreto)))
        return viaje.hayQueRepetirlo && real.cuantas(OrdenGuardada.Estado.PENDIENTE) > 0
    }

    /** Android destruyó la clave de los datos con algo sin enviar: queda la conexión, y solo para eso. */
    private fun soloQuedaEntregar() = conectado() && real.leer(CLAVE) == null

    /** Olvida las claves y los datos abiertos. Lo del disco sigue cerrado, como siempre. */
    fun bloquear(): Unit = synchronized(estadoInterno) {
        if (abierto?.esEjemplo == true || (abierto == null && estadoInterno.value !is EstadoSesion.Abierta)) return
        abierto = null
        estadoInterno.value = EstadoSesion.Bloqueada
    }

    private suspend fun abrirEjemplo() = withContext(fondo) {
        val reloj = OrdenadorDeEjemplo.reloj(transcurrido)
        if (ejemplo.mkdirs()) estrenos.value++
        abierto = Abierto(
            Libro(movilEjemplo, OrdenadorDeEjemplo.claves(), MOVIL_EJEMPLO, reloj), OrdenadorDeEjemplo(Almacen(File(ejemplo, "servidor")), MOVIL_EJEMPLO, reloj, esperaEjemplo),
            Cartero(movilEjemplo, reloj), reloj, esEjemplo = true,
        )
    }

    // ── Conectar ────────────────────────────────────────────────────────────

    /**
     * Conecta este móvil con el ordenador. Hay que acabar de identificarse: la clave se guarda protegida desde el primer momento.
     * @throws app.factudesk.movil.seguridad.HayQueIdentificarseException si a Android no le basta con cómo se ha identificado. No se ha gastado el código.
     * @throws CofreAveriadoException si el almacén de claves del teléfono falla. Tampoco se ha gastado.
     */
    suspend fun conectar(codigo: CodigoConexion): Conexion = sinCortes {
        try {
            // De uno en uno: un viaje a medias con la conexión anterior podría creer que han echado al móvil, y borrar la nueva
            turno.withLock { registrar(codigo) }
        } catch (_: IOException) {
            Conexion.SIN_ESPACIO
        }
    }

    private suspend fun registrar(codigo: CodigoConexion): Conexion {
        val credencial = intento?.takeIf { it.first == codigo.codigo }?.second ?: Credencial.nueva().also { intento = codigo.codigo to it }
        val claves = Claves(codigo.clave)
        // Antes de hablar con nadie: la clave del teléfono solo se puede usar unos segundos después de identificarse
        val (anterior, clave, enlace) = withContext(fondo) {
            Triple(anterior(), datos.cerrar(codigo.clave), conexion.cerrar(Json.encodeToString(Enlace(codigo.servidor, credencial.id, credencial.secreto)).encodeToByteArray()))
        }
        try {
            BuzonHttp.registrar(codigo, credencial, claves.cerrar(Uso.NOMBRES, Claves.deNombre(credencial.id), nombreDelMovil.encodeToByteArray()))
        } catch (e: FalloBuzon.Rechazo) {
            return if (e.codigo == Codigos.DEMASIADOS_MOVILES) Conexion.DEMASIADOS else Conexion.CODIGO_GASTADO
        } catch (_: FalloBuzon.SinConexion) {
            return Conexion.SIN_CONEXION
        } catch (_: FalloBuzon.LimiteDiario) {
            return Conexion.LIMITE_DIARIO
        } catch (_: FalloBuzon) {
            return Conexion.MAS_TARDE
        }
        withContext(fondo) {
            ejemplo.deleteRecursively()
            pdf?.cancelAndJoin()
            if (soloQuedaEntregar()) { // No se puede pasar a la conexión nueva: sale con la que tenía
                entregarCerrado()
                real.borrarLoYaEntregado()
            }
            // Mientras se pasan los cobros a la clave nueva, la anterior sigue guardada. Si se corta, se termina al abrir la app o al volver a conectar
            if (anterior != null) for (n in listOf(ENLACE, CLAVE)) real.guardar(n + ANTERIOR, real.leer(n)!!)
            real.guardar(CLAVE, clave)
            real.guardar(ENLACE, enlace)
            real.borrarDescargado() // Es del ordenador anterior
            val libro = Libro(real, claves, credencial.id, relojReal)
            ajustes.perdidos += libro.heredar(anterior)
            olvidarAnterior()
            ajustes.aviso = null
            intento = null
            estrenos.value++
            abierto = Abierto(libro, nuevoBuzon(codigo.servidor, credencial), cartero, relojReal, esEjemplo = false)
        }
        segundoPlano.cadaRato()
        publicar(EstadoRed(enCurso = true))
        ambito.launch { ponerAlDia() } // Ya está conectado: la primera descarga se ve en la pantalla siguiente
        return Conexion.HECHA
    }

    /** Lo que se apuntó cuando había otro ordenador, si aún se puede abrir. */
    private fun anterior(): Libro? = try {
        terminarTraspaso()
        libro()
    } catch (_: ClavePerdidaException) {
        null
    }

    /** Si el teléfono se apagó mientras se pasaban los cobros de un ordenador a otro, quedan algunos con la clave de antes. */
    private fun terminarTraspaso() {
        val viejo = libro(ANTERIOR) ?: return
        // Si la conexión es todavía la de antes, no se llegó a cambiar: se deja todo como estaba
        if (enlace()?.id == enlace(ANTERIOR)?.id) real.guardar(CLAVE, real.leer(CLAVE + ANTERIOR)!!) else libro()?.let { ajustes.perdidos += it.heredar(viejo) }
        olvidarAnterior()
    }

    private fun olvidarAnterior() = listOf(CLAVE, ENLACE).forEach { real.borrar(it + ANTERIOR) }

    private fun libro(cual: String = ""): Libro? = enlace(cual)?.let { e -> real.leer(CLAVE + cual)?.let { Libro(real, Claves(datos.abrir(it)), e.id, relojReal) } }

    private fun enlace(cual: String = ""): Enlace? = real.leer(ENLACE + cual)?.let { Json.decodeFromString<Enlace>(conexion.abrir(it).decodeToString()) }

    /** Ya sabe que esos cobros no se han podido recuperar. */
    suspend fun enterado() {
        ajustes.perdidos = 0
        refrescar()
    }

    /** Lo que se ha apuntado aquí y no ha llegado a salir. Se sabe también con los datos cerrados. */
    fun sinEnviar(): Int = real.cuantas(OrdenGuardada.Estado.PENDIENTE)

    /** Lo que es de los datos de verdad y espera a que se vuelva con ellos, porque ahora se ven los de prueba. */
    fun apartados(): Int = real.cuantas(OrdenGuardada.Estado.APARTADA)

    /** Borra los datos de este móvil y, después, lo desconecta. Primero lo que importa: despedirse puede tardar, o no poder ser. */
    suspend fun borrarEsteMovil() = sinCortes {
        val a = abierto
        abierto = null
        val buzon = withContext(fondo) {
            val b = try {
                a?.buzon ?: enlace()?.let { nuevoBuzon(it.servidor, Credencial(it.id, it.secreto)) }
            } catch (_: ClavePerdidaException) {
                null
            } catch (_: CofreAveriadoException) {
                null
            }
            pdf?.cancelAndJoin() // Si no, volvería a crear archivos
            if (a?.esEjemplo == true) ejemplo.deleteRecursively() else borrarReal()
            b
        }
        if (a?.esEjemplo != true) {
            ajustes.aviso = null
            ajustes.perdidos = 0
        }
        cerrarDelTodo()
        ambito.launch(fondo) {
            try {
                buzon?.despedirse()
            } catch (_: FalloBuzon) {
                // El ordenador lo seguirá viendo en su lista hasta que lo desconecte él
            }
            if (a?.esEjemplo != true) turno.withLock { if (!conectado()) real.borrarTodo() } // Un viaje que estuviera a medias puede haber dejado algo
        }
    }

    private fun conectado() = real.leer(ENLACE) != null

    private fun borrarReal() {
        real.borrarTodo()
        datos.destruir()
        conexion.destruir()
        ProveedorPdf.olvidar()
    }

    private fun cerrarDelTodo() {
        abierto = null
        segundoPlano.parar()
        if (soloQuedaEntregar()) segundoPlano.enviar()
        estadoInterno.value = EstadoSesion.SinConectar(ajustes.aviso)
    }

    // ── Al día ──────────────────────────────────────────────────────────────

    /** Envía lo apuntado, baja lo nuevo y lo enseña. */
    suspend fun sincronizar() = sinCortes { ponerAlDia() }

    /** Lo mismo, cuando no lo pide nadie. Si el servidor ha dicho que por hoy no puede más, no se le insiste. */
    suspend fun sincronizarSola() {
        val limite = (estado.value as? EstadoSesion.Abierta)?.red?.ultimo as? Viaje.LimiteDiario
        if (limite == null || relojReal.ahora() >= limite.vuelve) sincronizar()
    }

    private suspend fun ponerAlDia() {
        val a = abierto ?: return
        turno.withLock {
            if (abierto !== a) return // Mientras esperaba se ha bloqueado, o se ha conectado con otro ordenador
            publicar(EstadoRed(enCurso = true, (estado.value as? EstadoSesion.Abierta)?.red?.ultimo))
            val viaje = withContext(fondo) { a.cartero.viajar(a.buzon) }
            if (alVolver(viaje) && abierto === a) publicar(EstadoRed(ultimo = viaje))
        }
        if (!a.esEjemplo) pdf = ambito.launch(fondo) { traerPdf(a) }
        // El ordenador imitado tarda un momento, como el de verdad, y nadie va a avisar de que ha terminado
        if (a.esEjemplo && (estado.value as? EstadoSesion.Abierta)?.cartera?.porLlegar?.let { it > 0 } == true) ambito.launch {
            delay(esperaEjemplo.toMillis() + 200)
            ponerAlDia()
        }
    }

    /** Con la app cerrada: solo mueve sobres cerrados. Devuelve si hay que volver a intentarlo. */
    suspend fun enviarEnSegundoPlano(): Boolean = withContext(fondo) {
        turno.withLock {
            val e = try {
                if (soloQuedaEntregar()) return@withContext entregarCerrado().also { queda -> if (!queda) terminarEntrega() }
                enlace()
            } catch (_: ClavePerdidaException) { // Se dirá al abrir la app
                null
            } catch (_: CofreAveriadoException) {
                return@withContext true
            } ?: return@withContext false
            val viaje = cartero.viajar(nuevoBuzon(e.servidor, Credencial(e.id, e.secreto)))
            if (alVolver(viaje) && abierto != null) refrescar()
            viaje.hayQueRepetirlo
        }
    }

    /** Lo que se apuntó con una clave que ya no existe ha salido, o ya no puede salir. No queda nada que guardar. */
    private fun terminarEntrega() {
        ajustes.aviso = Aviso(Aviso.Motivo.CLAVE_PERDIDA, real.sinEnviar())
        borrarReal()
        synchronized(estadoInterno) { if (estadoInterno.value is EstadoSesion.SinConectar) estadoInterno.value = EstadoSesion.SinConectar(ajustes.aviso) }
    }

    /** Falso si se ha quedado sin datos. */
    private fun alVolver(viaje: Viaje): Boolean {
        if (!conectado() && (viaje is Viaje.Desconectado || viaje == Viaje.OtroOrdenador)) return false // Entretanto se han borrado desde aquí
        when (viaje) {
            is Viaje.Desconectado -> {
                if (viaje.sinEnviar == 0) borrarReal() // Si queda algo, hace falta la clave para poder enviarlo al volver a conectar
                ajustes.aviso = Aviso(Aviso.Motivo.DESCONECTADO, viaje.sinEnviar)
            }
            Viaje.OtroOrdenador -> ajustes.aviso = Aviso(Aviso.Motivo.OTRO_ORDENADOR)
            else -> return true
        }
        ProveedorPdf.olvidar()
        cerrarDelTodo()
        return false
    }

    private suspend fun traerPdf(a: Abierto) {
        try {
            a.libro.guardarPdf(a.buzon)
        } catch (_: FalloBuzon) {
            // Se pedirán al abrirlos
        } catch (_: IOException) {
            // Lo mismo
        }
    }

    /** Una a una: si no, unos datos leídos antes podrían tapar a otros leídos después. */
    private suspend fun publicar(red: EstadoRed) = publicando.withLock {
        val a = abierto ?: return@withLock
        val (cartera, viejo) = withContext(fondo) {
            try {
                a.libro.abrir() to false
            } catch (_: HayQueActualizarException) {
                null to true
            }
        }
        val nuevo = EstadoSesion.Abierta(cartera, red, a.esEjemplo, a.reloj.hoy(), viejo, if (a.esEjemplo) 0 else ajustes.perdidos)
        synchronized(estadoInterno) { if (abierto === a) estadoInterno.value = nuevo } // Si se acaba de bloquear, que no se vuelva a abrir
    }

    private suspend fun refrescar() = publicar((estado.value as? EstadoSesion.Abierta)?.red ?: EstadoRed())

    // ── Cobros ──────────────────────────────────────────────────────────────

    /**
     * Queda guardado antes de volver, y se envía en cuanto se pueda. Devuelve su identificador, para poder deshacerlo.
     * @throws IOException si el teléfono no tiene sitio. En ese caso no se ha apuntado nada.
     */
    suspend fun cobrar(factura: Factura, importe: Importe, fecha: LocalDate, formaPago: Long?, nota: String?): String {
        val uid = UUID.randomUUID().toString()
        apuntar { Orden.Cobrar(uid, it, factura.citada(), importe, fecha, formaPago, nota?.trim()?.ifEmpty { null }) }
        return uid
    }

    suspend fun deshacer(cobro: String, factura: FacturaCitada) = apuntar { Orden.Deshacer(UUID.randomUUID().toString(), it, cobro, factura) }

    /**
     * A cada pregunta, una respuesta: su identificador sale de ella. Si no, tocar dos veces contestaría también a la siguiente, que no ha visto nadie, y
     * podría apuntar un cobro repetido.
     */
    suspend fun responder(duda: Apunte, apuntarlo: Boolean) = apuntar { Orden.Responder(unoSolo(duda.uid, duda.pregunta), it, duda.uid, apuntarlo, duda.pregunta) }

    /**
     * El cobro era de una factura que se ha sustituido: se apunta en la nueva y se quita de aquella. En ese orden, y siempre con el mismo identificador:
     * si se corta en medio, o se toca dos veces, no se pierde ni se apunta otro. Entero: si es más de lo que se debe, el ordenador lo pregunta.
     */
    suspend fun pasarA(nueva: Factura, duda: Apunte) = sinCortes {
        val cobro = duda.orden
        apuntar { Orden.Cobrar(unoSolo(cobro.uid, nueva.uid), it, nueva.citada(), cobro.importe, cobro.fecha, cobro.formaPago, cobro.nota) }
        responder(duda, apuntarlo = false)
    }

    /** El mismo identificador para lo mismo, por muchas veces que se pida. */
    private fun unoSolo(vararg de: Any?) = UUID.nameUUIDFromBytes(de.joinToString("|").encodeToByteArray()).toString()

    private suspend fun apuntar(orden: (Instant) -> Orden) = sinCortes {
        val a = abierto ?: throw IOException("Está bloqueada") // Callárselo sería dar por apuntado lo que no lo está
        withContext(fondo) { a.libro.apuntar(orden(a.reloj.ahora())) }
        refrescar()
        if (!a.esEjemplo) segundoPlano.enviar() // Aunque se cierre la app ahora mismo
        ambito.launch { ponerAlDia() }
    }

    // ── PDF ─────────────────────────────────────────────────────────────────

    /** El original, o por qué no se puede ver. */
    suspend fun pdf(documento: Documento): Result<ByteArray> = withContext(fondo) {
        val a = abierto ?: return@withContext Result.failure(IOException("Está bloqueada"))
        try {
            Result.success(a.libro.pdf(documento, a.buzon))
        } catch (e: FalloBuzon) {
            Result.failure(e)
        } catch (e: IOException) {
            Result.failure(e)
        }
    }

    private companion object {
        const val CLAVE = "clave"
        const val ENLACE = "conexion"
        const val ANTERIOR = ".anterior"
        const val MOVIL_EJEMPLO = "movil-de-ejemplo"
    }
}

fun Factura.citada() = FacturaCitada(uid, numero, fecha)

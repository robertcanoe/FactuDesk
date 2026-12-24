package app.factudesk.movil.datos.ejemplo

import app.factudesk.movil.datos.almacen.Almacen
import app.factudesk.movil.datos.almacen.OrdenGuardada
import app.factudesk.movil.datos.cifrado.Claves
import app.factudesk.movil.datos.cifrado.Uso
import app.factudesk.movil.datos.cifrado.sha256
import app.factudesk.movil.datos.contrato.Empaquetado
import app.factudesk.movil.datos.contrato.Operacion
import app.factudesk.movil.datos.contrato.PaqueteCobrosMovil
import app.factudesk.movil.datos.contrato.PaqueteFacturas
import app.factudesk.movil.datos.contrato.PaqueteResumen
import app.factudesk.movil.datos.contrato.ReferenciaPaquete
import app.factudesk.movil.datos.red.Buzon
import app.factudesk.movil.datos.red.Codigos
import app.factudesk.movil.datos.red.Descarga
import app.factudesk.movil.datos.red.FalloBuzon
import app.factudesk.movil.datos.red.PaqueteEnBuzon
import app.factudesk.movil.dominio.ClaseCobro
import app.factudesk.movil.dominio.Reloj
import app.factudesk.movil.dominio.Respuesta.Estado
import app.factudesk.movil.dominio.Respuesta.Motivo
import java.time.Duration
import java.time.Instant
import java.time.LocalDate
import java.time.LocalTime
import java.util.UUID
import java.util.zip.ZipInputStream
import kotlin.math.abs
import kotlin.math.max
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.serialization.KSerializer

/**
 * Un ordenador y un servidor imitados, dentro del teléfono, para usar la app sin tener nada montado. Los datos los hizo FactuDesk 1.0 y los empaquetó el
 * Enlace, con el mismo cifrado: la app los lee por el mismo camino que los de verdad. Contesta a los cobros con las reglas del Enlace, y recuerda lo que
 * se apunta aunque se cierre la app.
 */
class OrdenadorDeEjemplo(private val servidor: Almacen, private val dispositivo: String, private val reloj: Reloj, private val tarda: Duration = Duration.ofSeconds(4)) : Buzon {
    private val claves = Claves(CLAVE)
    private val turno = Mutex()

    init {
        if (servidor.versiones(RESUMEN).isEmpty()) recorrer("paquetes/") { nombre, sobre -> servidor.guardarPaquete(nombre.substringBeforeLast('.'), nombre.substringAfterLast('.').toInt(), sobre) }
    }

    override suspend fun paquetes(): List<PaqueteEnBuzon> = turno.withLock {
        trabajar()
        val resumen = servidor.versiones(RESUMEN).first()
        leer(RESUMEN, resumen, PaqueteResumen.serializer()).paquetes.map { (nombre, r) -> PaqueteEnBuzon(nombre, r.version, r.suma) } + PaqueteEnBuzon(RESUMEN, resumen, servidor.paquete(RESUMEN, resumen)!!.sha256())
    }

    override suspend fun paquete(nombre: String): Descarga = turno.withLock { servidor.versiones(nombre).first().let { Descarga(it, servidor.paquete(nombre, it)!!) } }

    override suspend fun documento(id: String): ByteArray {
        recorrer("documentos/") { nombre, sobre -> if (nombre == id) return sobre }
        throw FalloBuzon.Rechazo(Codigos.NO_EXISTE, "No existe")
    }

    override suspend fun dejarOrden(uid: String, sobre: ByteArray) = turno.withLock { servidor.anadirOrden(uid, sobre, reloj.ahora()) }

    override suspend fun despedirse() = servidor.borrarTodo()

    /** Una pasada del ordenador: recoge lo que lleve un momento esperando, lo apunta y publica cómo queda. */
    private fun trabajar() {
        val nuevas = servidor.ordenes().filter { it.estado == OrdenGuardada.Estado.PENDIENTE && Duration.between(it.desde, reloj.ahora()).abs() >= tarda }
        if (nuevas.isEmpty()) return
        val version = servidor.versiones(RESUMEN).first()
        val pasada = Pasada(leer(RESUMEN, version, PaqueteResumen.serializer()))
        for (o in nuevas) {
            pasada.atender(abrir(o))
            servidor.cambiarOrden(o, OrdenGuardada.Estado.ENVIADA, reloj.ahora())
        }
        pasada.publicar(version + 1)
    }

    private fun abrir(o: OrdenGuardada) = Empaquetado.abrir(Operacion.serializer(), claves.abrir(Uso.OPERACIONES, Claves.deOperacion(o.uid, dispositivo), o.sobre))

    private fun <T> leer(nombre: String, version: Int, s: KSerializer<T>): T = Empaquetado.abrir(s, claves.abrir(Uso.PAQUETES, Claves.dePaquete(nombre, version), servidor.paquete(nombre, version)!!))

    private inner class Pasada(private var resumen: PaqueteResumen) {
        private val ahora = reloj.ahora()
        private val hoy = reloj.hoy()
        private val facturas = resumen.paquetes.filterKeys { it.startsWith("facturas-") }.mapValues { (nombre, r) -> leer(nombre, r.version, PaqueteFacturas.serializer()) }.toMutableMap()
        private val respuestas = leer(COBROS, resumen.paquetes.getValue(COBROS).version, PaqueteCobrosMovil.serializer()).operaciones.associateBy { it.uid }.toMutableMap()

        fun atender(o: Operacion) {
            if (o.uid in respuestas) return
            when (o.tipo) {
                Operacion.Tipo.COBRO -> responder(o.uid, cobrar(o, null))
                Operacion.Tipo.ANULAR_COBRO -> {
                    responder(o.uid, null)
                    deshacer(o)
                    respuestas[o.sobre]?.let { responder(it.uid, Motivo.RETIRADA, Estado.DESCARTADA) }
                }
                Operacion.Tipo.RESOLVER -> {
                    responder(o.uid, null)
                    val duda = respuestas[o.sobre]?.takeIf { it.estado == Estado.POR_REVISAR } ?: return
                    if (o.decision == Operacion.Decision.DESCARTAR) return responder(duda.uid, Motivo.RETIRADA, Estado.DESCARTADA)
                    responder(duda.uid, cobrar(abrir(servidor.ordenes().first { it.uid == duda.uid }), duda.motivo))
                }
            }
        }

        private fun responder(uid: String, motivo: Motivo?, estado: Estado = if (motivo == null) Estado.APLICADA else Estado.POR_REVISAR) {
            respuestas[uid] = PaqueteCobrosMovil.Resuelta(uid, estado, ahora, motivo)
        }

        /** Las reglas del Enlace, por el mismo orden (movil/docs/ARQUITECTURA.md §4). Devuelve la duda, o nulo si lo ha apuntado. */
        private fun cobrar(o: Operacion, aceptada: Motivo?): Motivo? {
            var f = buscar(o) ?: return Motivo.FACTURA_NO_COBRABLE
            if (f.numero == LA_QUE_YA_ESTABA_COBRADA && f.cobros.isEmpty()) f = anadir(f, PaqueteFacturas.CobroPublicado(UUID.randomUUID().toString(), ClaseCobro.COBRO, hoy, f.aPagar, "Transferencia", null, false, null, false))
            val (importe, fecha) = o.importe!! to o.fecha!!
            // Si ya constaba cobrada del todo, lo que se preguntó fue precisamente si era el mismo cobro
            val yaSeSabe = aceptada == Motivo.POSIBLE_REPETIDO || (f.aPagar <= f.cobrado && aceptada == Motivo.SUPERA_LO_PENDIENTE)
            when {
                f.estado == PaqueteFacturas.Estado.ANULADA -> return Motivo.FACTURA_NO_COBRABLE
                fecha > hoy -> return Motivo.FECHA_FUTURA
                importe > max(f.aPagar - f.cobrado, 0) && aceptada != Motivo.SUPERA_LO_PENDIENTE -> return Motivo.SUPERA_LO_PENDIENTE
                !yaSeSabe && f.cobros.any { !it.anulado && !it.delMovil && it.importe == importe && abs(it.fecha.toEpochDay() - fecha.toEpochDay()) <= 3 } -> return Motivo.POSIBLE_REPETIDO
            }
            anadir(f, PaqueteFacturas.CobroPublicado(o.uid, ClaseCobro.COBRO, fecha, importe, resumen.formasPago.firstOrNull { it.id == o.formaPago }?.nombre, o.nota, false, null, true))
            return null
        }

        private fun buscar(o: Operacion) = facturas["facturas-${o.fechaFactura!!.year}"]?.facturas?.firstOrNull { it.uid == o.factura && it.numero == o.numero }

        private fun anadir(f: PaqueteFacturas.Publicada, c: PaqueteFacturas.CobroPublicado) = cambiar(f, f.copy(cobrado = f.cobrado + c.importe, cobros = f.cobros + c), c.importe, c.fecha)

        private fun deshacer(o: Operacion) {
            val f = buscar(o) ?: return
            val c = f.cobros.firstOrNull { it.uid == o.sobre && it.delMovil && !it.anulado } ?: return
            cambiar(f, f.copy(cobrado = f.cobrado - c.importe, cobros = f.cobros.map { if (it === c) it.copy(anulado = true, motivoAnulacion = "Deshecho desde el móvil") else it }), -c.importe, c.fecha)
        }

        private fun cambiar(antes: PaqueteFacturas.Publicada, despues: PaqueteFacturas.Publicada, importe: Long, fecha: LocalDate): PaqueteFacturas.Publicada {
            val paquete = facturas.getValue("facturas-${antes.fecha.year}")
            facturas["facturas-${antes.fecha.year}"] = paquete.copy(facturas = paquete.facturas.map { if (it === antes) despues else it })
            resumen = resumen.copy(anios = resumen.anios.map { a -> if (a.anio == fecha.year) a.copy(cobrado = a.cobrado.mapIndexed { i, c -> if (i == fecha.monthValue - 1) c + importe else c }) else a })
            return despues
        }

        fun publicar(version: Int) {
            val referencias = resumen.paquetes.toMutableMap()
            fun <T> publicar(nombre: String, s: KSerializer<T>, dato: T, v: Int = referencias.getValue(nombre).version + 1) {
                val sobre = claves.cerrar(Uso.PAQUETES, Claves.dePaquete(nombre, v), Empaquetado.cerrar(s, dato))
                servidor.guardarPaquete(nombre, v, sobre)
                referencias[nombre] = ReferenciaPaquete(v, sobre.sha256())
            }
            facturas.forEach { (nombre, p) -> publicar(nombre, PaqueteFacturas.serializer(), p) }
            publicar(COBROS, PaqueteCobrosMovil.serializer(), PaqueteCobrosMovil(1, respuestas.values.toList()))
            val deben = facturas.values.flatMap { it.facturas }.filter { it.estado == PaqueteFacturas.Estado.EMITIDA && it.aPagar > it.cobrado }
            val pendiente = PaqueteResumen.Pendiente(deben.sumOf { it.aPagar - it.cobrado }, deben.size)
            publicar(RESUMEN, PaqueteResumen.serializer(), resumen.copy(generadoEn = ahora, pendiente = pendiente, paquetes = referencias.toMap()), version)
            servidor.conservar(RESUMEN, referencias.mapValues { it.value.version })
        }
    }

    companion object {
        /** El día en el que están hechos los datos de ejemplo. La app se comporta como si fuera hoy. */
        val DIA: LocalDate = LocalDate.of(2027, 6, 15)

        /** Para que se vea qué pasa cuando el ordenador tiene dudas: al cobrar esta desde el móvil resulta que allí ya constaba cobrada. */
        const val LA_QUE_YA_ESTABA_COBRADA = "F-2027-0016"
        private const val RESUMEN = "resumen"
        private const val COBROS = "cobros-movil"

        /** Pública: estos datos no son de nadie. */
        internal val CLAVE: ByteArray by lazy {
            recorrer("") { nombre, contenido -> if (nombre == "clave") return@lazy contenido }
            error("Faltan los datos de ejemplo")
        }

        /** Las siete de la tarde de ese día, y desde ahí el tiempo pasa de verdad. */
        fun reloj(transcurrido: () -> Duration): Reloj = object : Reloj {
            private val inicio: Instant = DIA.atTime(LocalTime.of(19, 0)).atZone(Reloj.MADRID).toInstant()

            override fun ahora(): Instant = inicio + minOf(transcurrido(), Duration.ofHours(4))
        }

        fun claves() = Claves(CLAVE)

        private inline fun recorrer(carpeta: String, hacer: (String, ByteArray) -> Unit) {
            ZipInputStream(OrdenadorDeEjemplo::class.java.getResourceAsStream("/ejemplo.zip")!!.buffered()).use { zip ->
                while (true) {
                    val nombre = zip.nextEntry?.name ?: break
                    if (nombre.startsWith(carpeta)) hacer(nombre.removePrefix(carpeta), zip.readBytes())
                }
            }
        }
    }
}

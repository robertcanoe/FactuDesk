package app.factudesk.movil.datos

import app.factudesk.movil.datos.almacen.Almacen
import app.factudesk.movil.datos.almacen.OrdenGuardada
import app.factudesk.movil.datos.almacen.PaqueteGuardado
import app.factudesk.movil.datos.almacen.Vigente
import app.factudesk.movil.datos.cifrado.Claves
import app.factudesk.movil.datos.cifrado.Uso
import app.factudesk.movil.datos.cifrado.sha256
import app.factudesk.movil.datos.contrato.Empaquetado
import app.factudesk.movil.datos.contrato.FORMATO
import app.factudesk.movil.datos.contrato.Operacion
import app.factudesk.movil.datos.contrato.PaqueteClientes
import app.factudesk.movil.datos.contrato.PaqueteCobrosMovil
import app.factudesk.movil.datos.contrato.PaqueteFacturas
import app.factudesk.movil.datos.contrato.PaquetePresupuestos
import app.factudesk.movil.datos.contrato.PaqueteResumen
import app.factudesk.movil.datos.contrato.componer
import app.factudesk.movil.datos.red.Buzon
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.dominio.Documento
import app.factudesk.movil.dominio.Foto
import app.factudesk.movil.dominio.Orden
import app.factudesk.movil.dominio.Reloj
import app.factudesk.movil.dominio.Respuesta
import java.io.IOException
import java.security.GeneralSecurityException
import java.time.Duration
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import kotlinx.serialization.KSerializer
import kotlinx.serialization.SerializationException

/** El Enlace es más nuevo que la app y ha cambiado el formato de los datos. */
class HayQueActualizarException : Exception("Los datos son de una versión más nueva: actualiza la app")

/** Los datos, abiertos. Solo existe mientras la app está desbloqueada, y nada de lo que devuelve se escribe en el disco sin cifrar. */
class Libro(private val almacen: Almacen, private val claves: Claves, private val dispositivo: String, private val reloj: Reloj) {
    /** La foto que se está viendo. [suma] es la de su resumen: un servidor recreado puede repetir el número de versión. */
    private class Vista(val version: Int, val suma: String, val foto: Foto)

    private var vista: Vista? = null

    /**
     * La foto más nueva que esté completa, con lo apuntado en este móvil encima. Si se ha cortado una descarga, sigue valiendo la anterior.
     * Nulo si aún no se ha descargado ninguna.
     */
    @Synchronized
    fun abrir(): Cartera? {
        for (r in almacen.paquetes(RESUMEN)) {
            if (r.suma == vista?.suma) continue
            val resumen = abrir(RESUMEN, r, PaqueteResumen.serializer()) ?: continue
            if (resumen.formato != FORMATO) throw HayQueActualizarException()
            if (!vale(r, resumen)) continue
            val (nueva, archivos) = completa(resumen) ?: continue
            vista = Vista(r.version, r.suma, nueva)
            try {
                almacen.conservar(RESUMEN, Vigente(r.version, nueva.generadaEn, archivos + r.archivo))
                almacen.conservarDocumentos((nueva.facturas.mapNotNull { it.pdf } + nueva.presupuestos.mapNotNull { it.pdf }).map { it.id }.toSet())
                repasarOrdenes(nueva)
            } catch (_: IOException) {
                // El teléfono no tiene sitio. No impide ver los datos, y se repasará con la próxima foto
            }
        }
        val guardadas = almacen.ordenes()
        return vista?.let { v -> Cartera(v.foto, leer(guardadas), guardadas.filter { it.estado == OrdenGuardada.Estado.CERRADA }.mapTo(HashSet()) { it.uid }) }
    }

    /**
     * La última que se dio por buena, y las que avancen en la versión o en la fecha que les puso el ordenador. Quien lleve el servidor no puede hacer
     * retroceder las dos, y tampoco cerrando la app y volviendo a abrirla.
     */
    private fun vale(r: PaqueteGuardado, resumen: PaqueteResumen): Boolean {
        val (version, fecha) = vista?.let { it.version to it.foto.generadaEn } ?: almacen.vigente()?.let { if (r.archivo in it.archivos) null else it.version to it.generadaEn } ?: return true
        return r.version > version || resumen.generadoEn > fecha
    }

    /** Todo lo que se ha apuntado en este móvil, por orden. */
    fun ordenes(): List<Orden> = leer(almacen.ordenes())

    /** Queda guardado, y cifrado, antes de que nadie intente enviarlo. */
    fun apuntar(o: Orden) = almacen.anadirOrden(o.uid, cerrar(Operacion.de(o, vista?.let { edicionDe(it.foto) })), reloj.ahora())

    /** El PDF original, del teléfono o del servidor. Se comprueba que es exactamente el que emitió el ordenador. */
    suspend fun pdf(documento: Documento, buzon: Buzon): ByteArray {
        almacen.documento(documento.id)?.let { sobre -> abrirPdf(documento, sobre)?.let { return it } }
        val sobre = buzon.documento(documento.id)
        val contenido = abrirPdf(documento, sobre) ?: throw IOException("El PDF que ha llegado no es el original")
        almacen.guardarDocumento(documento.id, sobre)
        return contenido
    }

    /** Baja los PDF que más se van a pedir, para tenerlos sin conexión: los de lo que se debe y los últimos. */
    suspend fun guardarPdf(buzon: Buzon) {
        val f = vista?.foto ?: return
        val (debidas, demas) = f.facturas.sortedByDescending { it.fecha }.partition { it.pendiente.esPositivo }
        val pedidos = (debidas + demas.take(PDF_RECIENTES)).mapNotNull { it.pdf } + f.presupuestos.sortedByDescending { it.fecha }.take(PDF_RECIENTES / 2).mapNotNull { it.pdf }
        for (d in pedidos) {
            currentCoroutineContext().ensureActive() // Si entretanto se han borrado los datos, que no vuelva a crear archivos
            if (!almacen.tieneDocumento(d.id)) pdf(d, buzon)
        }
    }

    /**
     * Se ha cambiado de ordenador: lo que se apuntó con la clave del anterior se cierra con la del nuevo y se vuelve a enviar. El nuevo ya tendrá
     * casi todo, por la copia de seguridad, y lo que ya tiene no lo apunta otra vez. Se puede cortar y repetir: lo ya pasado no se toca.
     * @param anterior Nulo si Android destruyó la clave con la que estaban cerradas. Entonces ya no las puede leer nadie.
     * @return Cuántas se han perdido de las que no consta que llegaran al ordenador.
     */
    fun heredar(anterior: Libro?): Int {
        var perdidas = 0
        for (o in almacen.ordenes()) {
            if (leerOperacion(o) != null) continue
            val orden = anterior?.leerOperacion(o)
            when {
                orden == null -> {
                    if (o.sinConfirmar) perdidas++
                    almacen.olvidarOrden(o)
                }
                // Las respuestas eran a preguntas del ordenador anterior
                o.estado == OrdenGuardada.Estado.CERRADA || orden.tipo == Operacion.Tipo.RESOLVER -> almacen.olvidarOrden(o)
                else -> almacen.sustituirOrden(o, cerrar(orden), reloj.ahora())
            }
        }
        return perdidas
    }

    /** Nulo si le falta algo. Si no, la foto y los archivos que la forman, sin contar el del resumen. */
    private fun completa(resumen: PaqueteResumen): Pair<Foto, Set<String>>? {
        val archivos = HashSet<String>()
        fun <T> uno(nombre: String, s: KSerializer<T>): T? = resumen.paquetes[nombre]?.let { almacen.paquete(nombre, it.version, it.suma) }?.let { p ->
            archivos += p.archivo
            abrir(nombre, p, s)
        }
        fun <T> porAnios(prefijo: String, s: KSerializer<T>): List<T>? {
            val nombres = resumen.paquetes.keys.filter { it.startsWith(prefijo) }.sorted()
            return nombres.mapNotNull { uno(it, s) }.takeIf { it.size == nombres.size }
        }
        val nueva = componer(
            resumen,
            uno("clientes", PaqueteClientes.serializer()) ?: return null,
            porAnios("facturas-", PaqueteFacturas.serializer()) ?: return null,
            porAnios("presupuestos-", PaquetePresupuestos.serializer()) ?: return null,
            uno("cobros-movil", PaqueteCobrosMovil.serializer()) ?: return null,
        )
        return nueva to archivos
    }

    /** Nulo si no se puede abrir. No se borra: si se ha estropeado aquí, el cartero lo vuelve a bajar. */
    private fun <T> abrir(nombre: String, p: PaqueteGuardado, s: KSerializer<T>): T? = try {
        Empaquetado.abrir(s, claves.abrir(Uso.PAQUETES, Claves.dePaquete(nombre, p.version), p.sobre))
    } catch (_: GeneralSecurityException) {
        null
    } catch (_: IOException) {
        null
    } catch (_: SerializationException) {
        throw HayQueActualizarException()
    }

    private fun abrirPdf(d: Documento, sobre: ByteArray): ByteArray? = try {
        claves.abrir(Uso.DOCUMENTOS, Claves.deDocumento(d.id), sobre).takeIf { it.sha256() == d.suma }
    } catch (_: GeneralSecurityException) {
        null
    }

    /** Con lo que ha contestado el ordenador: cierra lo descartado, vuelve a enviar lo que no parece haberle llegado y olvida lo de hace más de un año. */
    private fun repasarOrdenes(f: Foto) {
        val ahora = reloj.ahora()
        val constan = f.facturas.flatMap { it.cobros }.mapTo(HashSet()) { it.uid }
        val edicion = edicionDe(f)
        for (o in almacen.ordenes()) {
            val respuesta = f.respuestas[o.uid]
            val suya = leerOperacion(o)?.edicion ?: edicion
            when {
                // Se apuntó sobre los datos de prueba, y ahora se ven los de verdad
                suya == PaqueteResumen.Edicion.PRUEBAS && edicion != suya -> almacen.olvidarOrden(o)
                // Al revés, el dinero es de verdad: espera a que se vuelva a conectar con ellos
                suya != edicion -> almacen.cambiarOrden(o, OrdenGuardada.Estado.APARTADA, ahora)
                o.estado == OrdenGuardada.Estado.APARTADA -> almacen.cambiarOrden(o, OrdenGuardada.Estado.PENDIENTE, ahora)
                // Con la fecha del ordenador: si el reloj del móvil se adelanta, no puede hacer olvidar nada
                Duration.between(o.desde, minOf(ahora, f.generadaEn)) > SE_RECUERDA && !o.porEnviar -> almacen.olvidarOrden(o)
                respuesta?.estado == Respuesta.Estado.DESCARTADA -> almacen.cambiarOrden(o, OrdenGuardada.Estado.CERRADA, ahora)
                o.estado != OrdenGuardada.Estado.ENVIADA && o.estado != OrdenGuardada.Estado.CONFIRMADA -> Unit
                respuesta != null || o.uid in constan -> almacen.cambiarOrden(o, OrdenGuardada.Estado.CONFIRMADA, o.desde) // Desde que salió: así se cuenta el año, y si falta en una foto posterior se repite
                // El ordenador ha publicado después de que se le enviara, y no dice nada de ella: el servidor se vació o se cambió
                Duration.between(o.desde, f.generadaEn) > MARGEN -> almacen.cambiarOrden(o, OrdenGuardada.Estado.PENDIENTE, ahora)
            }
        }
    }

    private fun edicionDe(f: Foto) = if (f.esDePruebas) PaqueteResumen.Edicion.PRUEBAS else PaqueteResumen.Edicion.REAL

    private fun cerrar(o: Operacion) = claves.cerrar(Uso.OPERACIONES, Claves.deOperacion(o.uid, dispositivo), Empaquetado.cerrar(Operacion.serializer(), o))

    private fun leer(guardadas: List<OrdenGuardada>): List<Orden> = guardadas.filter { it.estado != OrdenGuardada.Estado.APARTADA }.mapNotNull { leerOperacion(it)?.aOrden() }

    private fun leerOperacion(o: OrdenGuardada): Operacion? = try {
        Empaquetado.abrir(Operacion.serializer(), claves.abrir(Uso.OPERACIONES, Claves.deOperacion(o.uid, dispositivo), o.sobre))
    } catch (_: GeneralSecurityException) {
        null
    }

    private companion object {
        const val RESUMEN = "resumen"
        const val PDF_RECIENTES = 30
        val SE_RECUERDA: Duration = Duration.ofDays(366)
        val MARGEN: Duration = Duration.ofMinutes(5)
    }
}

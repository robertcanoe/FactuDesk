package app.factudesk.movil.datos

import app.factudesk.movil.datos.almacen.Almacen
import app.factudesk.movil.datos.almacen.OrdenGuardada
import app.factudesk.movil.datos.cifrado.Claves
import app.factudesk.movil.datos.cifrado.Credencial
import app.factudesk.movil.datos.cifrado.Uso
import app.factudesk.movil.datos.cifrado.alAzar
import app.factudesk.movil.datos.cifrado.sha256
import app.factudesk.movil.datos.contrato.Empaquetado
import app.factudesk.movil.datos.contrato.Operacion
import app.factudesk.movil.datos.contrato.PaqueteCobrosMovil
import app.factudesk.movil.datos.contrato.PaqueteFacturas
import app.factudesk.movil.datos.contrato.PaqueteResumen
import app.factudesk.movil.datos.contrato.PaqueteResumen.Edicion
import app.factudesk.movil.datos.contrato.ReferenciaPaquete
import app.factudesk.movil.datos.ejemplo.OrdenadorDeEjemplo
import app.factudesk.movil.datos.red.Buzon
import app.factudesk.movil.datos.red.BuzonHttp
import app.factudesk.movil.datos.red.Codigos
import app.factudesk.movil.datos.red.Descarga
import app.factudesk.movil.datos.red.FalloBuzon
import app.factudesk.movil.datos.red.PaqueteEnBuzon
import app.factudesk.movil.dominio.Cartera
import app.factudesk.movil.dominio.ClaseCobro
import app.factudesk.movil.dominio.EstadoApunte
import app.factudesk.movil.dominio.Importe
import app.factudesk.movil.dominio.Orden
import app.factudesk.movil.dominio.Respuesta
import com.sun.net.httpserver.HttpServer
import java.io.File
import java.io.IOException
import java.net.InetSocketAddress
import java.time.Duration
import java.time.Instant
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.test.runTest
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Assert.fail
import org.junit.Test

/** Cuando algo se pierde, se restaura o se cambia: el servidor, el ordenador o el propio teléfono. */
class RecuperacionTest {
    private val t = Telefono()
    private val claves = t.claves

    private fun pasan(minutos: Long = 10) = t.reloj.pasan(Duration.ofMinutes(minutos))

    /** Un servidor que se puede vaciar, restaurar o estropear, y un ordenador que publica en él los datos de ejemplo. */
    private inner class Escena : Buzon {
        private val ejemplo = OrdenadorDeEjemplo(Almacen(carpeta()), "x", t.reloj)
        private val publicado = mutableMapOf<String, ByteArray>()
        val paquetes = linkedMapOf<String, Descarga>()
        val documentos = mutableMapOf<String, ByteArray>()
        val ordenes = mutableListOf<String>()
        var bajados = 0

        override suspend fun paquetes() = paquetes.map { (nombre, d) -> PaqueteEnBuzon(nombre, d.version, d.sobre.sha256()) }

        override suspend fun paquete(nombre: String) = paquetes.getValue(nombre).also { bajados++ }

        override suspend fun documento(id: String) = documentos[id] ?: throw FalloBuzon.Rechazo(Codigos.NO_EXISTE, "")

        override suspend fun dejarOrden(uid: String, sobre: ByteArray) {
            ordenes += uid
        }

        override suspend fun despedirse() = Unit

        private suspend fun deEjemplo(nombre: String) = ejemplo.paquete(nombre).let { claves.abrir(Uso.PAQUETES, Claves.dePaquete(nombre, it.version), it.sobre) }

        /** Como el Enlace: solo lo que ha cambiado, con la versión siguiente a la que diga el servidor, y el resumen al final. */
        suspend fun publicar(menos: Int = 0, respuestas: List<PaqueteCobrosMovil.Resuelta> = emptyList(), edicion: Edicion = Edicion.PRUEBAS, en: Instant = t.reloj.ahora(), cobro: Orden.Cobrar? = null) {
            val resumen = Empaquetado.abrir(PaqueteResumen.serializer(), deEjemplo("resumen"))
            val referencias = resumen.paquetes.keys.associateWith { nombre ->
                when (nombre) {
                    "cobros-movil" -> poner(nombre, Empaquetado.cerrar(PaqueteCobrosMovil.serializer(), PaqueteCobrosMovil(1, respuestas)))
                    "facturas-2027" -> Empaquetado.abrir(PaqueteFacturas.serializer(), deEjemplo(nombre)).let { p ->
                        val facturas = p.facturas.dropLast(menos).map { f ->
                            if (f.uid != cobro?.factura?.uid) f
                            else f.copy(cobrado = f.cobrado + cobro.importe.centimos, cobros = f.cobros + PaqueteFacturas.CobroPublicado(cobro.uid, ClaseCobro.COBRO, cobro.fecha, cobro.importe.centimos, anulado = false, delMovil = true))
                        }
                        poner(nombre, Empaquetado.cerrar(PaqueteFacturas.serializer(), p.copy(facturas = facturas)))
                    }
                    else -> poner(nombre, deEjemplo(nombre))
                }
            }
            poner("resumen", Empaquetado.cerrar(PaqueteResumen.serializer(), resumen.copy(generadoEn = en, edicion = edicion, paquetes = referencias)))
        }

        private fun poner(nombre: String, contenido: ByteArray): ReferenciaPaquete {
            val hay = paquetes[nombre]
            if (hay == null || !publicado[nombre].contentEquals(contenido)) {
                val version = (hay?.version ?: 0) + 1
                paquetes[nombre] = Descarga(version, claves.cerrar(Uso.PAQUETES, Claves.dePaquete(nombre, version), contenido))
                publicado[nombre] = contenido
            }
            return paquetes.getValue(nombre).let { ReferenciaPaquete(it.version, it.sobre.sha256()) }
        }
    }

    private fun Cartera.cuantas() = foto.facturas.count { it.fecha.year == 2027 }

    @Test
    fun `Si el servidor se vacia, las versiones empiezan otra vez y el movil lo entiende`() = runTest {
        for (cerrada in listOf(false, true)) {
            File(t.raiz, "paquetes").deleteRecursively()
            val pc = Escena()
            for (menos in 6 downTo 3) {
                pasan()
                pc.publicar(menos)
                t.cartero.viajar(pc)
            }
            val antes = t.reiniciar().libro.abrir()!!.cuantas()
            pc.paquetes.clear()
            // Se vuelve a pasar por los números que ya se usaron, con otro contenido. Cerrada, el móvil solo baja: lo abre al final
            for (menos in 2 downTo -2) {
                pasan()
                pc.publicar(maxOf(menos, 0))
                assertTrue(t.cartero.viajar(pc) is Viaje.Hecho)
                if (!cerrada) assertEquals("Faltan $menos", antes + 3 - maxOf(menos, 0), t.libro.abrir()!!.cuantas())
            }
            assertEquals(antes + 3, t.reiniciar().libro.abrir()!!.cuantas())
            val quedan = File(t.raiz, "paquetes").list()!!.size
            assertTrue("Los de antes se borran: quedan $quedan", quedan <= pc.paquetes.size + 2)
        }
    }

    @Test
    fun `Con la app cerrada tampoco se atasca si a medias llega otro paquete con el numero de los de antes`() = runTest {
        val pc = Escena()
        repeat(2) {
            pasan()
            pc.publicar(menos = 5 - it)
        }
        t.cartero.viajar(pc)
        val antes = t.libro.abrir()!!.cuantas()
        pc.paquetes.clear()
        repeat(2) {
            pasan()
            pc.publicar(menos = 2 - it) // Las facturas llegan otra vez a la versión 2, y son otras
            val resumen = pc.paquetes.remove("resumen")!!
            t.cartero.viajar(pc) // Y se corta antes de bajar el resumen
            pc.paquetes["resumen"] = resumen
            assertEquals("Lo nuevo no se mezcla con el resumen de antes, ni lo pisa", antes, t.reiniciar().libro.abrir()!!.cuantas())
        }
        repeat(3) {
            t.cartero.viajar(pc)
            assertEquals(antes + 3, t.reiniciar().libro.abrir()!!.cuantas())
        }
    }

    @Test
    fun `Si el servidor vuelve atras no se ven datos viejos, ni se bajan una y otra vez`() = runTest {
        val pc = Escena()
        pc.publicar(menos = 4)
        val copia = LinkedHashMap(pc.paquetes)
        pasan()
        pc.publicar(menos = 2)
        t.cartero.viajar(pc)
        val antes = t.libro.abrir()!!.cuantas()
        pc.paquetes.clear()
        pc.paquetes += copia
        t.cartero.viajar(pc)
        val bajados = pc.bajados
        repeat(3) {
            assertEquals(Viaje.Hecho(0, false), t.cartero.viajar(pc))
            assertEquals(antes, t.libro.abrir()!!.cuantas())
            assertEquals("Ni cerrándola", antes, t.reiniciar().libro.abrir()!!.cuantas())
        }
        assertEquals(bajados, pc.bajados)
        pasan()
        pc.publicar(menos = 1)
        t.cartero.viajar(pc)
        assertEquals(antes + 1, t.libro.abrir()!!.cuantas())
    }

    @Test
    fun `Un paquete que no se puede abrir no tapa a los buenos, ni se baja una y otra vez`() = runTest {
        val pc = Escena()
        pc.publicar(menos = 2)
        t.cartero.viajar(pc)
        val antes = t.libro.abrir()!!.cuantas()
        val bueno = pc.paquetes.getValue("resumen")
        pc.paquetes["resumen"] = Descarga(99, ByteArray(500))
        t.cartero.viajar(pc)
        val bajados = pc.bajados
        t.cartero.viajar(pc)
        assertEquals(bajados, pc.bajados)
        assertEquals(antes, t.reiniciar().libro.abrir()!!.cuantas())
        pc.paquetes["resumen"] = bueno
        pasan()
        pc.publicar(menos = 1)
        t.cartero.viajar(pc)
        assertEquals(antes + 1, t.libro.abrir()!!.cuantas())
    }

    @Test
    fun `Uno que se estropea en el telefono se vuelve a bajar`() = runTest {
        val pc = Escena()
        pc.publicar()
        t.cartero.viajar(pc)
        val antes = t.libro.abrir()!!.cuantas()
        File(t.raiz, "paquetes").listFiles()!!.single { it.name.startsWith("facturas-2027.") }.let { f -> f.writeBytes(f.readBytes().also { it[100] = (it[100] + 1).toByte() }) }
        assertNull(t.reiniciar().libro.abrir())
        assertEquals(Viaje.Hecho(0, true), t.cartero.viajar(pc))
        assertEquals(antes, t.libro.abrir()!!.cuantas())
    }

    @Test
    fun `El servidor no decide donde se escribe ni que se guarda`() = runTest {
        val pc = Escena()
        pc.publicar()
        for (nombre in listOf("../fuera", "/tmp/fuera", "resumen.9", "otra-cosa", "Resumen", "facturas-20270", "facturas-2027/x", "", "cobros-movil ")) pc.paquetes[nombre] = Descarga(1, ByteArray(10))
        assertEquals(Viaje.Hecho(0, true), t.cartero.viajar(pc))
        fun guardados() = t.raiz.walk().filter { it.isFile }.map { it.name.substringBeforeLast('.') }.sorted().toList()
        assertEquals(listOf("clientes.1", "cobros-movil.1", "facturas-2026.1", "facturas-2027.1", "presupuestos-2026.1", "presupuestos-2027.1", "resumen.1"), guardados())
        assertEquals(listOf(t.raiz.name), t.raiz.parentFile!!.list()!!.filter { it == t.raiz.name || it == "fuera" })
        // Ni puede llenar el teléfono a base de inventarse versiones, y los datos buenos siguen
        val antes = t.libro.abrir()!!.cuantas()
        for (v in 1..60) {
            pc.paquetes["resumen"] = Descarga(v, alAzar(500))
            pc.paquetes["facturas-2027"] = Descarga(1, alAzar(500))
            assertEquals(Viaje.Hecho(0, true), t.cartero.viajar(pc))
        }
        assertTrue("${guardados()}", guardados().size < 20)
        assertEquals(antes, t.reiniciar().libro.abrir()!!.cuantas())
    }

    @Test
    fun `Quien lleve el servidor no puede hacer que se vean datos viejos, tampoco al volver a abrir la app`() = runTest {
        val pc = Escena()
        pc.publicar(menos = 3)
        val vieja = LinkedHashMap(pc.paquetes)
        t.cartero.viajar(pc)
        t.libro.abrir()
        pasan(60 * 24 * 5)
        pc.publicar()
        t.cartero.viajar(pc)
        val hoy = t.libro.abrir()!!
        // Primero estropea lo bueno, con el mismo número de versión. Después vuelve a poner lo de hace cinco días, que es auténtico
        for ((nombre, p) in pc.paquetes.toMap()) pc.paquetes[nombre] = Descarga(p.version, ByteArray(64))
        t.cartero.viajar(pc)
        pc.paquetes.clear()
        pc.paquetes += vieja
        t.cartero.viajar(pc)
        repeat(2) { assertEquals(hoy.cuantas() to hoy.foto.generadaEn, t.reiniciar().libro.abrir()!!.let { it.cuantas() to it.foto.generadaEn }) }
        // Aunque lo bueno se hubiera perdido en el teléfono: mejor no enseñar nada que enseñar lo de antes como si fuera lo de ahora
        File(t.raiz, "paquetes/" + t.almacen.vigente()!!.archivos.single { it.startsWith("resumen.") }).delete()
        assertNull(t.reiniciar().libro.abrir())
    }

    @Test
    fun `Al actualizar desde la version anterior de la app siguen los datos, y no hay que volver a bajarlos`() = runTest {
        val pc = Escena()
        pc.publicar()
        t.cartero.viajar(pc)
        val antes = t.libro.abrir()!!.cuantas()
        for (f in File(t.raiz, "paquetes").listFiles()!!) f.renameTo(File(f.parentFile, f.name.substringBeforeLast('.'))) // Como los guardaba la 0.9.1
        t.almacen.borrar("vigente")
        repeat(2) { assertEquals(antes, t.reiniciar().libro.abrir()!!.cuantas()) }
        assertEquals(Viaje.Hecho(0, false), t.cartero.viajar(pc))
    }

    @Test
    fun `Si se atrasa el reloj del ordenador, lo que publica despues se sigue viendo`() = runTest {
        val pc = Escena()
        pc.publicar(menos = 2)
        t.cartero.viajar(pc)
        val antes = t.libro.abrir()!!.cuantas()
        for ((i, cerrada) in listOf(false, true).withIndex()) {
            pc.publicar(menos = 1 - i, en = t.reloj.ahora() - Duration.ofDays(2L + i))
            t.cartero.viajar(pc)
            if (cerrada) t.reiniciar()
            assertEquals(antes + 1 + i, t.libro.abrir()!!.cuantas())
        }
    }

    @Test
    fun `Un PDF que no es el original ni se ensena ni se guarda, y el estropeado se vuelve a bajar`() = runTest {
        val pc = Escena()
        pc.publicar()
        t.cartero.viajar(pc)
        val d = t.libro.abrir()!!.facturas.first { it.pdf != null }.pdf!!
        pc.documentos[d.id] = claves.cerrar(Uso.DOCUMENTOS, Claves.deDocumento(d.id), "%PDF de otra factura".encodeToByteArray())
        try {
            t.libro.pdf(d, pc)
            fail("Es otro")
        } catch (e: IOException) {
            assertEquals("El PDF que ha llegado no es el original", e.message)
        }
        assertFalse(t.almacen.tieneDocumento(d.id))
        // El bueno, y el mismo con un byte cambiado en el disco
        val original = OrdenadorDeEjemplo(Almacen(carpeta()), "x", t.reloj)
        pc.documentos[d.id] = original.documento(d.id)
        assertEquals(d.tamano, t.libro.pdf(d, pc).size)
        File(t.raiz, "documentos/${d.id}").let { f -> f.writeBytes(f.readBytes().also { it[60] = (it[60] + 1).toByte() }) }
        assertEquals(d.tamano, t.libro.pdf(d, pc).size)
    }

    @Test
    fun `Al cambiar de ordenador no se pierde nada, tampoco si el telefono se llena a medias`() = runTest {
        val pc = Escena()
        pc.publicar()
        t.cartero.viajar(pc)
        val f = t.libro.abrir()!!.pendientes().first()
        val (descartado, enviado, sinSalir, otro) = List(4) { cobrar(f, Importe(100L + it), reloj = t.reloj) }
        listOf(descartado, enviado, Orden.Responder("00000000-0000-0000-0000-000000000009", t.reloj.ahora(), descartado.uid, false)).forEach(t.libro::apuntar)
        t.cartero.viajar(pc)
        pasan()
        pc.publicar(respuestas = listOf(PaqueteCobrosMovil.Resuelta(descartado.uid, Respuesta.Estado.DESCARTADA, t.reloj.ahora(), Respuesta.Motivo.RETIRADA), PaqueteCobrosMovil.Resuelta(enviado.uid, Respuesta.Estado.APLICADA, t.reloj.ahora())))
        t.cartero.viajar(pc)
        t.libro.abrir()
        t.libro.apuntar(sinSalir)
        // Y tres que no se pueden leer, de una clave que ya no existe. Uno no había salido, otro salió y no se sabe más de él, y el tercero sí llegó
        Libro(t.almacen, Claves(alAzar(32)), t.dispositivo, t.reloj).run {
            apuntar(otro)
            apuntar(otro.copy(uid = "00000000-0000-0000-0000-000000000008"))
            apuntar(otro.copy(uid = "00000000-0000-0000-0000-000000000007"))
        }
        val (salio, llego) = t.almacen.ordenes().takeLast(2)
        t.almacen.cambiarOrden(salio, OrdenGuardada.Estado.ENVIADA, t.reloj.ahora())
        t.almacen.cambiarOrden(llego, OrdenGuardada.Estado.CONFIRMADA, t.reloj.ahora())
        assertEquals("El que ha contestado el ordenador, también", OrdenGuardada.Estado.CONFIRMADA, t.almacen.ordenes().single { it.uid == enviado.uid }.estado)

        val viejo = t.libro
        t.claves = Claves(alAzar(32))
        t.dispositivo = Credencial.nueva().id
        val estorbo = File(t.raiz, "ordenes/4-${sinSalir.uid}.PENDIENTE.tmp").apply { mkdirs() }
        try {
            t.reiniciar().libro.heredar(viejo)
            fail("No cabía")
        } catch (_: IOException) {
            estorbo.delete()
        }
        assertEquals("Los que no se pueden leer y no consta que llegaran", 2, t.reiniciar().libro.heredar(viejo))
        assertEquals("Repetirlo no cambia nada", 0, t.libro.heredar(viejo))
        // Lo descartado y lo que se contestó al ordenador anterior no le interesan al nuevo
        assertEquals(listOf(enviado.uid, sinSalir.uid), t.libro.ordenes().map { it.uid })
        assertTrue(t.almacen.ordenes().all { it.estado == OrdenGuardada.Estado.PENDIENTE })
        t.claves = Claves(alAzar(32))
        assertEquals("Si no se puede leer ninguna, se cuentan", 2, t.reiniciar().libro.heredar(null))
        assertTrue(t.almacen.ordenes().isEmpty())
    }

    @Test
    fun `Lo que no ha salido no se olvida nunca, y un reloj adelantado no hace olvidar lo demas`() = runTest {
        val pc = Escena()
        pc.publicar()
        t.cartero.viajar(pc)
        val f = t.libro.abrir()!!.pendientes().first()
        val (enviado, sinSalir) = cobrar(f, Importe(100), reloj = t.reloj) to cobrar(f, Importe(200), reloj = t.reloj)
        t.libro.apuntar(enviado)
        t.cartero.viajar(pc)
        t.libro.apuntar(sinSalir)
        val respuestas = listOf(PaqueteCobrosMovil.Resuelta(enviado.uid, Respuesta.Estado.APLICADA, t.reloj.ahora()))
        val bien = t.reloj.ahora()
        // El reloj del teléfono salta dos años. El ordenador sigue en su sitio
        t.reloj.pasan(Duration.ofDays(730))
        pc.publicar(respuestas = respuestas, en = bien + Duration.ofMinutes(5))
        baja(pc)
        assertEquals(2, t.libro.abrir()!!.apuntes.size)
        // Y ahora sí que ha pasado más de un año
        pc.publicar(respuestas = respuestas, en = bien + Duration.ofDays(400))
        baja(pc)
        assertEquals(listOf(sinSalir.uid), t.libro.abrir()!!.apuntes.map { it.uid })
    }

    /** Baja sin enviar: como si el envío fallara siempre. */
    private suspend fun baja(pc: Escena) = Almacen(t.raiz).let { a -> for (p in pc.paquetes()) a.guardarPaquete(p.nombre, p.version, pc.paquete(p.nombre).sobre) }

    @Test
    fun `No se repite el que ya consta en la factura, aunque el ordenador no recuerde haberlo recibido`() = runTest {
        val pc = Escena()
        pc.publicar()
        t.cartero.viajar(pc)
        val o = cobrar(t.libro.abrir()!!.pendientes().first(), Importe(100), reloj = t.reloj)
        t.libro.apuntar(o)
        t.cartero.viajar(pc)
        pasan(60)
        pc.publicar(cobro = o)
        t.cartero.viajar(pc)
        assertEquals(EstadoApunte.APUNTADO, t.libro.abrir()!!.apuntes.single().estado)
        t.cartero.viajar(pc)
        assertEquals(listOf(o.uid), pc.ordenes)
    }

    @Test
    fun `La duda de un movil perdido se contesta desde el nuevo`() = runTest {
        val pc = Escena()
        pc.publicar()
        t.cartero.viajar(pc)
        val suyo = cobrar(t.libro.abrir()!!.pendientes().first(), Importe(99_999_900), reloj = t.reloj).copy(nota = "En mano")
        pasan()
        pc.publicar(respuestas = listOf(PaqueteCobrosMovil.Resuelta(suyo.uid, Respuesta.Estado.POR_REVISAR, t.reloj.ahora(), Respuesta.Motivo.SUPERA_LO_PENDIENTE, Operacion.de(suyo, Edicion.PRUEBAS))))
        t.cartero.viajar(pc)
        val duda = t.libro.abrir()!!.dudas.single()
        assertEquals(suyo, duda.orden)
        val respuesta = Orden.Responder("00000000-0000-0000-0000-000000000009", t.reloj.ahora(), suyo.uid, apuntar = false, duda.pregunta!!)
        t.libro.apuntar(respuesta)
        assertEquals("Lleva a qué pregunta contesta", respuesta, t.libro.ordenes().single())
    }

    @Test
    fun `Los cobros de prueba no pasan a los datos de verdad, y los de verdad esperan a que se vuelva con ellos`() = runTest {
        val (real, pruebas) = Escena() to Escena()
        pruebas.publicar()
        t.cartero.viajar(pruebas)
        val f = t.libro.abrir()!!.pendientes().first()
        val dePrueba = cobrar(f, Importe(100), reloj = t.reloj)
        t.libro.apuntar(dePrueba)
        pasan()
        real.publicar(edicion = Edicion.REAL)
        t.almacen.borrarDescargado()
        t.cartero.viajar(real)
        assertTrue(t.reiniciar().libro.abrir()!!.apuntes.isEmpty())
        assertTrue(t.almacen.ordenes().isEmpty())

        // Uno de verdad, sin cobertura, y antes de que salga se conecta otra vez con los de prueba
        val o = cobrar(f, Importe(200), reloj = t.reloj)
        t.libro.apuntar(o)
        pasan()
        t.almacen.borrarDescargado()
        pruebas.publicar(respuestas = listOf(PaqueteCobrosMovil.Resuelta(o.uid, Respuesta.Estado.DESCARTADA, t.reloj.ahora(), Respuesta.Motivo.NO_VALIDA)))
        baja(pruebas)
        assertTrue("Ahí no pinta nada", t.reiniciar().libro.abrir()!!.apuntes.isEmpty())
        assertEquals("Pero sigue contando como no entregado", 1, t.almacen.sinEnviar())
        assertEquals(Viaje.Hecho(0, false), t.cartero.viajar(pruebas))
        pasan()
        real.publicar(edicion = Edicion.REAL)
        baja(real)
        assertEquals(listOf(o.uid), t.reiniciar().libro.abrir()!!.apuntes.map { it.uid })
        assertEquals(Viaje.Hecho(1, false), t.cartero.viajar(real))
        assertEquals("El primero salió antes de saber con quién se habla: lo rechaza el Enlace, que mira de qué datos es", listOf(dePrueba.uid, o.uid), real.ordenes)
    }

    @Test
    fun `La credencial no se va detras de una redireccion`() = runBlocking {
        val llegado = mutableListOf<String?>()
        fun servidor(contesta: (com.sun.net.httpserver.HttpExchange) -> Unit) = HttpServer.create(InetSocketAddress("127.0.0.1", 0), 0).apply {
            createContext("/") { x ->
                contesta(x)
                x.close()
            }
            start()
        }
        val otro = servidor { x ->
            llegado += x.requestHeaders.getFirst("Authorization")
            x.sendResponseHeaders(204, -1)
        }
        var estado = 0
        val primero = servidor { x ->
            x.responseHeaders["Location"] = listOf("http://127.0.0.1:${otro.address.port}${x.requestURI}")
            x.sendResponseHeaders(estado, -1)
        }
        try {
            val pc = Escena()
            pc.publicar()
            t.cartero.viajar(pc)
            t.libro.apuntar(cobrar(t.libro.abrir()!!.pendientes().first(), reloj = t.reloj))
            val buzon = BuzonHttp("http://127.0.0.1:${primero.address.port}", Credencial.nueva())
            for (e in listOf(301, 302, 303, 307, 308)) {
                estado = e
                assertTrue("$e", t.cartero.viajar(buzon) is Viaje.MasTarde)
                try {
                    buzon.paquetes()
                    fail("$e")
                } catch (_: FalloBuzon.NoEsElBuzon) {
                }
            }
        } finally {
            primero.stop(0)
            otro.stop(0)
        }
        assertEquals(emptyList<String?>(), llegado)
    }
}

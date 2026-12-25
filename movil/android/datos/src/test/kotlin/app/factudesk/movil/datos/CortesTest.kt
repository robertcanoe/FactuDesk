package app.factudesk.movil.datos

import app.factudesk.movil.datos.almacen.Almacen
import app.factudesk.movil.datos.almacen.Vigente
import app.factudesk.movil.datos.cifrado.sha256
import app.factudesk.movil.datos.ejemplo.OrdenadorDeEjemplo
import app.factudesk.movil.datos.red.Buzon
import app.factudesk.movil.datos.red.Codigos
import app.factudesk.movil.datos.red.Descarga
import app.factudesk.movil.datos.red.FalloBuzon
import app.factudesk.movil.dominio.EstadoApunte
import app.factudesk.movil.dominio.Importe
import app.factudesk.movil.dominio.Orden
import java.io.File
import java.time.Duration
import java.time.Instant
import kotlin.random.Random
import kotlinx.coroutines.test.runTest
import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Test

/** La red se corta y el teléfono se apaga en el peor momento. */
class CortesTest {
    @Test
    fun `Cortar la descarga en cualquier punto deja la foto de antes, entera`() = runTest {
        for (despues in listOf(false, true)) {
            var corte = 1
            while (true) {
                val t = Telefono()
                val ordenador = OrdenadorDeEjemplo(Almacen(carpeta()), t.dispositivo, t.reloj)
                t.cartero.viajar(ordenador)
                val antes = t.libro.abrir()!!
                // Otro móvil cobra una factura, y al descargar los cambios se corta la red
                val f = antes.pendientes().first()
                ordenador.dejarOrden("00000000-0000-0000-0000-000000000001", cerrarPara(t, cobrar(f, reloj = t.reloj).copy(uid = "00000000-0000-0000-0000-000000000001")))
                t.reloj.pasan(Duration.ofMinutes(1))
                val red = BuzonConCortes(ordenador, corte, despues)
                val viaje = t.cartero.viajar(red)
                val c = t.reiniciar().libro.abrir()!!
                val esperado = if (viaje is Viaje.Hecho) antes.pendiente - f.pendiente else antes.pendiente
                // A medias no se ve nunca: o todo lo de antes o todo lo nuevo
                assertTrue("Corte $corte", c.pendiente == antes.pendiente || c.pendiente == antes.pendiente - f.pendiente)
                assertEquals("Corte $corte", c.pendiente, c.foto.facturas.fold(Importe.CERO) { a, x -> if (x.pendiente.esPositivo) a + x.pendiente else a })
                if (viaje is Viaje.Hecho) assertEquals(esperado, c.pendiente) else assertEquals(Viaje.SinConexion, viaje)
                // Al volver la conexión se completa
                red.corte = Int.MAX_VALUE
                t.cartero.viajar(red)
                assertEquals(antes.pendiente - f.pendiente, t.libro.abrir()!!.pendiente)
                if (viaje is Viaje.Hecho) break
                corte++
            }
            assertTrue("Se ha cortado en $corte puntos", corte > 5)
        }
    }

    @Test
    fun `Mientras el ordenador publica no se mezclan versiones`() = runTest {
        val t = Telefono()
        val servidor = Almacen(carpeta())
        val ordenador = OrdenadorDeEjemplo(servidor, t.dispositivo, t.reloj)
        t.cartero.viajar(ordenador)
        val antes = t.libro.abrir()!!
        // Las facturas ya son las nuevas, pero el resumen que las nombra aún no ha llegado al servidor
        val aMedias = object : Buzon by ordenador {
            override suspend fun paquetes() = ordenador.paquetes().map { if (it.nombre == "facturas-2027") it.copy(version = 2) else it }

            override suspend fun paquete(nombre: String) = if (nombre == "facturas-2027") Descarga(2, ByteArray(50)) else ordenador.paquete(nombre)
        }
        assertEquals(Viaje.MasTarde("Un paquete no es el que se anunció"), t.cartero.viajar(aMedias))
        assertEquals(antes.pendiente, t.reiniciar().libro.abrir()!!.pendiente)
    }

    @Test
    fun `Cobros con cortes al azar no se pierden ni se duplican`() = runTest {
        for (semilla in 1..(System.getenv("SEMILLAS")?.toInt() ?: 6)) {
            val azar = Random(semilla)
            val t = Telefono()
            val ordenador = OrdenadorDeEjemplo(Almacen(carpeta()), t.dispositivo, t.reloj)
            t.cartero.viajar(ordenador)
            val inicial = t.libro.abrir()!!
            var apuntado = Importe.CERO
            repeat(25) {
                t.reloj.pasan(Duration.ofSeconds(20))
                val c = t.libro.abrir()!!
                val f = c.pendientes().filter { it.numero != OrdenadorDeEjemplo.LA_QUE_YA_ESTABA_COBRADA }.randomOrNull(azar)
                when (azar.nextInt(5)) {
                    0, 1 -> if (f != null) {
                        val importe = Importe(azar.nextLong(1, f.pendiente.centimos + 1))
                        t.libro.apuntar(cobrar(f, importe, reloj = t.reloj))
                        apuntado += importe
                    }
                    2 -> c.apuntes.filter { it.estado == EstadoApunte.APUNTADO || it.estado == EstadoApunte.POR_LLEGAR }.randomOrNull(azar)?.let {
                        t.libro.apuntar(deshacer(it.orden, t.reloj))
                        apuntado -= it.orden.importe
                    }
                    else -> {
                        t.cartero.viajar(BuzonConCortes(ordenador, azar.nextInt(1, 9), azar.nextBoolean()))
                        if (azar.nextInt(3) == 0) t.reiniciar()
                    }
                }
                assertEquals("Semilla $semilla: lo que se ve cuadra siempre", inicial.pendiente - apuntado, t.libro.abrir()!!.pendiente)
            }
            repeat(3) {
                t.reloj.pasan(Duration.ofMinutes(10))
                t.cartero.viajar(ordenador)
                t.libro.abrir()
            }
            val fin = t.libro.abrir()!!
            assertEquals("Semilla $semilla", 0, fin.porLlegar)
            assertEquals("Semilla $semilla: y lo que dice el ordenador, también", inicial.pendiente - apuntado, fin.foto.facturas.fold(Importe.CERO) { a, x -> if (x.pendiente.esPositivo) a + x.pendiente else a })
        }
    }

    @Test
    fun `Si al ordenador no le llego, se vuelve a enviar`() = runTest {
        val t = Telefono()
        val ordenador = OrdenadorDeEjemplo(Almacen(carpeta()), t.dispositivo, t.reloj)
        t.cartero.viajar(ordenador)
        val f = t.libro.abrir()!!.pendientes().first()
        val (uno, otro) = cobrar(f, Importe(100), reloj = t.reloj) to cobrar(f, Importe(200), reloj = t.reloj)
        t.libro.apuntar(uno)
        // El servidor dice que sí, pero lo pierde
        t.cartero.viajar(object : Buzon by ordenador {
            override suspend fun dejarOrden(uid: String, sobre: ByteArray) = Unit
        })
        t.reloj.pasan(Duration.ofMinutes(30))
        t.libro.apuntar(otro)
        t.cartero.viajar(ordenador)
        t.reloj.pasan(Duration.ofMinutes(30))
        t.cartero.viajar(ordenador) // El ordenador publica con el segundo, y el móvil ve que del primero no dice nada
        assertEquals(1, t.libro.abrir()!!.porLlegar)
        t.cartero.viajar(ordenador)
        t.reloj.pasan(Duration.ofMinutes(1))
        t.cartero.viajar(ordenador)
        assertEquals(listOf(EstadoApunte.APUNTADO, EstadoApunte.APUNTADO), t.libro.abrir()!!.apuntes.map { it.estado })
    }

    @Test
    fun `Un archivo a medio escribir no cuenta`() {
        val raiz = carpeta()
        val a = Almacen(raiz)
        a.guardarPaquete("resumen", 3, ByteArray(10))
        File(raiz, "paquetes/resumen.4.0123456789abcdef.tmp").writeBytes(ByteArray(3))
        File(raiz, "ordenes").mkdirs()
        File(raiz, "ordenes/basura").writeText("x")
        assertEquals(listOf(3), a.versiones("resumen"))
        assertTrue(a.ordenes().isEmpty())
        a.guardarPaquete("resumen", 4, ByteArray(20)) // Y no estorba para el siguiente intento
        assertArrayEquals(ByteArray(20), a.paquete("resumen", 4, ByteArray(20).sha256())!!.sobre)
    }

    @Test
    fun `Lo de antes se borra aunque las fechas de los archivos no lleven milesimas`() {
        val raiz = carpeta()
        val a = Almacen(raiz)
        for (v in 1..4) a.guardarPaquete("resumen", v, ByteArray(10))
        a.guardarPaquete("clientes", 7, ByteArray(10))
        a.guardarPaquete("clientes", 8, ByteArray(10))
        for (f in File(raiz, "paquetes").listFiles()!!) f.setLastModified(1_800_000_000_000) // Como en Android 9: todos del mismo segundo
        a.guardarPaquete("clientes", 1, ByteArray(10)) // De un servidor que ha vuelto a empezar: es lo siguiente, aunque su número sea menor
        File(raiz, "paquetes").listFiles()!!.single { it.name.startsWith("clientes.1.") }.setLastModified(1_800_000_001_000)
        val forman = (a.paquetes("resumen").filter { it.version == 3 } + a.paquetes("clientes").filter { it.version == 7 }).map { it.archivo }.toSet()
        a.conservar("resumen", Vigente(3, Instant.EPOCH, forman))
        assertEquals(listOf(4, 3), a.versiones("resumen"))
        assertEquals(listOf(8, 7, 1), a.versiones("clientes"))
        assertEquals(listOf(3, Instant.EPOCH, forman), Almacen(raiz).vigente()!!.run { listOf(version, generadaEn, archivos) })
    }

    private fun Almacen.versiones(nombre: String) = paquetes(nombre).map { it.version }

    @Test
    fun `Un paquete estropeado o de otra clave no se ensena`() = runTest {
        val t = Telefono()
        val ordenador = OrdenadorDeEjemplo(Almacen(carpeta()), t.dispositivo, t.reloj)
        t.cartero.viajar(ordenador)
        File(t.raiz, "paquetes").listFiles()!!.single { it.name.startsWith("facturas-2027.") }.let { f -> f.writeBytes(f.readBytes().also { it[100] = (it[100] + 1).toByte() }) }
        assertNull(t.reiniciar().libro.abrir())
        val otro = Telefono(claves = app.factudesk.movil.datos.cifrado.Claves(ByteArray(32)))
        otro.cartero.viajar(ordenador)
        assertNull(otro.libro.abrir())
    }

    @Test
    fun `En el disco no se lee nada`() = runTest {
        val t = Telefono()
        val ordenador = OrdenadorDeEjemplo(Almacen(carpeta()), t.dispositivo, t.reloj)
        t.cartero.viajar(ordenador)
        val c = t.libro.abrir()!!
        t.libro.apuntar(cobrar(c.pendientes().first(), reloj = t.reloj).copy(nota = "NOTA-SECRETA"))
        t.libro.pdf(c.facturas.last().pdf!!, ordenador)
        val archivos = t.raiz.walk().filter { it.isFile }.toList()
        assertTrue(archivos.size > 8)
        val todo = archivos.joinToString("\n") { it.path.removePrefix(t.raiz.path) + it.readBytes().toString(Charsets.ISO_8859_1) }
        for (no in listOf("NOTA-SECRETA", "Hotel Mar", "B12345674", "F-2027", "%PDF", "Ana Ejemplo", c.pendientes().first().uid)) assertFalse(no, no in todo)
        // Todo está cerrado, menos la lista de los archivos que forman la última foto: sus nombres ya se ven, y no dicen nada de nadie
        for (a in archivos) if (a.name != "vigente") assertEquals(a.name, "FDM1", a.readBytes().decodeToString(0, 4))
        val lista = File(t.raiz, "vigente").readLines()
        assertEquals(listOf("1", c.foto.generadaEn.toString()) to File(t.raiz, "paquetes").list()!!.toSet(), lista.take(2) to lista.drop(2).toSet())
    }

    @Test
    fun `Si lo desconectan borra todo menos lo que no habia salido, y si cambia el ordenador conserva los cobros`() = runTest {
        fun rechaza(codigo: String) = { b: Buzon ->
            object : Buzon by b { // Como el de verdad: la credencial se mira antes que nada
                override suspend fun paquetes() = throw FalloBuzon.Rechazo(codigo, "")

                override suspend fun dejarOrden(uid: String, sobre: ByteArray) = throw FalloBuzon.Rechazo(codigo, "")
            }
        }
        for ((codigo, viaje) in listOf(Codigos.DISPOSITIVO_REVOCADO to Viaje.Desconectado(sinEnviar = 1), Codigos.ORDENADOR_SUSTITUIDO to Viaje.OtroOrdenador, Codigos.CREDENCIAL_NO_VALIDA to Viaje.NoMeConoce)) {
            val t = Telefono()
            val ordenador = OrdenadorDeEjemplo(Almacen(carpeta()), t.dispositivo, t.reloj)
            t.cartero.viajar(ordenador)
            t.almacen.guardar("clave", ByteArray(1))
            val f = t.libro.abrir()!!.pendientes().first()
            t.libro.apuntar(cobrar(f, Importe(100), reloj = t.reloj))
            t.cartero.viajar(ordenador)
            t.libro.apuntar(cobrar(f, Importe(200), reloj = t.reloj))
            assertEquals(viaje, t.cartero.viajar(rechaza(codigo)(ordenador)))
            val c = t.reiniciar().libro
            when (viaje) {
                is Viaje.Desconectado -> assertEquals(listOf(null, listOf(Importe(200)), 2), listOf(c.abrir(), c.ordenes().map { (it as Orden.Cobrar).importe }, t.raiz.walk().count { it.isFile })) // El cobro y la clave
                Viaje.OtroOrdenador -> assertEquals(listOf(null, 2, true), listOf(c.abrir(), c.ordenes().size, t.almacen.leer("clave") != null))
                else -> assertNotNull(c.abrir())
            }
        }
    }

    @Test
    fun `Con el telefono lleno no se rompe lo que habia`() = runTest {
        val t = Telefono()
        val ordenador = OrdenadorDeEjemplo(Almacen(carpeta()), t.dispositivo, t.reloj)
        File(t.raiz, "paquetes").writeText("ocupado")
        assertEquals(Viaje.SinEspacio, t.cartero.viajar(ordenador))
        File(t.raiz, "paquetes").delete()
        assertEquals(Viaje.Hecho(0, true), t.cartero.viajar(ordenador))
        assertNotNull(t.libro.abrir())
    }

    @Test
    fun `Un formato mas nuevo pide actualizar la app, no se inventa nada`() = runTest {
        val t = Telefono()
        val ordenador = OrdenadorDeEjemplo(Almacen(carpeta()), t.dispositivo, t.reloj)
        t.cartero.viajar(ordenador)
        val claves = OrdenadorDeEjemplo.claves()
        val futuro = """{"formato":2,"otra":"cosa"}""".encodeToByteArray().let { j -> java.io.ByteArrayOutputStream().also { s -> java.util.zip.GZIPOutputStream(s).use { it.write(j) } }.toByteArray() }
        t.almacen.guardarPaquete("resumen", 9, claves.cerrar(app.factudesk.movil.datos.cifrado.Uso.PAQUETES, "resumen|9", futuro))
        assertThrows(HayQueActualizarException::class.java) { t.reiniciar().libro.abrir() }
    }

    private fun cerrarPara(t: Telefono, o: Orden): ByteArray {
        val aparte = Telefono(t.reloj, dispositivo = t.dispositivo)
        aparte.libro.apuntar(o)
        return aparte.almacen.ordenes().single().sobre
    }
}

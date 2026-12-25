package app.factudesk.movil.dominio

import java.time.Instant
import kotlin.random.Random
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

class CobrosTest {
    private val f = factura("F-2027-0007", "407", vence = "2027-04-09")

    private fun respuesta(estado: Respuesta.Estado, motivo: Respuesta.Motivo? = null) = Respuesta(estado, motivo, AHORA)

    @Test
    fun `La situacion es la misma que en el escritorio`() {
        val casos = listOf(
            factura("A", "100") to Situacion.PENDIENTE,
            factura("B", "100", cobros = listOf(cobro("1", "30", "2027-04-02"))) to Situacion.PARCIAL,
            factura("C", "100", vence = "2027-04-29", cobros = listOf(cobro("1", "30", "2027-04-02"))) to Situacion.VENCIDA,
            factura("D", "100", vence = "2027-04-30") to Situacion.PENDIENTE, // El día que vence todavía está a tiempo
            factura("E", "100", vence = "2027-01-01", cobros = listOf(cobro("1", "100", "2027-04-02"))) to Situacion.COBRADA,
            factura("F", "100", cobros = listOf(cobro("1", "130", "2027-04-02"))) to Situacion.A_DEVOLVER,
            factura("G", "100", vence = "2027-01-01", anulada = true) to Situacion.ANULADA,
            factura("H", "100", vence = null) to Situacion.PENDIENTE,
            factura("I", "100", cobros = listOf(cobro("1", "100", "2027-04-02", anulado = true))) to Situacion.PENDIENTE,
        )
        for ((factura, situacion) in casos) assertEquals(factura.numero, situacion, factura.situacion(HOY))
    }

    @Test
    fun `Un cobro se descuenta solo hasta que aparece en los datos del ordenador`() {
        val o = cobrar("x", f, "407")
        val antes = Cartera(foto(f), listOf(o))
        assertEquals(Importe.CERO, antes.pendiente)
        assertEquals(Situacion.COBRADA, antes.factura(f.uid)!!.situacion(HOY))
        assertEquals(1, antes.porLlegar)
        assertEquals(euros("407"), antes.factura(f.uid)!!.porLlegar)

        val yaConsta = factura("F-2027-0007", "407", vence = "2027-04-09", cobros = listOf(cobro("x", "407", "2027-04-30", delMovil = true)))
        val despues = Cartera(foto(yaConsta, respuestas = mapOf("x" to respuesta(Respuesta.Estado.APLICADA))), listOf(o))
        assertEquals(Importe.CERO, despues.pendiente)
        assertEquals(0, despues.porLlegar)
        assertEquals(EstadoApunte.APUNTADO, despues.apuntes.single().estado)
        assertEquals(Importe.CERO, despues.factura(f.uid)!!.porLlegar)
    }

    @Test
    fun `Deshacerlo antes de que llegue es como si no hubiera existido`() {
        val c = Cartera(foto(f), listOf(cobrar("x", f, "407"), Orden.Deshacer("y", AHORA, "x", f.citada())))
        assertEquals(euros("407"), c.pendiente)
        assertEquals(EstadoApunte.DESCARTADO, c.apuntes.single().estado)
    }

    @Test
    fun `Deshacerlo despues vuelve a deberse aunque el ordenador no se haya enterado`() {
        val cobrada = factura("F-2027-0007", "407", cobros = listOf(cobro("x", "407", "2027-04-30", delMovil = true)))
        val ordenes = listOf(cobrar("x", f, "407"), Orden.Deshacer("y", AHORA, "x", f.citada()), Orden.Deshacer("z", AHORA, "x", f.citada()))
        val c = Cartera(foto(cobrada, respuestas = mapOf("x" to respuesta(Respuesta.Estado.APLICADA))), ordenes)
        assertEquals("Pedirlo dos veces no lo resta dos veces", euros("407"), c.pendiente)

        val anulado = factura("F-2027-0007", "407", cobros = listOf(cobro("x", "407", "2027-04-30", delMovil = true, anulado = true)))
        assertEquals(euros("407"), Cartera(foto(anulado, respuestas = mapOf("x" to respuesta(Respuesta.Estado.DESCARTADA, Respuesta.Motivo.RETIRADA))), ordenes).pendiente)
    }

    @Test
    fun `Una duda no cambia ningun importe hasta que se contesta`() {
        val o = cobrar("x", f, "407")
        val duda = mapOf("x" to respuesta(Respuesta.Estado.POR_REVISAR, Respuesta.Motivo.POSIBLE_REPETIDO))
        val c = Cartera(foto(f, respuestas = duda), listOf(o))
        assertEquals(euros("407"), c.pendiente)
        assertEquals(Respuesta.Motivo.POSIBLE_REPETIDO, c.dudas.single().motivo)

        val si = Orden.Responder("si", AHORA, "x", apuntar = true)
        val no = Orden.Responder("no", AHORA, "x", apuntar = false)
        assertEquals(Importe.CERO, Cartera(foto(f, respuestas = duda), listOf(o, si)).pendiente)
        assertEquals(euros("407"), Cartera(foto(f, respuestas = duda), listOf(o, no)).pendiente)
        assertTrue(Cartera(foto(f, respuestas = duda), listOf(o, no)).dudas.isEmpty())
        // El ordenador leyó el «sí» y sigue sin poder: vuelve a ser una duda
        val leida = duda + ("si" to respuesta(Respuesta.Estado.APLICADA))
        assertEquals(1, Cartera(foto(f, respuestas = leida), listOf(o, si)).dudas.size)
    }

    @Test
    fun `Una respuesta solo vale para la pregunta que se hizo`() {
        val o = cobrar("x", f, "407")
        val ahora = respuesta(Respuesta.Estado.POR_REVISAR, Respuesta.Motivo.POSIBLE_REPETIDO)
        fun con(pregunta: Instant) = Cartera(foto(f, respuestas = mapOf("x" to ahora)), listOf(o, Orden.Responder("si", AHORA, "x", apuntar = true, pregunta))).apuntes.single()
        assertEquals(EstadoApunte.POR_LLEGAR, con(ahora.en).estado)
        // Era de una anterior: entretanto el ordenador ha preguntado otra cosa, y hay que enseñarla
        assertEquals(EstadoApunte.DUDA to ahora.en, con(ahora.en.minusSeconds(900)).let { it.estado to it.pregunta })
    }

    @Test
    fun `A cada pregunta una respuesta, pero una duda nunca se queda sin salida`() {
        val o = cobrar("x", f, "407")
        val duda = respuesta(Respuesta.Estado.POR_REVISAR, Respuesta.Motivo.POSIBLE_REPETIDO)
        fun cartera(respuestas: Map<String, Respuesta>, vararg contestado: Orden) = Cartera(foto(f, respuestas = respuestas), listOf(o) + contestado)
        val c = cartera(mapOf("x" to duda))
        val primera = c.contestar(c.dudas.single(), apuntar = true, AHORA)
        assertEquals(listOf("x", true, duda.en), listOf(primera.cobro, primera.apuntar, primera.pregunta))
        assertEquals("Tocar otra vez, aunque sea lo contrario", primera.uid, c.contestar(c.dudas.single(), apuntar = false, AHORA).uid)
        // A otra pregunta, otra respuesta
        val siguiente = cartera(mapOf("x" to duda.copy(en = duda.en.plusSeconds(900))), primera)
        assertTrue(siguiente.contestar(siguiente.dudas.single(), apuntar = true, AHORA).uid != primera.uid)
        // Y si leyó la primera y sigue esperando a la misma, se puede volver a contestar
        val sigue = cartera(mapOf("x" to duda, primera.uid to respuesta(Respuesta.Estado.APLICADA)), primera)
        val segunda = sigue.contestar(sigue.dudas.single(), apuntar = true, AHORA)
        assertTrue(segunda.uid != primera.uid)
        assertEquals(EstadoApunte.POR_LLEGAR, cartera(sigue.foto.respuestas, primera, segunda).apuntes.single().estado)
    }

    @Test
    fun `De una factura no se cobra dos veces lo mismo, tampoco en lo cobrado del mes`() {
        fun abril(porLlegar: String, vararg ordenes: Orden, respuestas: Map<String, Respuesta> = emptyMap()): Importe {
            val cobrada = factura("F-2027-0007", "407", cobros = listOf(cobro("pc", "300", "2027-04-30")))
            val anio = ResumenAnual.vacio(2027).copy(cobrado = List(12) { if (it == 3) euros("300") else Importe.CERO })
            return Cartera(foto(cobrada, respuestas = respuestas, anios = listOf(anio)), listOf(cobrar("x", cobrada, porLlegar)) + ordenes).cobradoPorMeses(2027)[3]
        }
        assertEquals(euros("400"), abril("100"))
        assertEquals("Los 300 están en los dos sitios: el ordenador preguntará", euros("407"), abril("300"))
        assertEquals("Y entre varios, tampoco más de lo que faltaba", euros("407"), abril("100", cobrar("y", f, "100")))
        // Si ya se ha contestado que se apunte de todas formas, contará entero
        val duda = mapOf("x" to respuesta(Respuesta.Estado.POR_REVISAR, Respuesta.Motivo.SUPERA_LO_PENDIENTE))
        assertEquals(euros("600"), abril("300", Orden.Responder("si", AHORA, "x", apuntar = true), respuestas = duda))
    }

    /** Un ordenador de juguete, escrito aparte. Lo que enseña el móvil antes de que llegue nada tiene que ser lo que habrá cuando todo haya llegado. */
    @Test
    fun `Lo que se ve con cobros y anulaciones por llegar es lo que acaba habiendo`() {
        for (semilla in 1..2_000) {
            val azar = Random(semilla)
            val aPagar = azar.nextLong(100, 1_000)
            val cobros = mutableListOf<Cobro>()
            val ordenes = mutableListOf<Orden>()
            val respuestas = HashMap<String, Respuesta>()
            fun validos() = cobros.filter { !it.anulado }
            fun cartera(): Cartera {
                val anio = ResumenAnual.vacio(2027).copy(cobrado = List(12) { m -> validos().filter { it.fecha.monthValue == m + 1 }.sumar { it.importe } })
                val enOrdenador = factura("A", "1").copy(aPagar = Importe(aPagar), total = Importe(aPagar), cobros = cobros.toList(), cobrado = validos().sumar { it.importe })
                return Cartera(foto(enOrdenador, respuestas = respuestas, anios = listOf(anio)), ordenes)
            }

            fun recoger(cuantas: Int) = ordenes.take(cuantas).filter { it.uid !in respuestas }.forEach { o ->
                respuestas[o.uid] = respuesta(Respuesta.Estado.APLICADA)
                when (o) {
                    is Orden.Cobrar -> cobros += Cobro(o.uid, ClaseCobro.COBRO, o.fecha, o.importe, null, null, anulado = false, motivoAnulacion = null, delMovil = true)
                    is Orden.Deshacer -> cobros.replaceAll { if (it.uid == o.cobro) it.copy(anulado = true) else it }.also { respuestas[o.cobro] = respuesta(Respuesta.Estado.DESCARTADA, Respuesta.Motivo.RETIRADA) }
                    is Orden.Responder -> Unit
                }
            }
            repeat(azar.nextInt(1, 14)) { n ->
                val c = cartera()
                val x = c.facturas.single()
                when (azar.nextInt(4)) {
                    0, 1 -> if (x.pendiente.esPositivo) ordenes += cobrar("m$n", x, "1", listOf("2027-03-31", "2027-04-30").random(azar)).copy(importe = Importe(azar.nextLong(1, x.pendiente.centimos + 1)))
                    2 -> c.apuntes.filter { it.estado == EstadoApunte.APUNTADO || it.estado == EstadoApunte.POR_LLEGAR }.randomOrNull(azar)?.let { ordenes += Orden.Deshacer("d$n", AHORA, it.uid, it.orden.factura) }
                    3 -> recoger(azar.nextInt(ordenes.size + 1))
                }
            }
            val antes = cartera()
            recoger(ordenes.size)
            assertEquals("Semilla $semilla", cartera().run { pendiente to cobradoPorMeses(2027) }, antes.run { pendiente to cobradoPorMeses(2027) })
            assertEquals("Semilla $semilla", 0, cartera().porLlegar + cartera().deshaciendo.size)
        }
    }

    @Test
    fun `La duda de otro movil llega entera, y se puede contestar desde este`() {
        val suyo = cobrar("x", f, "500")
        val duda = mapOf("x" to respuesta(Respuesta.Estado.POR_REVISAR, Respuesta.Motivo.SUPERA_LO_PENDIENTE).copy(cobro = suyo))
        val c = Cartera(foto(f, respuestas = duda), emptyList())
        assertEquals(listOf<Any?>(euros("500"), "Estudio Norte SL"), c.dudas.single().let { listOf(it.orden.importe, it.clienteNombre) })
        assertEquals("Hasta que se conteste no cambia nada", euros("407"), c.pendiente)
        assertEquals("Si es de este, no sale dos veces", 1, Cartera(foto(f, respuestas = duda), listOf(suyo)).apuntes.size)
        assertTrue(Cartera(foto(f, respuestas = duda), listOf(Orden.Responder("no", AHORA, "x", apuntar = false))).dudas.isEmpty())
    }

    @Test
    fun `Lo descartado no vuelve aunque el ordenador deje de recordarlo`() {
        val c = Cartera(foto(f), listOf(cobrar("x", f, "407")), cerradas = setOf("x"))
        assertEquals(euros("407"), c.pendiente)
        assertEquals(EstadoApunte.DESCARTADO, c.apuntes.single().estado)
    }

    @Test
    fun `Lo que esta por llegar no hace devolver nada`() {
        // Se apuntó en los dos sitios, y el del móvil aún no ha llegado: el ordenador preguntará si es el mismo
        fun con(cobrado: String, porLlegar: String): Importe {
            val enOrdenador = factura("F-2027-0007", "407", cobros = listOf(cobro("pc", cobrado, "2027-04-30")))
            return Cartera(foto(enOrdenador), listOf(cobrar("x", enOrdenador, porLlegar))).facturas.single().pendiente
        }
        assertEquals(listOf("0", "0", "7", "-30").map(::euros), listOf(con("407", "407"), con("300", "200"), con("300", "100"), con("437", "10")))
    }

    @Test
    fun `Si se corrigio mas de una vez se propone la ultima`() {
        val ultima = factura("R-2027-0004", "407")
        fun corregida(numero: String, por: Factura) = factura(numero, "407", cobros = listOf(cobro("a-$numero", "407", "2027-04-30", ClaseCobro.AJUSTE)), corregidaPor = listOf(Referencia(por.uid, por.numero)))
        val medio = corregida("R-2027-0003", ultima)
        val primera = corregida("F-2027-0007", medio)
        val c = Cartera(foto(ultima, medio, primera, respuestas = mapOf("x" to respuesta(Respuesta.Estado.POR_REVISAR, Respuesta.Motivo.SUPERA_LO_PENDIENTE))), listOf(cobrar("x", primera, "407")))
        assertEquals("R-2027-0004", c.dudas.single().facturaNueva!!.numero)
        // Dos que dicen corregirse la una a la otra no lo dejan dando vueltas
        val (a, b) = corregida("A", ultima).copy(corregidaPor = listOf(Referencia("u-B", "B"))) to corregida("B", ultima).copy(corregidaPor = listOf(Referencia("u-A", "A")))
        assertNull(Cartera(foto(a, b), listOf(cobrar("x", a, "407"))).apuntes.single().facturaNueva)
    }

    @Test
    fun `Si la factura se sustituyo se propone la nueva`() {
        val nueva = factura("R-2027-0003", "407")
        val vieja = factura("F-2027-0007", "407", cobros = listOf(cobro("a", "407", "2027-04-30", ClaseCobro.AJUSTE)), corregidaPor = listOf(Referencia(nueva.uid, nueva.numero)))
        val c = Cartera(foto(vieja, nueva, respuestas = mapOf("x" to respuesta(Respuesta.Estado.POR_REVISAR, Respuesta.Motivo.SUPERA_LO_PENDIENTE))), listOf(cobrar("x", vieja, "407")))
        assertEquals("R-2027-0003", c.dudas.single().facturaNueva!!.numero)
    }

    @Test
    fun `Lo cobrado cada mes cuenta tambien lo que esta por llegar`() {
        val anio = ResumenAnual.vacio(2027).copy(cobrado = List(12) { if (it == 3) euros("50") else Importe.CERO })
        val c = Cartera(foto(f, anios = listOf(anio)), listOf(cobrar("x", f, "100"), cobrar("y", f, "7", "2027-03-31")))
        assertEquals(listOf(euros("7"), euros("150")), c.cobradoPorMeses(2027).subList(2, 4))
        assertEquals(List(12) { Importe.CERO }, c.cobradoPorMeses(2020))
        // Y lo que se ha deshecho aquí ya no, aunque el ordenador no se haya enterado
        val cobrada = factura("F-2027-0007", "407", cobros = listOf(cobro("x", "50", "2027-04-30", delMovil = true)))
        assertEquals(Importe.CERO, Cartera(foto(cobrada, anios = listOf(anio)), listOf(cobrar("x", f, "50"), Orden.Deshacer("y", AHORA, "x", f.citada()))).cobradoPorMeses(2027)[3])
    }

    @Test
    fun `Lo que no se puede apuntar se dice antes de guardarlo`() {
        fun no(importe: String?, fecha: String = "2027-04-30", de: Factura = f) = ReglasCobro.impedimento(de, importe?.let(::euros), dia(fecha), HOY)
        assertNull(no("407"))
        assertNull(no("0,01"))
        assertEquals("Es más de lo que se debe: quedan 407,00\u00A0€. Si te han pagado de más, apúntalo en el ordenador.", no("407,01"))
        assertEquals("Escribe el importe.", no(null))
        assertEquals("Escribe el importe.", no("0"))
        assertNotNull(no("10", "2027-05-01"))
        assertNotNull(no("10", "2010-05-01"))
        assertNotNull(no("10", de = factura("A", "100", anulada = true)))
        // También cuenta lo que ya se ha apuntado y no ha llegado
        val conOtro = Cartera(foto(f), listOf(cobrar("x", f, "400"))).factura(f.uid)!!
        assertNotNull(no("8", de = conOtro))
        assertNull(no("7", de = conOtro))
        assertEquals("Quedarán pendientes 3,00\u00A0€.", ReglasCobro.efecto(conOtro, euros("4")))
        assertEquals("Quedará cobrada del todo.", ReglasCobro.efecto(conOtro, euros("7")))
    }

    @Test
    fun `El limite de efectivo mira el total de la factura`() {
        val (efectivo, transferencia) = FormaPago(2, "Efectivo", true) to FormaPago(1, "Transferencia", false)
        assertTrue(ReglasCobro.superaLimiteEfectivo(factura("A", "1000"), efectivo))
        assertTrue(!ReglasCobro.superaLimiteEfectivo(factura("A", "999,99"), efectivo))
        assertTrue(!ReglasCobro.superaLimiteEfectivo(factura("A", "5000"), transferencia))
        assertTrue(!ReglasCobro.superaLimiteEfectivo(factura("A", "5000"), null))
        assertTrue("Con el IVA y sin quitar la retención", ReglasCobro.superaLimiteEfectivo(factura("A", "850").copy(total = euros("1000")), efectivo))
        assertTrue("Aunque solo falten cien por pagar", ReglasCobro.superaLimiteEfectivo(factura("A", "1500", cobros = listOf(cobro("1", "1400", "2027-04-02"))), efectivo))
    }

    @Test
    fun `Avisa si parece que ya se apunto`() {
        val g = factura("A", "300", cobros = listOf(cobro("1", "100", "2027-04-27"), cobro("2", "50", "2027-04-30", anulado = true)))
        assertEquals("1", ReglasCobro.parecido(g, euros("100"), HOY)?.uid)
        assertNull(ReglasCobro.parecido(g, euros("100"), HOY.plusDays(1)))
        assertNull(ReglasCobro.parecido(g, euros("50"), HOY))
        // También si aún no ha llegado al ordenador, que es cuando más fácil es olvidarse
        val c = Cartera(foto(g, f), listOf(cobrar("x", g, "80"), cobrar("y", f, "70"), cobrar("z", g, "60"), Orden.Deshacer("d", AHORA, "z", g.citada())))
        assertEquals(listOf("1", "x", null, null), listOf("100", "80", "70", "60").map { c.parecido(c.factura(g.uid)!!, euros(it), HOY)?.uid })
    }
}

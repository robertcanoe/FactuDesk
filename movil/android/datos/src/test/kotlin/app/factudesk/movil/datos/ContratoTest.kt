package app.factudesk.movil.datos

import app.factudesk.movil.datos.cifrado.Claves
import app.factudesk.movil.datos.cifrado.CodigoConexion
import app.factudesk.movil.datos.cifrado.Credencial
import app.factudesk.movil.datos.cifrado.Uso
import app.factudesk.movil.datos.cifrado.base64url
import app.factudesk.movil.datos.contrato.Empaquetado
import app.factudesk.movil.datos.contrato.Operacion
import app.factudesk.movil.datos.contrato.PaqueteClientes
import app.factudesk.movil.datos.contrato.PaqueteCobrosMovil
import app.factudesk.movil.datos.contrato.PaqueteFacturas
import app.factudesk.movil.datos.contrato.PaquetePresupuestos
import app.factudesk.movil.datos.contrato.PaqueteResumen
import app.factudesk.movil.dominio.Orden
import java.io.File
import java.io.IOException
import java.security.GeneralSecurityException
import java.util.Base64
import kotlinx.serialization.ExperimentalSerializationApi
import kotlinx.serialization.builtins.serializer
import kotlinx.serialization.descriptors.PolymorphicKind
import kotlinx.serialization.descriptors.SerialDescriptor
import kotlinx.serialization.descriptors.SerialKind
import kotlinx.serialization.descriptors.StructureKind
import kotlinx.serialization.descriptors.elementDescriptors
import kotlinx.serialization.descriptors.elementNames
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.contentOrNull
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import org.junit.Assert.assertArrayEquals
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Test

/** Que la app y el Enlace se entienden: los mismos archivos los comprueban los dos. */
@OptIn(ExperimentalSerializationApi::class)
class ContratoTest {
    private fun leer(archivo: String) = Json.parseToJsonElement(File(MOVIL, "contrato/$archivo").readText()).jsonObject

    private fun JsonObject.texto(campo: String) = getValue(campo).jsonPrimitive.content

    @Test
    fun `Los vectores se cumplen en los dos sentidos`() {
        val v = leer("vectores.json")
        val claves = Claves(Base64.getUrlDecoder().decode(v.texto("clave")))
        val sobres = v.getValue("sobres").jsonArray.map { it.jsonObject }
        assertTrue(sobres.size >= 5)
        for (s in sobres) {
            val uso = Uso.valueOf(s.texto("uso").uppercase())
            val (contenido, sobre) = listOf("contenido", "sobre").map { Base64.getDecoder().decode(s.texto(it)) }
            assertArrayEquals(contenido, claves.abrir(uso, s.texto("contexto"), sobre))
            assertArrayEquals(sobre, claves.cerrar(uso, s.texto("contexto"), contenido, s.texto("nonce").chunked(2).map { it.toInt(16).toByte() }.toByteArray()))
        }
        assertEquals(v.texto("huella"), Credencial("x", v.texto("secreto")).huella)
        val codigo = CodigoConexion.leer(v.texto("codigoConexion"))!!
        assertEquals(listOf("https://buzon.ejemplo.example", "AAECAwQFBgcICQoLDA0ODw", v.texto("clave")), listOf(codigo.servidor, codigo.codigo, codigo.clave.base64url()))
    }

    /** La otra mitad está en CifradoPruebas.cs, con los mismos textos. */
    @Test
    fun `La hora de una pregunta vuelve al ordenador igual que vino`() {
        val r = Json.decodeFromString(PaqueteCobrosMovil.Resuelta.serializer(), """{"uid":"x","estado":"POR_REVISAR","en":"2027-04-30T10:00:00.1234567+02:00"}""")
        val o = Operacion.de(Orden.Responder("00000000-0000-0000-0000-000000000001", r.en, "x", apuntar = true, r.en), null)
        assertTrue("\"pregunta\":\"2027-04-30T08:00:00.123456700Z\"" in Json.encodeToString(Operacion.serializer(), o))
    }

    @Test
    fun `Los datos tienen los mismos campos, y los mismos obligatorios, que en el esquema`() {
        val esquemas = leer("datos.schema.json").getValue("\$defs").jsonObject
        val mios = mapOf(
            "resumen" to PaqueteResumen.serializer(), "clientes" to PaqueteClientes.serializer(), "facturas" to PaqueteFacturas.serializer(), "presupuestos" to PaquetePresupuestos.serializer(),
            "cobros-movil" to PaqueteCobrosMovil.serializer(), "operacion" to Operacion.serializer(),
        )
        assertEquals(esquemas.keys, mios.keys)
        var comparados = 0

        fun buscar(referencia: String): JsonObject = referencia.removePrefix("#/\$defs/").split('/').fold(esquemas) { nodo, paso -> nodo.getValue(paso).jsonObject }

        fun comparar(donde: String, d: SerialDescriptor, puesto: JsonObject) {
            val e = puesto["\$ref"]?.let { buscar(it.jsonPrimitive.content) } ?: puesto
            val tipos = when (val t = e["type"]) {
                null -> emptyList()
                is JsonArray -> t.map { it.jsonPrimitive.content }
                else -> listOf(t.jsonPrimitive.content)
            }
            when (d.kind) {
                StructureKind.CLASS -> {
                    val campos = e.getValue("properties").jsonObject
                    assertEquals("Campos de $donde", campos.keys, d.elementNames.toSet())
                    // Los que el Enlace puede no escribir son los que aquí tienen un valor por defecto
                    for ((i, nombre) in d.elementNames.withIndex()) {
                        val puedeFaltar = "null" in (campos.getValue(nombre).jsonObject["type"] as? JsonArray).orEmpty().map { it.jsonPrimitive.content } || (campos.getValue(nombre).jsonObject["enum"] as? JsonArray).orEmpty().any { it.jsonPrimitive.contentOrNull == null }
                        assertEquals("$donde.$nombre puede faltar", puedeFaltar, d.isElementOptional(i))
                        comparar("$donde.$nombre", d.getElementDescriptor(i), campos.getValue(nombre).jsonObject)
                        comparados++
                    }
                }
                StructureKind.LIST -> comparar("$donde[]", d.getElementDescriptor(0), e.getValue("items").jsonObject)
                StructureKind.MAP -> comparar("$donde{}", d.getElementDescriptor(1), e.getValue("additionalProperties").jsonObject)
                SerialKind.ENUM -> assertEquals("Valores de $donde", e.getValue("enum").jsonArray.mapNotNull { it.jsonPrimitive.contentOrNull }.toSet(), d.elementNames.toSet())
                PolymorphicKind.OPEN, PolymorphicKind.SEALED -> error("$donde no debería ser polimórfico")
                else -> assertTrue("$donde: $tipos y ${d.kind}", tipos.first { it != "null" } in when (d.serialName.removeSuffix("?")) {
                    "kotlin.String", "Dia", "Momento" -> listOf("string")
                    "kotlin.Boolean" -> listOf("boolean")
                    else -> listOf("integer")
                })
            }
        }
        for ((nombre, s) in mios) comparar(nombre, s.descriptor, esquemas.getValue(nombre).jsonObject)
        assertTrue("Solo se han comparado $comparados campos", comparados > 100)
        assertTrue(PaqueteResumen.serializer().descriptor.elementDescriptors.count() == 8)
    }

    @Test
    fun `Un sobre solo se abre con su clave, en su sitio y entero`() {
        val raiz = ByteArray(32) { it.toByte() }
        val claves = Claves(raiz)
        val sobre = claves.cerrar(Uso.PAQUETES, Claves.dePaquete("facturas-2027", 17), "contenido".encodeToByteArray())
        assertEquals("contenido", Claves(raiz).abrir(Uso.PAQUETES, "facturas-2027|17", sobre).decodeToString())

        fun noSeAbre(con: Claves, uso: Uso, contexto: String, que: ByteArray) = assertThrows(GeneralSecurityException::class.java) { con.abrir(uso, contexto, que) }
        noSeAbre(Claves(ByteArray(32)), Uso.PAQUETES, "facturas-2027|17", sobre)
        noSeAbre(claves, Uso.DOCUMENTOS, "facturas-2027|17", sobre)
        for (otro in listOf("facturas-2027|16", "facturas-2026|17", "", "clientes|17")) noSeAbre(claves, Uso.PAQUETES, otro, sobre)
        for (i in sobre.indices) {
            noSeAbre(claves, Uso.PAQUETES, "facturas-2027|17", sobre.clone().also { it[i] = (it[i].toInt() xor 0x40).toByte() })
            noSeAbre(claves, Uso.PAQUETES, "facturas-2027|17", sobre.copyOf(i))
        }
        assertNotEquals(claves.cerrar(Uso.PAQUETES, "x", sobre).toList(), claves.cerrar(Uso.PAQUETES, "x", sobre).toList())
    }

    @Test
    fun `Un QR que no es de conexion se rechaza`() {
        val (codigo, clave) = "A".repeat(22) to "A".repeat(43)
        assertEquals("https://buzon.ejemplo.example", CodigoConexion.leer("  FACTUDESK1;https://buzon.ejemplo.example;$codigo;$clave\n")?.servidor)
        assertEquals("http://127.0.0.1:8080", CodigoConexion.leer("FACTUDESK1;http://127.0.0.1:8080;$codigo;$clave")?.servidor)
        val malos = listOf(
            "", "FACTUDESK1", "https://www.ejemplo.example/menu", "FACTUDESK2;https://buzon.ejemplo.example;$codigo;$clave", "FACTUDESK1;http://buzon.ejemplo.example;$codigo;$clave",
            "FACTUDESK1;https://buzon.ejemplo.example/otra;$codigo;$clave", "FACTUDESK1;https://yo@buzon.ejemplo.example;$codigo;$clave", "FACTUDESK1;https://buzon.ejemplo.example?a=1;$codigo;$clave",
            "FACTUDESK1;https://buzon.ejemplo.example;corto;$clave", "FACTUDESK1;https://buzon.ejemplo.example;$codigo;corta", "FACTUDESK1;file:///etc/passwd;$codigo;$clave", "FACTUDESK1;https://;$codigo;$clave",
        )
        for (malo in malos) assertNull(malo, CodigoConexion.leer(malo))
    }

    @Test
    fun `Una bomba comprimida no llena la memoria del telefono`() {
        val bomba = Empaquetado.cerrar(String.serializer(), "a".repeat(40 * 1024 * 1024))
        assertTrue(bomba.size < 100_000)
        assertThrows(IOException::class.java) { Empaquetado.abrir(String.serializer(), bomba) }
    }

    @Test
    fun `El secreto no sale al escribir la credencial en un registro`() = Credencial.nueva().let { assertTrue(it.secreto !in it.toString() && it.id in it.toString()) }
}

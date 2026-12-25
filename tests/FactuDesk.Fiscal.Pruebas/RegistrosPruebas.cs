using System.Text;
using System.Xml.Linq;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Infraestructura.BaseDatos;

namespace FactuDesk.Fiscal.Verifactu.Pruebas;

internal sealed class MarcaDePrueba : IMarcaInstalacion
{
    public string Marca { get; set; } = "equipo-1";
    public string Leer() => Marca;
}

internal static class Montaje
{
    /// <summary>Productor ficticio: la misma Ana Ejemplo que factura, como en el proyecto real.</summary>
    public static readonly DatosProductor Productor = new()
    {
        NombreRazon = "Ana Ejemplo Ficticio", Nif = "89890001K", Direccion = "C/ Inventada 1", Localidad = "14001 Córdoba", IdSistema = "01", Version = "1.0.0", FechaDeclaracion = new DateOnly(2027, 1, 1), LugarDeclaracion = "Córdoba (España)",
    };

    public static Entorno Crear(MarcaDePrueba? marca = null, EntornoAeat entorno = EntornoAeat.Pruebas, DatosProductor? productor = null) =>
        new(fiscal: e => new ModuloVerifactu(productor ?? Productor, entorno, e.Certificados, marca ?? new MarcaDePrueba(), e.Reloj));

    public static ModuloVerifactu Modulo(this Entorno e) => (ModuloVerifactu)e.Fiscal;

    public static List<RegistroFacturacion> Registros(this Entorno e, long factura) => e.Bd.Leer(s => s.Registros.DeFactura(factura).Select(r => s.Registros.Obtener(r.RegistroId)!).ToList());

    public static XElement Xml(this RegistroFacturacion r) => EsquemasAeat.LeerSeguro(r.Xml).Root!;

    /// <summary>Como si la AEAT hubiera contestado al último registro de la factura.</summary>
    public static void Responder(this Entorno e, long factura, ResultadoRegistro resultado, int? codigo = null) => e.Bd.Escribir(s =>
    {
        var registro = s.Registros.DeFactura(factura)[^1].RegistroId;
        var envio = s.Registros.IniciarEnvio(new EnvioAeat { Entorno = "PRUEBAS", IniciadoEn = e.Reloj.Ahora }, [registro]);
        s.Registros.TerminarEnvio(new EnvioAeat { Id = envio, Estado = EstadoEnvio.Respondido, TerminadoEn = e.Reloj.Ahora }, [new ResultadoLinea(registro, resultado, codigo, null)]);
    });
}

public class RegistrosPruebas
{
    /// <summary>El XML de docs/ARCHITECTURE.md §9, que se validó a mano contra el esquema oficial.</summary>
    [Fact]
    public void El_registro_de_ejemplo_del_diseno_sale_identico()
    {
        using var e = Montaje.Crear();
        e.Clientes.Guardar(e.Norte with { Nombre = "Cliente Ficticio SL" });
        var f = e.Emitir(e.Borrador(e.Norte, e.Linea("12.5", "48", descuento: "10", descripcion: "Diseño web, mantenimiento y manual impreso"), e.Linea("1", "89.95", descripcion: "x"), e.Linea("3", "14.95", "IVA_4", "x")));
        var r = Assert.Single(e.Registros(f.Id));
        var generado = r.Xml();

        var doc = File.ReadAllText(Path.Combine(HuellaPruebas.Raiz(), "docs", "ARCHITECTURE.md"));
        var ejemplo = XDocument.Parse(doc[doc.IndexOf("<sum:RegFactu", StringComparison.Ordinal)..(doc.IndexOf("</sum:RegFactuSistemaFacturacion>", StringComparison.Ordinal) + "</sum:RegFactuSistemaFacturacion>".Length)])
            .Descendants(Espacios.Informacion + "RegistroAlta").Single();
        // Cambia solo lo que no puede ser igual: el número de instalación y la descripción, que aquí junta las tres líneas.
        ejemplo.Descendants(Espacios.Informacion + "NumeroInstalacion").Single().Value = generado.Valor("SistemaInformatico/NumeroInstalacion")!;
        ejemplo.Element(Espacios.Informacion + "DescripcionOperacion")!.Value = generado.Valor("DescripcionOperacion")!;
        Assert.Equal(string.Join('\n', ejemplo.DescendantsAndSelf().Select(x => $"{x.Name.LocalName}={(x.HasElements ? "" : x.Value)}")),
            string.Join('\n', generado.DescendantsAndSelf().Select(x => $"{x.Name.LocalName}={(x.HasElements ? "" : x.Value)}")));
        Assert.Equal("9BD25B38584347A0AC19BAB6715358B38731C2DA5452B138E5F7642BF51A8EB7", r.Huella);
        Assert.Equal("https://prewww2.aeat.es/wlpl/TIKE-CONT/ValidarQR?nif=89890001K&numserie=F-2027-0001&fecha=15-01-2027&importe=808.88", r.UrlQr);
    }

    [Fact]
    public void Altas_y_anulaciones_forman_una_sola_cadena()
    {
        using var e = Montaje.Crear();
        var a = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        var b = e.Emitir(e.Borrador(e.Marta, e.Linea("1", "50")));
        e.Correcciones.Anular(b.Id, "No debió existir");
        var abono = e.Emitir(e.Facturas.Guardar(e.Correcciones.PrepararRectificativa(a.Id, QueHaPasado.DevolucionODescuento, "x") with { Lineas = [e.Linea("-1", "10")] }));
        var todos = e.Registros(a.Id).Concat(e.Registros(b.Id)).Concat(e.Registros(abono.Id)).OrderBy(r => r.Secuencia).ToList();

        Assert.Equal([1, 2, 3, 4], todos.Select(r => r.Secuencia));
        Assert.Equal("S", todos[0].Xml().Valor("Encadenamiento/PrimerRegistro"));
        for (var i = 1; i < todos.Count; i++)
        {
            Assert.Equal(todos[i - 1].Huella, todos[i].Xml().Valor("Encadenamiento/RegistroAnterior/Huella"));
            Assert.Null(todos[i].Xml().Valor("Encadenamiento/PrimerRegistro"));
        }

        Assert.Equal(("F-2027-0002", "15-01-2027"), (todos[3].Xml().Valor("Encadenamiento/RegistroAnterior/NumSerieFactura"), todos[3].Xml().Valor("Encadenamiento/RegistroAnterior/FechaExpedicionFactura")));
        Assert.Null(todos[2].UrlQr);
        Assert.Empty(e.Bd.Leer(e.Modulo().ComprobarCadenas));
        Assert.True(e.Integridad.Comprobar().Correcto);
    }

    [Fact]
    public void Un_registro_manipulado_rompe_la_cadena()
    {
        using var e = Montaje.Crear();
        for (var i = 1; i <= 3; i++) e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        using (var c = new Microsoft.Data.Sqlite.SqliteConnection(e.CadenaConexion))
        {
            c.Open();
            using var orden = c.CreateCommand();
            orden.CommandText = "DROP TRIGGER registro_no_cambia; UPDATE registro_facturacion SET xml = CAST(replace(CAST(xml AS TEXT), '121.00', '999.00') AS BLOB) WHERE secuencia = 2";
            orden.ExecuteNonQuery();
        }

        Assert.Contains("El registro 2 ", Assert.Single(e.Integridad.Comprobar().Problemas), StringComparison.Ordinal);
        Assert.Equal("F-2027-0004", e.Emitir(e.Borrador(e.Norte, e.Linea("1", "1"))).NumSerie); // Un problema en la cadena no impide facturar
    }

    [Fact]
    public void Una_sustitucion_informa_de_lo_que_sustituye()
    {
        using var e = Montaje.Crear();
        var f = e.Emitir("2027-01-20", e.Marta, [e.Linea("1", "250")], "2027-01-18");
        e.Reloj.Poner("2027-02-10");
        var r = e.Emitir(e.Facturas.Guardar(e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.IvaEquivocado, "x") with { Lineas = [e.Linea("1", "250", "IVA_10")] }));
        var x = e.Registros(r.Id).Single().Xml();
        Assert.Equal(("R1", "S", "250.00", "52.50", "F-2027-0001", "18-01-2027", "25.00"), (x.Valor("TipoFactura"), x.Valor("TipoRectificativa"), x.Valor("ImporteRectificacion/BaseRectificada"),
            x.Valor("ImporteRectificacion/CuotaRectificada"), x.Valor("FacturasRectificadas/IDFacturaRectificada/NumSerieFactura"), x.Valor("FechaOperacion"), x.Valor("CuotaTotal")));
    }

    /// <summary>R1 es para los errores de derecho, como un IVA que no era. Un precio mal escrito va con el «resto de causas»: R4.</summary>
    [Theory]
    [InlineData(QueHaPasado.ImporteEquivocado, "R4")]
    [InlineData(QueHaPasado.IvaEquivocado, "R1")]
    [InlineData(QueHaPasado.DatosDelCliente, "R4")]
    [InlineData(QueHaPasado.DevolucionODescuento, "R1")]
    public void Cada_correccion_se_comunica_con_su_clave(QueHaPasado motivo, string clave)
    {
        using var e = Montaje.Crear();
        var f = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        Assert.Equal(clave, e.Registros(e.Emitir(e.Correcciones.PrepararRectificativa(f.Id, motivo, "x")).Id).Single().Xml().Valor("TipoFactura"));
    }

    [Fact]
    public void Un_abono_va_en_negativo_y_sin_importe_rectificado()
    {
        using var e = Montaje.Crear();
        var f = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        var r = e.Emitir(e.Facturas.Guardar(e.Correcciones.PrepararRectificativa(f.Id, QueHaPasado.DevolucionODescuento, "x") with { Lineas = [e.Linea("-1", "20")] }));
        var x = e.Registros(r.Id).Single().Xml();
        Assert.Equal(("I", null, "-4.20", "-24.20"), (x.Valor("TipoRectificativa"), x.Valor("ImporteRectificacion"), x.Valor("CuotaTotal"), x.Valor("ImporteTotal")));
        Assert.Contains("importe=-24.20", e.Registros(r.Id).Single().UrlQr, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("EXENTO", null, "E1", null, null)]
    [InlineData("ISP", "S2", null, "0", "0.00")]
    [InlineData("IVA_21", "S1", null, "21", "21.00")]
    public void Cada_tratamiento_informa_solo_lo_que_la_AEAT_admite(string codigo, string? calificacion, string? exencion, string? tipo, string? cuota)
    {
        using var e = Montaje.Crear();
        var x = e.Registros(e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100", codigo))).Id).Single().Xml();
        Assert.Equal((calificacion, exencion, tipo, cuota), (x.Valor("Desglose/DetalleDesglose/CalificacionOperacion"), x.Valor("Desglose/DetalleDesglose/OperacionExenta"), x.Valor("Desglose/DetalleDesglose/TipoImpositivo"),
            x.Valor("Desglose/DetalleDesglose/CuotaRepercutida")));
    }

    [Fact]
    public void El_recargo_de_equivalencia_va_aparte_y_suma_en_la_cuota_total()
    {
        using var e = Montaje.Crear();
        var tienda = e.Clientes.Guardar(new Cliente { Nombre = "Papelería Sol", IdNumero = "X1234567L", Direccion = "C/ Ficticia 9", CodigoPostal = "14001", Localidad = "Córdoba", Provincia = "Córdoba" }).Cliente;
        var x = e.Registros(e.Emitir(e.Borrador(tienda, e.Linea("10", "20", "IVA_21_RE"))).Id).Single().Xml();
        Assert.Equal(("5.2", "10.40", "52.40", "252.40"), (x.Valor("Desglose/DetalleDesglose/TipoRecargoEquivalencia"), x.Valor("Desglose/DetalleDesglose/CuotaRecargoEquivalencia"), x.Valor("CuotaTotal"), x.Valor("ImporteTotal")));
    }

    [Fact]
    public void Los_clientes_de_fuera_se_identifican_a_su_manera()
    {
        using var e = Montaje.Crear();
        var atenas = e.Clientes.Guardar(new Cliente { Nombre = "Atenas EPE", IdTipo = "02", IdNumero = "EL123456789", Direccion = "Ermou 1", Pais = "GR" }).Cliente;
        var x = e.Registros(e.Emitir(e.Borrador(atenas, e.Linea("1", "500", "UE_SERVICIO"))).Id).Single().Xml();
        Assert.Equal(("02", "EL123456789", null, "N2"), (x.Valor("Destinatarios/IDDestinatario/IDOtro/IDType"), x.Valor("Destinatarios/IDDestinatario/IDOtro/ID"), x.Valor("Destinatarios/IDDestinatario/IDOtro/CodigoPais"),
            x.Valor("Desglose/DetalleDesglose/CalificacionOperacion")));

        var miami = e.Clientes.Guardar(new Cliente { Nombre = "Miami Inc", IdTipo = "06", IdPais = "US", IdNumero = "12-345", Direccion = "1 Ocean Dr", Pais = "US" }).Cliente;
        x = e.Registros(e.Emitir(e.Borrador(miami, e.Linea("1", "500", "FUERA_UE_SERVICIO"))).Id).Single().Xml();
        Assert.Equal(("06", "US"), (x.Valor("Destinatarios/IDDestinatario/IDOtro/IDType"), x.Valor("Destinatarios/IDDestinatario/IDOtro/CodigoPais")));
    }

    [Fact]
    public void Un_texto_con_simbolos_raros_no_rompe_el_XML()
    {
        using var e = Montaje.Crear();
        var c = e.Clientes.Guardar(e.Norte with { Nombre = "Bar & Copas <Ñoño> \"S.L.\"" }).Cliente;
        var f = e.Emitir(e.Borrador(c, e.Linea("1", "100", descripcion: "Línea\tuno\u0001\r\ndos 😀 & <b>")));
        var x = e.Registros(f.Id).Single().Xml();
        Assert.Equal(("Bar & Copas <Ñoño> \"S.L.\"", "Línea uno dos 😀 & <b>"), (x.Valor("Destinatarios/IDDestinatario/NombreRazon"), x.Valor("DescripcionOperacion")));
        Assert.Equal(500, RegistroXml.Limpio(new string('a', 900), 500).Length);
    }

    [Fact]
    public void Si_el_programa_se_reinstala_empieza_otra_cadena()
    {
        var marca = new MarcaDePrueba();
        using var e = Montaje.Crear(marca);
        var a = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        marca.Marca = "equipo-2";
        var b = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        var x = e.Registros(b.Id).Single();
        Assert.Equal((1, null, "S"), (x.Secuencia, x.HuellaAnterior, x.Xml().Valor("Encadenamiento/PrimerRegistro")));
        Assert.NotEqual(e.Registros(a.Id).Single().Xml().Valor("SistemaInformatico/NumeroInstalacion"), x.Xml().Valor("SistemaInformatico/NumeroInstalacion"));
        Assert.Equal([MotivoInstalacion.Instalacion, MotivoInstalacion.Reinstalacion], e.Bd.Leer(s => s.Registros.Instalaciones()).Select(i => i.Motivo));
        Assert.Equal([a.Id], e.Bd.Leer(s => s.Registros.Pendientes(100)).Select(r => r.FacturaId)); // Lo pendiente de la cadena anterior sale antes y por separado
    }

    [Fact]
    public void Volver_a_comunicar_usa_la_combinacion_que_toca()
    {
        using var e = Montaje.Crear();
        var f = e.Emitir(e.Borrador(e.Marta, e.Linea("1", "100")));
        (string?, string?, string?) Repetir(bool noCensado) => e.Bd.Escribir(s =>
        {
            var factura = s.Facturas.Obtener(f.Id)!;
            var r = e.Modulo().GenerarSubsanacion(s, factura, s.Emisores.Vigente()!, noCensado);
            s.Registros.Insertar(r);
            return (r.Xml().Valor("Subsanacion"), r.Xml().Valor("RechazoPrevio"), r.Xml().Valor("Destinatarios/IDDestinatario/IDOtro/IDType"));
        });

        Assert.Throws<Dominio.ReglaNegocioException>(() => Repetir(false)); // Aún sin respuesta
        e.Responder(f.Id, ResultadoRegistro.Incorrecto, 1109);
        Assert.Equal(("S", "X", null), Repetir(false));      // Nunca llegó a constar
        e.Responder(f.Id, ResultadoRegistro.AceptadoConErrores, 2001);
        Assert.Equal(("S", null, "07"), Repetir(true));      // Consta, con un dato por arreglar
        e.Responder(f.Id, ResultadoRegistro.Incorrecto, 1131);
        Assert.Equal(("S", "S", null), Repetir(false));      // Consta, pero la corrección se rechazó
        Assert.Equal(4, e.Registros(f.Id).Count);
        Assert.Empty(e.Bd.Leer(e.Modulo().ComprobarCadenas));
    }

    [Fact]
    public void Anular_lo_que_la_AEAT_no_tiene_se_dice()
    {
        using var e = Montaje.Crear();
        var rechazada = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        e.Responder(rechazada.Id, ResultadoRegistro.Incorrecto, 1109);
        e.Correcciones.Anular(rechazada.Id, "x");
        Assert.Equal("S", e.Registros(rechazada.Id)[^1].Xml().Valor("SinRegistroPrevio"));

        var pendiente = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        e.Correcciones.Anular(pendiente.Id, "x"); // El alta aún no ha salido, pero saldrá antes
        Assert.Null(e.Registros(pendiente.Id)[^1].Xml().Valor("SinRegistroPrevio"));
    }

    /// <summary>Orden HAC/1177/2024, arts. 4.b y 5. Sin un certificado válido e instalado el programa no puede usarse, y la AEAT lo repite en sus aclaraciones (apdos. 2 y 10).</summary>
    [Fact]
    public void En_produccion_no_se_emite_sin_un_certificado_que_valga()
    {
        using var e = Montaje.Crear(entorno: EntornoAeat.Produccion);
        var b = e.Borrador(e.Norte, e.Linea("1", "100"));
        void NoDeja(string contiene)
        {
            Assert.Contains(contiene, Assert.Throws<Dominio.ReglaNegocioException>(() => e.Emitir(b)).Message, StringComparison.Ordinal);
            var aviso = Assert.Single(e.Facturas.Revisar(b), a => a.Texto.Contains("certificado", StringComparison.OrdinalIgnoreCase)); // Se dice antes de emitir, y una sola vez
            Assert.Equal((NivelAviso.Impide, true), (aviso.Nivel, aviso.Texto.Contains(contiene, StringComparison.Ordinal)));
        }

        NoDeja("Falta elegir tu certificado digital");
        e.Configuracion.Cambiar(p => p.CertificadoHuella = "AA");
        NoDeja("No encontramos tu certificado digital en este ordenador");
        e.Certificados.Lista.Add(new CertificadoInfo("AA", "Ana", "89890001K", new DateOnly(2027, 1, 14), "x"));
        NoDeja("Tu certificado digital caducó el 14/01/2027");

        e.Reloj.Poner("2027-01-14"); // El último día aún vale
        var f = e.Emitir(b);
        Assert.StartsWith("https://www2.agenciatributaria.gob.es/", e.Registros(f.Id).Single().UrlQr, StringComparison.Ordinal);

        // Anular y volver a comunicar también generan registros
        e.Reloj.Poner("2027-01-15");
        e.Responder(f.Id, ResultadoRegistro.Incorrecto, 1109);
        var aeat = new ServidorAeatDePrueba(() => e.Reloj.Ahora);
        using var hacienda = new ServicioHacienda(e.Bd, e.Modulo(), e.Certificados, aeat, e.Reloj);
        Assert.All((Action[])[() => e.Correcciones.Anular(f.Id, "x"), () => hacienda.VolverAComunicar(f.Id, nifCorrecto: false)],
            accion => Assert.Contains("caducó", Assert.Throws<Dominio.ReglaNegocioException>(accion).Message, StringComparison.Ordinal));
        Assert.Single(e.Registros(f.Id));
    }

    [Fact]
    public void En_produccion_no_se_emite_sin_declaracion_ni_para_otro()
    {
        using var sinDeclaracion = Montaje.Crear(entorno: EntornoAeat.Produccion, productor: Montaje.Productor with { FechaDeclaracion = null, IdSistema = "ñ1" });
        Assert.Contains("Código del programa, Fecha y lugar de la declaración", sinDeclaracion.Bd.Leer(sinDeclaracion.Modulo().PorQueNoSePuedeEmitir), StringComparison.Ordinal);
        using var deOtro = Montaje.Crear(entorno: EntornoAeat.Produccion, productor: Montaje.Productor with { Nif = "12345678Z" });
        Assert.Contains("uso propio", deOtro.Bd.Leer(deOtro.Modulo().PorQueNoSePuedeEmitir), StringComparison.Ordinal);
    }

    [Fact]
    public void La_edicion_de_pruebas_avisa_del_certificado_y_del_reloj_sin_impedir()
    {
        using var e = Montaje.Crear();
        List<string> Avisos()
        {
            Assert.Null(e.Bd.Leer(e.Modulo().PorQueNoSePuedeEmitir));
            return [.. e.Bd.Leer(e.Modulo().Avisos).Select(a => $"{a.Nivel}: {a.Texto}")];
        }

        Assert.Equal(["Atencion: Falta elegir tu certificado digital. Está en Configuración, Hacienda. Mientras tanto, la factura quedará por comunicar."], Avisos());
        e.Certificados.Lista.Add(new CertificadoInfo("AA", "Ana", "89890001K", new DateOnly(2027, 1, 14), "x"));
        e.Configuracion.Cambiar(p => { p.CertificadoHuella = "AA"; p.DesfaseReloj = 7300; });
        Assert.Equal(["Atencion: Tu certificado digital caducó el 14/01/2027. Renuévalo y elige el nuevo en Configuración, Hacienda. Mientras tanto, la factura quedará por comunicar.", "Atencion: La última vez que hablamos con Hacienda, el reloj de tu ordenador iba 2 horas adelantado. Compruébalo."], Avisos());
        e.Reloj.Poner("2027-01-14");
        e.Configuracion.Cambiar(p => p.DesfaseReloj = -30);
        Assert.Equal(["Correcto: Certificado válido"], Avisos());
    }

    [Fact]
    public void Un_XML_que_no_cumple_el_esquema_no_pasa()
    {
        var mal = new XElement(Espacios.Informacion + "RegistroAlta", new XElement(Espacios.Informacion + "IDVersion", "2.0"));
        Assert.Throws<EsquemaException>(() => EsquemasAeat.Validar(mal));
        Assert.Throws<EsquemaException>(() => EsquemasAeat.Validar(new XElement("Desconocido")));
        Assert.Throws<System.Xml.XmlException>(() => EsquemasAeat.LeerSeguro(Encoding.UTF8.GetBytes("<!DOCTYPE a [<!ENTITY x SYSTEM \"file:///etc/passwd\">]><a>&x;</a>")));
    }
}

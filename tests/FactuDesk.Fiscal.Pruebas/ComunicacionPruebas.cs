using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Infraestructura.Seguridad;

namespace FactuDesk.Fiscal.Verifactu.Pruebas;

/// <summary>El programa contra una imitación de la AEAT. Con la de verdad hay que probarlo aparte: hace falta un certificado (docs/EXPERIMENTS.md, E1).</summary>
public class ComunicacionPruebas
{
    private sealed class Banco : IDisposable
    {
        public Banco(MarcaDePrueba? marca = null, int maximo = 1000)
        {
            E = Montaje.Crear(marca);
            Aeat = new ServidorAeatDePrueba(() => E.Reloj.Ahora);
            Hacienda = new ServicioHacienda(E.Bd, E.Modulo(), E.Certificados, Aeat, E.Reloj) { MaximoPorEnvio = maximo };
            E.Certificados.Lista.Add(new CertificadoInfo("AA", "Ana Ejemplo Ficticio", "89890001K", new DateOnly(2030, 1, 1), "Pruebas"));
            E.Configuracion.Cambiar(p => p.CertificadoHuella = "AA");
        }

        public Entorno E { get; }
        public ServidorAeatDePrueba Aeat { get; }
        public ServicioHacienda Hacienda { get; }

        public long Factura(Dominio.Clientes.Cliente? c = null) => E.Emitir(E.Borrador(c ?? E.Norte, E.Linea("1", "100"))).Id;

        public Task<Comunicacion> Comunicar(bool yaMismo = false) => Hacienda.ComunicarAsync(yaMismo, TestContext.Current.CancellationToken);

        public void Pasan(int segundos) => E.Reloj.Ahora = E.Reloj.Ahora.AddSeconds(segundos);

        public SituacionHacienda Situacion(long factura) => E.Facturas.Resumen(factura)!.Hacienda;

        public void Dispose()
        {
            Hacienda.Dispose();
            E.Dispose();
        }
    }

    [Fact]
    public async Task Lo_emitido_se_comunica_en_orden_y_una_sola_vez()
    {
        using var b = new Banco();
        var ids = new[] { b.Factura(), b.Factura(), b.Factura() };
        Assert.Equal(SituacionHacienda.EnEspera, b.Situacion(ids[0]));
        var r = await b.Comunicar();
        Assert.Equal((FinComunicacion.Comunicado, 3, 0), (r.Fin, r.Comunicadas, r.Pendientes));
        Assert.All(ids, id => Assert.Equal(SituacionHacienda.Comunicada, b.Situacion(id)));
        Assert.Equal(["F-2027-0001", "F-2027-0002", "F-2027-0003"], b.Aeat.Recibidos.Single().Descendants(Espacios.Informacion + "RegistroAlta").Select(x => x.Valor("IDFactura/NumSerieFactura")));
        Assert.Empty(b.Aeat.Recibidos.Single().Descendants(Espacios.Informacion + "RemisionVoluntaria"));
        Assert.Equal(FinComunicacion.NadaPendiente, (await b.Comunicar()).Fin);
        Assert.Equal(1, b.Aeat.Envios);
        Assert.NotNull(b.E.Bd.Leer(s => s.Registros.DeFactura(ids[0])).Single().Csv);
    }

    [Fact]
    public async Task Se_envia_byte_a_byte_lo_que_se_guardo()
    {
        using var b = new Banco();
        var registro = b.E.Registros(b.Factura()).Single();
        var mensaje = Mensajes.Envio("Ana & Ejemplo", "89890001K", [registro.Xml], true);
        Assert.True(mensaje.AsSpan().IndexOf(registro.Xml) > 0);
        Assert.Contains("<sum1:NombreRazon>Ana &amp; Ejemplo</sum1:NombreRazon>", Encoding.UTF8.GetString(mensaje), StringComparison.Ordinal);
        EsquemasAeat.Validar(EsquemasAeat.LeerSeguro(mensaje).Root!.Element(Espacios.Sobre + "Body")!.Elements().Single());
        await b.Comunicar();
        Assert.Equal(registro.Huella, b.Aeat.Registro[("F-2027-0001", "15-01-2027")].Xml.Valor("Huella"));
    }

    [Fact]
    public async Task Respeta_el_ritmo_que_marca_la_AEAT()
    {
        using var b = new Banco();
        b.Aeat.Espera = 90;
        b.Factura();
        await b.Comunicar();
        b.Factura();
        b.Pasan(60);
        var r = await b.Comunicar(yaMismo: true); // Ni aunque el usuario tenga prisa
        Assert.Equal((FinComunicacion.Esperando, b.E.Reloj.Ahora.AddSeconds(30)), (r.Fin, r.ProximoIntento));
        b.Pasan(30);
        Assert.Equal(FinComunicacion.Comunicado, (await b.Comunicar()).Fin);
    }

    [Fact]
    public async Task Sin_conexion_se_sigue_facturando_y_se_reintenta_cada_vez_mas_tarde()
    {
        using var b = new Banco();
        b.Aeat.SinConexion = true;
        var id = b.Factura();
        int[] minutos = [1, 5, 15, 30, 60, 60];
        foreach (var m in minutos)
        {
            var r = await b.Comunicar();
            Assert.Equal((FinComunicacion.SinConexion, b.E.Reloj.Ahora.AddMinutes(m)), (r.Fin, r.ProximoIntento));
            b.Pasan((m * 60) - 1);
            Assert.Equal(FinComunicacion.Esperando, (await b.Comunicar()).Fin);
            b.Pasan(1);
        }

        b.Factura(); // Se puede seguir facturando
        Assert.Equal((SituacionHacienda.EnEspera, 2), (b.Situacion(id), b.Hacienda.Situacion().Pendientes));
        Assert.Contains("No hemos podido hablar", b.Hacienda.Situacion().UltimoProblema!.Titulo, StringComparison.Ordinal);
        b.Aeat.SinConexion = false;
        Assert.Equal((FinComunicacion.Comunicado, 2), (await b.Comunicar(yaMismo: true) is var fin ? (fin.Fin, fin.Comunicadas) : default));
        Assert.Equal("S", b.Aeat.Recibidos.Single().Descendants(Espacios.Informacion + "Incidencia").Single().Value); // Se dice que no pudo salir a su hora
        Assert.Null(b.Hacienda.Situacion().UltimoProblema);
    }

    [Fact]
    public async Task Si_se_pierde_la_respuesta_se_averigua_que_ya_constaba()
    {
        using var b = new Banco();
        var id = b.Factura();
        b.Aeat.PierdeLaRespuesta = true;
        Assert.Equal(FinComunicacion.SinConexion, (await b.Comunicar()).Fin);
        Assert.Equal(SituacionHacienda.EnEspera, b.Situacion(id));
        b.Pasan(60);
        var r = await b.Comunicar();
        Assert.Equal((FinComunicacion.Comunicado, 0), (r.Fin, r.ConProblemas.Count));
        Assert.Equal((SituacionHacienda.Comunicada, 1), (b.Situacion(id), b.Aeat.Consultas));
    }

    [Fact]
    public async Task Lo_mismo_con_una_anulacion_cuya_respuesta_se_pierde()
    {
        using var b = new Banco();
        var id = b.Factura();
        await b.Comunicar();
        b.E.Correcciones.Anular(id, "x");
        b.Pasan(60);
        b.Aeat.PierdeLaRespuesta = true;
        await b.Comunicar();
        b.Pasan(60);
        Assert.Empty((await b.Comunicar()).ConProblemas);
        Assert.Equal(SituacionHacienda.Comunicada, b.Situacion(id));
        Assert.Equal("Anulado", b.Aeat.Registro[("F-2027-0001", "15-01-2027")].Estado);
    }

    [Fact]
    public async Task Si_la_AEAT_tiene_otra_factura_con_ese_numero_se_dice_y_no_se_da_por_buena()
    {
        using var b = new Banco();
        using var otro = Montaje.Crear();
        otro.Emitir(otro.Borrador(otro.Marta, otro.Linea("1", "999")));
        b.Aeat.Registro[("F-2027-0001", "15-01-2027")] = (otro.Registros(otro.Facturas.Listar(new FiltroFacturas())[0].Id).Single().Xml(), "Correcto", null, null);
        var id = b.Factura();
        Assert.Equal([id], (await b.Comunicar()).ConProblemas);
        Assert.Contains("otra factura con este número", b.Hacienda.Problema(id)!.Problema.Titulo, StringComparison.Ordinal);

        // Aunque antes se perdiera una respuesta, se compara la huella: no basta con que diga «duplicada».
        b.E.Reloj.Ahora = b.E.Reloj.Ahora.AddHours(1);
        using var c = new Banco();
        c.Aeat.Registro[("F-2027-0001", "15-01-2027")] = b.Aeat.Registro[("F-2027-0001", "15-01-2027")];
        c.Aeat.SinConexion = true;
        var suya = c.Factura();
        await c.Comunicar();
        c.Aeat.SinConexion = false;
        Assert.Equal([suya], (await c.Comunicar(yaMismo: true)).ConProblemas);
    }

    [Fact]
    public async Task Un_cliente_fuera_del_censo_se_resuelve_sin_tecnicismos()
    {
        using var b = new Banco();
        b.Aeat.FueraDelCenso.Add("12345678Z");
        var id = b.Factura(b.E.Marta);
        await b.Comunicar();
        Assert.Equal(SituacionHacienda.Rechazada, b.Situacion(id));
        var p = Assert.Single(b.Hacienda.Situacion().PorResolver);
        Assert.Equal(("Hacienda no encuentra a tu cliente", true), (p.Problema.Titulo, p.Rechazada));
        Assert.Contains(SalidaHacienda.ElNifEsCorrecto, p.Problema.Salidas);
        Assert.DoesNotContain("1109", p.Problema.Explicacion, StringComparison.Ordinal); // El código solo va en el detalle
        Assert.Contains("1109", p.Problema.Detalle, StringComparison.Ordinal);

        b.Hacienda.VolverAComunicar(id, nifCorrecto: true);
        b.Pasan(60);
        await b.Comunicar();
        Assert.Equal(SituacionHacienda.Revisar, b.Situacion(id));
        Assert.Contains("No corre prisa", b.Hacienda.Problema(id)!.Problema.Explicacion, StringComparison.Ordinal);

        b.Aeat.FueraDelCenso.Clear(); // Ya figura
        b.Hacienda.VolverAComunicar(id, nifCorrecto: false);
        b.Pasan(60);
        await b.Comunicar();
        Assert.Equal(SituacionHacienda.Comunicada, b.Situacion(id));
        Assert.Empty(b.Hacienda.Situacion().PorResolver);
        Assert.Empty(b.E.Bd.Leer(b.E.Modulo().ComprobarCadenas));
    }

    /// <summary>Lo que Hacienda rechazó se arregla con la factura que la sustituye. Desde que se emite, cuenta la nueva: la primera ya no está por revisar.</summary>
    [Fact]
    public async Task Una_factura_rechazada_y_ya_sustituida_no_sigue_por_revisar()
    {
        using var b = new Banco();
        List<long> PorRevisar()
        {
            var ids = b.Hacienda.Situacion().PorResolver.Select(p => p.FacturaId).ToList();
            Assert.Equal(ids.Count > 0, b.E.Inicio.Resumen().Avisos.Any(a => a.Accion == Aplicacion.Inicio.AccionAviso.VerHacienda)); // Inicio y Hacienda dicen lo mismo
            Assert.All(b.E.Facturas.Listar(new FiltroFacturas()), f => Assert.Equal(ids.Contains(f.Id), b.Hacienda.Problema(f.Id) is not null)); // Y cada factura, también
            return ids;
        }

        b.Aeat.FueraDelCenso.Add("12345678Z");
        var (conAbono, id) = (b.Factura(b.E.Marta), b.Factura(b.E.Marta));
        await b.Comunicar();
        Assert.Equal([conAbono, id], PorRevisar());
        b.E.Emitir(b.E.Facturas.Guardar(b.E.Correcciones.PrepararRectificativa(conAbono, QueHaPasado.DevolucionODescuento, "x") with { Lineas = [b.E.Linea("-1", "10")] }));
        Assert.Equal([conAbono, id], PorRevisar()); // Un descuento no arregla el NIF

        b.E.Clientes.Guardar(b.E.Marta with { IdNumero = "87654321X" });
        var nueva = b.E.Emitir(b.E.Correcciones.PrepararRectificativa(id, QueHaPasado.DatosDelCliente, "")).Id;
        Assert.Equal([conAbono], PorRevisar());
        Assert.Equal(2, b.Hacienda.Situacion().Pendientes);
        b.Aeat.FueraDelCenso.Add("87654321X"); // Tampoco era ese: ahora la que hay que revisar es la nueva
        b.Pasan(60);
        await b.Comunicar();
        Assert.Contains(nueva, PorRevisar());
        Assert.DoesNotContain(id, PorRevisar());
        Assert.Equal(SituacionHacienda.Rechazada, b.Situacion(id)); // Lo que pasó no se borra

        b.E.Correcciones.Anular(nueva, "No era eso"); // Sin la nueva, la primera vuelve a contar
        Assert.Contains(id, PorRevisar());
    }

    /// <summary>Aceptada con la hora desajustada: no hay nada que hacer con la factura, así que no se pide.</summary>
    [Fact]
    public void Una_factura_aceptada_con_la_hora_desajustada_no_esta_por_revisar()
    {
        using var b = new Banco();
        b.E.Responder(b.Factura(), ResultadoRegistro.AceptadoConErrores, 2004);
        Assert.Empty(b.Hacienda.Situacion().PorResolver);
        Assert.DoesNotContain(b.E.Inicio.Resumen().Avisos, a => a.Accion == Aplicacion.Inicio.AccionAviso.VerHacienda);
    }

    [Fact]
    public async Task Una_empresa_fuera_del_censo_no_se_marca_como_no_censada()
    {
        using var b = new Banco();
        b.Aeat.FueraDelCenso.Add("B12345674");
        var id = b.Factura();
        await b.Comunicar();
        Assert.DoesNotContain(SalidaHacienda.ElNifEsCorrecto, b.Hacienda.Problema(id)!.Problema.Salidas); // La AEAT solo lo admite para personas (error 1131)
    }

    [Theory]
    [InlineData("Codigo[4112].El titular del certificado debe ser Obligado Emisión, Colaborador Social, Apoderado o Sucesor.", null, "no acepta tu certificado", false)]
    [InlineData("Codigo[4104].Error en la cabecera: el valor del campo NIF del bloque ObligadoEmision no está identificado.", null, "no reconoce tus datos", false)]
    [InlineData("Codigo[4134].Servicio no activo.", null, "no está disponible", true)]
    [InlineData("Codigo[4102].El XML no cumple el esquema.", null, "ha rechazado el envío", false)]
    [InlineData(null, HttpStatusCode.Forbidden, "no acepta tu certificado", false)]
    [InlineData(null, HttpStatusCode.BadGateway, "No hemos podido hablar", true)]
    public async Task Si_se_rechaza_el_envio_entero_nada_se_pierde(string? fallo, HttpStatusCode? http, string titulo, bool seArreglaSolo)
    {
        using var b = new Banco();
        (b.Aeat.Fallo, b.Aeat.CodigoHttp) = (fallo, http);
        var id = b.Factura();
        var r = await b.Comunicar();
        Assert.Contains(titulo, r.Problema!.Titulo, StringComparison.Ordinal);
        Assert.Equal((1, SituacionHacienda.EnEspera), (r.Pendientes, b.Situacion(id)));
        Assert.Contains(titulo, b.Hacienda.Situacion().UltimoProblema!.Titulo, StringComparison.Ordinal);
        Assert.Equal(seArreglaSolo, b.Hacienda.Situacion().UltimoProblema!.SeArreglaSolo);
        (b.Aeat.Fallo, b.Aeat.CodigoHttp) = (null, null);
        Assert.Equal(1, (await b.Comunicar(yaMismo: true)).Comunicadas);
    }

    [Fact]
    public async Task Sin_certificado_no_se_envia_nada()
    {
        using var b = new Banco();
        b.Factura();
        b.E.Certificados.Lista.Clear();
        Assert.Equal(FinComunicacion.SinCertificado, (await b.Comunicar()).Fin);
        b.E.Configuracion.Cambiar(p => p.CertificadoHuella = null);
        Assert.Equal(FinComunicacion.SinCertificado, (await b.Comunicar()).Fin);
        Assert.Equal(0, b.Aeat.Envios);
    }

    [Fact]
    public async Task Si_el_programa_se_cierra_a_mitad_del_envio_se_repite_al_abrir()
    {
        using var b = new Banco();
        var id = b.Factura();
        b.E.Bd.Escribir(s => s.Registros.IniciarEnvio(new EnvioAeat { Entorno = "PRUEBAS", IniciadoEn = b.E.Reloj.Ahora }, [s.Registros.Pendientes(10)[0].Id]));
        Assert.Equal(FinComunicacion.Esperando, (await b.Comunicar()).Fin);
        Assert.Equal(FinComunicacion.Comunicado, (await b.Comunicar(yaMismo: true)).Fin);
        Assert.Equal(SituacionHacienda.Comunicada, b.Situacion(id));
    }

    [Fact]
    public async Task Los_envios_grandes_se_parten_y_dos_peticiones_a_la_vez_no_se_pisan()
    {
        using var b = new Banco(maximo: 2);
        for (var i = 0; i < 5; i++) b.Factura();
        var r = await Task.WhenAll(b.Comunicar(), b.Comunicar(), b.Comunicar());
        Assert.Equal([2, 2, 0], r.Select(x => x.Comunicadas).OrderDescending()); // Con un mensaje lleno no hay que esperar; con uno a medias, sí
        b.Pasan(60);
        Assert.Equal((1, 0), (await b.Comunicar() is var fin ? (fin.Comunicadas, fin.Pendientes) : default));
        Assert.Equal(5, b.Aeat.Registro.Count);
        Assert.Equal([2, 2, 1], b.Aeat.Recibidos.Select(m => m.Elements(Espacios.Envio + "RegistroFactura").Count()));
    }

    [Fact]
    public async Task Tras_reinstalar_cada_cadena_va_en_su_envio()
    {
        var marca = new MarcaDePrueba();
        using var b = new Banco(marca);
        b.Factura();
        marca.Marca = "otra";
        b.Factura();
        Assert.Equal((1, 1), (await b.Comunicar() is var r ? (r.Comunicadas, r.Pendientes) : default));
        b.Pasan(60);
        Assert.Equal((1, 0), (await b.Comunicar() is var t ? (t.Comunicadas, t.Pendientes) : default));
        Assert.All(b.Aeat.Registro.Values, v => Assert.Equal("Correcto", v.Estado)); // Ninguna repite «primer registro»
    }

    [Fact]
    public async Task Aprende_de_la_AEAT_si_el_reloj_va_mal()
    {
        using var b = new Banco();
        b.Aeat.Hora = () => b.E.Reloj.Ahora.AddHours(-2);
        b.Factura();
        await b.Comunicar();
        Assert.Contains(b.E.Bd.Leer(b.E.Modulo().Avisos), a => a.Texto.Contains("2 horas adelantado", StringComparison.Ordinal));
    }

    [Fact]
    public async Task La_consulta_trae_todas_las_paginas_y_los_datos_completos()
    {
        using var b = new Banco();
        for (var i = 0; i < 5; i++) b.Factura();
        var noviembre = b.E.Emitir("2027-01-15", b.E.Marta, [b.E.Linea("1", "50", "IVA_10", "Reparación")], "2026-11-30");
        await b.Comunicar();
        b.Aeat.TamanoPagina = 2;
        var enero = await b.Hacienda.ConsultarMesAsync(2027, 1, cancelacion: TestContext.Current.CancellationToken);
        Assert.Equal((5, 3), (enero.Count, b.Aeat.Consultas));
        var r = Assert.Single(await b.Hacienda.ConsultarMesAsync(2026, 11, cancelacion: TestContext.Current.CancellationToken)); // Está en el mes del trabajo
        Assert.Equal((noviembre.NumSerie, new DateOnly(2026, 11, 30), "Marta Gil Pérez", "12345678Z", "NIF", 55m, 5m, "Reparación", "F1"),
            (r.NumSerie, r.FechaOperacion, r.ClienteNombre, r.ClienteIdNumero, r.ClienteIdTipo, r.ImporteTotal, r.CuotaTotal, r.Descripcion, r.TipoFactura));
        Assert.Equal(("S1", 10m, 50m, 5m), (r.Desglose[0].Calificacion, r.Desglose[0].Tipo, r.Desglose[0].Base, r.Desglose[0].Cuota));
        Assert.Equal(b.E.Registros(noviembre.Id).Single().Huella, r.Huella);
        Assert.Empty(await b.Hacienda.ConsultarMesAsync(2027, 1, desde: new DateOnly(2027, 1, 16), cancelacion: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Comprueba_el_NIF_de_un_cliente_y_si_no_puede_no_molesta()
    {
        using var b = new Banco();
        var ct = TestContext.Current.CancellationToken;
        b.Aeat.Censo["12345678Z"] = ("IDENTIFICADO", "GIL PEREZ MARTA");
        b.Aeat.Censo["B12345674"] = ("IDENTIFICADO-REVOCADO", "ESTUDIO NORTE SL");
        b.Aeat.Censo["00000000T"] = ("NO IDENTIFICADO-SIMILAR", "OTRO NOMBRE");
        Assert.Equal(new RespuestaNif(ResultadoNif.Identificado, "GIL PEREZ MARTA"), await b.Hacienda.ComprobarNifAsync("12345678Z", "Marta Gil Pérez", ct));
        Assert.Equal(ResultadoNif.Revocado, (await b.Hacienda.ComprobarNifAsync("B12345674", "Estudio Norte SL", ct))!.Resultado);
        Assert.Equal(ResultadoNif.Parecido, (await b.Hacienda.ComprobarNifAsync("00000000T", "X", ct))!.Resultado);
        Assert.Equal(ResultadoNif.NoIdentificado, (await b.Hacienda.ComprobarNifAsync("X1234567L", "X", ct))!.Resultado);
        Assert.Null(await b.Hacienda.ComprobarNifAsync("mal", "X", ct));
        b.Aeat.SinConexion = true;
        Assert.Null(await b.Hacienda.ComprobarNifAsync("12345678Z", "X", ct));
    }

    [Fact]
    public async Task El_certificado_se_prueba_con_una_consulta_que_no_cambia_nada()
    {
        using var b = new Banco();
        var ct = TestContext.Current.CancellationToken;
        Assert.Null(await b.Hacienda.ProbarCertificadoAsync("AA", ct));
        Assert.Contains("no acepta tu certificado", (await b.Hacienda.ProbarCertificadoAsync("no-existe", ct))!.Titulo, StringComparison.Ordinal);
        b.Aeat.SinConexion = true;
        Assert.Contains("No hemos podido hablar", (await b.Hacienda.ProbarCertificadoAsync("AA", ct))!.Titulo, StringComparison.Ordinal);
        Assert.Equal(0, b.Aeat.Envios);
    }

    /// <summary>HTTPS de verdad, en este mismo equipo: se presenta el certificado, y el mensaje llega como pide SOAP 1.1.</summary>
    [Fact]
    public async Task El_transporte_presenta_el_certificado_y_envia_SOAP()
    {
        using var delCliente = CertificadosDePrueba.Propio("Ana Ejemplo");
        var (r, sujeto, texto) = await HablarAsync(delCliente);
        Assert.Equal((HttpStatusCode.OK, "ok", new DateTimeOffset(2027, 1, 15, 9, 20, 30, TimeSpan.Zero)), (r.Codigo, Encoding.ASCII.GetString(r.Cuerpo), r.FechaServidor));
        Assert.Equal("CN=Ana Ejemplo", sujeto);
        Assert.StartsWith("POST /servicio HTTP/1.1", texto, StringComparison.Ordinal);
        Assert.Contains("Content-Type: text/xml; charset=utf-8", texto, StringComparison.Ordinal);
        Assert.Contains("SOAPAction: \"\"", texto, StringComparison.Ordinal);
        Assert.EndsWith("<hola>ñ</hola>", texto, StringComparison.Ordinal);
    }

    /// <summary>
    /// Como el de verdad: instalado en el almacén del usuario y sin poder sacar su clave de ahí. Es de mentira y se quita al acabar; aun así, solo se
    /// hace en la integración continua, para no tocar los certificados de nadie.
    /// </summary>
    [Fact]
    public async Task Un_certificado_instalado_en_el_sistema_sirve_sin_poder_exportarlo()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("CI") == "true", "Solo en la integración continua");
        using var clave = RSA.Create(2048);
        var peticion = new CertificateRequest("CN=EJEMPLO FICTICIO ANA - 89890001K, SERIALNUMBER=IDCES-89890001K, C=ES", clave, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        peticion.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.2")], critical: false));
        using var firmado = peticion.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        using var instalado = X509CertificateLoader.LoadPkcs12(firmado.Export(X509ContentType.Pfx), null, X509KeyStorageFlags.UserKeySet | X509KeyStorageFlags.PersistKeySet);
        using var almacen = new X509Store(StoreName.My, StoreLocation.CurrentUser);
        almacen.Open(OpenFlags.ReadWrite);
        almacen.Add(instalado);
        try
        {
            var sistema = new CertificadosDelSistema();
            var c = Assert.Single(sistema.Disponibles(), x => x.Huella == instalado.Thumbprint);
            Assert.Equal(("EJEMPLO FICTICIO ANA", "89890001K"), (c.Titular, c.Nif));
            using var abierto = sistema.Abrir(c.Huella)!;
            if (OperatingSystem.IsWindows())
            {
                using var suya = abierto.GetRSAPrivateKey()!;
                Assert.ThrowsAny<CryptographicException>(() => suya.ExportParameters(includePrivateParameters: true));
            }

            var (r, sujeto, _) = await HablarAsync(abierto);
            Assert.Equal(HttpStatusCode.OK, r.Codigo);
            Assert.Contains("89890001K", sujeto, StringComparison.Ordinal);
        }
        finally
        {
            almacen.Remove(instalado);
        }

        Assert.Null(new CertificadosDelSistema().Buscar(instalado.Thumbprint));
    }

    /// <summary>Un servidor que exige el certificado del cliente, como el de la AEAT, y dice quién ha llamado y qué ha enviado.</summary>
    private static async Task<(RespuestaHttp Respuesta, string Sujeto, string Recibido)> HablarAsync(X509Certificate2 delCliente)
    {
        var ct = TestContext.Current.CancellationToken;
        using var delServidor = CertificadosDePrueba.Propio("servidor");
        using var escucha = new TcpListener(IPAddress.Loopback, 0);
        escucha.Start();
        var servidor = Task.Run(async () =>
        {
            using var conexion = await escucha.AcceptTcpClientAsync(ct);
            await using var tls = new SslStream(conexion.GetStream(), false, (_, c, _, _) => c?.GetCertHashString() == delCliente.Thumbprint);
            await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = delServidor, ClientCertificateRequired = true, EnabledSslProtocols = SslProtocols.None }, ct);
            var recibido = new MemoryStream();
            var trozo = new byte[4096];
            while (!Encoding.UTF8.GetString(recibido.ToArray()).EndsWith("</hola>", StringComparison.Ordinal))
            {
                var n = await tls.ReadAsync(trozo, ct);
                if (n == 0) break;
                recibido.Write(trozo, 0, n);
            }

            await tls.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nDate: Fri, 15 Jan 2027 09:20:30 GMT\r\nContent-Length: 2\r\nConnection: close\r\n\r\nok"), ct);
            return (tls.RemoteCertificate!.Subject, Encoding.UTF8.GetString(recibido.ToArray()));
        }, ct);

        var direccion = new Uri($"https://localhost:{((IPEndPoint)escucha.LocalEndpoint).Port}/servicio");
        var r = await new TransporteHttps((_, c, _, _) => c?.GetCertHashString() == delServidor.Thumbprint).EnviarAsync(direccion, "<hola>ñ</hola>"u8.ToArray(), delCliente, ct);
        var (sujeto, texto) = await servidor;
        return (r, sujeto, texto);
    }

    [Fact]
    public async Task No_se_fia_de_un_servidor_con_un_certificado_cualquiera_ni_habla_sin_cifrar()
    {
        var ct = TestContext.Current.CancellationToken;
        using var delServidor = CertificadosDePrueba.Propio("impostor");
        using var delCliente = CertificadosDePrueba.Propio("Ana Ejemplo");
        using var escucha = new TcpListener(IPAddress.Loopback, 0);
        escucha.Start();
        var servidor = Task.Run(async () =>
        {
            using var conexion = await escucha.AcceptTcpClientAsync(ct);
            await using var tls = new SslStream(conexion.GetStream(), false, (_, c, _, _) => c is null);
            await Assert.ThrowsAnyAsync<Exception>(async () =>
            {
                await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = delServidor }, ct);
                Assert.NotEqual(0, await tls.ReadAsync(new byte[1], ct));
            });
        }, ct);
        var transporte = new TransporteHttps();
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => transporte.EnviarAsync(new Uri($"https://localhost:{((IPEndPoint)escucha.LocalEndpoint).Port}/"), [1], delCliente, ct));
        Assert.IsType<AuthenticationException>(error.InnerException);
        await servidor;
        await Assert.ThrowsAsync<ArgumentException>(() => transporte.EnviarAsync(new Uri("http://localhost/"), [1], delCliente, ct));
    }
}

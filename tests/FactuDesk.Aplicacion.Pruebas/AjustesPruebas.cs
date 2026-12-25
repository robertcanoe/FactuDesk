using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Aplicacion.Facturas;
using FactuDesk.Aplicacion.Inicio;
using FactuDesk.Aplicacion.Seguridad;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Articulos;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Emisor;
using static FactuDesk.Pruebas.Entorno;

namespace FactuDesk.Aplicacion.Pruebas;

public class AjustesPruebas
{
    [Fact]
    public void Mis_datos_guardan_una_version_solo_si_cambian()
    {
        using var e = new Entorno();
        var primera = e.Configuracion.Emisor()!.Id;
        Assert.Equal(primera, e.Configuracion.GuardarEmisor(Ana).Id);
        Assert.NotEqual(primera, e.Configuracion.GuardarEmisor(Ana with { Logo = [1, 2, 3] }).Id);
        Assert.Equal("ES9121000418450200051332", e.Configuracion.GuardarEmisor(Ana with { Iban = "es91 2100 0418 4502 0005 1332" }).Iban);
        e.Emitir(e.Borrador(e.Norte, e.Linea("1", "1")));
        Assert.Contains("otro NIF", Assert.Throws<ReglaNegocioException>(() => e.Configuracion.GuardarEmisor(Ana with { Nif = "12345678Z" })).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Un_territorio_no_cubierto_se_dice_antes_de_empezar()
    {
        using var e = new Entorno(conDatos: false);
        var error = Assert.Throws<ReglaNegocioException>(() => e.Configuracion.GuardarEmisor(Ana with { Provincia = "Bizkaia" }));
        Assert.Equal("Provincia", Assert.Single(error.Errores).Campo);
        Assert.Null(e.Configuracion.Emisor());
    }

    [Fact]
    public void El_IVA_habitual_no_se_puede_esconder()
    {
        using var e = new Entorno();
        Assert.Throws<ReglaNegocioException>(() => e.Configuracion.MostrarTratamiento(e.Tratamiento["IVA_21"], false));
        e.Configuracion.MostrarTratamiento(e.Tratamiento["ISP"], true);
        Assert.Contains(e.Configuracion.Tratamientos(soloVisibles: true), t => t.Codigo == "ISP");
        e.Configuracion.GuardarPerfil(new PerfilFiscal { TratamientoHabitual = "UE_SERVICIO" });
        Assert.Contains(e.Configuracion.Tratamientos(soloVisibles: true), t => t.Codigo == "UE_SERVICIO");
    }

    [Fact]
    public void Las_formas_de_pago_se_pueden_ajustar()
    {
        using var e = new Entorno();
        e.Configuracion.GuardarFormaPago(new Dominio.Series.FormaPago { Nombre = "Bizum", Orden = 9 });
        var bizum = e.Configuracion.FormasPago().Single(f => f.Nombre == "Bizum");
        Assert.Equal("Bizum", bizum.TextoFactura);
        e.Configuracion.GuardarFormaPago(bizum with { Activa = false });
        Assert.DoesNotContain(e.Configuracion.FormasPago(), f => f.Nombre == "Bizum");
        Assert.Throws<ReglaNegocioException>(() => e.Configuracion.GuardarFormaPago(e.Configuracion.FormasPago()[0] with { Activa = false }));
        Assert.Throws<ReglaNegocioException>(() => e.Configuracion.GuardarFormaPago(new Dominio.Series.FormaPago { Nombre = " " }));
    }

    [Fact]
    public void Las_preferencias_se_guardan_con_su_tipo()
    {
        using var e = new Entorno();
        e.Configuracion.Cambiar(p =>
        {
            p.FrecuenciaCopia = FrecuenciaCopia.CadaSemana;
            p.ConciliacionDesde = F("2027-03-04");
            p.PerfilFiscal = new PerfilFiscal { Retencion = ClaseRetencion.Modulos, AnioInicio = 2020, DudasParaElAsesor = ["¿Régimen?"] };
            p.CorreoFactura = new PlantillaCorreo("Fra. {numero}", "{cliente}: {importe}. {nombre}");
        });
        Assert.Equal(FrecuenciaCopia.CadaSemana, e.Configuracion.Preferencia(p => p.FrecuenciaCopia));
        Assert.Equal(F("2027-03-04"), e.Configuracion.Preferencia(p => p.ConciliacionDesde));
        Assert.Equal((ClaseRetencion.Modulos, 2020, "¿Régimen?"), (e.Configuracion.Perfil().Retencion, e.Configuracion.Perfil().AnioInicio, e.Configuracion.Perfil().DudasParaElAsesor[0]));
        Assert.Equal("Uno: 5 €. Ana", e.Configuracion.Preferencia(p => p.CorreoFactura).MensajePara("F-1", "5 €", "Uno", "Ana"));
        e.Configuracion.Cambiar(p => p.ConciliacionDesde = null);
        Assert.Null(e.Configuracion.Preferencia(p => p.ConciliacionDesde));
    }

    [Fact]
    public void Un_cliente_repetido_se_avisa_pero_se_admite()
    {
        using var e = new Entorno();
        var r = e.Clientes.Guardar(new Cliente { Nombre = "  Estudio   Norte (obra 2) ", IdNumero = "b-12345674" });
        Assert.Equal(("Estudio Norte (obra 2)", "B12345674", "Estudio Norte SL"), (r.Cliente.Nombre, r.Cliente.IdNumero, r.Repetido?.Nombre));
        Assert.Throws<ReglaNegocioException>(() => e.Clientes.Guardar(new Cliente { Nombre = "x", IdNumero = "12345678A" }));
        Assert.False(e.Clientes.Guardar(new Cliente { Tipo = TipoCliente.Particular, Nombre = "Uno", LlevaRetencion = true }).Cliente.LlevaRetencion);
        Assert.Equal("GR", e.Clientes.Guardar(new Cliente { Nombre = "Atenas", IdTipo = Cliente.TipoIdNifIva, IdNumero = "EL 123456789" }).Cliente.IdPais);
    }

    [Fact]
    public void Un_cliente_con_facturas_se_archiva_y_uno_sin_nada_se_elimina()
    {
        using var e = new Entorno();
        e.Borrador(e.Norte, e.Linea("1", "1"));
        Assert.False(e.Clientes.QuitarOArchivar(e.Norte.Id));
        Assert.True(e.Clientes.QuitarOArchivar(e.Marta.Id));
        Assert.Equal(["Comunidad Sol 5", "Hotel Mar SA"], e.Clientes.Listar(new FiltroClientes()).Select(c => c.Nombre));
        Assert.Equal(["Estudio Norte SL"], e.Clientes.Listar(new FiltroClientes(Archivados: true)).Select(c => c.Nombre));

        // Archivado y todo, lo que debe se sigue viendo, y la suma por clientes es la de Inicio
        e.Clientes.Recuperar(e.Norte.Id);
        e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        e.Emitir(e.Borrador(e.Sol, e.Linea("1", "100")));
        e.Clientes.QuitarOArchivar(e.Norte.Id);
        var deben = e.Clientes.Listar(new FiltroClientes(SoloDeudores: true));
        Assert.Contains(deben, c => c.Nombre == "Estudio Norte SL");
        Assert.Equal(e.Inicio.Resumen().Pendiente, deben.Sum(c => c.Pendiente));
        e.Clientes.Recuperar(e.Norte.Id);
        Assert.Equal(3, e.Clientes.Listar(new FiltroClientes()).Count);
    }

    [Fact]
    public void Quien_pide_borrar_sus_datos_queda_bloqueado_sin_contacto_y_con_sus_facturas()
    {
        using var e = new Entorno();
        e.Clientes.Guardar(e.Marta with { Email = "marta@ejemplo.example", Telefono = "600000000", Observaciones = "Vecina" });
        e.Emitir(e.Borrador(e.Marta, e.Linea("1", "1")));
        e.Clientes.Bloquear(e.Marta.Id);
        var c = e.Clientes.Obtener(e.Marta.Id)!;
        Assert.Equal((EstadoCliente.Bloqueado, null, null, null), (c.Estado, c.Email, c.Telefono, c.Observaciones));
        Assert.Single(e.Facturas.Listar(new FiltroFacturas { ClienteId = e.Marta.Id }));
        Assert.Contains(e.Facturas.Revisar(e.Facturas.NuevaPara(e.Marta.Id)), a => a.Texto.Contains("bloqueado", StringComparison.Ordinal));
    }

    [Fact]
    public void Los_ultimos_clientes_salen_primero()
    {
        using var e = new Entorno();
        e.Emitir("2027-01-12", e.Mar, [e.Linea("1", "100")]);
        e.Emitir("2027-01-13", e.Marta, [e.Linea("1", "100")]);
        Assert.Equal(["Marta Gil Pérez", "Hotel Mar SA"], e.Clientes.Recientes("").Take(2).Select(c => c.Nombre));
        Assert.Equal(121m, e.Clientes.Recientes("marta").Single().UltimoTotal);
        Assert.Equal("Comunidad Sol 5", e.Clientes.Recientes("h123").Single().Nombre);
    }

    [Fact]
    public void Los_productos_mas_usados_se_sugieren_antes()
    {
        using var e = new Entorno();
        Articulo Nuevo(string nombre) => e.Articulos.Guardar(new Articulo { Nombre = nombre, Precio = 10, TratamientoId = e.Tratamiento["IVA_21"] });
        var diseno = Nuevo("Diseño web");
        var divulgacion = Nuevo("Divulgación");
        Nuevo("Mantenimiento de diseño");
        e.Emitir(e.Borrador(e.Norte, e.Linea("1", "10") with { ArticuloId = divulgacion.Id }));
        Assert.Equal(["Divulgación", "Diseño web"], e.Articulos.Buscar("di").Take(2).Select(a => a.Nombre));
        Assert.Equal(["Diseño web", "Mantenimiento de diseño"], e.Articulos.Buscar("DISEÑO").Select(a => a.Nombre));
        Assert.False(e.Articulos.QuitarOArchivar(divulgacion.Id));
        Assert.True(e.Articulos.QuitarOArchivar(diseno.Id));
        Assert.Single(e.Articulos.Buscar());
        Assert.Throws<ReglaNegocioException>(() => Nuevo(" "));
    }

    [Theory]
    [InlineData("12345", false)]
    [InlineData("123456", false)]
    [InlineData("111111", false)]
    [InlineData("987654", false)]
    [InlineData("482915", true)]
    [InlineData("corta1", false)]
    [InlineData("mi clave larga", true)]
    public void Un_PIN_facil_no_se_admite(string pin, bool vale) => Assert.Equal(vale, ServicioBloqueo.PorQueNoVale(pin) is null);

    [Fact]
    public void Tras_cinco_fallos_hay_que_esperar_y_la_hoja_de_recuperacion_lo_abre()
    {
        using var e = new Entorno();
        var b = new ServicioBloqueo(e.Bd, e.Reloj);
        Assert.False(b.TienePin);
        b.Poner("482915");
        Assert.True(b.Comprobar("482915").Correcto);
        for (var i = 0; i < 4; i++) Assert.Equal(new ResultadoPin(false, 0), b.Comprobar("000000"));
        Assert.Equal(new ResultadoPin(false, 30), b.Comprobar("000000"));
        Assert.False(b.Comprobar("482915").Correcto); // Ni siquiera el bueno, mientras dure la espera
        e.Reloj.Ahora = e.Reloj.Ahora.AddSeconds(31);
        Assert.Equal(new ResultadoPin(false, 60), b.Comprobar("000000"));
        e.Reloj.Ahora = e.Reloj.Ahora.AddSeconds(61);
        Assert.True(b.Comprobar("482915").Correcto);
        Assert.DoesNotContain("482915", e.Bd.Leer(s => s.Ajustes.Leer("bloqueo.pin")), StringComparison.Ordinal);

        e.Configuracion.Cambiar(p => p.ClaveRecuperacion = "ABCDE-FGHJK-LMNPQ-RSTUV-WXYZ2");
        Assert.False(b.RestablecerCon("ABCDE"));
        Assert.True(b.RestablecerCon("abcde fghjk lmnpq rstuv wxyz2"));
        Assert.False(b.TienePin);
    }

    [Fact]
    public void El_Inicio_avisa_solo_de_lo_que_hay_que_hacer()
    {
        using var e = new Entorno();
        Assert.Empty(e.Inicio.Resumen().Avisos);
        e.Emitir(e.Borrador(e.Norte, e.Linea("1", "1")));
        e.Borrador(e.Marta, e.Linea("1", "1"));
        Assert.Equal([AccionAviso.ConfigurarCopias, AccionAviso.ImprimirHoja, AccionAviso.ElegirCertificado, AccionAviso.ContinuarBorrador], e.Inicio.Resumen().Avisos.Select(a => a.Accion));

        e.Certificados.Lista.Add(new CertificadoInfo("AA", "Ana Ejemplo Ficticio", "89890001K", F("2027-01-27"), "FNMT"));
        e.Configuracion.Cambiar(p => { p.HojaComprobada = true; p.CertificadoHuella = "AA"; });
        var usb = e.Bd.Escribir(s => s.Copias.GuardarDestino(new DestinoCopia(0, "USB", "/usb", TipoDestino.Usb, true)));
        void Copia(bool bien, bool enElUsb = true) => e.Bd.Escribir(s => s.Copias.Anotar(new CopiaRealizada { DestinoId = enElUsb ? usb : null, Ruta = "x", Verificada = bien, Correcta = bien, Error = bien ? null : "El USB no está.", IniciadaEn = e.Reloj.Ahora, TerminadaEn = e.Reloj.Ahora }));
        Assert.Contains(e.Inicio.Resumen().Avisos, a => a.Grave && a.Texto == "Aún no tienes ninguna copia de seguridad.");
        Copia(true, enElUsb: false);
        Assert.Contains(e.Inicio.Resumen().Avisos, a => a.Grave && a.Texto == "Aún no tienes ninguna copia fuera de este ordenador. Conecta «USB».");
        Copia(true);
        Assert.Contains("caduca en 12 días", e.Inicio.Resumen().Avisos[0].Texto, StringComparison.Ordinal);
        Copia(false);
        Assert.Contains(e.Inicio.Resumen().Avisos, a => a.Texto.StartsWith("La última copia no se pudo guardar: El USB no está.", StringComparison.Ordinal));

        e.Reloj.Poner("2027-01-30");
        Copia(true, enElUsb: false); // La de hoy se ha quedado aquí: si se rompe el ordenador, se va con él
        var avisos = e.Inicio.Resumen().Avisos;
        Assert.Contains(avisos, a => a.Grave && a.Texto.Contains("caducó el 27/01/2027", StringComparison.Ordinal));
        Assert.Contains(avisos, a => a.Grave && a.Texto.StartsWith("Hace 14 días que no se guarda una copia en «USB».", StringComparison.Ordinal));
        Assert.Contains("para Marta Gil Pérez", avisos[^1].Texto, StringComparison.Ordinal);
    }

    /// <summary>La edición real no factura sin certificado, y lo dice en Inicio. La de pruebas sí deja, y avisa de que no se comunica.</summary>
    [Fact]
    public void El_Inicio_dice_lo_que_supone_quedarse_sin_certificado()
    {
        using var e = new Entorno();
        var real = new ServicioInicio(e.Bd, e.Reloj, e.Certificados, new EdicionPrograma(false, "1.0.1"));
        (string Prueba, string Real) Avisos() => (Texto(e.Inicio), Texto(real));
        static string Texto(ServicioInicio inicio) => inicio.Resumen().Avisos.Single(a => a.Accion == AccionAviso.ElegirCertificado).Texto;
        e.Configuracion.Cambiar(p => p.CertificadoHuella = "AA");
        Assert.Equal(("No encontramos tu certificado digital en este ordenador. Tus facturas se guardan, pero no se comunican.", "No encontramos tu certificado digital en este ordenador. Sin él no puedes facturar."), Avisos());
        e.Certificados.Lista.Add(new CertificadoInfo("AA", "Ana Ejemplo Ficticio", "89890001K", F("2027-01-20"), "FNMT"));
        Assert.Equal(("Tu certificado caduca en 5 días. Sin él no podremos comunicar tus facturas.", "Tu certificado caduca en 5 días. Sin él no podrás facturar."), Avisos());
        e.Reloj.Poner("2027-01-21");
        Assert.Equal(("Tu certificado caducó el 20/01/2027. Tus facturas se guardan, pero no se comunican.", "Tu certificado caducó el 20/01/2027. Sin él no puedes facturar."), Avisos());
    }

    /// <summary>Lo que se debe a un cliente se olvida con más facilidad que lo que él debe.</summary>
    [Fact]
    public void El_Inicio_recuerda_el_dinero_que_hay_que_devolver()
    {
        using var e = new Entorno();
        AvisoInicio? Aviso() => e.Inicio.Resumen().Avisos.SingleOrDefault(a => a.Accion == AccionAviso.Devolver);
        FacturaEmitida Devuelve(Cliente c, string cobrado, string importe)
        {
            var f = e.Emitir(e.Borrador(c, e.Linea("1", "100")));
            e.Cobrar(f.Id, "2027-01-15", cobrado);
            return e.Emitir(e.Facturas.Guardar(e.Correcciones.PrepararRectificativa(f.Id, Dominio.Correcciones.QueHaPasado.DevolucionODescuento, "") with { Lineas = [e.Linea("-1", importe)] }));
        }

        Assert.Null(Aviso());
        var abono = Devuelve(e.Marta, "121", "20");
        Assert.Equal(("Tienes que devolver 24,20 € a Marta Gil Pérez.", abono.Id), (Aviso()!.Texto.Replace('\u00A0', ' '), Aviso()!.Id));
        e.Reloj.Poner("2027-12-30");
        Devuelve(e.Marta, "121", "50");
        e.Reloj.Poner("2028-01-10"); // Y no se olvida al cambiar de año
        Assert.Equal(("Tienes que devolver 84,70 € de 2 facturas.", (long?)null), (Aviso()!.Texto.Replace('\u00A0', ' '), Aviso()!.Id));
        Assert.Equal(2, e.Facturas.Contar(new() { Anio = 2028 }).ADevolver);
        e.Cobrar(abono.Id, "2028-01-10", "-24.20");
        Assert.Contains("60,50", Aviso()!.Texto, StringComparison.Ordinal);
    }

    [Fact]
    public void Cuando_se_acaba_el_7_por_ciento_se_avisa_una_vez()
    {
        using var e = new Entorno();
        e.Configuracion.GuardarPerfil(new PerfilFiscal { AnioInicio = 2024 });
        Assert.Contains("al 15 %", Assert.Single(e.Inicio.Resumen().Avisos).Texto, StringComparison.Ordinal);
        e.Configuracion.Cambiar(p => p.AvisoRetencionVisto = 2027);
        Assert.Empty(e.Inicio.Resumen().Avisos);
    }

    [Theory]
    [InlineData("1.234,56", "1234.56")]
    [InlineData("1234.56", "1234.56")]
    [InlineData("1,234.56", "1234.56")]
    [InlineData("1.234", "1234")]
    [InlineData("0.500", "0.5")]
    [InlineData("1.234.567", "1234567")]
    [InlineData("12,5 €", "12.5")]
    [InlineData("3*14,95", "44.85")]
    [InlineData("2 x 30", "60")]
    [InlineData("(10+5)/2", "7.5")]
    [InlineData("-20", "-20")]
    [InlineData("−20", "-20")]
    [InlineData(",5", "0.5")]
    [InlineData("10-2-3", "5")]
    [InlineData("", null)]
    [InlineData("abc", null)]
    [InlineData("1,2,3", null)]
    [InlineData("5/0", null)]
    [InlineData("((((((((((((1", null)]
    [InlineData("99999999999999999999999999999999", null)]
    public void Los_importes_se_entienden_como_los_escribe_cada_uno(string texto, string? esperado)
    {
        Assert.Equal(esperado is not null, Formato.TryImporte(texto, out var valor));
        if (esperado is not null) Assert.Equal(D(esperado), valor);
    }

    [Fact]
    public void Importes_y_fechas_se_escriben_a_la_espanola()
    {
        Assert.Equal("1.234,50\u00A0€", Formato.Euros(1234.5m)); // Con punto de millares también en cuatro cifras
        Assert.Equal("−24,20\u00A0€", Formato.Euros(-24.2m));
        Assert.Equal("82,6446", Formato.Precio(82.6446m));
        Assert.Equal("12,5", Formato.Cantidad(12.5m));
        Assert.Equal("5 de enero de 2027", Formato.FechaLarga(F("2027-01-05")));
        Assert.Equal("Portugal", Paises.Nombre("PT"));
        Assert.Contains(Paises.Todos, p => p is ("DE", "Alemania"));
    }

    [Theory]
    [InlineData("15/01/2027", "2027-01-15")]
    [InlineData("15-1-27", "2027-01-15")]
    [InlineData(" 15.01.2027 ", "2027-01-15")]
    [InlineData("15 1 27", "2027-01-15")]
    [InlineData("150127", "2027-01-15")]
    [InlineData("15012027", "2027-01-15")]
    [InlineData("15 de enero de 2027", "2027-01-15")]
    [InlineData("15 ENE. 27", "2027-01-15")]
    [InlineData("3 de sept", "2026-09-03")] // Sin año, el que queda más cerca
    [InlineData("28/12", "2026-12-28")]
    [InlineData("2802", "2027-02-28")]
    [InlineData("29/2/2028", "2028-02-29")]
    [InlineData("hoy", "2027-01-15")]
    [InlineData("Ayer", "2027-01-14")]
    [InlineData("mañana", "2027-01-16")]
    [InlineData("31/02/2027", null)]
    [InlineData("29/2/2027", null)]
    [InlineData("15/13/2027", null)]
    [InlineData("15 de brumario", null)]
    [InlineData("15/1/202", null)]
    [InlineData("0/1/2027", null)]
    [InlineData("quince", null)]
    [InlineData("", null)]
    public void Las_fechas_se_entienden_como_las_escribe_cada_uno(string escrita, string? leida)
    {
        Assert.Equal(leida is not null, Formato.TryFecha(escrita, new DateOnly(2027, 1, 15), out var fecha));
        if (leida is not null) Assert.Equal(DateOnly.Parse(leida, System.Globalization.CultureInfo.InvariantCulture), fecha);
    }
}

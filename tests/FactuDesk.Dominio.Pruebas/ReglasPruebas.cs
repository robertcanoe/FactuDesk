using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Cobros;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Impuestos;
using FactuDesk.Dominio.Presupuestos;
using FactuDesk.Dominio.Series;
using static FactuDesk.Dominio.Pruebas.Datos;

namespace FactuDesk.Dominio.Pruebas;

public class ReglasPruebas
{
    private static readonly DateOnly Hoy = new(2027, 1, 15);

    private static Factura Borrador(Cliente cliente, params LineaDocumento[] lineas) =>
        new() { ClienteId = cliente.Id, Cliente = DatosCliente.De(cliente), Lineas = lineas };

    private static List<AvisoEmision> Revisar(Factura f, decimal retencion = 0) =>
        [.. ReglasEmision.Revisar(f, CalculadoraDocumento.Calcular(f.Lineas, Tratamiento, retencion), Tratamiento, Hoy)];

    private static void Impide(Factura f, string campo, string contiene, decimal retencion = 0) =>
        Assert.Contains(Revisar(f, retencion), a => a.Nivel == NivelAviso.Impide && a.Campo == campo && a.Texto.Contains(contiene, StringComparison.Ordinal));

    [Fact]
    public void Una_factura_correcta_no_tiene_avisos() => Assert.Empty(Revisar(Borrador(Empresa, Linea("1", "100", Iva21)), 15));

    [Fact]
    public void Dice_que_falta_y_donde()
    {
        Impide(new Factura(), "Cliente", "Elige el cliente");
        Impide(Borrador(Empresa), "Lineas", "Añade al menos un concepto");
        Impide(Borrador(Empresa, Suplido("10")), "Lineas", "solo suplidos");
        Impide(Borrador(Empresa with { IdNumero = null }, Linea("1", "1", Iva21)), "ClienteNif", "Falta el NIF de Estudio Norte SL");
        Impide(Borrador(Empresa with { IdNumero = "B12345678" }, Linea("1", "1", Iva21)), "ClienteNif", "no es correcto");
        Impide(Borrador(Empresa with { Direccion = " " }, Linea("1", "1", Iva21)), "ClienteDireccion", "Falta la dirección");
        Impide(Borrador(Empresa, Linea("0", "1", Iva21)), "Lineas", "Línea 1: falta la cantidad");
        Impide(Borrador(Empresa, new LineaDocumento { Descripcion = "", Cantidad = 1, TratamientoId = 1 }), "Lineas", "falta el precio");
        Impide(Borrador(Empresa, new LineaDocumento { Descripcion = "x", Cantidad = 1, Precio = 1 }), "Lineas", "elige el IVA");
    }

    /// <summary>El domicilio es obligatorio (ROF, art. 6.1.e), y sin la localidad no es un domicilio.</summary>
    [Theory]
    [InlineData("C/ Ficticia 2", "14001", "Córdoba", "ES", null, "")]
    [InlineData("C/ Ficticia 2", "14001", " ", "ES", NivelAviso.Impide, "le falta la localidad")]
    [InlineData("C/ Ficticia 2", null, null, "ES", NivelAviso.Impide, "le faltan la localidad y el código postal")]
    [InlineData("C/ Ficticia 2", null, "Córdoba", "ES", NivelAviso.Atencion, "le falta el código postal")]
    [InlineData(null, "14001", "Córdoba", "ES", NivelAviso.Impide, "Falta la dirección")]
    [InlineData("Ermou 1", null, "Atenas", "GR", null, "")] // En otros países, cada uno la escribe a su manera
    [InlineData("Ermou 1, 105 63 Atenas", null, null, "GR", NivelAviso.Atencion, "Comprueba que está completa")]
    public void La_direccion_del_cliente_tiene_que_estar_entera(string? direccion, string? codigoPostal, string? localidad, string pais, NivelAviso? nivel, string contiene)
    {
        var avisos = Revisar(Borrador(Empresa with { Direccion = direccion, CodigoPostal = codigoPostal, Localidad = localidad, Pais = pais }, Linea("1", "1", Iva21)));
        Assert.Equal(nivel is null ? 0 : 1, avisos.Count);
        Assert.All(avisos, a => Assert.Equal((nivel, "ClienteDireccion", true), (a.Nivel, a.Campo, a.Texto.Contains(contiene, StringComparison.Ordinal))));
    }

    [Fact]
    public void No_deja_pasar_lo_que_la_AEAT_o_la_ley_rechazan()
    {
        Impide(Borrador(Empresa, Linea("-1", "100", Iva21)), "Lineas", "no puede quedar en negativo");
        Impide(Borrador(Empresa, Linea("1", "100", Iva21), Linea("1", "10", Iva21Recargo)), "Lineas", "recargo de equivalencia van en una factura aparte");
        Impide(Borrador(Empresa, Linea("1", "100", Iva5Antiguo)), "Lineas", "no estaba vigente");
        Impide(Borrador(Empresa, Linea("1", "100", Iva5Antiguo)), "Lineas", "no admite hoy el IVA");
        Impide(Borrador(Empresa, Linea("1", "100", UeServicio)), "Lineas", "NIF-IVA de otro país");
        Impide(Borrador(Particular, Linea("1", "100", Isp)), "Lineas", "solo lo puede declarar el cliente si es empresa");
        Impide(Borrador(Particular, Linea("1", "100", Iva21)), "Retencion", "Un particular no retiene", 15);
        Impide(Borrador(Empresa, Linea("1", "100", Iva21)) with { FechaOperacion = Hoy.AddDays(1) }, "FechaOperacion", "posterior a hoy");
    }

    [Theory]
    [InlineData(2026, 12, 20, false)] // Empresa: hasta el 15 del mes siguiente
    [InlineData(2026, 11, 30, true)]
    public void A_una_empresa_se_le_factura_antes_del_dia_16_del_mes_siguiente(int a, int m, int d, bool avisa) =>
        Assert.Equal(avisa, Revisar(Borrador(Empresa, Linea("1", "100", Iva21)) with { FechaOperacion = new(a, m, d) }).Any(x => x.Texto.Contains("plazo", StringComparison.Ordinal)));

    /// <summary>Los casos con otros países, con lo que se propone y lo que se impide.</summary>
    [Theory]
    [InlineData(TipoCliente.Empresa, "02", "DE", CasosIva.ServicioUe)]
    [InlineData(TipoCliente.Empresa, "04", "US", CasosIva.ServicioFueraUe)]
    [InlineData(TipoCliente.Empresa, "04", "DE", null)] // De la UE, pero sin NIF-IVA: como si fuera de aquí
    [InlineData(TipoCliente.Empresa, "04", "GR", null)]
    [InlineData(TipoCliente.Empresa, "NIF", "ES", null)]
    [InlineData(TipoCliente.Particular, "03", "US", null)] // A quien no es empresa se le cobra el IVA de aquí
    public void A_cada_cliente_de_fuera_se_le_propone_su_IVA(TipoCliente tipo, string idTipo, string pais, string? codigo)
    {
        Assert.Equal(codigo, CasosIva.Propuesto(tipo, idTipo, pais));
        var c = Empresa with { Tipo = tipo, IdTipo = idTipo, IdPais = pais, IdNumero = idTipo switch { "02" => "DE123456789", "NIF" => Empresa.IdNumero, _ => "X1" } };
        var avisa = Revisar(Borrador(c, Linea("1", "100", Iva21))).Any(a => a.Nivel == NivelAviso.Atencion && a.Texto.Contains("IVA español", StringComparison.Ordinal));
        Assert.Equal(codigo is not null, avisa);
    }

    [Fact]
    public void Un_caso_de_IVA_que_no_encaja_con_el_cliente_no_se_usa()
    {
        static string? PorQueNo(string codigo, TipoCliente tipo, string idTipo, string pais) =>
            CasosIva.PorQueNo(new() { Id = 9, Codigo = codigo, Nombre = codigo, ClaveRegimen = "01" }, tipo, idTipo, pais, "X1");
        Assert.NotNull(PorQueNo(CasosIva.ServicioUe, TipoCliente.Empresa, "NIF", "ES"));
        Assert.Null(PorQueNo(CasosIva.BienesUe, TipoCliente.Empresa, "02", "FR"));
        Assert.NotNull(PorQueNo(CasosIva.ServicioFueraUe, TipoCliente.Empresa, "04", "DE"));
        Assert.Null(PorQueNo(CasosIva.Exportacion, TipoCliente.Empresa, "04", "CH"));
        Assert.NotNull(PorQueNo(CasosIva.InversionSujetoPasivo, TipoCliente.Particular, "NIF", "ES"));
        Assert.Null(PorQueNo(CasosIva.InversionSujetoPasivo, TipoCliente.Empresa, "NIF", "ES"));
        Assert.Null(PorQueNo("IVA_21", TipoCliente.Particular, "NIF", "ES"));
    }

    /// <summary>Ley 37/1992, arts. 148 y 156: minoristas que sean personas físicas o entidades en atribución de rentas. Nunca sociedades mercantiles.</summary>
    [Theory]
    [InlineData(TipoCliente.Empresa, "NIF", "12345678Z", true)]
    [InlineData(TipoCliente.Empresa, "NIF", "X1234567L", true)]
    [InlineData(TipoCliente.Empresa, "NIF", "E12345674", true)] // Comunidad de bienes
    [InlineData(TipoCliente.Entidad, "NIF", "E12345674", true)]
    [InlineData(TipoCliente.Particular, "NIF", "12345678Z", false)]
    [InlineData(TipoCliente.Administracion, "NIF", "P1234567D", false)]
    [InlineData(TipoCliente.Empresa, "NIF", "B12345674", false)]
    [InlineData(TipoCliente.Empresa, "NIF", "A12345674", false)]
    [InlineData(TipoCliente.Empresa, "02", "FR12345678901", false)]
    [InlineData(TipoCliente.Empresa, "04", "X1", false)]
    public void El_recargo_de_equivalencia_es_solo_para_tiendas_que_no_sean_sociedades(TipoCliente tipo, string idTipo, string numero, bool vale)
    {
        var c = Empresa with { Tipo = tipo, IdTipo = idTipo, IdNumero = numero, IdPais = idTipo == "NIF" ? "ES" : "FR" };
        var impide = Revisar(Borrador(c, Linea("1", "100", Iva21Recargo))).Where(a => a.Nivel == NivelAviso.Impide && a.Campo == "Lineas").Select(a => a.Texto).ToList();
        Assert.Equal(vale ? [] : ["«IVA_21_RE» es solo para tiendas de un autónomo o de una comunidad de bienes, con NIF español. Elige otro IVA."], impide);
    }

    /// <summary>Un gasto pagado por cuenta del cliente también se devuelve. Fuera de una rectificativa no puede ir en negativo.</summary>
    [Fact]
    public void Un_suplido_solo_va_en_negativo_en_una_rectificativa()
    {
        var abono = Borrador(Empresa, Linea("-1", "100", Iva21), Suplido("-45.30")) with { Tipo = TipoFactura.R1, Rectificacion = ModoRectificacion.Diferencias };
        Assert.DoesNotContain(Revisar(abono), a => a.Nivel == NivelAviso.Impide);
        Impide(abono with { Lineas = [Linea("-1", "100", Iva21), Suplido("0")] }, "Lineas", "Línea 2: el suplido necesita un importe");
        Impide(Borrador(Empresa, Linea("1", "100", Iva21), Suplido("-45.30")), "Lineas", "Línea 2: el suplido necesita un importe");
        Impide(Borrador(Empresa, Linea("1", "100", Iva21), Suplido("0")), "Lineas", "Línea 2: el suplido necesita un importe");
    }

    [Fact]
    public void El_IVA_del_cliente_manda_sobre_el_del_producto()
    {
        TratamientoFiscal recargo21 = Iva21 with { Id = 21, Codigo = "IVA_21_RE", Recargo = 5.2m }, recargo10 = Iva10 with { Id = 22, Codigo = "IVA_10_RE", Recargo = 1.4m };
        TratamientoFiscal[] todos = [Iva21, Iva10, recargo21, recargo10];
        Assert.Equal(Iva10, CasosIva.ParaElCliente(Iva10, null, todos));
        Assert.Equal(Iva21, CasosIva.ParaElCliente(Iva10, Iva21, todos));
        Assert.Equal(recargo10, CasosIva.ParaElCliente(Iva10, recargo21, todos)); // Un minorista: el tipo del producto, con su recargo
        Assert.Equal(Iva21 with { Tipo = 4 }, CasosIva.ParaElCliente(Iva21 with { Tipo = 4 }, null, todos));
    }

    [Fact]
    public void A_un_particular_se_le_factura_el_mismo_dia() =>
        Assert.Contains(Revisar(Borrador(Particular, Linea("1", "100", Iva21)) with { FechaOperacion = Hoy.AddDays(-1) }), x => x.Nivel == NivelAviso.Atencion);

    [Fact]
    public void Avisa_de_mas_de_60_dias_solo_entre_empresas()
    {
        Assert.Contains(Revisar(Borrador(Empresa, Linea("1", "100", Iva21)) with { DiasVencimiento = 61 }), x => x.Campo == "Vencimiento");
        Assert.DoesNotContain(Revisar(Borrador(Empresa, Linea("1", "100", Iva21)) with { DiasVencimiento = 60 }), x => x.Campo == "Vencimiento");
        Assert.DoesNotContain(Revisar(Borrador(Particular, Linea("1", "100", Iva21)) with { DiasVencimiento = 90 }), x => x.Campo == "Vencimiento");
    }

    [Theory]
    [InlineData(2026, 2026, 7)]
    [InlineData(2026, 2028, 7)]
    [InlineData(2026, 2029, 15)]
    [InlineData(2020, 2027, 15)]
    public void La_retencion_del_7_dura_el_anio_de_inicio_y_los_dos_siguientes(int inicio, int anio, int esperada)
    {
        var perfil = new PerfilFiscal { AnioInicio = inicio };
        Assert.Equal(esperada, perfil.PorcentajeRetencion(anio));
        Assert.Equal(anio == inicio + 3, perfil.AcabaElPeriodoDeInicio(anio));
    }

    [Fact]
    public void Otras_retenciones()
    {
        Assert.Equal(15m, new PerfilFiscal { AnioInicio = 2027, SinActividadPrevia = false }.PorcentajeRetencion(2027));
        Assert.Equal(1m, new PerfilFiscal { Retencion = ClaseRetencion.Modulos }.PorcentajeRetencion(2027));
        Assert.Equal(2m, new PerfilFiscal { Retencion = ClaseRetencion.Agricola }.PorcentajeRetencion(2027));
        Assert.Equal(0m, new PerfilFiscal { Retencion = ClaseRetencion.Ninguna }.PorcentajeRetencion(2027));
    }

    [Fact]
    public void El_pie_informa_de_las_hojas_de_quejas_solo_si_no_hay_local()
    {
        Assert.Contains("hojas de quejas", TextoAlPie.Proponer("Ana Ejemplo", "ana@ejemplo.example", tieneLocal: false), StringComparison.Ordinal);
        Assert.DoesNotContain("hojas de quejas", TextoAlPie.Proponer("Ana Ejemplo", null, tieneLocal: true), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Córdoba", true)]
    [InlineData("Madrid", true)]
    [InlineData("Navarra", false)]
    [InlineData("Bizkaia", false)]
    [InlineData("Las Palmas", false)]
    [InlineData("Ceuta", false)]
    public void Los_territorios_no_cubiertos_se_explican(string provincia, bool cubierto) => Assert.Equal(cubierto, Territorio.NoCubierto(provincia) is null);

    [Theory]
    [InlineData("121", "0", "2027-01-20", SituacionCobro.Pendiente)]
    [InlineData("121", "0", "2027-01-15", SituacionCobro.Pendiente)] // El día del vencimiento aún no está vencida
    [InlineData("121", "0", "2027-01-14", SituacionCobro.Vencida)]
    [InlineData("121", "50", "2027-01-20", SituacionCobro.Parcial)]
    [InlineData("121", "50", "2027-01-14", SituacionCobro.Vencida)]
    [InlineData("121", "121", "2027-01-01", SituacionCobro.Cobrada)]
    [InlineData("-24.20", "0", "2027-01-20", SituacionCobro.ADevolver)]
    [InlineData("0", "0", null, SituacionCobro.Cobrada)]
    public void La_situacion_de_cobro_se_calcula(string total, string cobrado, string? vence, SituacionCobro esperada) =>
        Assert.Equal(esperada, ReglasCobro.Situacion(D(total), D(cobrado), vence is null ? null : DateOnly.Parse(vence, System.Globalization.CultureInfo.InvariantCulture), Hoy));

    [Fact]
    public void El_limite_de_efectivo_mira_la_operacion_no_el_pago()
    {
        Assert.True(ReglasCobro.SuperaLimiteEfectivo(true, 1000m));
        Assert.False(ReglasCobro.SuperaLimiteEfectivo(true, 999.99m));
        Assert.False(ReglasCobro.SuperaLimiteEfectivo(false, 5000m));
    }

    [Theory]
    [InlineData("-24.20", "121", "24.20")]  // Se debía todo: baja la deuda
    [InlineData("-24.20", "0", "0")]        // Ya cobrada: hay que devolver, no se compensa
    [InlineData("-121", "71", "71")]        // Se debía parte
    public void Un_abono_se_compensa_con_lo_que_aun_se_debe(string abono, string pendiente, string esperado)
    {
        var r = Compensaciones.PorDiferencias(D(abono), D(pendiente));
        Assert.Equal((D(esperado), -D(esperado)), (r.EnLaOriginal, r.EnLaNueva));
    }

    [Fact]
    public void Cada_respuesta_lleva_al_procedimiento_legal()
    {
        Assert.Equal((TipoFactura.R1, ModoRectificacion.Diferencias), Decision(QueHaPasado.DevolucionODescuento));
        Assert.Equal((TipoFactura.R4, ModoRectificacion.Sustitucion), Decision(QueHaPasado.ImporteEquivocado)); // Un precio mal escrito no es un error de derecho
        Assert.Equal((TipoFactura.R1, ModoRectificacion.Sustitucion), Decision(QueHaPasado.IvaEquivocado));
        Assert.Equal((TipoFactura.R4, ModoRectificacion.Sustitucion), Decision(QueHaPasado.DatosDelCliente));
        Assert.Equal(ViaCorreccion.Anulacion, DecisorCorreccion.Decidir(QueHaPasado.NoDebioExistir, false).Via);
        Assert.Equal(ViaCorreccion.ConsultarAsesor, DecisorCorreccion.Decidir(QueHaPasado.NoPaga, false).Via);
        Assert.All((QueHaPasado[])[QueHaPasado.DevolucionODescuento, QueHaPasado.ImporteEquivocado, QueHaPasado.IvaEquivocado, QueHaPasado.DatosDelCliente], q => Assert.Equal(TipoFactura.R5, DecisorCorreccion.Decidir(q, true).Tipo));

        static (TipoFactura?, ModoRectificacion?) Decision(QueHaPasado q)
        {
            var d = DecisorCorreccion.Decidir(q, false);
            return (d.Tipo, d.Modo);
        }
    }

    [Fact]
    public void Solo_se_anula_lo_que_no_debio_existir()
    {
        var f = new Factura { Estado = EstadoFactura.Emitida };
        Assert.Null(DecisorCorreccion.PorQueNoSePuedeAnular(f, false, false, false));
        Assert.Contains("cobros", DecisorCorreccion.PorQueNoSePuedeAnular(f, true, false, false), StringComparison.Ordinal);
        Assert.Contains("enviado", DecisorCorreccion.PorQueNoSePuedeAnular(f, false, true, false), StringComparison.Ordinal);
        Assert.NotNull(DecisorCorreccion.PorQueNoSePuedeAnular(f with { Estado = EstadoFactura.Borrador }, false, false, false));
    }

    [Fact]
    public void No_se_rectifica_despues_de_cuatro_anios_ni_dos_veces_la_misma()
    {
        var f = new Factura { Estado = EstadoFactura.Emitida, FechaExpedicion = Hoy.AddYears(-4) };
        Assert.Null(DecisorCorreccion.PorQueNoSePuedeRectificar(f, false, Hoy));
        Assert.Contains("cuatro años", DecisorCorreccion.PorQueNoSePuedeRectificar(f, false, Hoy.AddDays(1)), StringComparison.Ordinal);
        Assert.Contains("ya se sustituyó", DecisorCorreccion.PorQueNoSePuedeRectificar(f, true, Hoy), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(TipoCliente.Particular, "10", "21", true)]
    [InlineData(TipoCliente.Entidad, "10", "21", true)]
    [InlineData(TipoCliente.Empresa, "10", "21", false)]
    [InlineData(TipoCliente.Particular, "21", "10", false)]
    public void No_se_le_sube_el_IVA_despues_a_un_particular(TipoCliente tipo, string antes, string despues, bool impide) =>
        Assert.Equal(impide, DecisorCorreccion.SubeElIvaAQuienNoSeLePuedeSubir(tipo, D(antes), D(despues)));

    [Fact]
    public void Un_presupuesto_solo_avanza_por_su_camino()
    {
        Assert.True(new Presupuesto { Estado = EstadoPresupuesto.Aceptado }.PuedePasarA(EstadoPresupuesto.Facturado));
        Assert.False(new Presupuesto { Estado = EstadoPresupuesto.Borrador }.PuedePasarA(EstadoPresupuesto.Facturado));
        Assert.False(new Presupuesto { Estado = EstadoPresupuesto.Facturado }.PuedePasarA(EstadoPresupuesto.Borrador));
        Assert.True(new Presupuesto { Estado = EstadoPresupuesto.Entregado, ValidoHasta = Hoy.AddDays(-1) }.Caducado(Hoy));
        Assert.False(new Presupuesto { Estado = EstadoPresupuesto.Entregado, ValidoHasta = Hoy }.Caducado(Hoy));
    }

    [Fact]
    public void La_numeracion_lleva_serie_anio_y_ceros()
    {
        var s = new Serie { Codigo = Serie.ComponerCodigo("F", 2027), SiguienteNumero = 14 };
        Assert.Equal("F-2027-0014", s.Siguiente);
        Assert.Equal("F-2027-12345", s.Numerar(12345));
        Assert.True(Serie.PrefijoValido("OBRA"));
        Assert.False(Serie.PrefijoValido("F=1"));
        Assert.False(Serie.PrefijoValido("ñ"));
    }

    [Fact]
    public void Un_cliente_mal_escrito_se_explica_campo_a_campo()
    {
        var errores = new Cliente { Nombre = " ", IdNumero = "12345678A", Email = "sin-arroba", CodigoPostal = "140", DiasVencimiento = 400 }.Validar();
        Assert.Equal(["Nombre", "IdNumero", "Email", "DiasVencimiento", "CodigoPostal"], errores.Select(e => e.Campo));
        Assert.Empty(Empresa.Validar());
    }

    [Theory]
    [InlineData("ana@ejemplo.example", true)]
    [InlineData("ana@@ejemplo.example", false)]
    [InlineData("ana ejemplo@x.es", false)]
    [InlineData("ana@ejemplo", false)]
    [InlineData("@x.es", false)]
    public void Comprueba_el_correo(string correo, bool valido) => Assert.Equal(valido, Cliente.CorreoValido(correo));

    [Fact]
    public void Los_datos_del_emisor_se_comprueban()
    {
        var bien = new DatosEmisor { NombreFiscal = "Ana Ejemplo Ficticio", Nif = "89890001K", Direccion = "C/ Inventada 1", CodigoPostal = "14001", Localidad = "Córdoba", Provincia = "Córdoba" };
        Assert.Empty(bien.Validar());
        Assert.Contains((bien with { Iban = "ES00" }).Validar(), e => e.Campo == "Iban");
        Assert.Equal(6, new DatosEmisor().Validar().Count);
    }
}

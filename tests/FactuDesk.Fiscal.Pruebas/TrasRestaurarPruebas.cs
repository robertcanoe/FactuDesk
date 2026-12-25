using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Aplicacion.Informes;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Series;

namespace FactuDesk.Fiscal.Verifactu.Pruebas;

/// <summary>
/// La copia es de un día cualquiera, y después pudo pasar de todo: enviarse lo que estaba pendiente, rechazarlo Hacienda, corregirse o anularse.
/// Al terminar de comprobarlo, el programa y Hacienda tienen que contar lo mismo.
/// </summary>
public class TrasRestaurarPruebas
{
    private const string Numero = "F-2027-0001";
    private static readonly CancellationToken Ct = CancellationToken.None;

    /// <summary>Un ordenador que trabaja, hace una copia el día 18, sigue trabajando el 20 y se rompe. Y otro, el 2 de febrero, con esa copia.</summary>
    private sealed class Averia : IDisposable
    {
        private const string DiaDeLaCopia = "2027-01-18";

        public Averia(Action<Averia, Entorno> antes, Action<Averia, Entorno>? despues = null)
        {
            Roto = Montaje.Crear();
            Aeat = new ServidorAeatDePrueba(() => Roto.Reloj.Ahora);
            PonerCertificado(Roto);
            antes(this, Roto);
            Roto.Reloj.Poner(DiaDeLaCopia);
            var copia = Roto.Copiar();
            Roto.Reloj.Poner("2027-01-20");
            despues?.Invoke(this, Roto);

            Nuevo = new Entorno(conDatos: false, fiscal: e => new ModuloVerifactu(Montaje.Productor, EntornoAeat.Pruebas, e.Certificados, new MarcaDePrueba { Marca = "equipo nuevo" }, e.Reloj), copiaDe: copia);
            Nuevo.Reloj.Poner("2027-02-02");
            Aeat.Hora = () => Nuevo.Reloj.Ahora;
            PonerCertificado(Nuevo);
            Hacienda = new ServicioHacienda(Nuevo.Bd, Nuevo.Modulo(), Nuevo.Certificados, Aeat, Nuevo.Reloj);
            Conciliacion = new ServicioConciliacion(Nuevo.Bd, Hacienda, Nuevo.Modulo(), new CarpetaDePrueba(), Nuevo.Reloj);
            Nuevo.Bd.Escribir(s => ServicioConciliacion.Empezar(s, Nuevo.Modulo(), Entorno.F(DiaDeLaCopia)));
        }

        public Entorno Roto { get; }
        public Entorno Nuevo { get; }
        public ServidorAeatDePrueba Aeat { get; }
        public ServicioHacienda Hacienda { get; }
        public ServicioConciliacion Conciliacion { get; }

        /// <summary>La factura de la que trata la prueba.</summary>
        public long F { get; private set; }

        public FacturaResumen Resumen => Nuevo.Facturas.Resumen(F)!;
        public string EnHacienda => Aeat.Registro.Single(r => r.Key.Num == Numero).Value.Estado;

        public void Emitir(Entorno e, string dia)
        {
            e.Reloj.Poner(dia);
            F = e.Emitir(e.Borrador(e.Marta, e.Linea("1", "50"))).Id;
        }

        public void Comunicar(Entorno e)
        {
            e.Reloj.Ahora = e.Reloj.Ahora.AddMinutes(2);
            using var h = new ServicioHacienda(e.Bd, e.Modulo(), e.Certificados, Aeat, e.Reloj);
            Assert.NotEqual(FinComunicacion.Esperando, h.ComunicarAsync(true, Ct).GetAwaiter().GetResult().Fin);
        }

        public void VolverAComunicar(Entorno e)
        {
            using var h = new ServicioHacienda(e.Bd, e.Modulo(), e.Certificados, Aeat, e.Reloj);
            h.VolverAComunicar(F, nifCorrecto: false);
        }

        /// <summary>Lo que se hace en la pantalla, de principio a fin. Después se envía lo que quede.</summary>
        public async Task<Hallazgos> ComprobarAsync()
        {
            var h = await Conciliacion.BuscarAsync(null, Ct);
            Conciliacion.Incorporar(h.Nuevas);
            Conciliacion.Terminar(Conciliacion.Ultimas().ToDictionary(u => u.SerieId, u => u.UltimoNumero));
            if (Hacienda.Situacion().Pendientes > 0) Comunicar(Nuevo);
            Assert.True(Nuevo.Integridad.Comprobar().Correcto, string.Join(" ", Nuevo.Integridad.Comprobar().Problemas));
            return h;
        }

        public void Dispose()
        {
            Hacienda.Dispose();
            Roto.Dispose();
            Nuevo.Dispose();
        }

        private static void PonerCertificado(Entorno e)
        {
            e.Certificados.Lista.Add(new CertificadoInfo("AA", "Ana Ejemplo Ficticio", "89890001K", new DateOnly(2030, 1, 1), "Pruebas"));
            e.Configuracion.Cambiar(p => p.CertificadoHuella = "AA");
        }
    }

    // ── Lo que en la copia estaba por enviar ────────────────────────────────

    [Theory]
    [InlineData("2027-01-17")]
    [InlineData("2027-01-18")]
    public async Task Una_anulacion_sin_enviar_se_envia_aunque_la_factura_ya_conste(string dia)
    {
        using var a = new Averia((a, e) =>
        {
            a.Emitir(e, dia);
            a.Comunicar(e);
            e.Correcciones.Anular(a.F, "No debió existir");
        });
        Assert.Empty((await a.ComprobarAsync()).PorRevisar);
        Assert.Equal((SituacionHacienda.Comunicada, "Anulado"), (a.Resumen.Hacienda, a.EnHacienda));
    }

    [Theory]
    [InlineData("2027-01-17")]
    [InlineData("2027-01-18")]
    public async Task Una_factura_comunicada_otra_vez_y_sin_enviar_se_envia(string dia)
    {
        using var a = new Averia((a, e) =>
        {
            a.Emitir(e, dia);
            a.Comunicar(e);
            a.VolverAComunicar(e);
        });
        Assert.Equal(1, a.Hacienda.Situacion().Pendientes);
        await a.ComprobarAsync();
        Assert.Equal(a.Nuevo.Registros(a.F)[^1].Huella, a.Aeat.Registro.Single().Value.Xml.Valor("Huella"));
        Assert.Equal(SituacionHacienda.Comunicada, a.Resumen.Hacienda);
    }

    [Theory]
    [InlineData("2027-01-17", false)]
    [InlineData("2027-01-17", true)]
    [InlineData("2027-01-18", false)]
    public async Task Una_factura_que_se_envio_despues_de_la_copia_consta_como_comunicada(string dia, bool elProgramaSeAdelanta)
    {
        using var a = new Averia((a, e) => a.Emitir(e, dia), (a, e) => a.Comunicar(e));
        if (elProgramaSeAdelanta)
        {
            a.Comunicar(a.Nuevo); // Manda lo pendiente nada más abrirse. Hacienda dice «duplicado», y se compara: es el mismo
            Assert.Equal(SituacionHacienda.Comunicada, a.Resumen.Hacienda);
        }

        await a.ComprobarAsync();
        Assert.Equal((SituacionHacienda.Comunicada, elProgramaSeAdelanta ? 2 : 1), (a.Resumen.Hacienda, a.Aeat.Envios));
        Assert.All(a.Nuevo.Bd.Leer(s => s.Registros.DeFactura(a.F)), r => Assert.Equal(ResultadoRegistro.Correcto, r.Resultado));
    }

    // ── Lo que cambió después de la copia ───────────────────────────────────

    [Theory]
    [InlineData("2027-01-16", true, false, false)]
    [InlineData("2027-01-16", true, false, true)]
    [InlineData("2027-01-18", true, false, false)]
    [InlineData("2027-01-16", false, false, false)] // Ni siquiera se había enviado
    [InlineData("2027-01-16", false, false, true)]
    [InlineData("2027-01-18", false, false, false)]
    [InlineData("2027-01-16", false, true, false)]
    [InlineData("2027-01-16", false, true, true)]
    public async Task Una_factura_anulada_despues_de_la_copia_queda_anulada(string dia, bool enviadaAntes, bool elProgramaSeAdelanta, bool deLaOtraManera)
    {
        using var a = new Averia((a, e) =>
        {
            a.Aeat.DeLaOtraManera = deLaOtraManera;
            a.Emitir(e, dia);
            if (enviadaAntes) a.Comunicar(e);
        }, (a, e) =>
        {
            if (!enviadaAntes) a.Comunicar(e);
            e.Correcciones.Anular(a.F, "No debió existir");
            a.Comunicar(e);
        });
        if (elProgramaSeAdelanta) a.Comunicar(a.Nuevo);
        Assert.Empty((await a.ComprobarAsync()).PorRevisar);
        Assert.Equal((EstadoFactura.Anulada, SituacionHacienda.Comunicada, "Anulado"), (a.Resumen.Estado, a.Resumen.Hacienda, a.EnHacienda));
        Assert.All(a.Nuevo.Bd.Leer(s => s.Registros.DeFactura(a.F)), r => Assert.Equal(ResultadoRegistro.Correcto, r.Resultado));
        Assert.Empty((await a.Conciliacion.BuscarOtraVezAsync(a.Nuevo)).PorRevisar); // Repetirlo no cambia nada
    }

    [Theory]
    [InlineData("2027-01-16", true, false)]
    [InlineData("2027-01-18", true, false)]
    [InlineData("2027-01-16", false, false)]
    [InlineData("2027-01-18", false, false)]
    [InlineData("2027-01-16", false, true)]
    public async Task Una_factura_rechazada_y_arreglada_despues_de_la_copia_consta_como_comunicada(string dia, bool rechazadaAntes, bool elProgramaSeAdelanta)
    {
        using var a = new Averia((a, e) =>
        {
            a.Aeat.FueraDelCenso.Add(e.Marta.IdNumero!);
            a.Emitir(e, dia);
            if (rechazadaAntes) a.Comunicar(e);
        }, (a, e) =>
        {
            if (!rechazadaAntes) a.Comunicar(e);
            Assert.Equal(SituacionHacienda.Rechazada, e.Facturas.Resumen(a.F)!.Hacienda);
            a.Aeat.FueraDelCenso.Clear();
            a.VolverAComunicar(e);
            a.Comunicar(e);
        });
        if (elProgramaSeAdelanta) a.Comunicar(a.Nuevo);
        Assert.Empty((await a.ComprobarAsync()).PorRevisar);
        Assert.Equal(SituacionHacienda.Comunicada, a.Resumen.Hacienda);
        Assert.Empty(a.Hacienda.Situacion().PorResolver);
    }

    /// <summary>
    /// Se restaura una copia vieja, se trabaja con ella y, tras otra avería, se restaura una más nueva, de antes de la primera. En esa consta rechazado
    /// un registro que Hacienda aceptó en medio. Si se volviera a comunicar como si no lo tuviera, lo rechazaría siempre.
    /// </summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(1, false, true)]
    public async Task Si_Hacienda_acepto_un_registro_que_aqui_consta_rechazado_se_puede_seguir(int elQueTiene, bool elUltimoSeRechazo, bool elProgramaSeAdelanta = false)
    {
        using var a = new Averia((a, e) =>
        {
            a.Aeat.FueraDelCenso.Add(e.Marta.IdNumero!);
            a.Emitir(e, "2027-01-16");
            a.Comunicar(e);
            a.VolverAComunicar(e);
            a.Comunicar(e);
            a.VolverAComunicar(e);
            if (elUltimoSeRechazo) a.Comunicar(e);
            Assert.Equal(elUltimoSeRechazo ? 0 : 1, e.Bd.Leer(s => s.Registros.ContarPendientes()));
        }, (a, e) =>
        {
            a.Aeat.FueraDelCenso.Clear();
            a.Aeat.Registro[(Numero, "16-01-2027")] = (e.Registros(a.F)[elQueTiene].Xml(), "Correcto", null, null);
        });
        if (elProgramaSeAdelanta)
        {
            a.Comunicar(a.Nuevo); // «La anterior la rechazaste»: no es verdad, y Hacienda no lo admite
            Assert.Equal(3000, a.Nuevo.Bd.Leer(s => s.Registros.DeFactura(a.F))[^1].CodigoError);
        }

        await a.ComprobarAsync();
        if (elUltimoSeRechazo)
        {
            a.VolverAComunicar(a.Nuevo);
            Assert.Equal("S", a.Nuevo.Registros(a.F)[^1].Xml().Valor("RechazoPrevio"));
            a.Comunicar(a.Nuevo);
        }

        Assert.Equal((SituacionHacienda.Comunicada, 0), (a.Resumen.Hacienda, a.Hacienda.Situacion().PorResolver.Count));
    }

    [Fact]
    public async Task Un_aviso_de_Hacienda_que_llego_despues_de_la_copia_tambien_se_ve()
    {
        using var a = new Averia((a, e) => a.Emitir(e, "2027-01-17"), (a, e) =>
        {
            a.Comunicar(e);
            var (clave, consta) = a.Aeat.Registro.Single();
            a.Aeat.Registro[clave] = consta with { Estado = "AceptadoConErrores", Codigo = 2001, Error = "El NIF no está identificado" };
        });
        await a.ComprobarAsync();
        Assert.Equal(SituacionHacienda.Revisar, a.Resumen.Hacienda);
        Assert.Equal([a.F], a.Hacienda.Situacion().PorResolver.Select(p => p.FacturaId));
    }

    [Fact]
    public async Task Una_factura_corregida_y_las_dos_anuladas_despues_quedan_anuladas()
    {
        using var a = new Averia((a, e) =>
        {
            a.Emitir(e, "2027-01-16");
            e.Emitir(e.Correcciones.PrepararRectificativa(a.F, QueHaPasado.ImporteEquivocado, "x"));
            a.Comunicar(e);
        }, (a, e) =>
        {
            e.Correcciones.Anular(e.Facturas.Listar(new FiltroFacturas()).Single(f => f.Tipo == TipoFactura.R4).Id, "Era otra");
            e.Correcciones.Anular(a.F, "No debió existir");
            a.Comunicar(e);
        });
        Assert.Empty((await a.ComprobarAsync()).PorRevisar);
        Assert.All(a.Nuevo.Facturas.Listar(new FiltroFacturas()), f => Assert.Equal(EstadoFactura.Anulada, f.Estado));
        Assert.Equal(0, a.Nuevo.Inicio.Resumen().Pendiente);
    }

    [Fact]
    public async Task Si_la_anulada_tiene_cobros_en_la_copia_se_dice()
    {
        using var a = new Averia((a, e) =>
        {
            a.Emitir(e, "2027-01-16");
            a.Comunicar(e);
            e.Cobrar(a.F, "2027-01-16", "10");
        }, (a, e) =>
        {
            e.Cobros.Anular(e.Cobros.De(a.F).Single().Id, "Me equivoqué");
            e.Correcciones.Anular(a.F, "No debió existir");
            a.Comunicar(e);
        });
        Assert.Contains($"La factura {Numero} consta anulada en Hacienda, pero aquí tiene cobros", Assert.Single((await a.ComprobarAsync()).PorRevisar), StringComparison.Ordinal);
        a.Nuevo.Cobros.Anular(a.Nuevo.Cobros.De(a.F).Single().Id, "Me equivoqué");
        a.Nuevo.Correcciones.Anular(a.F, "No debió existir");
        a.Comunicar(a.Nuevo);
        Assert.Equal((EstadoFactura.Anulada, SituacionHacienda.Comunicada), (a.Resumen.Estado, a.Resumen.Hacienda));
    }

    // ── Otra factura con el mismo número ────────────────────────────────────

    [Theory]
    [InlineData("2027-01-18", "999")]
    [InlineData("2027-01-19", "50")]
    public async Task Otra_factura_distinta_con_ese_numero_no_se_da_por_buena(string dia, string precio)
    {
        using var a = new Averia((a, e) => a.Emitir(e, "2027-01-18"), (a, _) =>
        {
            using var otro = Montaje.Crear();
            otro.Reloj.Poner(dia);
            var ajena = otro.Emitir(otro.Borrador(otro.Marta, otro.Linea("1", precio)));
            a.Aeat.Registro[(Numero, RegistroXml.Fecha(ajena.Fecha))] = (otro.Registros(ajena.Id).Single().Xml(), "Correcto", null, null);
        });
        var h = await a.Conciliacion.BuscarAsync(null, Ct);
        Assert.Contains($"La factura {Numero} no es la misma aquí que en Hacienda", Assert.Single(h.PorRevisar), StringComparison.Ordinal);
        Assert.Equal(1, a.Hacienda.Situacion().Pendientes); // Sigue sin enviar: lo que tiene Hacienda no es esta
    }

    [Fact]
    public async Task Si_Hacienda_tiene_dos_con_el_mismo_numero_se_dice()
    {
        using var a = new Averia((_, _) => { }, (a, e) =>
        {
            a.Emitir(e, "2027-01-19");
            a.Comunicar(e);
            using var otro = Montaje.Crear();
            otro.Reloj.Poner("2027-01-20");
            var ajena = otro.Emitir(otro.Borrador(otro.Marta, otro.Linea("1", "50")));
            a.Aeat.Registro[(Numero, "20-01-2027")] = (otro.Registros(ajena.Id).Single().Xml(), "Correcto", null, null);
        });
        var h = await a.Conciliacion.BuscarAsync(null, Ct);
        Assert.Equal((1, $"Hacienda tiene dos facturas distintas con el número {Numero}. Consúltalo con tu asesor."), (h.Nuevas.Count, Assert.Single(h.PorRevisar)));
    }

    // ── Rectificativas recuperadas ──────────────────────────────────────────

    [Theory]
    [InlineData(QueHaPasado.ImporteEquivocado, "1", "40")]
    [InlineData(QueHaPasado.DevolucionODescuento, "-1", "10")]
    public async Task Al_recuperar_una_rectificativa_se_debe_lo_mismo_que_antes(QueHaPasado motivo, string cantidad, string precio)
    {
        using var a = new Averia((a, e) =>
        {
            a.Emitir(e, "2027-01-16");
            a.Comunicar(e);
        }, (a, e) =>
        {
            e.Emitir(e.Facturas.Guardar(e.Correcciones.PrepararRectificativa(a.F, motivo, "x") with { Lineas = [e.Linea(cantidad, precio)] }));
            a.Comunicar(e);
        });
        await a.ComprobarAsync();
        Assert.Equal((48.40m, 48.40m), (a.Roto.Inicio.Resumen().Pendiente, a.Nuevo.Inicio.Resumen().Pendiente));
        Assert.Equal(a.Roto.Facturas.Listar(new FiltroFacturas()).Select(f => (f.NumSerie, f.Pendiente)), a.Nuevo.Facturas.Listar(new FiltroFacturas()).Select(f => (f.NumSerie, f.Pendiente)));
    }

    /// <summary>Con otro prefijo, por orden alfabético la rectificativa iría antes que la factura que corrige.</summary>
    [Fact]
    public async Task Una_rectificativa_del_mismo_dia_se_recupera_despues_de_la_que_corrige()
    {
        using var a = new Averia((_, _) => { }, (a, e) =>
        {
            e.Configuracion.CambiarSerie(e.Configuracion.CrearSerie(UsoSerie.Rectificativa, "ABONO", 1).Id, predeterminada: true, activa: true);
            a.Emitir(e, "2027-01-20");
            var r = e.Emitir(e.Facturas.Guardar(e.Correcciones.PrepararRectificativa(a.F, QueHaPasado.ImporteEquivocado, "x") with { Lineas = [e.Linea("1", "40")] }));
            Assert.Equal("ABONO-2027-0001", r.NumSerie);
            a.Comunicar(e);
        });
        await a.ComprobarAsync();
        var r = a.Nuevo.Facturas.Listar(new FiltroFacturas()).Single(f => f.Tipo == TipoFactura.R4);
        Assert.Equal(Numero, a.Nuevo.Facturas.Obtener(r.Id)!.Relaciones.Single().NumSerie);
        Assert.Equal(40m, a.Nuevo.Informes.Iva(Periodo.Anio(2027)).Totales![1]); // Y no 90
    }

    [Fact]
    public async Task Si_corrige_una_del_programa_anterior_que_no_esta_se_avisa_antes_de_recuperarla()
    {
        using var a = new Averia((_, _) => { }, (a, e) =>
        {
            var antigua = e.Facturas.TraerDeOtroPrograma(e.Facturas.NuevaPara(e.Marta.Id) with { Lineas = [e.Linea("1", "100")] }, "2026/115", new DateOnly(2026, 12, 10), null, cobrada: true);
            e.Emitir(e.Correcciones.PrepararRectificativa(antigua.Id, QueHaPasado.ImporteEquivocado, "x"));
            a.Comunicar(e);
        });
        Assert.StartsWith("La R-2027-0001 corrige la 2026/115, que no está aquí.", Assert.Single((await a.Conciliacion.BuscarAsync(null, Ct)).PorRevisar), StringComparison.Ordinal);
        a.Nuevo.Facturas.TraerDeOtroPrograma(a.Nuevo.Facturas.NuevaPara(2) with { Lineas = [a.Nuevo.Linea(a.Roto, "1", "100")] }, "2026/115", new DateOnly(2026, 12, 10), null, cobrada: true);
        Assert.Empty((await a.ComprobarAsync()).PorRevisar);
        Assert.Equal(0m, a.Nuevo.Informes.Iva(Periodo.Anio(2027)).Totales![1]); // En 2027 solo cuenta la diferencia
    }

    [Fact]
    public async Task Una_recuperada_con_un_aviso_de_Hacienda_se_dice()
    {
        using var a = new Averia((_, _) => { }, (a, e) =>
        {
            a.Emitir(e, "2027-01-20");
            a.Comunicar(e);
            var (clave, consta) = a.Aeat.Registro.Single();
            a.Aeat.Registro[clave] = consta with { Estado = "AceptadoConErrores", Codigo = 2001, Error = "El NIF no está identificado" };
        });
        Assert.StartsWith($"Hacienda tiene la factura {Numero} con un aviso: «Hacienda no encuentra a tu cliente».", Assert.Single((await a.ComprobarAsync()).PorRevisar), StringComparison.Ordinal);
    }

    // ── Números que faltan ──────────────────────────────────────────────────

    /// <summary>Hacienda no guarda las que rechaza: si después aceptó otra, falta un número en medio. La tiene el cliente.</summary>
    [Fact]
    public async Task Una_rechazada_despues_de_la_copia_se_echa_en_falta_y_se_escribe()
    {
        using var a = new Averia((a, e) =>
        {
            a.Emitir(e, "2027-01-16");
            a.Comunicar(e);
        }, (a, e) =>
        {
            a.Aeat.FueraDelCenso.Add(e.Norte.IdNumero!);
            e.Emitir("2027-01-19", e.Norte, [e.Linea("1", "60")]);
            e.Emitir("2027-01-20", e.Marta, [e.Linea("1", "70")]);
            a.Comunicar(e);
            a.Aeat.FueraDelCenso.Clear();
        });
        var c = a.Conciliacion;
        c.Incorporar((await c.BuscarAsync(null, Ct)).Nuevas);
        var ultima = c.Ultimas().Single(u => u.Uso == UsoSerie.Factura);
        Assert.Equal((3, 2), (ultima.UltimoNumero, ultima.Hueco));
        var numeros = c.Ultimas().ToDictionary(u => u.SerieId, u => u.UltimoNumero);
        Assert.Equal("Falta la factura F-2027-0002.", Assert.Throws<ReglaNegocioException>(() => c.Terminar(numeros)).Message);

        var papel = a.Nuevo.Facturas.NuevaPara(1) with { Lineas = [a.Nuevo.Linea(a.Roto, "1", "60")] };
        void NoVale(string dice, int numero, string dia) => Assert.Contains(dice, Assert.Throws<ReglaNegocioException>(() => c.Escribir(papel, ultima.SerieId, numero, Entorno.F(dia), null)).Message, StringComparison.Ordinal);
        NoVale("La siguiente que falta es la F-2027-0002", 4, "2027-01-20");
        NoVale("no encaja", 2, "2027-01-15"); // Antes que la 1
        NoVale("no encaja", 2, "2027-01-21"); // Después que la 3
        papel = papel with { Lineas = [a.Nuevo.Linea(a.Roto, "-1", "60")] };
        NoVale("no puede quedar en negativo", 2, "2027-01-19");
        papel = papel with { Lineas = [a.Nuevo.Linea(a.Roto, "1", "60")] };
        var id = c.Escribir(papel, ultima.SerieId, 2, new DateOnly(2027, 1, 19), null);
        Assert.Null(c.Ultimas().Single(u => u.Uso == UsoSerie.Factura).Hueco);
        c.Terminar(numeros);
        a.Comunicar(a.Nuevo);
        Assert.Equal(("F-2027-0002", SituacionHacienda.Comunicada), (a.Nuevo.Facturas.Resumen(id)!.NumSerie, a.Nuevo.Facturas.Resumen(id)!.Hacienda));
        Assert.Equal("F-2027-0004", a.Nuevo.Configuracion.ProximoNumero(UsoSerie.Factura));
        Assert.Equal(180m, a.Nuevo.Inicio.Resumen().FacturadoAnio);
    }

    [Fact]
    public async Task Si_la_que_falta_no_aparece_se_puede_seguir_y_queda_anotado()
    {
        using var a = new Averia((_, _) => { }, (a, e) =>
        {
            a.Aeat.FueraDelCenso.Add(e.Norte.IdNumero!);
            e.Emitir("2027-01-19", e.Norte, [e.Linea("1", "60")]);
            e.Emitir("2027-01-20", e.Marta, [e.Linea("1", "70")]);
            a.Comunicar(e);
        });
        a.Conciliacion.Incorporar((await a.Conciliacion.BuscarAsync(null, Ct)).Nuevas);
        Assert.Equal(["F-2027-0001"], a.Conciliacion.QueFaltan());
        a.Conciliacion.Terminar(a.Conciliacion.Ultimas().ToDictionary(u => u.SerieId, u => u.UltimoNumero), sinLasQueFaltan: true);
        Assert.Equal("F-2027-0003", a.Nuevo.Configuracion.ProximoNumero(UsoSerie.Factura));
        Assert.Contains("F-2027-0001", a.Nuevo.Bd.Leer(s => s.Auditoria.Listar(null, null, 5)).Single(x => x.Tipo == "RESTAURACION_COMPROBADA").Detalle, StringComparison.Ordinal);
    }

    /// <summary>Escrita como una factura cualquiera, Hacienda la recibiría como si fuera una venta más.</summary>
    [Theory]
    [InlineData("-1", "10", "IVA_21", TipoFactura.R1, ModoRectificacion.Diferencias)]
    [InlineData("1", "40", "IVA_21", TipoFactura.R4, ModoRectificacion.Sustitucion)]
    [InlineData("1", "50", "IVA_10", TipoFactura.R1, ModoRectificacion.Sustitucion)]
    public async Task Una_rectificativa_que_no_llego_se_escribe_como_lo_que_es(string cantidad, string precio, string iva, TipoFactura tipo, ModoRectificacion modo)
    {
        using var a = new Averia((a, e) =>
        {
            a.Emitir(e, "2027-01-16");
            a.Comunicar(e);
        });
        var c = a.Conciliacion;
        await c.BuscarAsync(null, Ct);
        var serie = c.Ultimas().Single(u => u.Uso == UsoSerie.Rectificativa).SerieId;
        void NoVale(string dice, Action accion) => Assert.Contains(dice, Assert.Throws<ReglaNegocioException>(accion).Message, StringComparison.Ordinal);
        NoVale("No encontramos la factura «F-2027-0009»", () => c.RectificativaEnPapel(" F-2027-0009 "));
        NoVale("Falta decir qué factura corrige la R-2027-0001", () => c.Escribir(a.Nuevo.Facturas.NuevaPara(2) with { Lineas = [a.Nuevo.Linea(a.Roto, "1", "40")] }, serie, 1, new DateOnly(2027, 1, 20), null));

        var papel = c.RectificativaEnPapel(Numero.ToLowerInvariant()) with { Lineas = [a.Roto.Linea(cantidad, precio, iva)] };
        var r = a.Nuevo.Facturas.Obtener(c.Escribir(papel, serie, 1, new DateOnly(2027, 1, 20), null))!;
        Assert.Equal(("R-2027-0001", tipo, (ModoRectificacion?)modo, Numero, new DateOnly(2027, 1, 16)), (r.NumSerie, r.Tipo, r.Rectificacion, r.Relaciones.Single().NumSerie, r.FechaOperacion));
        Assert.Equal(modo == ModoRectificacion.Sustitucion ? 50m : null, r.BaseRectificada);
        if (modo == ModoRectificacion.Sustitucion) NoVale("ya la sustituye la R-2027-0001", () => c.RectificativaEnPapel(Numero));
        c.Terminar(c.Ultimas().ToDictionary(u => u.SerieId, u => u.UltimoNumero));
        a.Comunicar(a.Nuevo);
        Assert.Equal(tipo.ToString(), a.Aeat.Registro.Single(x => x.Key.Num == "R-2027-0001").Value.Xml.Valor("TipoFactura"));
        Assert.Equal(modo == ModoRectificacion.Sustitucion ? r.TotalPagar : 60.50m + r.TotalPagar, a.Nuevo.Inicio.Resumen().Pendiente);
    }

    /// <summary>
    /// Lo normal con un NIF equivocado: Hacienda rechaza la factura y se corrige con otra, que sí acepta. Después de restaurar solo se encuentra la
    /// segunda. Sin la primera, en los libros contarían las dos.
    /// </summary>
    [Fact]
    public async Task Una_rectificativa_espera_a_que_se_escriba_la_que_corrige()
    {
        using var a = new Averia((a, e) => a.Emitir(e, "2027-01-16"), (a, e) =>
        {
            a.Aeat.FueraDelCenso.Add(e.Norte.IdNumero!);
            var mala = e.Emitir("2027-01-19", e.Norte, [e.Linea("1", "60")]);
            a.Comunicar(e);
            a.Aeat.FueraDelCenso.Clear();
            e.Reloj.Poner("2027-01-20");
            e.Emitir(e.Correcciones.PrepararRectificativa(mala.Id, QueHaPasado.DatosDelCliente, "El NIF estaba mal"));
            a.Comunicar(e);
        });
        var c = a.Conciliacion;
        var h = await c.BuscarAsync(null, Ct);
        c.Incorporar(h.Nuevas);
        Assert.Equal(["R-2027-0001"], h.Nuevas.Select(n => n.Registro.NumSerie));
        Assert.Single(a.Nuevo.Facturas.Listar(new FiltroFacturas())); // Aún no
        Assert.Equal([("F-2027", 1, (int?)2), ("R-2027", 1, null)], c.Ultimas().Select(u => (u.Codigo, u.UltimoNumero, u.Hueco)));
        Assert.Equal(["F-2027-0002"], c.QueFaltan());

        var serie = c.Ultimas().Single(u => u.Uso == UsoSerie.Factura).SerieId;
        void NoVale(string precio, string dia) => Assert.Contains("No coincide con la R-2027-0001, que la sustituye. Tiene que ser del 19/01/2027, con 60,00", Assert.Throws<ReglaNegocioException>(() =>
            c.Escribir(a.Nuevo.Facturas.NuevaPara(1) with { Lineas = [a.Nuevo.Linea(a.Roto, "1", precio)] }, serie, 2, Entorno.F(dia), null)).Message, StringComparison.Ordinal);
        NoVale("61", "2027-01-19");
        NoVale("60", "2027-01-18");
        c.Escribir(a.Nuevo.Facturas.NuevaPara(1) with { Lineas = [a.Nuevo.Linea(a.Roto, "1", "60")] }, serie, 2, new DateOnly(2027, 1, 19), null);
        Assert.Empty(c.QueFaltan());
        var r = a.Nuevo.Facturas.Listar(new FiltroFacturas()).Single(f => f.Tipo == TipoFactura.R4); // Ya ha entrado, enlazada con la suya
        Assert.Equal("F-2027-0002", a.Nuevo.Facturas.Obtener(r.Id)!.Relaciones.Single().NumSerie);
        c.Terminar(c.Ultimas().ToDictionary(u => u.SerieId, u => u.UltimoNumero));
        Assert.Equal((110m, 110m), (a.Roto.Inicio.Resumen().FacturadoAnio, a.Nuevo.Inicio.Resumen().FacturadoAnio));
        Assert.Equal("R-2027-0002", a.Nuevo.Configuracion.ProximoNumero(UsoSerie.Rectificativa));
    }

    [Fact]
    public async Task Si_no_aparece_la_que_corrige_se_incorpora_sola_al_terminar()
    {
        using var a = new Averia((a, e) => a.Emitir(e, "2027-01-16"), (a, e) =>
        {
            a.Aeat.FueraDelCenso.Add(e.Norte.IdNumero!);
            var mala = e.Emitir("2027-01-19", e.Norte, [e.Linea("1", "60")]);
            a.Comunicar(e);
            a.Aeat.FueraDelCenso.Clear();
            var buena = e.Emitir(e.Correcciones.PrepararRectificativa(mala.Id, QueHaPasado.DatosDelCliente, "El NIF estaba mal"));
            e.Emitir(e.Correcciones.PrepararRectificativa(buena.Id, QueHaPasado.ImporteEquivocado, "Y el precio"));
            a.Comunicar(e);
        });
        a.Conciliacion.Incorporar((await a.Conciliacion.BuscarAsync(null, Ct)).Nuevas);
        a.Conciliacion.Terminar(a.Conciliacion.Ultimas().ToDictionary(u => u.SerieId, u => u.UltimoNumero), sinLasQueFaltan: true);
        Assert.Equal(["R-2027-0002", "R-2027-0001", Numero], a.Nuevo.Facturas.Listar(new FiltroFacturas()).Select(f => f.NumSerie));
        Assert.Equal((110m, "R-2027-0003"), (a.Nuevo.Inicio.Resumen().FacturadoAnio, a.Nuevo.Configuracion.ProximoNumero(UsoSerie.Rectificativa)));
    }

    /// <summary>La copia es de diciembre, y las primeras de enero no llegaron a enviarse: aquí no hay rastro de la numeración nueva.</summary>
    [Fact]
    public async Task Tambien_se_pregunta_por_la_numeracion_del_anio_nuevo()
    {
        using var viejo = Montaje.Crear();
        viejo.Emitir("2027-12-30", viejo.Marta, [viejo.Linea("1", "50")]);
        viejo.Configuracion.CrearSerie(UsoSerie.Factura, "OBRA", 1);
        var copia = viejo.Copiar();
        using var e = new Entorno(conDatos: false, fiscal: e => new ModuloVerifactu(Montaje.Productor, EntornoAeat.Pruebas, e.Certificados, new MarcaDePrueba { Marca = "nuevo" }, e.Reloj), copiaDe: copia);
        e.Reloj.Poner("2028-01-10");
        e.Certificados.Lista.Add(new CertificadoInfo("AA", "Ana Ejemplo Ficticio", "89890001K", new DateOnly(2030, 1, 1), "Pruebas"));
        e.Configuracion.Cambiar(p => p.CertificadoHuella = "AA");
        using var hacienda = new ServicioHacienda(e.Bd, e.Modulo(), e.Certificados, new ServidorAeatDePrueba(() => e.Reloj.Ahora), e.Reloj);
        var c = new ServicioConciliacion(e.Bd, hacienda, e.Modulo(), new CarpetaDePrueba(), e.Reloj);
        e.Bd.Escribir(s => ServicioConciliacion.Empezar(s, e.Modulo(), new DateOnly(2027, 12, 30)));

        await c.BuscarAsync(null, Ct);
        await c.BuscarAsync(null, Ct); // Repetirlo no crea otras
        Assert.Equal(["F-2027", "OBRA-2027", "R-2027", "F-2028", "OBRA-2028", "R-2028"], c.Ultimas().Select(u => u.Codigo));
        var serie = c.Ultimas().Single(u => u.Codigo == "F-2028").SerieId;
        c.Escribir(e.Facturas.NuevaPara(2) with { Lineas = [e.Linea(viejo, "1", "80")] }, serie, 1, new DateOnly(2028, 1, 3), null);
        c.Terminar(c.Ultimas().ToDictionary(u => u.SerieId, u => u.UltimoNumero));
        Assert.Equal("F-2028-0002", e.Configuracion.ProximoNumero(UsoSerie.Factura));
        Assert.Equal("R-2028-0001", e.Configuracion.ProximoNumero(UsoSerie.Rectificativa));
    }

    /// <summary>Una numeración que se creó después de la copia puede no empezar en el 1.</summary>
    [Fact]
    public async Task De_una_numeracion_desconocida_no_se_echan_en_falta_las_anteriores()
    {
        using var a = new Averia((_, _) => { }, (a, e) =>
        {
            var obra = e.Configuracion.CrearSerie(UsoSerie.Factura, "OBRA", 50);
            e.Emitir(e.Facturas.Guardar(e.Facturas.NuevaPara(e.Marta.Id) with { Lineas = [e.Linea("1", "10")], SerieId = obra.Id }));
            e.Emitir(e.Facturas.Guardar(e.Facturas.NuevaPara(e.Marta.Id) with { Lineas = [e.Linea("1", "20")], SerieId = obra.Id }));
            a.Comunicar(e);
        });
        await a.ComprobarAsync();
        Assert.Equal((51, (int?)null), a.Conciliacion.Ultimas().Where(u => u.Codigo == "OBRA-2027").Select(u => (u.UltimoNumero, u.Hueco)).Single());
        Assert.Equal("OBRA-2027-0052", a.Nuevo.Configuracion.Series().Single(s => s.Codigo == "OBRA-2027").Siguiente);
    }
}

file static class Ayudas
{
    /// <summary>En los datos restaurados el IVA lleva los mismos identificadores que en los de antes.</summary>
    public static Dominio.Documentos.LineaDocumento Linea(this Entorno _, Entorno antes, string cantidad, string precio) => antes.Linea(cantidad, precio);

    public static Task<Hallazgos> BuscarOtraVezAsync(this ServicioConciliacion c, Entorno e)
    {
        e.Configuracion.Cambiar(p => p.ConciliacionDesde = new DateOnly(2027, 1, 18));
        return c.BuscarAsync(null, CancellationToken.None);
    }
}

using FactuDesk.Aplicacion.Cobros;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Cobros;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Enlace.Contrato;
using static FactuDesk.Pruebas.Entorno;

namespace FactuDesk.Enlace.Pruebas;

/// <summary>Los catorce casos de docs/TEST_CASES.md §5, de punta a punta: móvil, servidor, Enlace y FactuDesk. Cada uno empieza con 1.193,00 pendientes.</summary>
public class CobrosDelMovilPruebas(ServidorDePrueba servidor) : IClassFixture<ServidorDePrueba>
{
    /// <summary>Un ordenador y un móvil al día, el 30/04/2027.</summary>
    private async Task ConAsync(Func<Ordenador, MovilDePrueba, Task> hacer)
    {
        using var pc = await Ordenador.ActivarAsync(servidor, Escenarios.JuegoDeDatos());
        await pc.PasarAsync();
        using var m = await pc.EmparejarAsync();
        await m.DescargarAsync();
        Assert.Equal(119_300, m.Pendiente);
        await hacer(pc, m);
    }

    /// <summary>El ordenador recoge, el móvil descarga, y los dos ven lo mismo.</summary>
    private static async Task ComprobarAsync(Ordenador pc, MovilDePrueba m, string pendienteTotal, params (string Numero, string Pendiente, SituacionCobro Situacion)[] facturas)
    {
        await pc.PasarAsync();
        await m.DescargarAsync();
        Assert.Equal(D(pendienteTotal), pc.F.Pendiente());
        Assert.Equal(Serializacion.Centimos(D(pendienteTotal)), m.Pendiente);
        Assert.Equal(m.Pendiente, m.Resumen.Pendiente.Importe);
        foreach (var (numero, pendiente, situacion) in facturas)
        {
            var f = pc.F.Factura(numero);
            Assert.Equal((numero, D(pendiente), situacion), (numero, f.Pendiente, f.Cobro(pc.F.Reloj.Hoy)));
            Assert.Equal(Serializacion.Centimos(D(pendiente)), m.Facturas[numero].APagar - m.Facturas[numero].Cobrado);
        }
    }

    private static void Responde(MovilDePrueba m, Operacion o, EstadoOperacion estado, MotivoOperacion? motivo = null) => Assert.Equal((estado, motivo), (m.Respuestas[o.Uid].Estado, m.Respuestas[o.Uid].Motivo));

    [Fact]
    public Task M01_Marcar_como_cobrada() => ConAsync(async (pc, m) =>
    {
        var o = await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30", forma: 2, nota: "En mano"));
        await ComprobarAsync(pc, m, "786", ("F-2027-0007", "0", SituacionCobro.Cobrada));
        Responde(m, o, EstadoOperacion.Aplicada);
        // En FactuDesk queda como cualquier otro cobro, y se ve de dónde vino
        var c = pc.F.Cobros.De(pc.F.Factura("F-2027-0007").Id).Single();
        Assert.Equal((o.Uid, 407m, F("2027-04-30"), 2L, "En mano", "Apuntado en el móvil"), (c.Uid, c.Importe, c.Fecha, c.FormaPagoId!.Value, c.Nota, c.Referencia));
        Assert.Equal((true, "Efectivo", "En mano"), (m.Facturas["F-2027-0007"].Cobros[0].DelMovil, m.Facturas["F-2027-0007"].Cobros[0].Forma, m.Facturas["F-2027-0007"].Cobros[0].Nota));
        Assert.False(m.Facturas["F-2027-0003"].Cobros[0].DelMovil);
        Assert.Equal(1, pc.F.Bd.Leer(s => s.Auditoria.Listar("factura", c.FacturaId, 100)).Count(a => a.Tipo == "COBRO_REGISTRADO"));
        // Y en el servidor ya no queda nada de él
        Assert.Empty((await pc.Servidor.OperacionesAsync(0, TestContext.Current.CancellationToken)).Operaciones);
    });

    [Fact]
    public Task M02_Se_corta_la_red_y_llega_tres_veces() => ConAsync(async (pc, m) =>
    {
        var o = m.Cobro("F-2027-0007", "407", "2027-04-30");
        var sobre = m.Cerrar(o);
        await m.EnviarAsync(o.Uid, sobre);
        await m.EnviarAsync(o.Uid, sobre);
        await pc.PasarAsync();
        await m.EnviarAsync(o.Uid, sobre); // El ordenador ya lo recogió, pero el móvil aún no lo sabe
        await ComprobarAsync(pc, m, "786", ("F-2027-0007", "0", SituacionCobro.Cobrada));
        Responde(m, o, EstadoOperacion.Aplicada);
        Assert.Single(pc.F.Cobros.De(pc.F.Factura("F-2027-0007").Id));
    });

    [Fact]
    public Task M03_Un_cobro_parcial() => ConAsync(async (pc, m) =>
    {
        await m.EnviarAsync(m.Cobro("F-2027-0008", "100", "2027-04-30"));
        await ComprobarAsync(pc, m, "1093", ("F-2027-0008", "430", SituacionCobro.Parcial));
    });

    [Fact]
    public Task M04_Apuntado_en_los_dos_sitios() => ConAsync(async (pc, m) =>
    {
        pc.F.Cobrar(pc.F.Factura("F-2027-0007").Id, "2027-04-30", "407");
        var o = await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30"));
        await ComprobarAsync(pc, m, "786", ("F-2027-0007", "0", SituacionCobro.Cobrada));
        Responde(m, o, EstadoOperacion.PorRevisar, MotivoOperacion.SuperaLoPendiente);
        // «Es el mismo»: se descarta y no cambia nada
        await m.EnviarAsync(MovilDePrueba.Contestar(o, DecisionMovil.Descartar));
        await ComprobarAsync(pc, m, "786", ("F-2027-0007", "0", SituacionCobro.Cobrada));
        Responde(m, o, EstadoOperacion.Descartada, MotivoOperacion.Retirada);
        Assert.Single(pc.F.Cobros.De(pc.F.Factura("F-2027-0007").Id));
    });

    [Fact]
    public Task Si_dice_que_le_han_pagado_dos_veces_no_se_le_pregunta_otra_cosa() => ConAsync(async (pc, m) =>
    {
        pc.F.Cobrar(pc.F.Factura("F-2027-0007").Id, "2027-04-30", "407");
        var o = await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30"));
        await pc.PasarAsync();
        await m.EnviarAsync(MovilDePrueba.Contestar(o, DecisionMovil.Aplicar));
        await ComprobarAsync(pc, m, "786", ("F-2027-0007", "-407", SituacionCobro.ADevolver));
        Responde(m, o, EstadoOperacion.Aplicada);
    });

    [Fact]
    public Task Si_aun_se_debe_algo_son_dos_preguntas_distintas() => ConAsync(async (pc, m) =>
    {
        pc.F.Cobrar(pc.F.Factura("F-2027-0007").Id, "2027-04-30", "300");
        var o = await m.EnviarAsync(m.Cobro("F-2027-0007", "300", "2027-04-30"));
        await pc.PasarAsync();
        await m.EnviarAsync(MovilDePrueba.Contestar(o, DecisionMovil.Aplicar)); // «Sí, son más de los 107 que quedan»
        await ComprobarAsync(pc, m, "893");
        Responde(m, o, EstadoOperacion.PorRevisar, MotivoOperacion.PosibleRepetido); // Pero ya hay otro igual, y eso aún no se le ha dicho
        await m.EnviarAsync(MovilDePrueba.Contestar(o, DecisionMovil.Aplicar));
        await ComprobarAsync(pc, m, "786", ("F-2027-0007", "-193", SituacionCobro.ADevolver));
    });

    [Fact]
    public Task M05_y_M06_Posible_repetido_y_el_usuario_dice_que_es_otro() => ConAsync(async (pc, m) =>
    {
        pc.F.Cobrar(pc.F.Factura("F-2027-0008").Id, "2027-04-29", "100");
        var o = await m.EnviarAsync(m.Cobro("F-2027-0008", "100", "2027-04-30"));
        await ComprobarAsync(pc, m, "1093", ("F-2027-0008", "430", SituacionCobro.Parcial));
        Responde(m, o, EstadoOperacion.PorRevisar, MotivoOperacion.PosibleRepetido);

        var si = await m.EnviarAsync(MovilDePrueba.Contestar(o, DecisionMovil.Aplicar));
        await ComprobarAsync(pc, m, "993", ("F-2027-0008", "330", SituacionCobro.Parcial));
        Responde(m, o, EstadoOperacion.Aplicada);
        Responde(m, si, EstadoOperacion.Aplicada);
    });

    [Fact]
    public Task M07_Dos_cobros_distintos_valen_los_dos() => ConAsync(async (pc, m) =>
    {
        pc.F.Cobrar(pc.F.Factura("F-2027-0008").Id, "2027-04-30", "100");
        await m.EnviarAsync(m.Cobro("F-2027-0008", "130", "2027-04-30"));
        await ComprobarAsync(pc, m, "963", ("F-2027-0008", "300", SituacionCobro.Parcial));
    });

    [Fact]
    public Task M08_Mas_de_lo_que_se_debe() => ConAsync(async (pc, m) =>
    {
        var o = await m.EnviarAsync(m.Cobro("F-2027-0003", "300", "2027-04-30"));
        await ComprobarAsync(pc, m, "1193", ("F-2027-0003", "256", SituacionCobro.Vencida));
        Responde(m, o, EstadoOperacion.PorRevisar, MotivoOperacion.SuperaLoPendiente);
        // «Sí, me pagó de más»
        await m.EnviarAsync(MovilDePrueba.Contestar(o, DecisionMovil.Aplicar));
        await ComprobarAsync(pc, m, "937", ("F-2027-0003", "-44", SituacionCobro.ADevolver));
        // Un céntimo también es de más
        var centimo = await m.EnviarAsync(m.Cobro("F-2027-0007", "407.01", "2027-04-30"));
        await ComprobarAsync(pc, m, "937", ("F-2027-0007", "407", SituacionCobro.Vencida));
        Responde(m, centimo, EstadoOperacion.PorRevisar, MotivoOperacion.SuperaLoPendiente);
    });

    [Fact]
    public Task Se_apaga_justo_despues_de_apuntarlo_y_antes_de_recordarlo() => ConAsync(async (pc, m) =>
    {
        var o = await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30"));
        pc.F.Cobros.Registrar(new PeticionCobro(o.Uid, pc.F.Factura("F-2027-0007").Id, 407, F("2027-04-30"), 1), confirmado: true);
        await ComprobarAsync(pc, m, "786", ("F-2027-0007", "0", SituacionCobro.Cobrada));
        Responde(m, o, EstadoOperacion.Aplicada); // No es una duda: es él mismo
    });

    [Fact]
    public Task M09_La_factura_se_habia_anulado() => ConAsync(async (pc, m) =>
    {
        var o = await m.EnviarAsync(m.Cobro("F-2027-0006", "95.40", "2027-04-30"));
        await ComprobarAsync(pc, m, "1193");
        Responde(m, o, EstadoOperacion.PorRevisar, MotivoOperacion.FacturaNoCobrable);
        // Insistir no la vuelve cobrable
        await m.EnviarAsync(MovilDePrueba.Contestar(o, DecisionMovil.Aplicar));
        await ComprobarAsync(pc, m, "1193");
        Responde(m, o, EstadoOperacion.PorRevisar, MotivoOperacion.FacturaNoCobrable);
        Assert.Empty(pc.F.Cobros.De(pc.F.Factura("F-2027-0006").Id));
    });

    [Fact]
    public Task M10_La_factura_se_habia_sustituido_por_otra() => ConAsync(async (pc, m) =>
    {
        var sustituta = pc.F.Correcciones.PrepararRectificativa(pc.F.Factura("F-2027-0007").Id, QueHaPasado.ImporteEquivocado, "Mal repartido");
        pc.F.Emitir(pc.F.Facturas.Guardar(sustituta));
        var o = await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30"));
        await ComprobarAsync(pc, m, "1193", ("F-2027-0007", "0", SituacionCobro.Cobrada), ("R-2027-0003", "407", SituacionCobro.Pendiente));
        Responde(m, o, EstadoOperacion.PorRevisar, MotivoOperacion.SuperaLoPendiente);
        // El móvil sabe cuál la sustituye, y propone apuntarlo en ella
        Assert.Equal(["R-2027-0003"], m.Facturas["F-2027-0007"].CorregidaPor!.Select(r => r.Numero));
        await m.EnviarAsync(MovilDePrueba.Contestar(o, DecisionMovil.Descartar));
        await m.EnviarAsync(m.Cobro("R-2027-0003", "407", "2027-04-30"));
        await ComprobarAsync(pc, m, "786", ("R-2027-0003", "0", SituacionCobro.Cobrada));
    });

    [Fact]
    public Task M11_Deshacer_su_propio_cobro() => ConAsync(async (pc, m) =>
    {
        var o = await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30"));
        await ComprobarAsync(pc, m, "786", ("F-2027-0007", "0", SituacionCobro.Cobrada));
        await m.EnviarAsync(MovilDePrueba.Deshacer(o));
        await ComprobarAsync(pc, m, "1193", ("F-2027-0007", "407", SituacionCobro.Vencida));
        Responde(m, o, EstadoOperacion.Descartada, MotivoOperacion.Retirada);
        var c = pc.F.Cobros.De(pc.F.Factura("F-2027-0007").Id).Single();
        Assert.Equal((true, "Deshecho desde el móvil"), (c.Anulado, c.MotivoAnulacion)); // Anulado, no borrado
    });

    [Fact]
    public Task Deshacer_antes_de_que_llegue_o_al_reves() => ConAsync(async (pc, m) =>
    {
        var o = m.Cobro("F-2027-0007", "407", "2027-04-30");
        await m.EnviarAsync(MovilDePrueba.Deshacer(o));
        await m.EnviarAsync(o);
        await ComprobarAsync(pc, m, "1193", ("F-2027-0007", "407", SituacionCobro.Vencida));
        Responde(m, o, EstadoOperacion.Descartada, MotivoOperacion.Retirada);
        Assert.Empty(pc.F.Cobros.De(pc.F.Factura("F-2027-0007").Id));
    });

    [Fact]
    public Task M12_El_reloj_del_movil_va_adelantado() => ConAsync(async (pc, m) =>
    {
        var o = await m.EnviarAsync(m.Cobro("F-2027-0008", "530", "2027-05-15"));
        await ComprobarAsync(pc, m, "1193", ("F-2027-0008", "530", SituacionCobro.Pendiente));
        Responde(m, o, EstadoOperacion.PorRevisar, MotivoOperacion.FechaFutura);
        // Llegado ese día, contestar que sí lo apunta
        pc.F.Reloj.Poner("2027-05-15");
        await m.EnviarAsync(MovilDePrueba.Contestar(o, DecisionMovil.Aplicar));
        await ComprobarAsync(pc, m, "663", ("F-2027-0008", "0", SituacionCobro.Cobrada));
    });

    [Fact]
    public Task M13_Se_restaura_una_copia_anterior_a_dos_cobros() => ConAsync(async (pc, m) =>
    {
        var copia = pc.F.Copiar();
        await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30"));
        await m.EnviarAsync(m.Cobro("F-2027-0008", "100", "2027-04-30"));
        var deshecho = await m.EnviarAsync(m.Cobro("F-2027-0003", "56", "2027-04-30"));
        await pc.PasarAsync();
        await m.EnviarAsync(MovilDePrueba.Deshacer(deshecho));
        await ComprobarAsync(pc, m, "686", ("F-2027-0003", "256", SituacionCobro.Vencida));

        // El mismo Enlace, con los datos de la copia. El servidor ya no los tiene: los recuerda él
        using var restaurado = new Ordenador(servidor, new Entorno(conDatos: false, copiaDe: copia, reloj: pc.F.Reloj), pc.Estado);
        Assert.Equal(1193m, restaurado.F.Pendiente());
        Assert.Equal(2, (await restaurado.PasarAsync()).Repuestos);
        await ComprobarAsync(restaurado, m, "686", ("F-2027-0007", "0", SituacionCobro.Cobrada), ("F-2027-0008", "430", SituacionCobro.Parcial), ("F-2027-0003", "256", SituacionCobro.Vencida));
        Assert.Equal(0, (await restaurado.PasarAsync()).Repuestos);
    });

    [Fact]
    public Task Si_tras_restaurar_ya_se_habian_apuntado_a_mano_se_pregunta() => ConAsync(async (pc, m) =>
    {
        var copia = pc.F.Copiar();
        var o = await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30"));
        await pc.PasarAsync();
        using var restaurado = new Ordenador(servidor, new Entorno(conDatos: false, copiaDe: copia, reloj: pc.F.Reloj), pc.Estado);
        restaurado.F.Cobrar(restaurado.F.Factura("F-2027-0007").Id, "2027-04-30", "407");
        await ComprobarAsync(restaurado, m, "786", ("F-2027-0007", "0", SituacionCobro.Cobrada));
        Responde(m, o, EstadoOperacion.PorRevisar, MotivoOperacion.SuperaLoPendiente);
    });

    [Fact]
    public Task Se_cambia_de_ordenador_y_el_movil_repite_lo_que_apunto() => ConAsync(async (pc, m) =>
    {
        var (cobrado, deshecho, perdido) = (m.Cobro("F-2027-0007", "407", "2027-04-30"), m.Cobro("F-2027-0008", "100", "2027-04-30"), m.Cobro("F-2027-0003", "56", "2027-04-30"));
        await m.EnviarAsync(cobrado);
        await m.EnviarAsync(deshecho);
        await pc.PasarAsync();
        var copia = pc.F.Copiar();
        // Después de la copia: se deshace uno y se apunta otro. Y el ordenador se rompe
        await m.EnviarAsync(MovilDePrueba.Deshacer(deshecho));
        await m.EnviarAsync(perdido);
        await pc.PasarAsync();
        await ComprobarAsync(pc, m, "730");

        // FactuDesk vuelve con la copia; el Enlace, sin recordar nada
        using var nuevo = await Ordenador.ActivarAsync(servidor, new Entorno(conDatos: false, copiaDe: copia, reloj: pc.F.Reloj));
        Assert.Equal(686m, nuevo.F.Pendiente());
        await nuevo.PasarAsync();
        using var otraVez = await nuevo.EmparejarAsync();
        await otraVez.DescargarAsync();
        Assert.True(otraVez.Facturas["F-2027-0008"].Cobros[0].DelMovil); // Lo dice el cobro, no el Enlace
        foreach (var o in new[] { MovilDePrueba.Deshacer(deshecho), cobrado, perdido }) await otraVez.EnviarAsync(o);
        await ComprobarAsync(nuevo, otraVez, "730", ("F-2027-0007", "0", SituacionCobro.Cobrada), ("F-2027-0008", "530", SituacionCobro.Pendiente), ("F-2027-0003", "200", SituacionCobro.Vencida));

        // Lo apuntado en el ordenador no se deshace desde el móvil
        var delOrdenador = nuevo.F.Cobros.De(nuevo.F.Factura("F-2027-0003").Id)[0];
        await otraVez.EnviarAsync(MovilDePrueba.Deshacer(perdido with { Uid = delOrdenador.Uid }));
        await ComprobarAsync(nuevo, otraVez, "730");
    });

    [Fact]
    public async Task M14_Cuatro_cobros_en_los_24_ordenes_posibles_y_repetidos()
    {
        (string Numero, string Importe)[] cobros = [("F-2027-0003", "56"), ("F-2027-0007", "407"), ("F-2027-0008", "100"), ("F-2027-0008", "130")];
        using var pc = await Ordenador.ActivarAsync(servidor, Escenarios.JuegoDeDatos());
        await pc.PasarAsync();
        using var m = await pc.EmparejarAsync();
        await m.DescargarAsync();
        var copia = pc.F.Copiar();
        var probados = 0;
        foreach (var orden in Permutaciones([0, 1, 2, 3]))
        {
            using var e = new Ordenador(servidor, new Entorno(conDatos: false, copiaDe: copia, reloj: pc.F.Reloj), new Estado { Servidor = pc.Estado.Servidor, Credencial = pc.Estado.Credencial, Clave = pc.Estado.Clave });
            var operaciones = cobros.Select(c => m.Cobro(c.Numero, c.Importe, "2027-04-30")).ToList();
            var sobres = operaciones.ConvertAll(m.Cerrar);
            foreach (var i in orden.Concat(orden.Take(probados % 4))) await m.EnviarAsync(operaciones[i].Uid, sobres[i]);
            if (probados % 3 == 0) await e.PasarAsync();
            if (probados % 3 == 0) await m.EnviarAsync(operaciones[orden[0]].Uid, sobres[orden[0]]);
            await e.PasarAsync();
            Assert.Equal((200m, 0m, 300m, 500m), (e.F.Factura("F-2027-0003").Pendiente, e.F.Factura("F-2027-0007").Pendiente, e.F.Factura("F-2027-0008").Pendiente, e.F.Pendiente()));
            probados++;
        }

        Assert.Equal(24, probados);

        static IEnumerable<int[]> Permutaciones(int[] de) => de.Length <= 1 ? [de] : de.SelectMany(x => Permutaciones([.. de.Where(y => y != x)]).Select(resto => (int[])[x, .. resto]));
    }

    [Fact]
    public Task Solo_cambian_los_cobros_y_su_anotacion() => ConAsync(async (pc, m) =>
    {
        string[] losQueCambian = ["cobro", "auditoria", "sqlite_sequence"];
        var (antes, cobros) = (PublicarPruebas.Volcar(pc.F, losQueCambian), PublicarPruebas.Volcar(pc.F));
        var o = await m.EnviarAsync(m.Cobro("F-2027-0007", "7", "2027-04-30"));
        await m.EnviarAsync(m.Cobro("F-2027-0008", "100", "2027-04-30"));
        await pc.PasarAsync();
        await m.EnviarAsync(MovilDePrueba.Deshacer(o));
        await pc.PasarAsync();
        Assert.Equal(antes, PublicarPruebas.Volcar(pc.F, losQueCambian));
        Assert.NotEqual(cobros, PublicarPruebas.Volcar(pc.F));
        Assert.True(pc.F.Integridad.Comprobar().Correcto);
        Assert.Null(pc.F.Bd.Leer(s => s.Auditoria.PrimerEventoAlterado()));
    });

    [Fact]
    public Task Dos_iguales_del_mismo_movil_valen_y_de_dos_moviles_se_pregunta() => ConAsync(async (pc, m) =>
    {
        using var otro = await pc.EmparejarAsync();
        await otro.DescargarAsync();
        await m.EnviarAsync(m.Cobro("F-2027-0008", "100", "2027-04-30"));
        await m.EnviarAsync(m.Cobro("F-2027-0008", "100", "2027-04-30"));
        var dudoso = await otro.EnviarAsync(otro.Cobro("F-2027-0008", "100", "2027-04-28"));
        await ComprobarAsync(pc, m, "993", ("F-2027-0008", "330", SituacionCobro.Parcial));
        Responde(m, dudoso, EstadoOperacion.PorRevisar, MotivoOperacion.PosibleRepetido);
        // Contesta cualquiera de los dos, y solo cuenta la primera respuesta
        await m.EnviarAsync(MovilDePrueba.Contestar(dudoso, DecisionMovil.Descartar));
        await otro.EnviarAsync(MovilDePrueba.Contestar(dudoso, DecisionMovil.Aplicar));
        await ComprobarAsync(pc, m, "993", ("F-2027-0008", "330", SituacionCobro.Parcial));
    });

    [Fact]
    public Task Un_si_a_lo_que_ya_ha_cambiado_se_vuelve_a_preguntar() => ConAsync(async (pc, m) =>
    {
        // Se deben 407 y han pagado 500: se pregunta
        var id = pc.F.Factura("F-2027-0007").Id;
        var o = await m.EnviarAsync(m.Cobro("F-2027-0007", "500", "2027-04-30"));
        await ComprobarAsync(pc, m, "1193");
        Responde(m, o, EstadoOperacion.PorRevisar, MotivoOperacion.SuperaLoPendiente);
        var primera = m.Respuestas[o.Uid].En;

        // Alguien lo apunta a mano en FactuDesk. El móvil, que no se ha puesto al día, contesta que sí
        pc.F.Cobros.Registrar(new PeticionCobro(Guid.NewGuid(), id, 500, F("2027-04-30"), 1), confirmado: true);
        pc.F.Reloj.Ahora = pc.F.Reloj.Ahora.AddMinutes(15);
        await m.EnviarAsync(MovilDePrueba.Contestar(o, DecisionMovil.Aplicar, primera));
        await ComprobarAsync(pc, m, "786");
        Assert.Equal([500m], pc.F.Cobros.De(id).Select(c => c.Importe));
        Responde(m, o, EstadoOperacion.PorRevisar, MotivoOperacion.SuperaLoPendiente);
        var segunda = m.Respuestas[o.Uid].En;
        Assert.NotEqual(primera, segunda);

        // Otra respuesta a la primera, de otro móvil o de otro toque, no contesta a esta. A la de ahora, sí
        await m.EnviarAsync(MovilDePrueba.Contestar(o, DecisionMovil.Descartar, primera));
        await ComprobarAsync(pc, m, "786");
        Responde(m, o, EstadoOperacion.PorRevisar, MotivoOperacion.SuperaLoPendiente);
        await m.EnviarAsync(MovilDePrueba.Contestar(o, DecisionMovil.Descartar, segunda));
        await ComprobarAsync(pc, m, "786");
        Responde(m, o, EstadoOperacion.Descartada, MotivoOperacion.Retirada);
    });

    [Fact]
    public Task Dos_toques_en_si_no_contestan_a_dos_preguntas() => ConAsync(async (pc, m) =>
    {
        // Los mismos 300, en el ordenador y en el móvil
        var id = pc.F.Factura("F-2027-0007").Id;
        pc.F.Cobrar(id, "2027-04-30", "300");
        var o = await m.EnviarAsync(m.Cobro("F-2027-0007", "300", "2027-04-30"));
        await ComprobarAsync(pc, m, "893");
        Responde(m, o, EstadoOperacion.PorRevisar, MotivoOperacion.SuperaLoPendiente);
        pc.F.Reloj.Ahora = pc.F.Reloj.Ahora.AddMinutes(15);
        for (var i = 0; i < 2; i++) await m.EnviarAsync(MovilDePrueba.Contestar(o, DecisionMovil.Aplicar, m.Respuestas[o.Uid].En));
        await ComprobarAsync(pc, m, "893");
        Assert.Single(pc.F.Cobros.De(id));
        Responde(m, o, EstadoOperacion.PorRevisar, MotivoOperacion.PosibleRepetido); // La segunda pregunta no la ha visto nadie
    });

    [Fact]
    public Task Lo_que_llega_a_la_vez_que_la_duda_no_obliga_a_contestar_dos_veces() => ConAsync(async (pc, m) =>
    {
        pc.F.Cobrar(pc.F.Factura("F-2027-0008").Id, "2027-04-30", "100");
        var o = await m.EnviarAsync(m.Cobro("F-2027-0008", "100", "2027-04-30"));
        await m.EnviarAsync(m.Cobro("F-2027-0008", "50", "2027-04-30"));
        await ComprobarAsync(pc, m, "1043");
        Responde(m, o, EstadoOperacion.PorRevisar, MotivoOperacion.PosibleRepetido); // Se pregunta ya con los 50 apuntados
        await m.EnviarAsync(MovilDePrueba.Contestar(o, DecisionMovil.Aplicar, m.Respuestas[o.Uid].En));
        await ComprobarAsync(pc, m, "943");
        Responde(m, o, EstadoOperacion.Aplicada);
    });

    [Fact]
    public Task Es_otro_deja_de_valer_si_ya_se_ha_apuntado_a_mano() => ConAsync(async (pc, m) =>
    {
        // Dos pagos de 100, de verdad: uno en el ordenador y otro en el móvil
        var id = pc.F.Factura("F-2027-0008").Id;
        pc.F.Cobrar(id, "2027-04-30", "100");
        var o = await m.EnviarAsync(m.Cobro("F-2027-0008", "100", "2027-04-30"));
        await ComprobarAsync(pc, m, "1093");
        Responde(m, o, EstadoOperacion.PorRevisar, MotivoOperacion.PosibleRepetido);
        pc.F.Cobrar(id, "2027-04-30", "100");
        await m.EnviarAsync(MovilDePrueba.Contestar(o, DecisionMovil.Aplicar));
        await ComprobarAsync(pc, m, "993");
        Responde(m, o, EstadoOperacion.PorRevisar, MotivoOperacion.PosibleRepetido);
    });

    [Fact]
    public Task Lo_que_no_se_puede_leer_no_se_da_por_contestado() => ConAsync(async (pc, m) =>
    {
        var antes = PublicarPruebas.Volcar(pc.F);
        var bueno = m.Cobro("F-2027-0007", "407", "2027-04-30");
        // Cambiado un byte por el camino, el sobre de otro cobro con otro nombre, y el de una app más nueva que este Enlace
        var tocado = m.Cerrar(bueno);
        tocado[^1] ^= 1;
        await m.EnviarAsync(bueno.Uid, tocado);
        await m.EnviarAsync(Guid.NewGuid(), m.Cerrar(bueno));
        await m.EnviarAsync(bueno with { Uid = Guid.NewGuid(), Formato = 9 });
        Assert.Equal((0, 3), (await pc.PasarAsync()) switch { var r => (r.Recogidos, r.Ilegibles) });
        await m.DescargarAsync();
        Assert.Empty(m.Respuestas);
        Assert.Equal(antes, PublicarPruebas.Volcar(pc.F));
        // Como nadie le ha contestado, el móvil lo repite. Llega entero, y se apunta
        await m.EnviarAsync(bueno);
        await ComprobarAsync(pc, m, "786", ("F-2027-0007", "0", SituacionCobro.Cobrada));
        Responde(m, bueno, EstadoOperacion.Aplicada);
    });

    [Fact]
    public Task Lo_que_pide_algo_imposible_se_descarta_y_se_dice() => ConAsync(async (pc, m) =>
    {
        var antes = PublicarPruebas.Volcar(pc.F);
        var bueno = m.Cobro("F-2027-0007", "407", "2027-04-30");
        var malos = new List<Guid>();
        foreach (var malo in new[]
        {
            bueno with { Importe = 0 }, bueno with { Importe = -40_700 }, bueno with { Importe = long.MaxValue }, bueno with { Importe = 100_000_000_001 }, bueno with { Importe = null }, bueno with { Fecha = null }, bueno with { Numero = null }, bueno with { Factura = null },
            bueno with { Fecha = F("1999-01-01") }, bueno with { Tipo = TipoOperacion.Resolver },
        })
            malos.Add((await m.EnviarAsync(malo with { Uid = Guid.NewGuid() })).Uid);
        // El número es de esta factura, pero el identificador no: podría ser otra, de antes de restaurar una copia
        var otra = await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30") with { Factura = Guid.NewGuid() });
        await pc.PasarAsync();
        await m.DescargarAsync();
        Assert.Equal(antes, PublicarPruebas.Volcar(pc.F));
        foreach (var uid in malos) Assert.Equal((EstadoOperacion.Descartada, MotivoOperacion.NoValida), (m.Respuestas[uid].Estado, m.Respuestas[uid].Motivo!.Value));
        Responde(m, otra, EstadoOperacion.PorRevisar, MotivoOperacion.FacturaNoCobrable);
    });

    [Fact]
    public Task Un_cobro_de_hace_mas_de_un_ano_se_pregunta() => ConAsync(async (pc, m) =>
    {
        // Quien controle el servidor podría guardarse un cobro que se deshizo, y soltarlo cuando ya nadie lo recuerda
        var o = await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30") with { CreadaEn = pc.F.Reloj.Ahora.AddDays(-367) });
        await ComprobarAsync(pc, m, "1193");
        Responde(m, o, EstadoOperacion.PorRevisar, MotivoOperacion.PosibleRepetido);
        await m.EnviarAsync(MovilDePrueba.Contestar(o, DecisionMovil.Aplicar));
        await ComprobarAsync(pc, m, "786", ("F-2027-0007", "0", SituacionCobro.Cobrada));
    });

    [Fact]
    public Task Una_forma_de_pago_que_ya_no_existe_no_impide_apuntarlo() => ConAsync(async (pc, m) =>
    {
        await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30", forma: 999));
        await ComprobarAsync(pc, m, "786", ("F-2027-0007", "0", SituacionCobro.Cobrada));
        Assert.Null(pc.F.Cobros.De(pc.F.Factura("F-2027-0007").Id).Single().FormaPagoId);
    });

    [Fact]
    public Task Con_FactuDesk_abierto_y_cobrando_a_la_vez_no_se_pierde_ni_se_duplica_nada() => ConAsync(async (pc, m) =>
    {
        for (var i = 1; i <= 20; i++) await m.EnviarAsync(m.Cobro("F-2027-0008", $"{i}.01", "2027-04-30"));
        var id = pc.F.Factura("F-2027-0007").Id;
        var enElOrdenador = Task.Run(() =>
        {
            for (var i = 1; i <= 20; i++) pc.F.Cobros.Registrar(new PeticionCobro(Guid.NewGuid(), id, i, F("2027-04-30"), 1), confirmado: true);
        }, TestContext.Current.CancellationToken);
        await pc.PasarAsync();
        await enElOrdenador;
        await ComprobarAsync(pc, m, "772.80", ("F-2027-0008", "319.80", SituacionCobro.Parcial), ("F-2027-0007", "197", SituacionCobro.Vencida));
    });
}

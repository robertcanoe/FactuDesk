using System.Security.Cryptography;
using System.Text;
using FactuDesk.Aplicacion.Clientes;
using FactuDesk.Aplicacion.Cobros;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Enlace.Contrato;
using FactuDesk.Infraestructura.Pdf;
using static FactuDesk.Pruebas.Entorno;

namespace FactuDesk.Enlace.Pruebas;

/// <summary>Lo que pasa en el móvil cuando en FactuDesk se restaura una copia. El Enlace y el móvil siguen recordando lo de después.</summary>
public class TrasRestaurarPruebas(ServidorDePrueba servidor) : IClassFixture<ServidorDePrueba>
{
    private async Task ConAsync(Func<Ordenador, MovilDePrueba, Task> hacer)
    {
        using var pc = await Ordenador.ActivarAsync(servidor, Escenarios.JuegoDeDatos());
        await pc.PasarAsync();
        using var m = await pc.EmparejarAsync();
        await m.DescargarAsync();
        await hacer(pc, m);
    }

    /// <summary>El mismo ordenador, con los datos de una copia.</summary>
    private Ordenador Restaurar(Ordenador pc, (string, byte[]) copia, bool pdf = false)
    {
        var r = new Ordenador(servidor, new Entorno(conDatos: false, pdf: pdf ? new GeneradorPdf() : null, copiaDe: copia, reloj: pc.F.Reloj), pc.Estado);
        foreach (var t in r.F.Configuracion.Tratamientos()) r.F.Tratamiento[t.Codigo] = t.Id;
        return r;
    }

    [Fact]
    public async Task El_PDF_de_una_factura_que_se_vuelve_a_emitir_es_el_nuevo()
    {
        using var pc = await Ordenador.ActivarAsync(servidor, new Entorno());
        var borrador = pc.F.Borrador(pc.F.Norte, pc.F.Linea("1", "100", descripcion: "Primera versión"));
        var copia = pc.F.Copiar(); // La de anoche: la factura todavía era un borrador
        pc.F.Emitir(borrador);
        await pc.PasarAsync();
        using var m = await pc.EmparejarAsync();

        // Se restaura, se emite antes otra y se corrige el borrador. Es la misma fila de FactuDesk, con el mismo identificador
        using var r = Restaurar(pc, copia);
        r.F.Reloj.Ahora = r.F.Reloj.Ahora.AddDays(1);
        var norte = r.F.Clientes.Listar(new FiltroClientes()).First(c => c.Nombre == "Estudio Norte SL").Id;
        r.F.Emitir(r.F.Facturas.Guardar(r.F.Facturas.NuevaPara(norte) with { Lineas = [r.F.Linea("1", "10")] }));
        r.F.Emitir(r.F.Facturas.Guardar(r.F.Facturas.Obtener(borrador.Id)! with { Lineas = [r.F.Linea("1", "500", descripcion: "La buena")] }));
        await r.PasarAsync();
        await m.DescargarAsync();
        var original = r.F.Facturas.PdfOriginal(borrador.Id)!;
        Assert.Equal(original, await m.PdfAsync(m.Facturas["F-2027-0002"].Pdf!));
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(original)), m.Facturas["F-2027-0002"].Pdf!.Suma);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task El_PDF_de_un_presupuesto_que_se_vuelve_a_entregar_es_el_nuevo(bool conUnaPasadaEnMedio)
    {
        using var pc = await Ordenador.ActivarAsync(servidor, new Entorno(pdf: new GeneradorPdf()));
        var p = pc.F.Presupuestos.Guardar(pc.F.Presupuestos.NuevoPara(pc.F.Mar.Id) with { Titulo = "Folleto", Lineas = [pc.F.Linea("1", "780")] });
        pc.F.Presupuestos.Entregar(p);
        await pc.PasarAsync();
        var copia = pc.F.Copiar();
        pc.F.Presupuestos.Entregar(pc.F.Presupuestos.Obtener(p.Id)! with { Lineas = [pc.F.Linea("1", "900")] }); // Revisión 2, después de la copia
        await pc.PasarAsync();
        using var m = await pc.EmparejarAsync();

        using var r = Restaurar(pc, copia, pdf: true);
        if (conUnaPasadaEnMedio) await r.PasarAsync();
        r.F.Reloj.Ahora = r.F.Reloj.Ahora.AddHours(1);
        r.F.Presupuestos.Entregar(r.F.Presupuestos.Obtener(p.Id)! with { Lineas = [r.F.Linea("1", "650")] }); // Otra revisión 2, con otro precio
        await r.PasarAsync();
        await m.DescargarAsync();
        Assert.Equal(65_000, m.Presupuestos["P-2027-0001"].Base);
        Assert.Equal(r.F.Presupuestos.UltimoPdf(p.Id)!.Contenido, await m.PdfAsync(m.Presupuestos["P-2027-0001"].Pdf!));
    }

    [Fact]
    public async Task Las_facturas_posteriores_a_la_copia_no_desaparecen_del_movil_sin_preguntar()
    {
        using var pc = await Ordenador.ActivarAsync(servidor, new Entorno());
        pc.F.Emitir("2027-02-01", pc.F.Norte, [pc.F.Linea("1", "100")]);
        var copia = pc.F.Copiar();
        pc.F.Emitir("2027-02-10", pc.F.Mar, [pc.F.Linea("1", "2000")]);
        pc.F.Emitir("2027-02-11", pc.F.Marta, [pc.F.Linea("1", "300")]);
        await pc.PasarAsync();
        using var m = await pc.EmparejarAsync();
        await m.DescargarAsync();
        await m.EnviarAsync(m.Cobro("F-2027-0001", "10", "2027-02-11"));

        // La tarea programada llega antes de que nadie se dé cuenta. Recoge los cobros, pero no publica
        using var r = Restaurar(pc, copia);
        var e = await Assert.ThrowsAsync<FaltanFacturasException>(r.PasarAsync);
        Assert.Contains("F-2027-0002, F-2027-0003", e.Message, StringComparison.Ordinal);
        Assert.Single(r.F.Cobros.De(r.F.Factura("F-2027-0001").Id));
        await m.DescargarAsync();
        Assert.Equal(3, m.Facturas.Count);
        Assert.NotEmpty(await m.PdfAsync(m.Facturas["F-2027-0003"].Pdf!)); // Se puede abrir y compartir desde el móvil

        await r.Sincronizador.PasarAsync(r.Estado, r.Servidor, TestContext.Current.CancellationToken, aunqueFalten: true);
        await m.DescargarAsync();
        Assert.Equal(["F-2027-0001"], m.Facturas.Keys);
        await r.PasarAsync(); // Ya no vuelve a preguntar
    }

    [Fact]
    public Task Un_cobro_del_movil_que_se_anulo_a_mano_no_vuelve() => ConAsync(async (pc, m) =>
    {
        var copia = pc.F.Copiar();
        var o = await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30"));
        await pc.PasarAsync();
        pc.F.Cobros.Anular(pc.F.Cobros.De(pc.F.Factura("F-2027-0007").Id).Single().Id, "No me pagó: me equivoqué de factura");
        await pc.PasarAsync();
        using var r = Restaurar(pc, copia);
        Assert.Equal(0, (await r.PasarAsync()).Repuestos);
        await m.DescargarAsync();
        Assert.Equal(407m, r.F.Factura("F-2027-0007").Pendiente);
        Assert.Equal((EstadoOperacion.Descartada, MotivoOperacion.Retirada), (m.Respuestas[o.Uid].Estado, m.Respuestas[o.Uid].Motivo!.Value));
    });

    [Fact]
    public Task Lo_que_se_contesto_antes_de_restaurar_se_vuelve_a_preguntar() => ConAsync(async (pc, m) =>
    {
        pc.F.Cobrar(pc.F.Factura("F-2027-0008").Id, "2027-04-30", "100");
        var copia = pc.F.Copiar();
        var o = await m.EnviarAsync(m.Cobro("F-2027-0008", "100", "2027-04-30"));
        await pc.PasarAsync();
        await m.EnviarAsync(MovilDePrueba.Contestar(o, DecisionMovil.Aplicar)); // «No, es otro»: son dos pagos de 100
        await pc.PasarAsync();
        Assert.Equal(330m, pc.F.Factura("F-2027-0008").Pendiente);

        // Se restaura, y antes de la pasada siguiente alguien apunta a mano el que falta. No puede haber tres sin que nadie pregunte
        using var r = Restaurar(pc, copia);
        r.F.Cobros.Registrar(new PeticionCobro(Guid.NewGuid(), r.F.Factura("F-2027-0008").Id, 100, F("2027-04-30"), 1), confirmado: true);
        await r.PasarAsync();
        await m.DescargarAsync();
        Assert.Equal((330m, EstadoOperacion.PorRevisar), (r.F.Factura("F-2027-0008").Pendiente, m.Respuestas[o.Uid].Estado));
    });

    [Fact]
    public Task Restaurar_una_copia_que_no_era_y_despues_la_buena_no_pierde_el_cobro() => ConAsync(async (pc, m) =>
    {
        var vieja = pc.F.Copiar();
        pc.F.Emitir("2027-05-03", pc.F.Norte, [pc.F.Linea("1", "200")]);
        pc.F.Reloj.Poner("2027-05-03");
        await pc.PasarAsync();
        await m.DescargarAsync();
        var buena = pc.F.Copiar();
        var numero = m.Facturas.Values.Single(f => f.Fecha == F("2027-05-03")).Numero;
        await m.EnviarAsync(m.Cobro(numero, "212", "2027-05-03"));
        await pc.PasarAsync();
        Assert.Equal(0m, pc.F.Factura(numero).Pendiente);

        using (var equivocada = Restaurar(pc, vieja)) await Assert.ThrowsAsync<FaltanFacturasException>(equivocada.PasarAsync);
        using var r = Restaurar(pc, buena);
        await r.PasarAsync();
        await m.DescargarAsync();
        Assert.Equal((0m, 0L), (r.F.Factura(numero).Pendiente, m.Facturas[numero].APagar - m.Facturas[numero].Cobrado));
    });

    [Fact]
    public Task Un_cobro_deshecho_desde_el_movil_no_vuelve_aunque_la_copia_lo_tuviera() => ConAsync(async (pc, m) =>
    {
        var o = await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30"));
        await pc.PasarAsync();
        var copia = pc.F.Copiar(); // Con el cobro apuntado
        await m.EnviarAsync(MovilDePrueba.Deshacer(o));
        await pc.PasarAsync();
        Assert.Equal(407m, pc.F.Factura("F-2027-0007").Pendiente);
        using var r = Restaurar(pc, copia);
        Assert.Equal(0m, r.F.Factura("F-2027-0007").Pendiente);
        await r.PasarAsync();
        Assert.Equal(407m, r.F.Factura("F-2027-0007").Pendiente);
    });

    [Fact]
    public Task Un_cobro_anulado_que_vuelve_a_contar_por_una_copia_queda_otra_vez_protegido() => ConAsync(async (pc, m) =>
    {
        var sin = pc.F.Copiar();
        var o = await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30"));
        await pc.PasarAsync();
        var con = pc.F.Copiar();
        pc.F.Cobros.Anular(pc.F.Cobros.De(pc.F.Factura("F-2027-0007").Id).Single().Id, "Me equivoqué de factura");
        await pc.PasarAsync();
        await m.DescargarAsync();
        Assert.Equal((EstadoOperacion.Descartada, MotivoOperacion.Retirada), (m.Respuestas[o.Uid].Estado, m.Respuestas[o.Uid].Motivo!.Value));

        // Se restaura una copia de antes de anularlo: en FactuDesk cuenta otra vez, y el móvil tiene que decir lo mismo
        using var r = Restaurar(pc, con);
        await r.PasarAsync();
        await m.DescargarAsync();
        Assert.Equal((0m, EstadoOperacion.Aplicada), (r.F.Factura("F-2027-0007").Pendiente, m.Respuestas[o.Uid].Estado));

        // Y si después se restaura otra en la que no estaba, se repone como cualquier otro
        using var s = Restaurar(r, sin);
        Assert.Equal(1, (await s.PasarAsync()).Repuestos);
        Assert.Equal(0m, s.F.Factura("F-2027-0007").Pendiente);
    });

    [Fact]
    public Task Lo_apuntado_hace_once_meses_se_repone_y_lo_de_hace_mas_de_un_ano_ya_no() => ConAsync(async (pc, m) =>
    {
        var copia = pc.F.Copiar();
        await m.EnviarAsync(m.Cobro("F-2027-0007", "407", "2027-04-30"));
        await pc.PasarAsync();
        pc.F.Reloj.Ahora = pc.F.Reloj.Ahora.AddDays(330);
        await pc.PasarAsync();
        using (var r = Restaurar(pc, copia)) Assert.Equal(1, (await r.PasarAsync()).Repuestos);
        pc.F.Reloj.Ahora = pc.F.Reloj.Ahora.AddDays(400);
        using (var r = Restaurar(pc, copia)) Assert.Equal(0, (await r.PasarAsync()).Repuestos);
    });
}

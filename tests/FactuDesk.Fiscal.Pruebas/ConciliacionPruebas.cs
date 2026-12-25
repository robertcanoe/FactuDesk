using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Series;

namespace FactuDesk.Fiscal.Verifactu.Pruebas;

internal sealed class CarpetaDePrueba : ICarpetaFacturas
{
    public Dictionary<string, byte[]> Archivos { get; } = [];
    public string Raiz => "facturas";

    public string Guardar(int anio, string nombreArchivo, byte[] contenido)
    {
        Archivos[nombreArchivo] = contenido;
        return nombreArchivo;
    }

    public byte[]? Buscar(int anio, string numSerie) => Archivos.FirstOrDefault(a => a.Key.StartsWith(numSerie + " ", StringComparison.Ordinal)).Value;
}

/// <summary>Se rompe el ordenador y se restaura una copia antigua: qué pasa con las facturas hechas después.</summary>
public class ConciliacionPruebas
{
    private static readonly System.Threading.CancellationToken Ct = CancellationToken.None;

    private sealed class Mundo : IDisposable
    {
        public Mundo(Action<Mundo> despuesDeLaCopia)
        {
            Antes = Montaje.Crear();
            Aeat = new ServidorAeatDePrueba(() => Antes.Reloj.Ahora);
            Preparar(Antes);
            A = Antes.Emitir(Antes.Borrador(Antes.Norte, Antes.Linea("1", "100"))).Id;
            B = Antes.Emitir(Antes.Borrador(Antes.Marta, Antes.Linea("1", "50"))).Id;
            Comunicar(Antes);
            var copia = Antes.Copiar();
            Antes.Reloj.Poner("2027-01-20");
            despuesDeLaCopia(this);

            Ahora = new Entorno(conDatos: false, fiscal: e => new ModuloVerifactu(Montaje.Productor, EntornoAeat.Pruebas, e.Certificados, new MarcaDePrueba { Marca = "equipo nuevo" }, e.Reloj), copiaDe: copia);
            Ahora.Reloj.Poner("2027-02-02");
            Aeat.Hora = () => Ahora.Reloj.Ahora;
            Preparar(Ahora);
            Hacienda = new ServicioHacienda(Ahora.Bd, Ahora.Modulo(), Ahora.Certificados, Aeat, Ahora.Reloj);
            Conciliacion = new ServicioConciliacion(Ahora.Bd, Hacienda, Ahora.Modulo(), Carpeta, Ahora.Reloj);
            Ahora.Bd.Escribir(s => ServicioConciliacion.Empezar(s, Ahora.Modulo(), new DateOnly(2027, 1, 15)));
        }

        public Entorno Antes { get; }
        public Entorno Ahora { get; }
        public ServidorAeatDePrueba Aeat { get; }
        public ServicioHacienda Hacienda { get; }
        public ServicioConciliacion Conciliacion { get; }
        public CarpetaDePrueba Carpeta { get; } = new();
        public long A { get; }
        public long B { get; }

        public void Comunicar(Entorno e)
        {
            e.Reloj.Ahora = e.Reloj.Ahora.AddMinutes(2);
            using var h = new ServicioHacienda(e.Bd, e.Modulo(), e.Certificados, Aeat, e.Reloj);
            Assert.NotEqual(FinComunicacion.Esperando, h.ComunicarAsync(true, Ct).GetAwaiter().GetResult().Fin);
        }

        public Dictionary<long, int> Ultimos(params (UsoSerie Uso, int N)[] distintos) =>
            Conciliacion.Ultimas().ToDictionary(u => u.SerieId, u => distintos.Where(d => d.Uso == u.Uso).Select(d => (int?)d.N).FirstOrDefault() ?? u.UltimoNumero);

        public void Dispose()
        {
            Hacienda.Dispose();
            Antes.Dispose();
            Ahora.Dispose();
        }

        private static void Preparar(Entorno e)
        {
            e.Certificados.Lista.Add(new CertificadoInfo("AA", "Ana Ejemplo Ficticio", "89890001K", new DateOnly(2030, 1, 1), "Pruebas"));
            e.Configuracion.Cambiar(p => p.CertificadoHuella = "AA");
        }
    }

    [Fact]
    public async Task Recupera_de_Hacienda_lo_hecho_despues_de_la_copia_y_sigue_numerando()
    {
        using var m = new Mundo(m =>
        {
            var e = m.Antes;
            var c = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "300", descripcion: "Diseño"), e.Linea("1", "100", "IVA_4", "Manual")));
            m.Carpeta.Guardar(2027, c.NombreArchivo, [1, 2, 3]);
            e.Emitir("2027-01-20", e.Marta, [e.Linea("1", "80")], "2026-11-30"); // Trabajo de noviembre: la AEAT la guarda en ese mes
            e.Emitir(e.Facturas.Guardar(e.Correcciones.PrepararRectificativa(m.A, QueHaPasado.DevolucionODescuento, "x") with { Lineas = [e.Linea("-1", "20")] }));
            e.Correcciones.Anular(m.B, "No debió existir");
            m.Comunicar(e);
        });
        var a = m.Ahora;
        Assert.Contains("restaurado una copia del 15/01/2027", Assert.Throws<ReglaNegocioException>(() => a.Emitir(a.Borrador(a.Clientes.Obtener(1)!, new Dominio.Documentos.LineaDocumento { Descripcion = "x", Cantidad = 1, Precio = 1, TratamientoId = 1 }))).Message, StringComparison.Ordinal);

        var h = await m.Conciliacion.BuscarAsync(null, Ct);
        Assert.Equal(["F-2027-0003", "F-2027-0004", "R-2027-0001"], h.Nuevas.Select(n => n.Registro.NumSerie));
        Assert.Empty(h.PorRevisar);
        Assert.Equal((true, 467m, 407m), (h.Nuevas[0].LlevaRetencion, h.Nuevas[0].Registro.ImporteTotal, h.Nuevas[0].TotalPagar)); // Lo propone la ficha del cliente
        m.Conciliacion.Incorporar(h.Nuevas);
        m.Conciliacion.Incorporar(h.Nuevas); // Repetirlo no duplica

        var f = a.Facturas.Listar(new FiltroFacturas()).ToDictionary(x => x.NumSerie!);
        Assert.Equal(5, f.Count);
        Assert.Equal((Procedencia.Recuperada, 467m, 407m, "Estudio Norte SL"), (f["F-2027-0003"].Procedencia, f["F-2027-0003"].TotalFactura, f["F-2027-0003"].TotalPagar, f["F-2027-0003"].ClienteNombre));
        Assert.Equal([1, 2, 3], a.Facturas.PdfOriginal(f["F-2027-0003"].Id)!); // El PDF seguía en la carpeta
        Assert.Equal(new DateOnly(2026, 11, 30), a.Facturas.Obtener(f["F-2027-0004"].Id)!.FechaOperacion);
        Assert.Equal(EstadoFactura.Anulada, f["F-2027-0002"].Estado);
        Assert.Equal(m.A, a.Facturas.Obtener(f["R-2027-0001"].Id)!.Relaciones.Single().RelacionadaId);

        Assert.Equal([("F-2027", 4), ("R-2027", 1)], m.Conciliacion.Ultimas().Select(u => (u.Codigo, u.UltimoNumero)));
        Assert.Throws<ReglaNegocioException>(() => m.Conciliacion.Terminar(m.Ultimos((UsoSerie.Factura, 3))));
        m.Conciliacion.Terminar(m.Ultimos());
        Assert.Null(m.Conciliacion.Pendiente);
        var nueva = a.Emitir(a.Borrador(a.Clientes.Obtener(1)!, new Dominio.Documentos.LineaDocumento { Descripcion = "x", Cantidad = 1, Precio = 1, TratamientoId = 1 }));
        Assert.Equal("F-2027-0005", nueva.NumSerie);

        m.Comunicar(a);
        Assert.Equal(SituacionHacienda.Comunicada, a.Facturas.Resumen(nueva.Id)!.Hacienda);
        Assert.Equal(SituacionHacienda.Comunicada, a.Facturas.Resumen(m.B)!.Hacienda); // «Ya dada de baja»: es lo que se pedía
        Assert.All(m.Aeat.Registro.Values, v => Assert.True(v.Codigo is null, $"{v.Codigo}"));
        Assert.Equal([], a.Integridad.Comprobar().Problemas);
    }

    [Fact]
    public async Task Una_factura_que_nunca_llego_a_Hacienda_se_escribe_con_su_numero_y_se_comunica()
    {
        using var m = new Mundo(m =>
        {
            m.Antes.Emitir(m.Antes.Borrador(m.Antes.Norte, m.Antes.Linea("1", "100")));
            m.Comunicar(m.Antes);
            m.Antes.Emitir(m.Antes.Borrador(m.Antes.Marta, m.Antes.Linea("1", "70"))); // Sin conexión; después se rompió el ordenador
        });
        var a = m.Ahora;
        m.Conciliacion.Incorporar((await m.Conciliacion.BuscarAsync(null, Ct)).Nuevas);
        var numeros = m.Ultimos((UsoSerie.Factura, 4));
        Assert.Contains("Falta escribir la factura F-2027-0004", Assert.Throws<ReglaNegocioException>(() => m.Conciliacion.Terminar(numeros)).Message, StringComparison.Ordinal);

        var serie = m.Conciliacion.Ultimas().Single(u => u.Uso == UsoSerie.Factura).SerieId;
        var f = a.Facturas.NuevaPara(2) with { Lineas = [new() { Descripcion = "Arreglo", Cantidad = 1, Precio = 70, TratamientoId = 1 }] };
        Assert.Contains("La siguiente que falta es la F-2027-0004", Assert.Throws<ReglaNegocioException>(() => m.Conciliacion.Escribir(f, serie, 6, new DateOnly(2027, 1, 21), null)).Message, StringComparison.Ordinal);
        Assert.Throws<ReglaNegocioException>(() => m.Conciliacion.Escribir(f, serie, 4, new DateOnly(2027, 3, 1), null));
        var id = m.Conciliacion.Escribir(f, serie, 4, new DateOnly(2027, 1, 21), [9]);
        m.Conciliacion.Terminar(numeros);
        m.Comunicar(a);
        Assert.Equal((84.70m, SituacionHacienda.Comunicada, "F-2027-0004"), (a.Facturas.Resumen(id)!.TotalPagar, a.Facturas.Resumen(id)!.Hacienda, a.Facturas.Resumen(id)!.NumSerie));
        Assert.Equal("F-2027-0005", a.Configuracion.ProximoNumero(UsoSerie.Factura));
        Assert.Throws<ReglaNegocioException>(() => m.Conciliacion.Escribir(f, serie, 5, new DateOnly(2027, 1, 22), null)); // Fuera de una restauración, no
    }

    [Fact]
    public async Task Lo_que_en_la_copia_estaba_sin_enviar_no_se_envia_dos_veces()
    {
        var antes = Montaje.Crear();
        using var _ = antes;
        var aeat = new ServidorAeatDePrueba(() => antes.Reloj.Ahora);
        antes.Certificados.Lista.Add(new CertificadoInfo("AA", "Ana", "89890001K", new DateOnly(2030, 1, 1), "x"));
        antes.Configuracion.Cambiar(p => p.CertificadoHuella = "AA");
        var id = antes.Emitir(antes.Borrador(antes.Norte, antes.Linea("1", "100"))).Id;
        var copia = antes.Copiar(); // Aún pendiente
        using (var h = new ServicioHacienda(antes.Bd, antes.Modulo(), antes.Certificados, aeat, antes.Reloj)) await h.ComunicarAsync(false, Ct);

        using var ahora = new Entorno(conDatos: false, fiscal: e => new ModuloVerifactu(Montaje.Productor, EntornoAeat.Pruebas, e.Certificados, new MarcaDePrueba(), e.Reloj), copiaDe: copia);
        ahora.Certificados.Lista.Add(antes.Certificados.Lista[0]);
        using var hacienda = new ServicioHacienda(ahora.Bd, ahora.Modulo(), ahora.Certificados, aeat, ahora.Reloj);
        var conciliacion = new ServicioConciliacion(ahora.Bd, hacienda, ahora.Modulo(), new CarpetaDePrueba(), ahora.Reloj);
        ahora.Bd.Escribir(s => ServicioConciliacion.Empezar(s, ahora.Modulo(), ahora.Reloj.Hoy));
        Assert.Equal(1, hacienda.Situacion().Pendientes);
        Assert.Empty((await conciliacion.BuscarAsync(null, Ct)).Nuevas);
        Assert.Equal((0, SituacionHacienda.Comunicada, 1), (hacienda.Situacion().Pendientes, ahora.Facturas.Resumen(id)!.Hacienda, aeat.Envios));
    }

    [Fact]
    public void La_declaracion_lleva_los_apartados_en_su_orden_y_la_de_pruebas_no_vale()
    {
        var apartados = DeclaracionResponsable.Apartados(Montaje.Productor);
        Assert.Equal("a b c d e f g h i j k l".Split(' ').Select(l => $"1.{l})"), apartados.Select(a => a.Apartado[..4]));
        Assert.DoesNotContain(apartados, a => a.Texto.Contains("PENDIENTE", StringComparison.Ordinal));
        Assert.Equal(("C/ Inventada 1\n14001 Córdoba\nEspaña", "1 de enero de 2027\nCórdoba (España)"), (apartados[9].Texto, apartados[11].Texto)); // Dirección completa, y localidad y país
        Assert.True(DeclaracionResponsable.EstaSuscrita(Montaje.Productor, EntornoAeat.Produccion));
        Assert.False(DeclaracionResponsable.EstaSuscrita(Montaje.Productor, EntornoAeat.Pruebas));
        Assert.Equal("SIN VALOR", DeclaracionResponsable.Hoja(Montaje.Productor, EntornoAeat.Pruebas).Bloques[0].Titulo);
        Assert.Contains(DeclaracionResponsable.Apartados(new DatosProductor()), a => a.Texto == "PENDIENTE");
    }

    /// <summary>Orden HAC/1177/2024, art. 15.1.j y l: la dirección postal completa, y la localidad y el país donde se suscribe.</summary>
    [Theory]
    [InlineData("14001 Córdoba", "Córdoba (España)", null)]
    [InlineData("14800 Priego de Córdoba (Córdoba)", "Priego de Córdoba, España", null)]
    [InlineData("Córdoba, Córdoba, España", "Córdoba (España)", "con su código postal")]
    [InlineData("14001", "Córdoba (España)", "con su código postal")]
    [InlineData("14001 Córdoba", "Córdoba", "con el país")]
    [InlineData("14001 Córdoba", "Córdoba ()", "con el país")]
    [InlineData("14001 Córdoba", "(España)", "con el país")]
    public void Con_la_direccion_o_el_lugar_a_medias_la_declaracion_no_vale(string localidad, string lugar, string? falta)
    {
        var p = Montaje.Productor with { Localidad = localidad, LugarDeclaracion = lugar };
        Assert.Equal(falta is null, DeclaracionResponsable.EstaSuscrita(p, EntornoAeat.Produccion));
        if (falta is null) Assert.Empty(p.Validar());
        else Assert.Contains(falta, Assert.Single(p.Validar()), StringComparison.Ordinal);
    }

    [Fact]
    public void La_hoja_de_recuperacion_dice_que_hacer_sin_tecnicismos()
    {
        var hoja = HojaRecuperacion.Redactar("Ana Ejemplo", "ABCDE-FGHJK-LMNPQ-RSTUV-WXYZ2", new DateOnly(2027, 1, 15), 2);
        Assert.Contains(hoja.Bloques, b => b is { Estilo: EstiloBloque.Clave, Texto: "ABCDE   FGHJK   LMNPQ   RSTUV   WXYZ2" });
        Assert.Contains("fuera de casa", hoja.Bloques[3].Texto, StringComparison.Ordinal);
    }
}

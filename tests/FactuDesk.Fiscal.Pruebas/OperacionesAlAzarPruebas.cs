using System.Globalization;
using FactuDesk.Aplicacion.Cobros;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Informes;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Cobros;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Series;

namespace FactuDesk.Fiscal.Verifactu.Pruebas;

/// <summary>
/// Meses de trabajo al azar con los registros de verdad y una imitación de la AEAT que a veces falla. Se factura, se cobra, se corrige, se anula y
/// se presupuesta sin orden. Pase lo que pase, las facturas, los cobros, los informes, Inicio y lo que consta en la AEAT tienen que contar lo mismo.
/// Y también si el ordenador se rompe en cualquier momento y se sigue en otro con una copia de antes.
/// </summary>
public class OperacionesAlAzarPruebas
{
    private static readonly string[] Ivas = ["IVA_21", "IVA_21", "IVA_21", "IVA_10", "IVA_4", "EXENTO"];
    private static readonly string[] IvasDeTienda = ["IVA_21_RE", "IVA_10_RE", "IVA_4_RE"];

    /// <summary>Lo único que puede impedir hacer algo. Cualquier otro «no se puede» es que el programa no deja hacer lo que debería.</summary>
    private static readonly string[] Impedimentos =
    [
        "Aún no hay", "Se descuenta más de lo facturado", "La corrección es de 0,00 €", "no se le puede cobrar después más IVA", "ya se sustituyó por otra", "Sustituirla ahora descuadraría las cuentas",
        "Esta factura está anulada", "Solo se anulan facturas emitidas", "ya está corregida por otra", "Esta factura tiene cobros", "Una factura no puede llevar solo suplidos", "Añade al menos un concepto", "Se devuelven más suplidos de los que llevaba",
        "Solo se factura un presupuesto entregado o aceptado", "Hacienda aún no ha contestado", "Escribe el importe",
    ];

    private static readonly Periodo Siempre = new(new DateOnly(2020, 1, 1), new DateOnly(2049, 12, 31), "Todo");

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public Task Meses_de_trabajo_al_azar_siempre_cuadran(int semilla) => TrabajarAsync(semilla, 150);

    /// <summary>Se rompe el ordenador, se restaura una copia de unos días antes y se sigue. Varias veces.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public Task Se_rompe_el_ordenador_en_cualquier_momento_y_todo_vuelve_a_cuadrar(int semilla) => TrabajarAsync(semilla, 120, averias: 4);

    /// <summary>«SEMILLA=100 PASOS=1000 AVERIAS=20 … -explicit only»: para insistir con otras.</summary>
    [Fact(Explicit = true)]
    public Task Un_anio_de_trabajo_al_azar() => TrabajarAsync(Numero("SEMILLA", 100), Numero("PASOS", 1000), Numero("AVERIAS", 0));

    private static int Numero(string variable, int siNo) => int.TryParse(Environment.GetEnvironmentVariable(variable), out var n) ? n : siNo;

    private static async Task TrabajarAsync(int semilla, int pasos, int averias = 0)
    {
        using var t = new Trabajo(semilla, averias > 0);
        var azar = new Random(semilla);
        var cuando = Enumerable.Range(0, averias).Select(_ => azar.Next(1, pasos)).ToHashSet();
        var hecho = new List<string>();
        try
        {
            for (var i = 1; i <= pasos; i++)
            {
                hecho.Add(await t.PasoAsync());
                if (cuando.Contains(i)) hecho.Add(await t.RomperseAsync());
                if (i % 25 == 0) t.Cuadrar();
            }

            await t.CuadrarConLaAeatAsync();
            TestContext.Current.TestOutputHelper?.WriteLine($"Semilla {semilla}: " + string.Join(" · ", hecho.GroupBy(h => h.Split(':')[0]).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}")));
        }
        catch (Exception e)
        {
            throw new InvalidOperationException($"Semilla {semilla}, paso {hecho.Count}. Últimos: {string.Join(" → ", hecho.TakeLast(25))}", e);
        }
    }

    private sealed class Trabajo : IDisposable
    {
        private readonly Random _azar;
        private readonly ServidorAeatDePrueba _aeat;
        private readonly Dictionary<string, long> _tratamiento;
        private Entorno _e = Montaje.Crear();
        private ServicioHacienda _hacienda;
        private readonly List<((string Ruta, byte[] Clave) Datos, DateOnly Dia)> _copias = [];
        private readonly List<Entorno> _rotos = [];
        private readonly bool _conAverias;

        public Trabajo(int semilla, bool conAverias)
        {
            _azar = new Random(semilla);
            _conAverias = conAverias;
            _aeat = new ServidorAeatDePrueba(() => _e.Reloj.Ahora) { DeLaOtraManera = semilla % 2 == 0 };
            _tratamiento = _e.Tratamiento;
            _e.Clientes.Guardar(new Cliente { Nombre = "Papelería Ficticia", IdNumero = "X1234567L", Direccion = "C/ Ficticia 9", CodigoPostal = "14001", Localidad = "Córdoba", Provincia = "Córdoba" });
            _hacienda = Conectar(_e);
            _copias.Add((_e.Copiar(), _e.Reloj.Hoy));
        }

        private ServicioHacienda Conectar(Entorno e)
        {
            e.Certificados.Lista.Add(new CertificadoInfo("AA", "Ana Ejemplo Ficticio", "89890001K", new DateOnly(2040, 1, 1), "Pruebas"));
            e.Configuracion.Cambiar(p => p.CertificadoHuella = "AA");
            return new ServicioHacienda(e.Bd, e.Modulo(), e.Certificados, _aeat, e.Reloj);
        }

        public void Dispose()
        {
            _hacienda.Dispose();
            _e.Dispose();
            foreach (var roto in _rotos) roto.Dispose();
        }

        /// <summary>Una cosa cualquiera. Si una regla de negocio lo impide, también vale: lo que no puede haber es otro error.</summary>
        public async Task<string> PasoAsync()
        {
            _e.Reloj.Ahora = _e.Reloj.Ahora.AddHours(_azar.Next(1, 40));
            var suerte = _azar.Next(100);
            var que = _conAverias // Más idas y venidas con Hacienda, que es lo que una copia no sabe
                ? suerte switch { < 26 => "facturar", < 33 => "cobrar", < 35 => "anular cobro", < 45 => "corregir", < 52 => "anular", < 54 => "presupuesto", < 56 => "cambiar cliente", < 65 => "copiar", < 82 => "resolver", _ => "comunicar" }
                : suerte switch { < 38 => "facturar", < 58 => "cobrar", < 62 => "anular cobro", < 74 => "corregir", < 78 => "anular", < 84 => "presupuesto", < 87 => "cambiar cliente", < 89 => "resolver", _ => "comunicar" };
            try
            {
                return $"{que}: " + que switch
                {
                    "facturar" => Facturar(),
                    "cobrar" => Cobrar(),
                    "anular cobro" => AnularCobro(),
                    "corregir" => Corregir(Uno(Emitidas)),
                    "anular" => Anular(),
                    "presupuesto" => Presupuestar(),
                    "cambiar cliente" => CambiarCliente(),
                    "copiar" => Copiar(),
                    "resolver" => Resolver(Uno(_hacienda.Situacion().PorResolver)),
                    _ => await ComunicarAsync(),
                };
            }
            catch (ReglaNegocioException r)
            {
                Assert.True(Impedimentos.Any(i => r.Message.Contains(i, StringComparison.Ordinal)), $"No debería impedirlo: {que}: {r.Message}");
                return $"no se puede: {que}: {r.Message}";
            }
        }

        private List<Cliente> Clientes => [.. Enumerable.Range(1, 5).Select(id => _e.Clientes.Obtener(id)!)];

        private List<FacturaResumen> Emitidas => [.. _e.Facturas.Listar(new FiltroFacturas { Limite = 100_000 })];

        private T Uno<T>(IReadOnlyList<T> de) => de.Count == 0 ? throw new ReglaNegocioException("Aún no hay") : de[_azar.Next(de.Count)];

        private decimal Decimal(int maximo, int decimales) => Math.Round((decimal)_azar.NextDouble() * maximo, _azar.Next(decimales + 1));

        /// <summary>El que le puede tocar: el recargo es solo para la tienda, y a un particular no se le pasa la obligación de declararlo.</summary>
        private string[] IvasDe(Cliente c) => c.Nombre.StartsWith("Papelería", StringComparison.Ordinal) ? IvasDeTienda : c.Tipo == TipoCliente.Particular ? Ivas : [.. Ivas, "ISP"];

        private LineaDocumento[] Lineas(Cliente c) => Lineas(IvasDe(c));

        private LineaDocumento[] Lineas(string[] ivas) => [.. Enumerable.Range(0, _azar.Next(1, 6)).Select(_ => _azar.Next(15) == 0
            ? new LineaDocumento { Clase = ClaseLinea.Suplido, Descripcion = "Tasa pagada por el cliente", Importe = Decimal(200, 2) + 0.01m }
            : new LineaDocumento
            {
                Descripcion = "Trabajo", Cantidad = Decimal(20, 4) + 0.01m, Precio = Decimal(_azar.Next(8) == 0 ? 5000 : 200, 4), Descuento = _azar.Next(4) == 0 ? Decimal(100, 2) : 0, UnidadCodigo = "C62",
                TratamientoId = _tratamiento[Uno(ivas)], LlevaRetencion = _azar.Next(6) > 0,
            })];

        private string Facturar()
        {
            var c = Uno(Clientes);
            return Emitir(_e.Facturas.NuevaPara(c.Id) with { Lineas = Lineas(c), FechaOperacion = _azar.Next(5) == 0 ? _e.Reloj.Hoy.AddDays(-_azar.Next(1, 20)) : null });
        }

        private string Emitir(Factura borrador)
        {
            var f = _e.Facturas.Guardar(borrador);
            try
            {
                return _e.Facturas.Emitir(f.Id, f.Revision).NumSerie;
            }
            catch (ReglaNegocioException)
            {
                _e.Facturas.Descartar(f.Id);
                throw;
            }
        }

        private string Cobrar()
        {
            var f = Uno([.. Emitidas.Where(f => f.Estado == EstadoFactura.Emitida && f.Pendiente != 0)]);
            var importe = _azar.Next(5) switch { 0 => f.Pendiente + Math.Sign(f.Pendiente), 1 or 2 => Math.Round(f.Pendiente * (decimal)_azar.NextDouble(), 2), _ => f.Pendiente };
            _e.Cobros.Registrar(new PeticionCobro(Guid.NewGuid(), f.Id, importe, _e.Reloj.Hoy, _azar.Next(1, 5)), confirmado: true);
            return $"{f.NumSerie} {importe}";
        }

        private string AnularCobro()
        {
            var c = Uno([.. Emitidas.SelectMany(f => _e.Cobros.De(f.Id)).Where(c => !c.Anulado && c.Clase != ClaseCobro.Compensacion)]);
            _e.Cobros.Anular(c.Id, "Me equivoqué");
            return $"{c.Importe}";
        }

        private string Corregir(FacturaResumen f)
        {
            var motivo = Uno((QueHaPasado[])[QueHaPasado.DevolucionODescuento, QueHaPasado.ImporteEquivocado, QueHaPasado.IvaEquivocado, QueHaPasado.DatosDelCliente]);
            var r = _e.Correcciones.PrepararRectificativa(f.Id, motivo, "Al azar");
            LineaDocumento[] lineas = [.. r.Lineas];
            var cual = _azar.Next(lineas.Length);
            if (motivo == QueHaPasado.DevolucionODescuento) lineas = lineas[cual].Clase == ClaseLinea.Concepto ? [lineas[cual] with { Cantidad = Math.Round(lineas[cual].Cantidad!.Value * (decimal)_azar.NextDouble(), 4) }] : lineas;
            else if (motivo == QueHaPasado.ImporteEquivocado && lineas[cual].Clase == ClaseLinea.Concepto) lineas[cual] = lineas[cual] with { Precio = Decimal(300, 4) };
            else if (motivo == QueHaPasado.IvaEquivocado && lineas[cual].Clase == ClaseLinea.Concepto) lineas[cual] = lineas[cual] with { TratamientoId = _tratamiento[Uno(IvasDe(_e.Clientes.Obtener(r.ClienteId!.Value)!))] };
            // La que sustituye a otra no le cambia el signo: sería deshacerla, y para eso está el abono
            var total = Aplicacion.Facturas.ServicioFacturas.Calcular(r with { Lineas = lineas }, _e.Configuracion.Tratamientos()).TotalFactura;
            if (r.Rectificacion == ModoRectificacion.Sustitucion && Math.Sign(total) * Math.Sign(f.TotalFactura) < 0) lineas = [.. r.Lineas];
            return $"{f.NumSerie} con {Emitir(r with { Lineas = lineas })}";
        }

        private string Anular()
        {
            var f = Uno(Emitidas);
            _e.Correcciones.Anular(f.Id, "No debió existir");
            return f.NumSerie!;
        }

        private string Presupuestar()
        {
            var c = Uno(Clientes);
            var p = _e.Presupuestos.Guardar(_e.Presupuestos.NuevoPara(c.Id) with { Lineas = Lineas(c) });
            _e.Presupuestos.Entregar(p);
            if (_azar.Next(4) == 0) _e.Presupuestos.Rechazar(p.Id);
            else _e.Presupuestos.Aceptar(p.Id);
            return Emitir(_e.Presupuestos.HacerFactura(p.Id).Factura);
        }

        private string CambiarCliente()
        {
            var c = _e.Clientes.Obtener(Uno(Clientes).Id)!;
            _e.Clientes.Guardar(c with { Direccion = $"C/ Inventada {_azar.Next(1, 99)}" });
            return c.Nombre;
        }

        private string Copiar()
        {
            _copias.Add((_e.Copiar(), _e.Reloj.Hoy));
            return $"{Emitidas.Count} facturas";
        }

        /// <summary>Hacienda ha puesto una pega: se corrige la factura o se comunica otra vez. El cliente puede seguir sin estar en el censo.</summary>
        private string Resolver(FacturaPorResolver f)
        {
            if (_azar.Next(2) == 0) return Corregir(_e.Facturas.Resumen(f.FacturaId)!);
            _hacienda.VolverAComunicar(f.FacturaId, nifCorrecto: _azar.Next(2) == 0);
            return f.NumSerie;
        }

        private async Task<string> ComunicarAsync()
        {
            (_aeat.SinConexion, _aeat.PierdeLaRespuesta) = (_azar.Next(4) == 0, _azar.Next(5) == 0);
            if (_azar.Next(3) == 0) _aeat.FueraDelCenso.Clear();
            else if (_conAverias || _azar.Next(3) == 0) _aeat.FueraDelCenso.Add(Uno(Clientes).IdNumero!);
            return (await _hacienda.ComunicarAsync(_azar.Next(2) == 0, TestContext.Current.CancellationToken)).Fin.ToString();
        }

        /// <summary>
        /// En otro ordenador se restaura una de las últimas copias, se pregunta a Hacienda y se escribe lo que solo tienen los clientes. Al acabar están todas las
        /// facturas que había en el que se rompió, con su número, su fecha, su importe y lo que corrigen. Los cobros sí se pierden.
        /// </summary>
        public async Task<string> RomperseAsync()
        {
            var roto = _e;
            _rotos.Add(roto); // Sus copias siguen haciendo falta
            _hacienda.Dispose();
            var (datos, dia) = _copias[^Math.Min(_azar.Next(1, 4), _copias.Count)];
            var papeles = Emitidas.OrderBy(f => f.Id).Select(f => roto.Facturas.Obtener(f.Id)!).ToList();
            _e = new Entorno(conDatos: false, fiscal: e => new ModuloVerifactu(Montaje.Productor, EntornoAeat.Pruebas, e.Certificados, new MarcaDePrueba { Marca = $"equipo {_rotos.Count}" }, e.Reloj), copiaDe: datos);
            _e.Reloj.Ahora = roto.Reloj.Ahora.AddHours(_azar.Next(1, 200));
            _hacienda = Conectar(_e);
            var c = new ServicioConciliacion(_e.Bd, _hacienda, _e.Modulo(), new CarpetaDePrueba(), _e.Reloj);
            _e.Bd.Escribir(s => ServicioConciliacion.Empezar(s, _e.Modulo(), dia));
            var tenia = Emitidas.Count;
            if (_azar.Next(2) == 0) await ComunicarAsync(); // El programa manda lo pendiente nada más abrirse, sin esperar a que se compruebe

            (_aeat.SinConexion, _aeat.PierdeLaRespuesta) = (false, false);
            if (_azar.Next(3) == 0) await c.BuscarAsync(null, TestContext.Current.CancellationToken); // Se sale sin terminar y se vuelve a empezar
            var h = await c.BuscarAsync(null, TestContext.Current.CancellationToken);
            Assert.All(h.PorRevisar, p => Assert.True(p.Contains("consta anulada en Hacienda, pero aquí tiene cobros", StringComparison.Ordinal) || p.Contains("con un aviso", StringComparison.Ordinal), p));
            var anuladas = _aeat.Registro.Where(r => r.Value.Estado == "Anulado").Select(r => r.Key.Num).ToList();
            c.Incorporar([.. h.Nuevas.Select(n => n with { LlevaRetencion = papeles.Single(p => p.NumSerie == n.Registro.NumSerie).PorcentajeRetencion > 0 })]);

            Assert.All(anuladas, n => Assert.True(Hay(n)!.Estado == EstadoFactura.Anulada || h.PorRevisar.Any(p => p.Contains(n, StringComparison.Ordinal)), $"Hacienda tiene anulada la {n}, y aquí no se dice"));

            // Las que faltan en medio, y las que cita una rectificativa, se echan en falta sin que nadie lo diga. Y ninguna que no existiera
            var (faltaban, ultimas) = (c.QueFaltan(), c.Ultimas());
            var perdidas = papeles.Where(p => Hay(p.NumSerie!) is null && h.Nuevas.All(n => n.Registro.NumSerie != p.NumSerie)).ToList();
            Assert.All(faltaban, n => Assert.Contains(n, perdidas.Select(p => p.NumSerie)));
            Assert.All(perdidas.Where(p => ultimas.Any(u => p.NumSerie!.StartsWith(u.Codigo + "-", StringComparison.Ordinal) && p.Numero < u.UltimoNumero) || h.Nuevas.Any(n => n.Registro.Rectificadas.Any(o => o.NumSerie == p.NumSerie))),
                p => Assert.Contains(p.NumSerie, faltaban));

            var escritas = 0;
            foreach (var p in papeles)
            {
                // Lo que se anuló sin que llegara a saberse, se anula otra vez. Va antes que lo que se hizo después
                foreach (var anulada in papeles.Where(x => x.AnuladaEn <= p.EmitidaEn).OrderByDescending(x => x.Id)) AnularOtraVez(anulada.NumSerie!);
                if (c.Ultimas().All(u => !p.NumSerie!.StartsWith(u.Codigo + "-", StringComparison.Ordinal)) || Hay(p.NumSerie!) is not null) continue;
                var serie = c.Ultimas().Single(u => p.NumSerie!.StartsWith(u.Codigo + "-", StringComparison.Ordinal));
                if (serie.Hueco is null && p.Numero <= serie.UltimoNumero) continue; // Espera a la que corrige, que aún no se ha escrito
                var papel = p.EsRectificativa ? c.RectificativaEnPapel(p.Relaciones.Single().NumSerie) : _e.Facturas.NuevaPara(p.ClienteId!.Value);
                c.Escribir(papel with { ClienteId = p.ClienteId, Lineas = p.Lineas, PorcentajeRetencion = p.PorcentajeRetencion, FechaOperacion = p.FechaOperacion, MotivoRectificacion = p.MotivoRectificacion }, serie.SerieId, p.Numero!.Value, p.FechaExpedicion!.Value, null);
                escritas++;
            }

            foreach (var anulada in papeles.Where(x => x.Estado == EstadoFactura.Anulada).OrderByDescending(x => x.Id)) AnularOtraVez(anulada.NumSerie!);
            Assert.Empty(c.QueFaltan());
            c.Terminar(c.Ultimas().ToDictionary(u => u.SerieId, u => u.UltimoNumero));

            var ahora = Emitidas.Select(f => _e.Facturas.Obtener(f.Id)!).ToDictionary(f => f.NumSerie!);
            Assert.Equal(papeles.Select(p => p.NumSerie).Order(StringComparer.Ordinal), ahora.Keys.Order(StringComparer.Ordinal));
            Assert.All(papeles, p => Assert.Equal((p.NumSerie, p.FechaExpedicion, p.Estado), (ahora[p.NumSerie!].NumSerie, ahora[p.NumSerie!].FechaExpedicion, ahora[p.NumSerie!].Estado)));
            Assert.All(papeles.Where(p => p.Estado == EstadoFactura.Emitida), p => Assert.Equal((p.TotalFactura, p.Rectificacion, p.Relaciones.SingleOrDefault()?.NumSerie, p.Cliente!.IdNumero), (ahora[p.NumSerie!].TotalFactura, ahora[p.NumSerie!].Rectificacion, ahora[p.NumSerie!].Relaciones.SingleOrDefault()?.NumSerie, ahora[p.NumSerie!].Cliente!.IdNumero)));
            if (_e.Reloj.Hoy.Year == roto.Reloj.Hoy.Year)
                Assert.All((UsoSerie[])[UsoSerie.Factura, UsoSerie.Rectificativa], u => Assert.Equal(roto.Configuracion.ProximoNumero(u), _e.Configuracion.ProximoNumero(u)));
            Cuadrar();
            return $"{papeles.Count} facturas, {tenia} en la copia, {h.Nuevas.Count} de Hacienda, {escritas} en papel, {faltaban.Count} echadas en falta";

            FacturaResumen? Hay(string numero) => _e.Bd.Leer(s => s.Facturas.PorNumero(numero, papeles.Single(x => x.NumSerie == numero).FechaExpedicion!.Value.Year));

            void AnularOtraVez(string numero)
            {
                if (Hay(numero) is not { Estado: EstadoFactura.Emitida } f) return;
                foreach (var cobro in _e.Cobros.De(f.Id).Where(x => !x.Anulado && x.Clase != ClaseCobro.Compensacion)) _e.Cobros.Anular(cobro.Id, "Me equivoqué");
                _e.Correcciones.Anular(f.Id, "No debió existir");
            }
        }

        public void Cuadrar()
        {
            var todas = Emitidas;
            var vivas = todas.Where(f => f.Estado == EstadoFactura.Emitida).Select(f => _e.Facturas.Obtener(f.Id)!).ToList();

            // Numeración seguida en cada serie, y en el orden en que se emitieron
            foreach (var serie in todas.GroupBy(f => f.NumSerie![..f.NumSerie!.LastIndexOf('-')]))
            {
                var orden = serie.OrderBy(f => f.Id).ToList();
                Assert.Equal(Enumerable.Range(1, orden.Count), orden.Select(f => int.Parse(f.NumSerie![^4..], CultureInfo.InvariantCulture)).Order());
                Assert.Equal(serie.OrderBy(f => f.NumSerie, StringComparer.Ordinal).Select(f => f.Fecha), serie.Select(f => f.Fecha).Order());
            }

            // Cada factura, por dentro
            foreach (var f in vivas)
            {
                Assert.Equal((f.Base, f.Cuota, f.Recargo), (f.Impuestos.Sum(i => i.Base), f.Impuestos.Sum(i => i.Cuota), f.Impuestos.Sum(i => i.Recargo)));
                Assert.Equal((f.Base + f.Cuota + f.Recargo, f.TotalFactura - f.Retencion + f.Suplidos), (f.TotalFactura, f.TotalPagar));
            }

            // Lo pendiente de cada una es lo que le falta por cobrar
            var cobros = todas.ToDictionary(f => f.Id, f => _e.Cobros.De(f.Id).Where(c => !c.Anulado).ToList());
            Assert.All(todas, f => Assert.Equal(f.TotalPagar - cobros[f.Id].Sum(c => c.Importe), f.Pendiente));
            var entrado = cobros.Values.SelectMany(c => c).Where(c => c.Clase != ClaseCobro.Compensacion).Sum(c => c.Importe);

            // Y lo de todas, lo facturado menos lo que ha entrado: al corregir, el dinero pasa de una factura a otra pero ni aparece ni desaparece
            var (sustitutas, r) = (vivas.Where(f => f.Rectificacion == ModoRectificacion.Sustitucion).ToList(), _e.Informes);
            var sustituidas = sustitutas.Select(f => f.Relaciones.Single(x => x.Clase == ClaseRelacion.Rectifica).RelacionadaId).ToHashSet();
            Assert.Equal(sustitutas.Count, sustituidas.Count); // Ninguna se sustituye dos veces
            Assert.Equal(vivas.Where(f => !sustituidas.Contains(f.Id)).Sum(f => f.TotalPagar) - entrado, todas.Where(f => f.Estado == EstadoFactura.Emitida).Sum(f => f.Pendiente));

            // Los informes: lo emitido, menos lo que otras sustituyen
            var @base = vivas.Sum(f => f.Base) - sustitutas.Sum(f => f.BaseRectificada ?? 0);
            var (cuota, recargo) = (vivas.Sum(f => f.Cuota) - sustitutas.Sum(f => f.CuotaRectificada ?? 0), vivas.Sum(f => f.Recargo) - sustitutas.Sum(f => f.RecargoRectificado ?? 0));
            var retencion = vivas.Sum(f => f.Retencion) - vivas.Where(f => sustituidas.Contains(f.Id)).Sum(f => f.Retencion);
            Assert.Equal(@base, r.Ventas(Siempre).Totales![2]);
            Assert.Equal((@base, cuota + recargo), ((decimal)r.PorCliente(Siempre).Totales![3]!, (decimal)r.PorCliente(Siempre).Totales![4]!));
            Assert.Equal((@base, cuota, recargo), ((decimal)r.Iva(Siempre).Totales![1]!, (decimal)r.Iva(Siempre).Totales![2]!, (decimal?)r.Iva(Siempre).Totales![3] ?? 0));
            Assert.Equal(retencion, r.Retenciones(Siempre).Totales![3]);
            Assert.Equal(entrado, r.Cobros(Siempre).Totales![4]);
            var deben = todas.Where(f => f.Estado == EstadoFactura.Emitida && f.Pendiente > 0).Sum(f => f.Pendiente);
            Assert.Equal((deben, deben), ((decimal)r.Pendiente().Totales![6]!, _e.Inicio.Resumen().Pendiente));

            // El libro dice de cada trimestre lo mismo que el informe de IVA, y entre todos los años está todo
            var anios = Enumerable.Range(2026, _e.Reloj.Hoy.Year - 2025).ToList();
            foreach (var p in anios.SelectMany(a => Enumerable.Range(1, 4), (a, n) => Periodo.Trimestre(a, n)))
            {
                var filas = r.Libro(p).Filas.Where(f => f.FechaDeclaracion >= p.Desde).ToList();
                var iva = r.Iva(p).Totales!;
                Assert.Equal(((decimal)iva[1]!, (decimal)iva[2]!, (decimal?)iva[3] ?? 0), (filas.Sum(f => f.Base), filas.Sum(f => f.Cuota), filas.Sum(f => f.Recargo)));
            }

            Assert.Equal(@base, anios.Sum(a => r.Libro(Periodo.Anio(a)).Filas.Sum(f => f.Base)));

            Assert.True(_e.Integridad.Comprobar() is { Correcto: true } i, string.Join(" ", _e.Integridad.Comprobar().Problemas));
            Assert.Empty(_e.Bd.Leer(s => s.Copias.Incoherencias()));
        }

        /// <summary>Vuelve la conexión y se resuelve lo que Hacienda pidiera: al final tiene lo mismo que el programa, factura por factura.</summary>
        public async Task CuadrarConLaAeatAsync()
        {
            (_aeat.SinConexion, _aeat.PierdeLaRespuesta) = (false, false);
            _aeat.FueraDelCenso.Clear();
            for (var i = 0; i < 20 && _hacienda.Situacion() is var s && (s.Pendientes > 0 || s.PorResolver.Count > 0); i++)
            {
                foreach (var p in s.PorResolver) _hacienda.VolverAComunicar(p.FacturaId, nifCorrecto: false);
                await _hacienda.ComunicarAsync(true, TestContext.Current.CancellationToken);
                _e.Reloj.Ahora = _e.Reloj.Ahora.AddHours(2);
            }

            Cuadrar();
            Assert.Equal(0, _hacienda.Situacion().Pendientes);
            Assert.Empty(_hacienda.Situacion().PorResolver);
            var constan = new HashSet<string>();
            foreach (var f in Emitidas)
            {
                var sustituida = _e.Bd.Leer(s => s.Facturas.QueCorrigen(f.Id)).Any(r => _e.Facturas.Obtener(r.Id)!.Rectificacion == ModoRectificacion.Sustitucion);
                if (!_aeat.Registro.TryGetValue((f.NumSerie!, f.Fecha!.Value.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture)), out var consta))
                {
                    Assert.True(sustituida, $"Hacienda no tiene la {f.NumSerie}"); // La rechazó, y ya cuenta la nueva
                    continue;
                }

                constan.Add(f.NumSerie!);
                var recuperada = _e.Bd.Leer(s => s.Registros.DeFactura(f.Id)).Count == 0; // Si Hacienda le puso un aviso, se dijo al recuperarla
                Assert.True((f.Estado == EstadoFactura.Anulada, consta.Estado) is (true, "Anulado") or (false, "Correcto") || (consta.Estado == "AceptadoConErrores" && (sustituida || recuperada)), $"Hacienda tiene la {f.NumSerie} como {consta.Estado}, y aquí está {f.Estado}");
                if (f.Estado == EstadoFactura.Emitida) Assert.Equal(f.TotalFactura.ToString("0.00", CultureInfo.InvariantCulture), consta.Xml.Valor("ImporteTotal"));
            }

            Assert.Equal(constan.Order(StringComparer.Ordinal), _aeat.Registro.Keys.Select(k => k.Num).Order(StringComparer.Ordinal)); // Ni una de más
        }
    }
}

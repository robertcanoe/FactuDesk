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
/// </summary>
public class OperacionesAlAzarPruebas
{
    private static readonly string[] Ivas = ["IVA_21", "IVA_21", "IVA_21", "IVA_10", "IVA_4", "EXENTO", "ISP", "IVA_21_RE", "IVA_10_RE", "IVA_4_RE"];
    private static readonly Periodo Siempre = new(new DateOnly(2020, 1, 1), new DateOnly(2049, 12, 31), "Todo");

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public Task Meses_de_trabajo_al_azar_siempre_cuadran(int semilla) => TrabajarAsync(semilla, 150);

    /// <summary>«SEMILLA=100 PASOS=1000 … -explicit only»: para insistir con otras.</summary>
    [Fact(Explicit = true)]
    public Task Un_anio_de_trabajo_al_azar() => TrabajarAsync(Numero("SEMILLA", 100), Numero("PASOS", 1000));

    private static int Numero(string variable, int siNo) => int.TryParse(Environment.GetEnvironmentVariable(variable), out var n) ? n : siNo;

    private static async Task TrabajarAsync(int semilla, int pasos)
    {
        using var t = new Trabajo(semilla);
        var hecho = new List<string>();
        try
        {
            for (var i = 1; i <= pasos; i++)
            {
                hecho.Add(await t.PasoAsync());
                if (i % 25 == 0) t.Cuadrar();
            }

            await t.CuadrarConLaAeatAsync();
            TestContext.Current.TestOutputHelper?.WriteLine($"Semilla {semilla}: " + string.Join(" · ", hecho.GroupBy(h => h.Split(':')[0]).OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {g.Count()}")));
        }
        catch (Exception e)
        {
            throw new InvalidOperationException($"Semilla {semilla}, paso {hecho.Count}. Últimos: {string.Join(" → ", hecho.TakeLast(15))}", e);
        }
    }

    private sealed class Trabajo : IDisposable
    {
        private readonly Random _azar;
        private readonly Entorno _e = Montaje.Crear();
        private readonly ServidorAeatDePrueba _aeat;
        private readonly ServicioHacienda _hacienda;

        public Trabajo(int semilla)
        {
            _azar = new Random(semilla);
            _aeat = new ServidorAeatDePrueba(() => _e.Reloj.Ahora);
            _hacienda = new ServicioHacienda(_e.Bd, _e.Modulo(), _e.Certificados, _aeat, _e.Reloj);
            _e.Certificados.Lista.Add(new CertificadoInfo("AA", "Ana Ejemplo Ficticio", "89890001K", new DateOnly(2040, 1, 1), "Pruebas"));
            _e.Configuracion.Cambiar(p => p.CertificadoHuella = "AA");
        }

        public void Dispose()
        {
            _hacienda.Dispose();
            _e.Dispose();
        }

        /// <summary>Una cosa cualquiera. Si una regla de negocio lo impide, también vale: lo que no puede haber es otro error.</summary>
        public async Task<string> PasoAsync()
        {
            _e.Reloj.Ahora = _e.Reloj.Ahora.AddHours(_azar.Next(1, 40));
            var suerte = _azar.Next(100);
            var que = suerte switch { < 40 => "facturar", < 60 => "cobrar", < 64 => "anular cobro", < 76 => "corregir", < 80 => "anular", < 86 => "presupuesto", < 89 => "cambiar cliente", _ => "comunicar" };
            try
            {
                return $"{que}: " + que switch
                {
                    "facturar" => Emitir(_e.Facturas.NuevaPara(Uno(Clientes).Id) with { Lineas = Lineas(), FechaOperacion = _azar.Next(5) == 0 ? _e.Reloj.Hoy.AddDays(-_azar.Next(1, 20)) : null }),
                    "cobrar" => Cobrar(),
                    "anular cobro" => AnularCobro(),
                    "corregir" => Corregir(),
                    "anular" => Anular(),
                    "presupuesto" => Presupuestar(),
                    "cambiar cliente" => CambiarCliente(),
                    _ => await ComunicarAsync(),
                };
            }
            catch (ReglaNegocioException r)
            {
                return $"no se puede: {que}: {r.Message}";
            }
        }

        private IReadOnlyList<Cliente> Clientes => [_e.Norte, _e.Marta, _e.Sol, _e.Mar];

        private List<FacturaResumen> Emitidas => [.. _e.Facturas.Listar(new FiltroFacturas { Limite = 100_000 })];

        private T Uno<T>(IReadOnlyList<T> de) => de.Count == 0 ? throw new ReglaNegocioException("Aún no hay") : de[_azar.Next(de.Count)];

        private decimal Decimal(int maximo, int decimales) => Math.Round((decimal)_azar.NextDouble() * maximo, _azar.Next(decimales + 1));

        private LineaDocumento[] Lineas() => Uno(Ivas).EndsWith("_RE", StringComparison.Ordinal) ? Lineas([.. Ivas.Where(i => i.EndsWith("_RE", StringComparison.Ordinal))]) : Lineas([.. Ivas.Where(i => !i.EndsWith("_RE", StringComparison.Ordinal))]);

        private LineaDocumento[] Lineas(string[] ivas) => [.. Enumerable.Range(0, _azar.Next(1, 6)).Select(_ => _azar.Next(15) == 0
            ? new LineaDocumento { Clase = ClaseLinea.Suplido, Descripcion = "Tasa pagada por el cliente", Importe = Decimal(200, 2) + 0.01m }
            : new LineaDocumento
            {
                Descripcion = "Trabajo", Cantidad = Decimal(20, 4) + 0.01m, Precio = Decimal(_azar.Next(8) == 0 ? 5000 : 200, 4), Descuento = _azar.Next(4) == 0 ? Decimal(100, 2) : 0, UnidadCodigo = "C62",
                TratamientoId = _e.Tratamiento[Uno(ivas)], LlevaRetencion = _azar.Next(6) > 0,
            })];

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

        private string Corregir()
        {
            var f = Uno(Emitidas);
            var motivo = Uno((QueHaPasado[])[QueHaPasado.DevolucionODescuento, QueHaPasado.ImporteEquivocado, QueHaPasado.IvaEquivocado, QueHaPasado.DatosDelCliente]);
            var r = _e.Correcciones.PrepararRectificativa(f.Id, motivo, "Al azar");
            LineaDocumento[] lineas = [.. r.Lineas];
            var cual = _azar.Next(lineas.Length);
            if (motivo == QueHaPasado.DevolucionODescuento) lineas = lineas[cual].Clase == ClaseLinea.Concepto ? [lineas[cual] with { Cantidad = Math.Round(lineas[cual].Cantidad!.Value * (decimal)_azar.NextDouble(), 4) }] : lineas;
            else if (motivo == QueHaPasado.ImporteEquivocado && lineas[cual].Clase == ClaseLinea.Concepto) lineas[cual] = lineas[cual] with { Precio = Decimal(300, 4) };
            else if (motivo == QueHaPasado.IvaEquivocado && lineas[cual].Clase == ClaseLinea.Concepto) lineas[cual] = lineas[cual] with { TratamientoId = _e.Tratamiento[Uno(Ivas)] };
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
            var p = _e.Presupuestos.Guardar(_e.Presupuestos.NuevoPara(Uno(Clientes).Id) with { Lineas = Lineas() });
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

        private async Task<string> ComunicarAsync()
        {
            (_aeat.SinConexion, _aeat.PierdeLaRespuesta) = (_azar.Next(4) == 0, _azar.Next(5) == 0);
            return (await _hacienda.ComunicarAsync(_azar.Next(2) == 0, TestContext.Current.CancellationToken)).Fin.ToString();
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

        /// <summary>Vuelve la conexión: al final, la AEAT tiene lo mismo que el programa, factura por factura.</summary>
        public async Task CuadrarConLaAeatAsync()
        {
            (_aeat.SinConexion, _aeat.PierdeLaRespuesta) = (false, false);
            for (var i = 0; i < 20 && (await _hacienda.ComunicarAsync(true, TestContext.Current.CancellationToken)).Pendientes > 0; i++) _e.Reloj.Ahora = _e.Reloj.Ahora.AddHours(2);
            Cuadrar();
            Assert.Equal(0, _hacienda.Situacion().Pendientes);
            Assert.Empty(_hacienda.Situacion().PorResolver);
            var todas = Emitidas;
            Assert.Equal(todas.Count, _aeat.Registro.Count);
            foreach (var f in todas)
            {
                var consta = _aeat.Registro[(f.NumSerie!, f.Fecha!.Value.ToString("dd-MM-yyyy", CultureInfo.InvariantCulture))];
                Assert.Equal(f.Estado == EstadoFactura.Anulada ? "Anulado" : "Correcto", consta.Estado);
                if (f.Estado == EstadoFactura.Emitida) Assert.Equal(f.TotalFactura.ToString("0.00", CultureInfo.InvariantCulture), consta.Xml.Valor("ImporteTotal"));
            }
        }
    }
}

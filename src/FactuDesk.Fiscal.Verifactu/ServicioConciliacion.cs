using System.Globalization;
using System.Security.Cryptography;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Correcciones;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Cobros;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Series;
using FactuDesk.Dominio.Texto;
using FactuDesk.Dominio.Tiempo;

namespace FactuDesk.Fiscal.Verifactu;

/// <param name="LlevaRetencion">La AEAT no conoce la retención. Se propone según la ficha del cliente y el usuario lo confirma.</param>
public sealed record FacturaHallada(RegistroAeat Registro, bool LlevaRetencion, decimal PorcentajeRetencion)
{
    public decimal TotalPagar => (Registro.ImporteTotal ?? 0) - (LlevaRetencion ? Dominio.Dinero.Redondeo.DosDecimales(Registro.Desglose.Sum(d => d.Base) * PorcentajeRetencion / 100) : 0);
}

/// <param name="Nuevas">Facturas que la AEAT tiene y la copia restaurada no.</param>
/// <param name="PorRevisar">Diferencias que el programa no puede resolver solo.</param>
public sealed record Hallazgos(IReadOnlyList<FacturaHallada> Nuevas, IReadOnlyList<string> PorRevisar);

/// <param name="UltimoNumero">El último que consta, contando lo recuperado. Cero si la serie está sin estrenar.</param>
/// <param name="Hueco">El primer número que falta aunque se sepa que existió, porque hay otro posterior o porque una rectificativa lo cita. Suele ser una que
/// Hacienda rechazó, y solo la tiene el cliente.</param>
public sealed record UltimaDeSerie(long SerieId, string Codigo, UsoSerie Uso, int UltimoNumero, string? NumSerie, DateOnly? Fecha, int? Hueco);

/// <summary>
/// Después de restaurar una copia: averigua qué se hizo después, incorpora las facturas que faltan, pone al día las que ya estaban y ajusta la
/// numeración. Mientras no termine, el programa no deja emitir. El porqué está en docs/ARCHITECTURE.md §12.4.
/// </summary>
public sealed class ServicioConciliacion(IBaseDatos bd, ServicioHacienda hacienda, ModuloVerifactu modulo, ICarpetaFacturas carpeta, IReloj reloj)
{
    /// <summary>Meses anteriores a la copia que se revisan: es el plazo máximo habitual para rectificar.</summary>
    private const int MesesAtras = 48;

    /// <summary>Rectificativas halladas que aún no se pueden incorporar porque falta la factura que corrigen: sin ella, en los informes contarían las dos.</summary>
    private IReadOnlyList<FacturaHallada> _esperan = [];

    public DateOnly? Pendiente => bd.Leer(s => s.Preferencias().ConciliacionDesde);

    /// <summary>Nada más restaurar: cadena nueva, y prohibido emitir hasta conciliar.</summary>
    public static void Empezar(ISesion sesion, ModuloVerifactu modulo, DateOnly fechaDeLaCopia)
    {
        ArgumentNullException.ThrowIfNull(modulo);
        modulo.AbrirInstalacion(sesion, MotivoInstalacion.Restauracion);
        sesion.Preferencias().ConciliacionDesde = fechaDeLaCopia;
        sesion.Auditoria.Anotar("COPIA_RESTAURADA", null, null, new { FechaCopia = fechaDeLaCopia });
    }

    /// <summary>
    /// Pregunta a la AEAT, mes a mes, qué tiene. No solo lo expedido desde el día de la copia: después de ella también pudo enviarse, corregirse o
    /// anularse una factura anterior.
    /// </summary>
    public async Task<Hallazgos> BuscarAsync(IProgress<double>? progreso = null, CancellationToken cancelacion = default)
    {
        var desde = Pendiente ?? throw new ReglaNegocioException("No hay nada que comprobar.");
        _esperan = [];
        var primero = new DateOnly(desde.Year, desde.Month, 1).AddMonths(-MesesAtras);
        var meses = ((reloj.Hoy.Year - primero.Year) * 12) + reloj.Hoy.Month - primero.Month + 1;
        var constan = new List<RegistroAeat>();
        for (var i = 0; i < meses; i++)
        {
            var mes = primero.AddMonths(i);
            constan.AddRange(await hacienda.ConsultarMesAsync(mes.Year, mes.Month, cancelacion: cancelacion).ConfigureAwait(false));
            progreso?.Report((i + 1d) / meses);
        }

        // Solo lo hecho con este programa: el autónomo puede haber usado otro.
        var propias = constan.Where(r => r.ProductorNif == modulo.Productor.Nif && r.IdSistema == modulo.Productor.IdSistema).DistinctBy(r => (r.NumSerie, r.FechaExpedicion))
            .OrderBy(r => r.FechaExpedicion).ThenBy(r => r.NumSerie, StringComparer.Ordinal).ToList();
        return bd.Escribir(s =>
        {
            for (var anio = desde.Year; anio <= reloj.Hoy.Year; anio++) ServicioConfiguracion.PrepararAnio(s, anio);
            var porRevisar = new List<string>();
            var nuevas = new List<FacturaHallada>();
            var estaban = new List<(FacturaResumen Local, RegistroAeat Consta)>();
            foreach (var r in propias)
            {
                if (s.Facturas.PorNumero(r.NumSerie, r.FechaExpedicion.Year) is { } local)
                {
                    if (EsLaMisma(local, r)) estaban.Add((local, r));
                    else porRevisar.Add($"La factura {r.NumSerie} no es la misma aquí que en Hacienda. Aquí es del {Formato.Fecha(local.Fecha!.Value)}, de {Formato.Euros(local.TotalFactura)}; allí, del {Formato.Fecha(r.FechaExpedicion)}{(r.ImporteTotal is { } total ? $", de {Formato.Euros(total)}" : "")}. Consúltalo con tu asesor.");
                }
                else if (nuevas.Any(n => n.Registro.NumSerie == r.NumSerie && n.Registro.FechaExpedicion.Year == r.FechaExpedicion.Year))
                {
                    porRevisar.Add($"Hacienda tiene dos facturas distintas con el número {r.NumSerie}. Consúltalo con tu asesor.");
                }
                else if (r.Desglose.Count == 0 && !r.Anulado)
                {
                    porRevisar.Add($"La factura {r.NumSerie} consta en Hacienda, pero sin sus importes.");
                }
                else
                {
                    nuevas.Add(Proponer(s, r));
                    if (r is { Estado: "AceptadoConErrores", CodigoError: not 2004 })
                        porRevisar.Add($"Hacienda tiene la factura {r.NumSerie} con un aviso: «{ExplicadorErrores.DeFactura(r.CodigoError, r.DescripcionError, r.ClienteNombre ?? "tu cliente", r.ClienteIdNumero, rechazada: false).Titulo}». Si aún no está arreglado, corrígela cuando termines.");
                    foreach (var o in r.Rectificadas.Where(o => s.Facturas.PorNumero(o.NumSerie, o.Fecha.Year) is null && s.Series.Listar().All(x => Numero(x, o.NumSerie) == 0)))
                        porRevisar.Add($"La {r.NumSerie} corrige la {o.NumSerie}, que no está aquí. Si era de tu programa anterior, tráela antes de seguir: búscala en Facturas y te dirá cómo.");
                }
            }

            PonerAlDia(s, estaban);
            porRevisar.AddRange(Anular(s, estaban).Select(f => $"La factura {f.NumSerie} consta anulada en Hacienda, pero aquí tiene cobros o la corrige otra. Anula eso primero y después la factura."));
            return new Hallazgos(nuevas, porRevisar);
        });
    }

    /// <summary>Incorpora las facturas halladas con lo que la AEAT sabe de ellas, y su PDF si sigue en la carpeta.</summary>
    public void Incorporar(IReadOnlyList<FacturaHallada> halladas) => _esperan = bd.Escribir(s => Incorporar(s, halladas));

    /// <summary>Para copiar una rectificativa que solo tiene el cliente: parte de la factura que dice corregir.</summary>
    public Factura RectificativaEnPapel(string corrige) => bd.Leer(s =>
    {
        var numero = (corrige ?? "").Trim();
        var id = s.Facturas.Listar(new FiltroFacturas { Texto = numero, Limite = int.MaxValue }, DateOnly.MaxValue)
            .Where(f => f.Estado == EstadoFactura.Emitida && string.Equals(f.NumSerie, numero, StringComparison.OrdinalIgnoreCase)).MaxBy(f => f.Fecha)?.Id
            ?? throw new ReglaNegocioException($"No encontramos la factura «{numero}». Escribe su número tal como aparece. Si también falta, guárdala antes.");
        var original = s.Facturas.Obtener(id)!;
        if (s.Facturas.QueCorrigen(id).FirstOrDefault(r => s.Facturas.Obtener(r.Id)!.Rectificacion == ModoRectificacion.Sustitucion) is { } otra)
            throw new ReglaNegocioException($"La {original.NumSerie} ya la sustituye la {otra.NumSerie}. Comprueba el número.");
        return ServicioCorrecciones.Rectificativa(original, DecisorCorreccion.Decidir(QueHaPasado.ImporteEquivocado, original.EsSimplificada), "");
    });

    /// <summary>
    /// Una factura que nunca llegó a la AEAT, porque el ordenador se rompió antes de enviarla o porque la rechazó. Solo la tiene el cliente. Entra
    /// con su número y su fecha, y se comunica ahora.
    /// </summary>
    public long Escribir(Factura factura, long serieId, int numero, DateOnly fecha, byte[]? pdfOriginal)
    {
        (var id, _esperan) = bd.Escribir(s => (Escribir(s, factura, serieId, numero, fecha, pdfOriginal), Incorporar(s, _esperan)));
        return id;
    }

    /// <summary>La última factura que consta de cada serie que pudo usarse desde la copia. Se enseña para preguntar: «¿hiciste alguna después?».</summary>
    public IReadOnlyList<UltimaDeSerie> Ultimas() => bd.Leer(s => SeriesUsadas(s).Select(x => Ultima(s, x)).ToList());

    /// <summary>Las facturas que se sabe que existieron y no están. Mientras quede alguna, no conviene terminar.</summary>
    public IReadOnlyList<string> QueFaltan() => bd.Leer(QueFaltan);

    /// <summary>El usuario confirma cuál fue la última de cada serie. Si falta alguna por escribir, no termina.</summary>
    /// <param name="sinLasQueFaltan">El usuario no las encuentra y prefiere seguir. Queda anotado.</param>
    public void Terminar(IReadOnlyDictionary<long, int> ultimosNumeros, bool sinLasQueFaltan = false)
    {
        bd.Escribir(s =>
        {
            var faltan = QueFaltan(s);
            if (faltan.Count > 0 && !sinLasQueFaltan) throw new ReglaNegocioException($"Falta la factura {faltan[0]}.");
            for (var quedan = _esperan; quedan.Count > 0; quedan = Incorporar(s, quedan)) Incorporar(s, quedan[0]); // Sin la que corrige: no aparece
            foreach (var (serieId, declarado) in ultimosNumeros)
            {
                var serie = s.Series.Obtener(serieId)!;
                var ultima = Ultima(s, serie);
                if (declarado > ultima.UltimoNumero)
                    throw new ReglaNegocioException($"Falta escribir {(declarado == ultima.UltimoNumero + 1 ? $"la factura {serie.Numerar(declarado)}" : $"las facturas de la {serie.Numerar(ultima.UltimoNumero + 1)} a la {serie.Numerar(declarado)}")}.");
                if (declarado < ultima.UltimoNumero) throw new ReglaNegocioException($"La factura {ultima.NumSerie} ya consta: la última no puede ser anterior.");
                if (serie.SiguienteNumero != ultima.UltimoNumero + 1 && ultima.UltimoNumero > 0) s.Series.CambiarSiguiente(serieId, ultima.UltimoNumero + 1);
            }

            s.Preferencias().ConciliacionDesde = null;
            s.Auditoria.Anotar("RESTAURACION_COMPROBADA", null, null, faltan.Count == 0 ? null : new { SinEncontrar = faltan });
        });
        _esperan = [];
    }

    private long Escribir(ISesion s, Factura factura, long serieId, int numero, DateOnly fecha, byte[]? pdfOriginal)
    {
        ArgumentNullException.ThrowIfNull(factura);
        if (s.Preferencias().ConciliacionDesde is null) throw new ReglaNegocioException("Esto solo se puede hacer después de restaurar una copia.");
        var serie = s.Series.Obtener(serieId) ?? throw new ReglaNegocioException("Esa numeración ya no existe.");
        if ((serie.Uso == UsoSerie.Rectificativa) != (factura.Relaciones.Count > 0)) throw new ReglaNegocioException($"Falta decir qué factura corrige la {serie.Numerar(numero)}.");
        var ultima = Ultima(s, serie);
        var falta = ultima.Hueco ?? ultima.UltimoNumero + 1;
        if (numero != falta) throw new ReglaNegocioException($"La siguiente que falta es la {serie.Numerar(falta)}.");
        var constan = Numeradas(s, serie);
        if (fecha > reloj.Hoy || fecha.Year != serie.Ejercicio || fecha < constan.LastOrDefault(f => f.Numero < numero).Fecha || fecha > constan.FirstOrDefault(f => f.Numero > numero).Fecha)
            throw new ReglaNegocioException("Revisa la fecha: no encaja con la numeración.");
        var emisor = s.Emisores.Vigente()!;
        var cliente = factura.ClienteId is { } c ? s.Clientes.Obtener(c) : null;
        var calculada = Aplicacion.Facturas.ServicioFacturas.Calcular(factura with { Cliente = cliente is null ? null : DatosCliente.De(cliente) }, s.Catalogos.Tratamientos());
        if (calculada.Cliente is null || calculada.Impuestos.Count == 0 || calculada.Lineas.Any(l => string.IsNullOrWhiteSpace(l.Descripcion))) throw new ReglaNegocioException("Faltan el cliente o los conceptos de la factura.");
        if (calculada.EsRectificativa) calculada = ComoEnElPapel(calculada, s.Facturas.Obtener(calculada.Relaciones[0].RelacionadaId)!);
        else if (calculada.Impuestos.Any(i => i.Base < 0)) throw new ReglaNegocioException("Una factura no puede quedar en negativo. Comprueba las cantidades.");
        ComprobarConLaQueLaCorrige(serie.Numerar(numero), fecha, calculada);
        var f = calculada with
        {
            Id = 0,
            Uid = Guid.NewGuid(),
            Procedencia = Procedencia.Recuperada,
            SerieId = serieId,
            Numero = numero,
            NumSerie = serie.Numerar(numero),
            FechaExpedicion = fecha,
            FechaOperacion = factura.FechaOperacion == fecha ? null : factura.FechaOperacion,
            FechaVencimiento = factura.FechaVencimiento ?? fecha.AddDays(factura.DiasVencimiento ?? 0),
            EmisorVersionId = emisor.Id,
            DescripcionOperacion = Normalizador.UnaLinea(string.Join("; ", calculada.Lineas.Where(l => l.Clase == ClaseLinea.Concepto).Select(l => l.Descripcion)), 500),
        };
        f = Guardar(s, f, pdfOriginal);
        AjustesSaldo.Hacer(s, f, reloj.Ahora);
        s.Registros.Insertar(modulo.GenerarAlta(s, f, emisor));
        s.Auditoria.Anotar("FACTURA_RECUPERADA", "factura", f.Id, new { f.NumSerie, Desde = "papel" });
        return f.Id;
    }

    /// <summary>La que la sustituye, y que sí tiene Hacienda, dice de qué día era y cuánto sumaba.</summary>
    private void ComprobarConLaQueLaCorrige(string numSerie, DateOnly fecha, Factura f)
    {
        if (_esperan.Select(h => h.Registro).FirstOrDefault(r => r.BaseRectificada is not null && r.Rectificadas is [var o] && o.NumSerie == numSerie) is not { } r) return;
        if ((r.Rectificadas[0].Fecha, r.BaseRectificada, r.CuotaRectificada, r.RecargoRectificado ?? 0) != (fecha, f.Base, f.Cuota, f.Recargo))
            throw new ReglaNegocioException($"No coincide con la {r.NumSerie}, que la sustituye. Tiene que ser del {Formato.Fecha(r.Rectificadas[0].Fecha)}, con {Formato.Euros(r.BaseRectificada!.Value)} de base y {Formato.Euros((r.CuotaRectificada ?? 0) + (r.RecargoRectificado ?? 0))} de IVA.");
    }

    private List<FacturaHallada> Incorporar(ISesion s, IReadOnlyList<FacturaHallada> halladas)
    {
        var quedan = halladas.Where(h => s.Facturas.PorNumero(h.Registro.NumSerie, h.Registro.FechaExpedicion.Year) is null) // Repetir el paso no duplica
            .OrderBy(h => h.Registro.FechaExpedicion).ThenBy(h => h.Registro.NumSerie, StringComparer.Ordinal).ToList();
        while (quedan.Find(h => h.Registro.Anulado || h.Registro.Rectificadas.All(o => s.Facturas.PorNumero(o.NumSerie, o.Fecha.Year) is not null)) is { } h) // Cada una, después de la que corrige
        {
            quedan.Remove(h);
            Incorporar(s, h);
        }

        return quedan;
    }

    private IEnumerable<Serie> SeriesUsadas(ISesion s)
    {
        var desde = s.Preferencias().ConciliacionDesde ?? reloj.Hoy;
        return s.Series.Listar().Where(x => x.Uso != UsoSerie.Presupuesto && x.Ejercicio >= desde.Year && x.Ejercicio <= reloj.Hoy.Year).OrderBy(x => x.Ejercicio).ThenBy(x => x.Uso);
    }

    private List<string> QueFaltan(ISesion s)
    {
        var citadas = _esperan.SelectMany(h => h.Registro.Rectificadas).Where(o => s.Facturas.PorNumero(o.NumSerie, o.Fecha.Year) is null && _esperan.All(h => h.Registro.NumSerie != o.NumSerie)).Select(o => o.NumSerie);
        return [.. SeriesUsadas(s).SelectMany(x => Huecos(s, x).Select(x.Numerar)).Union(citadas)];
    }

    private UltimaDeSerie Ultima(ISesion s, Serie serie)
    {
        var ultima = Numeradas(s, serie).LastOrDefault();
        return new UltimaDeSerie(serie.Id, serie.Codigo, serie.Uso, Math.Max(ultima.Numero, serie.PrimerNumero - 1), ultima.NumSerie, ultima.Fecha, Huecos(s, serie).Cast<int?>().FirstOrDefault());
    }

    /// <summary>Números que no constan aunque hay otro posterior, o una rectificativa que los cita. Hacienda no guarda las facturas que rechaza.</summary>
    private IEnumerable<int> Huecos(ISesion s, Serie serie)
    {
        var numeros = Numeradas(s, serie).Select(f => f.Numero).ToHashSet();
        var hasta = numeros.Concat(_esperan.SelectMany(h => h.Registro.Rectificadas).Select(o => Numero(serie, o.NumSerie))).DefaultIfEmpty().Max();
        return Enumerable.Range(serie.PrimerNumero, Math.Max(0, hasta - serie.PrimerNumero + 1)).Where(n => !numeros.Contains(n));
    }

    /// <summary>Las facturas de una serie, en el orden de sus números, contando las que esperan a otra.</summary>
    private List<(string? NumSerie, DateOnly? Fecha, int Numero)> Numeradas(ISesion s, Serie serie) =>
        [.. s.Facturas.Listar(new FiltroFacturas { Anio = serie.Ejercicio, Limite = int.MaxValue }, DateOnly.MaxValue).Select(f => (f.NumSerie, f.Fecha))
            .Concat(_esperan.Select(h => ((string?)h.Registro.NumSerie, (DateOnly?)h.Registro.FechaExpedicion))).Select(f => (f.Item1, f.Item2, Numero: Numero(serie, f.Item1!))).Where(f => f.Numero > 0).OrderBy(f => f.Numero)];

    private static int Numero(Serie serie, string numSerie) =>
        numSerie.StartsWith(serie.Codigo + "-", StringComparison.Ordinal) && int.TryParse(numSerie[(serie.Codigo.Length + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0;

    /// <summary>
    /// Deja cada factura que ya estaba como consta en la AEAT. En la copia podía estar sin enviar, rechazada o con un aviso, y haberse resuelto
    /// después. Lo que la AEAT aún no tiene sigue pendiente, y se enviará.
    /// </summary>
    private void PonerAlDia(ISesion s, List<(FacturaResumen Local, RegistroAeat Consta)> estaban)
    {
        var resultados = new List<ResultadoLinea>();
        foreach (var (local, consta) in estaban)
        {
            var registros = s.Registros.DeFactura(local.Id);
            var alta = registros.LastOrDefault(r => r.Clase == ClaseRegistro.Alta);
            var anulacion = registros.LastOrDefault(r => r.Clase == ClaseRegistro.Anulacion);
            bool EsEse(SituacionRegistro r) => s.Registros.Obtener(r.RegistroId)!.Huella == consta.Huella;
            void QuedaComoAlli(SituacionRegistro r)
            {
                if (consta.Estado == "AceptadoConErrores") Queda(r, ResultadoRegistro.AceptadoConErrores, consta.CodigoError, consta.DescripcionError);
                else Queda(r, ResultadoRegistro.Correcto);
            }

            void Queda(SituacionRegistro r, ResultadoRegistro resultado, int? codigo = null, string? descripcion = null)
            {
                if (r.Resultado != resultado || (codigo is not null && codigo != r.CodigoError)) resultados.Add(new ResultadoLinea(r.RegistroId, resultado, codigo, descripcion));
            }

            if (consta.Anulado)
            {
                // Si consta anulada es que antes llegó. Una anulación que no sea esa misma se envía: repetirla no cambia nada
                if (alta is { Resultado: ResultadoRegistro.Pendiente or ResultadoRegistro.Incorrecto }) Queda(alta, ResultadoRegistro.Correcto);
                if (anulacion is { Resultado: ResultadoRegistro.Incorrecto } || (anulacion is { Resultado: ResultadoRegistro.Pendiente } && EsEse(anulacion))) Queda(anulacion, ResultadoRegistro.Correcto);
            }
            else if (alta is not null)
            {
                // Tiene uno de los de aquí o, si no, otro que se envió después de la copia. Si no es el último, ese aún no le ha llegado
                var suyo = registros.FirstOrDefault(EsEse) ?? alta;
                QuedaComoAlli(suyo);

                // Salvo que el último diga que la AEAT no tenía ninguno: entonces no lo admite, y no hace falta
                if (suyo != alta && (alta.CodigoError == 3000 || (alta.Resultado == ResultadoRegistro.Pendiente && s.Registros.Obtener(alta.RegistroId)!.RechazoPrevio == RechazoPrevio.X))) QuedaComoAlli(alta);
            }
        }

        if (resultados.Count == 0) return;
        var envio = new EnvioAeat { Entorno = modulo.Entorno == EntornoAeat.Produccion ? "PRODUCCION" : "PRUEBAS", Estado = EstadoEnvio.Respondido, IniciadoEn = reloj.Ahora, TerminadoEn = reloj.Ahora, EsperaSegundos = 0, Error = "Comprobado con una consulta tras restaurar" };
        s.Registros.TerminarEnvio(envio with { Id = s.Registros.IniciarEnvio(envio, [.. resultados.Select(c => c.RegistroId)]) }, resultados);
    }

    /// <summary>Volver a comunicar una factura cambia su huella, pero no su fecha ni su total. De las anuladas, la AEAT puede no decir el total.</summary>
    private static bool EsLaMisma(FacturaResumen local, RegistroAeat r) => r.FechaExpedicion == local.Fecha && (r.ImporteTotal ?? local.TotalFactura) == local.TotalFactura;

    private static FacturaHallada Proponer(ISesion s, RegistroAeat r)
    {
        var cliente = r.ClienteIdNumero is null ? null : s.Clientes.OtroConNumero(r.ClienteIdNumero, 0);
        var porcentaje = s.Preferencias().PerfilFiscal.PorcentajeRetencion(r.FechaExpedicion.Year);
        return new FacturaHallada(r, cliente?.LlevaRetencion == true && porcentaje > 0, porcentaje);
    }

    /// <summary>Se anularon después de la copia: aquí se dejan igual. La AEAT contestará que ya lo estaban.</summary>
    /// <returns>Las que no se pueden anular todavía.</returns>
    private List<FacturaResumen> Anular(ISesion s, List<(FacturaResumen Local, RegistroAeat Consta)> estaban)
    {
        var quedan = estaban.Where(x => x.Consta.Anulado && x.Local.Estado == EstadoFactura.Emitida).Select(x => x.Local).ToList();
        while (quedan.RemoveAll(Hecho) > 0)
        {
            // Una corregida espera a que se anule la que la corrige
        }

        return quedan;

        bool Hecho(FacturaResumen local)
        {
            if (s.Facturas.QueCorrigen(local.Id).Count > 0 || s.Cobros.DeFactura(local.Id).Any(c => c is { Anulado: false, Clase: not ClaseCobro.Compensacion })) return false;
            var f = s.Facturas.Obtener(local.Id)!;
            AjustesSaldo.Deshacer(s, f, reloj.Ahora);
            s.Registros.Insertar(modulo.GenerarAnulacion(s, f, s.Emisores.Version(f.EmisorVersionId!.Value)!));
            s.Facturas.Anular(local.Id, "Anulada después de la copia restaurada", reloj.Ahora);
            s.Auditoria.Anotar("FACTURA_ANULADA", "factura", local.Id, new { f.NumSerie, Desde = "Hacienda" });
            return true;
        }
    }

    private void Incorporar(ISesion s, FacturaHallada h)
    {
        var r = h.Registro;
        var tipo = Enum.TryParse<TipoFactura>(r.TipoFactura, out var t) ? t : TipoFactura.F1;
        var tratamientos = s.Catalogos.Tratamientos();
        var texto = string.IsNullOrWhiteSpace(r.Descripcion) ? "Sin detalle" : r.Descripcion;
        decimal baseTotal = r.Desglose.Sum(d => d.Base), cuota = r.Desglose.Sum(d => d.Cuota), recargo = r.Desglose.Sum(d => d.Recargo);
        var retencion = h.LlevaRetencion ? Dominio.Dinero.Redondeo.DosDecimales(baseTotal * h.PorcentajeRetencion / 100) : 0;
        var relaciones = r.Rectificadas.Select(x => (x, Local: s.Facturas.PorNumero(x.NumSerie, x.Fecha.Year))).Where(x => x.Local is not null)
            .Select(x => new RelacionFactura(ClaseRelacion.Rectifica, x.Local!.Id, x.x.NumSerie, x.x.Fecha)).ToList();
        var serie = SerieDe(s, r, tipo);
        var clienteId = ClienteDe(s, r, h.LlevaRetencion);
        var f = Guardar(s, new Factura
        {
            Uid = Guid.NewGuid(), Procedencia = Procedencia.Recuperada, Tipo = tipo, SerieId = serie?.Id, Numero = serie is null ? null : Numero(serie, r.NumSerie), NumSerie = r.NumSerie, FechaExpedicion = r.FechaExpedicion,
            FechaOperacion = r.FechaOperacion, FechaVencimiento = r.FechaExpedicion, EmisorVersionId = s.Emisores.Vigente()?.Id, ClienteId = clienteId, Cliente = clienteId is { } c ? DatosCliente.De(s.Clientes.Obtener(c)!) : null,
            DescripcionOperacion = r.Descripcion, Rectificacion = r.TipoRectificativa switch { "S" => ModoRectificacion.Sustitucion, "I" => ModoRectificacion.Diferencias, _ => null },
            MotivoRectificacion = r.TipoRectificativa is null ? null : "Recuperada de Hacienda", BaseRectificada = r.BaseRectificada, CuotaRectificada = r.CuotaRectificada, RecargoRectificado = r.RecargoRectificado,
            PorcentajeRetencion = h.LlevaRetencion ? h.PorcentajeRetencion : 0, Base = baseTotal, Cuota = cuota, Recargo = recargo, TotalFactura = baseTotal + cuota + recargo, BaseRetencion = h.LlevaRetencion ? baseTotal : 0,
            Retencion = retencion, TotalPagar = baseTotal + cuota + recargo - retencion, Impuestos = r.Desglose, Relaciones = relaciones,
            NotaInterna = "Recuperada de Hacienda tras restaurar una copia. Faltan sus conceptos y los suplidos, si llevaba: Hacienda no los guarda.",
            // La AEAT no conoce las líneas. Una por tipo de IVA permite verla, sumarla y corregirla.
            Lineas = [.. r.Desglose.Select(d => tratamientos.FirstOrDefault(x => (x.Calificacion, x.Exencion, x.Tipo, x.Recargo) == (d.Calificacion, d.Exencion, d.Tipo, d.PorcentajeRecargo)) is { } x
                ? new LineaDocumento { Descripcion = texto, Cantidad = 1, Precio = d.Base, Importe = d.Base, TratamientoId = x.Id, LlevaRetencion = h.LlevaRetencion } : new LineaDocumento { Clase = ClaseLinea.Texto, Descripcion = texto })],
        }, carpeta.Buscar(r.FechaExpedicion.Year, r.NumSerie));
        if (r.Anulado) s.Facturas.Anular(f.Id, "Constaba anulada en Hacienda", reloj.Ahora);
        else AjustesSaldo.Hacer(s, f, reloj.Ahora);
        s.Auditoria.Anotar("FACTURA_RECUPERADA", "factura", f.Id, new { r.NumSerie, Desde = "Hacienda" });
    }

    /// <summary>
    /// En el papel no está la clave de Hacienda, pero se deduce: un abono lleva el signo contrario al de la factura que corrige, y si lo que cambia es
    /// el IVA es que estaba mal.
    /// </summary>
    private static Factura ComoEnElPapel(Factura f, Factura original)
    {
        static IEnumerable<(string?, string?, decimal?, decimal?)> Ivas(Factura f) => f.Impuestos.Select(i => (i.Calificacion, i.Exencion, i.Tipo, i.PorcentajeRecargo)).Order();
        var motivo = Math.Sign(f.TotalFactura) * Math.Sign(original.TotalFactura) < 0 ? QueHaPasado.DevolucionODescuento : Ivas(f).SequenceEqual(Ivas(original)) ? QueHaPasado.ImporteEquivocado : QueHaPasado.IvaEquivocado;
        var r = ServicioCorrecciones.Rectificativa(original, DecisorCorreccion.Decidir(motivo, original.EsSimplificada), string.IsNullOrWhiteSpace(f.MotivoRectificacion) ? "Copiada de la que tiene el cliente" : f.MotivoRectificacion.Trim());
        return f with { Tipo = r.Tipo, Rectificacion = r.Rectificacion, MotivoRectificacion = r.MotivoRectificacion, BaseRectificada = r.BaseRectificada, CuotaRectificada = r.CuotaRectificada, RecargoRectificado = r.RecargoRectificado };
    }

    private Factura Guardar(ISesion s, Factura f, byte[]? pdf)
    {
        var texto = Normalizador.ParaBuscar($"{f.NumSerie} {f.Cliente?.Nombre} {f.Cliente?.IdNumero} {f.DescripcionOperacion}");
        f = f with { CreadaEn = reloj.Ahora, ActualizadaEn = reloj.Ahora, EmitidaEn = reloj.Ahora };
        f = f with { Id = s.Facturas.InsertarBorrador(f with { Impuestos = [] }, texto) };
        s.Facturas.Emitir(f, texto);
        if (pdf is not null)
            s.Documentos.Insertar(new DocumentoGuardado { Clase = ClaseDocumento.Factura, FacturaId = f.Id, NombreArchivo = $"{f.NumSerie}.pdf", Contenido = pdf, Sha256 = Convert.ToHexStringLower(SHA256.HashData(pdf)), CreadoEn = reloj.Ahora });
        return f;
    }

    private static Serie? SerieDe(ISesion s, RegistroAeat r, TipoFactura tipo)
    {
        if (s.Series.Listar().FirstOrDefault(x => Numero(x, r.NumSerie) > 0) is { } serie) return serie;
        // Una serie creada después de la copia: «OBRA-2027-0001».
        var corte = r.NumSerie.LastIndexOf('-');
        if (corte <= 0 || !int.TryParse(r.NumSerie[(corte + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var numero) || numero < 1) return null;
        var codigo = r.NumSerie[..corte];
        var anio = "-" + r.FechaExpedicion.Year.ToString(CultureInfo.InvariantCulture);
        var nueva = new Serie
        {
            Uso = tipo is TipoFactura.R1 or TipoFactura.R2 or TipoFactura.R3 or TipoFactura.R4 or TipoFactura.R5 ? UsoSerie.Rectificativa : UsoSerie.Factura, Codigo = codigo, Ejercicio = r.FechaExpedicion.Year,
            Prefijo = codigo.EndsWith(anio, StringComparison.Ordinal) ? codigo[..^anio.Length] : codigo, Digitos = Math.Clamp(r.NumSerie.Length - corte - 1, 1, 9), PrimerNumero = numero, SiguienteNumero = numero,
        };
        return nueva with { Id = s.Series.Insertar(nueva with { Predeterminada = s.Series.Predeterminada(nueva.Uso, nueva.Ejercicio) is null }) };
    }

    private long? ClienteDe(ISesion s, RegistroAeat r, bool retiene)
    {
        if (r.ClienteIdNumero is null || r.ClienteNombre is null) return null;
        if (s.Clientes.OtroConNumero(r.ClienteIdNumero, 0) is { } c) return c.Id;
        var esPersona = Dominio.Identificadores.Nif.Clase(r.ClienteIdNumero) is Dominio.Identificadores.ClaseNif.Dni or Dominio.Identificadores.ClaseNif.Nie;
        return s.Clientes.Insertar(new Cliente
        {
            Uid = Guid.NewGuid(), Nombre = r.ClienteNombre, IdTipo = r.ClienteIdTipo is null or "07" ? Cliente.TipoIdNif : r.ClienteIdTipo, IdNumero = r.ClienteIdNumero, IdPais = r.ClienteIdPais ?? "ES",
            Tipo = esPersona && !retiene ? TipoCliente.Particular : TipoCliente.Empresa, LlevaRetencion = retiene, Observaciones = "Creado al recuperar facturas de Hacienda. Completa su dirección.", CreadoEn = reloj.Ahora, ActualizadoEn = reloj.Ahora,
        });
    }
}

using System.Globalization;
using System.Security.Cryptography;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Clientes;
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
public sealed record UltimaDeSerie(long SerieId, string Codigo, UsoSerie Uso, int UltimoNumero, string? NumSerie, DateOnly? Fecha);

/// <summary>
/// Después de restaurar una copia: averigua qué facturas se hicieron después, las incorpora y ajusta la numeración. Mientras no termine,
/// el programa no deja emitir. El porqué está en docs/ARCHITECTURE.md §12.4.
/// </summary>
public sealed class ServicioConciliacion(IBaseDatos bd, ServicioHacienda hacienda, ModuloVerifactu modulo, ICarpetaFacturas carpeta, IReloj reloj)
{
    /// <summary>Meses anteriores a la copia que se revisan: es el plazo máximo habitual para rectificar.</summary>
    private const int MesesAtras = 48;

    public DateOnly? Pendiente => bd.Leer(s => s.Preferencias().ConciliacionDesde);

    /// <summary>Nada más restaurar: cadena nueva, y prohibido emitir hasta conciliar.</summary>
    public static void Empezar(ISesion sesion, ModuloVerifactu modulo, DateOnly fechaDeLaCopia)
    {
        ArgumentNullException.ThrowIfNull(modulo);
        modulo.AbrirInstalacion(sesion, MotivoInstalacion.Restauracion);
        sesion.Preferencias().ConciliacionDesde = fechaDeLaCopia;
        sesion.Auditoria.Anotar("COPIA_RESTAURADA", null, null, new { FechaCopia = fechaDeLaCopia });
    }

    /// <summary>Pregunta a la AEAT, mes a mes, lo expedido desde el día de la copia.</summary>
    public async Task<Hallazgos> BuscarAsync(IProgress<double>? progreso = null, CancellationToken cancelacion = default)
    {
        var desde = Pendiente ?? throw new ReglaNegocioException("No hay nada que comprobar.");
        var primero = new DateOnly(desde.Year, desde.Month, 1).AddMonths(-MesesAtras);
        var meses = ((reloj.Hoy.Year - primero.Year) * 12) + reloj.Hoy.Month - primero.Month + 1;
        var constan = new List<RegistroAeat>();
        for (var i = 0; i < meses; i++)
        {
            var mes = primero.AddMonths(i);
            constan.AddRange(await hacienda.ConsultarMesAsync(mes.Year, mes.Month, desde: desde, hasta: reloj.Hoy, cancelacion: cancelacion).ConfigureAwait(false));
            progreso?.Report((i + 1d) / meses);
        }

        // Solo lo hecho con este programa: el autónomo puede haber usado otro.
        var propias = constan.Where(r => r.ProductorNif == modulo.Productor.Nif && r.IdSistema == modulo.Productor.IdSistema).OrderBy(r => r.FechaExpedicion).ThenBy(r => r.NumSerie, StringComparer.Ordinal).ToList();
        return bd.Escribir(s =>
        {
            ConfirmarPendientes(s, propias);
            var porRevisar = new List<string>();
            var nuevas = new List<FacturaHallada>();
            foreach (var r in propias)
            {
                if (s.Facturas.PorNumero(r.NumSerie, r.FechaExpedicion.Year) is not { } local)
                {
                    if (r.Desglose.Count == 0 && !r.Anulado) porRevisar.Add($"La factura {r.NumSerie} consta en Hacienda, pero sin sus importes.");
                    else nuevas.Add(Proponer(s, r));
                }
                else if (r.Anulado && local.Estado == EstadoFactura.Emitida && !Anular(s, local))
                {
                    porRevisar.Add($"La factura {r.NumSerie} consta anulada en Hacienda y aquí tiene cobros. Anula el cobro y después la factura.");
                }
                else if (!r.Anulado && r.ImporteTotal is { } total && total != local.TotalFactura)
                {
                    porRevisar.Add($"La factura {r.NumSerie} tiene aquí un total de {Formato.Euros(local.TotalFactura)} y en Hacienda de {Formato.Euros(total)}. Consúltalo con tu asesor.");
                }
            }

            return new Hallazgos(nuevas, porRevisar);
        });
    }

    /// <summary>Incorpora las facturas halladas con lo que la AEAT sabe de ellas, y su PDF si sigue en la carpeta.</summary>
    public void Incorporar(IReadOnlyList<FacturaHallada> halladas) => bd.Escribir(s =>
    {
        foreach (var h in halladas.OrderBy(h => h.Registro.FechaExpedicion).ThenBy(h => h.Registro.NumSerie, StringComparer.Ordinal))
        {
            if (s.Facturas.PorNumero(h.Registro.NumSerie, h.Registro.FechaExpedicion.Year) is not null) continue; // Repetir el paso no duplica
            Incorporar(s, h);
        }
    });

    /// <summary>
    /// Una factura que nunca llegó a la AEAT, porque el ordenador se rompió antes de enviarla. Solo la tiene el cliente. Entra con su número y su
    /// fecha, y se comunica ahora.
    /// </summary>
    public long Escribir(Factura factura, long serieId, int numero, DateOnly fecha, byte[]? pdfOriginal) => bd.Escribir(s =>
    {
        ArgumentNullException.ThrowIfNull(factura);
        if (s.Preferencias().ConciliacionDesde is null) throw new ReglaNegocioException("Esto solo se puede hacer después de restaurar una copia.");
        var serie = s.Series.Obtener(serieId) ?? throw new ReglaNegocioException("Esa numeración ya no existe.");
        var ultima = Ultima(s, serie);
        if (numero != ultima.UltimoNumero + 1) throw new ReglaNegocioException($"La siguiente que falta es la {serie.Numerar(ultima.UltimoNumero + 1)}.");
        if (fecha > reloj.Hoy || fecha.Year != serie.Ejercicio || fecha < ultima.Fecha) throw new ReglaNegocioException("Revisa la fecha: no encaja con la numeración.");
        var emisor = s.Emisores.Vigente()!;
        var calculada = Aplicacion.Facturas.ServicioFacturas.Calcular(factura, s.Catalogos.Tratamientos());
        if (calculada.Cliente is null || calculada.Impuestos.Count == 0 || calculada.Lineas.Any(l => string.IsNullOrWhiteSpace(l.Descripcion))) throw new ReglaNegocioException("Faltan el cliente o los conceptos de la factura.");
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
        s.Registros.Insertar(modulo.GenerarAlta(s, f, emisor));
        s.Auditoria.Anotar("FACTURA_RECUPERADA", "factura", f.Id, new { f.NumSerie, Desde = "papel" });
        return f.Id;
    });

    /// <summary>La última factura que consta de cada serie que pudo usarse desde la copia. Se enseña para preguntar: «¿hiciste alguna después?».</summary>
    public IReadOnlyList<UltimaDeSerie> Ultimas() => bd.Leer(s =>
    {
        var desde = s.Preferencias().ConciliacionDesde ?? reloj.Hoy;
        return s.Series.Listar().Where(x => x.Uso != UsoSerie.Presupuesto && x.Ejercicio >= desde.Year && x.Ejercicio <= reloj.Hoy.Year).OrderBy(x => x.Ejercicio).ThenBy(x => x.Uso).Select(x => Ultima(s, x)).ToList();
    });

    /// <summary>El usuario confirma cuál fue la última de cada serie. Si falta alguna por escribir, no termina.</summary>
    public void Terminar(IReadOnlyDictionary<long, int> ultimosNumeros) => bd.Escribir(s =>
    {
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
        s.Auditoria.Anotar("RESTAURACION_COMPROBADA");
    });

    private static UltimaDeSerie Ultima(ISesion s, Serie serie)
    {
        var ultima = s.Facturas.Listar(new FiltroFacturas { Anio = serie.Ejercicio, Limite = int.MaxValue }, DateOnly.MaxValue)
            .Select(f => (f.NumSerie, f.Fecha, Numero: Numero(serie, f.NumSerie!))).Where(f => f.Numero > 0).OrderByDescending(f => f.Numero).FirstOrDefault();
        return new UltimaDeSerie(serie.Id, serie.Codigo, serie.Uso, Math.Max(ultima.Numero, serie.PrimerNumero - 1), ultima.NumSerie, ultima.Fecha);
    }

    private static int Numero(Serie serie, string numSerie) =>
        numSerie.StartsWith(serie.Codigo + "-", StringComparison.Ordinal) && int.TryParse(numSerie[(serie.Codigo.Length + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0;

    /// <summary>Registros que en la copia constaban sin enviar, pero que quizá sí salieron: se compara la huella antes de repetirlos.</summary>
    private void ConfirmarPendientes(ISesion s, List<RegistroAeat> constan)
    {
        var confirmados = new List<ResultadoLinea>();
        foreach (var r in s.Registros.TodosLosPendientes())
        {
            var f = s.Facturas.Obtener(r.FacturaId)!;
            if (constan.FirstOrDefault(c => c.NumSerie == f.NumSerie && c.FechaExpedicion == f.FechaExpedicion) is { } c)
                confirmados.Add(c.Estado == "AceptadoConErrores" ? new ResultadoLinea(r.Id, ResultadoRegistro.AceptadoConErrores, c.CodigoError, c.DescripcionError) : new ResultadoLinea(r.Id, ResultadoRegistro.Correcto, null, null));
        }

        if (confirmados.Count == 0) return;
        var envio = new EnvioAeat { Entorno = modulo.Entorno == EntornoAeat.Produccion ? "PRODUCCION" : "PRUEBAS", Estado = EstadoEnvio.Respondido, IniciadoEn = reloj.Ahora, TerminadoEn = reloj.Ahora, EsperaSegundos = 0, Error = "Comprobado con una consulta tras restaurar" };
        s.Registros.TerminarEnvio(envio with { Id = s.Registros.IniciarEnvio(envio, [.. confirmados.Select(c => c.RegistroId)]) }, confirmados);
    }

    private static FacturaHallada Proponer(ISesion s, RegistroAeat r)
    {
        var cliente = r.ClienteIdNumero is null ? null : s.Clientes.OtroConNumero(r.ClienteIdNumero, 0);
        var porcentaje = s.Preferencias().PerfilFiscal.PorcentajeRetencion(r.FechaExpedicion.Year);
        return new FacturaHallada(r, cliente?.LlevaRetencion == true && porcentaje > 0, porcentaje);
    }

    /// <summary>Se anuló después de la copia: aquí se deja igual. La AEAT contestará que ya lo estaba.</summary>
    private bool Anular(ISesion s, FacturaResumen local)
    {
        if (s.Cobros.DeFactura(local.Id).Any(c => !c.Anulado)) return false;
        var f = s.Facturas.Obtener(local.Id)!;
        s.Registros.Insertar(modulo.GenerarAnulacion(s, f, s.Emisores.Version(f.EmisorVersionId!.Value)!));
        s.Facturas.Anular(local.Id, "Anulada después de la copia restaurada", reloj.Ahora);
        return true;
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
            NotaInterna = "Recuperada de Hacienda tras restaurar una copia. Faltan sus conceptos: Hacienda no los guarda.",
            // La AEAT no conoce las líneas. Una por tipo de IVA permite verla, sumarla y corregirla.
            Lineas = [.. r.Desglose.Select(d => tratamientos.FirstOrDefault(x => (x.Calificacion, x.Exencion, x.Tipo, x.Recargo) == (d.Calificacion, d.Exencion, d.Tipo, d.PorcentajeRecargo)) is { } x
                ? new LineaDocumento { Descripcion = texto, Cantidad = 1, Precio = d.Base, Importe = d.Base, TratamientoId = x.Id, LlevaRetencion = h.LlevaRetencion } : new LineaDocumento { Clase = ClaseLinea.Texto, Descripcion = texto })],
        }, carpeta.Buscar(r.FechaExpedicion.Year, r.NumSerie));
        if (r.Anulado) s.Facturas.Anular(f.Id, "Constaba anulada en Hacienda", reloj.Ahora);
        s.Auditoria.Anotar("FACTURA_RECUPERADA", "factura", f.Id, new { r.NumSerie, Desde = "Hacienda" });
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
        if (corte <= 0 || !int.TryParse(r.NumSerie[(corte + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out _)) return null;
        var codigo = r.NumSerie[..corte];
        var anio = "-" + r.FechaExpedicion.Year.ToString(CultureInfo.InvariantCulture);
        var nueva = new Serie
        {
            Uso = tipo is TipoFactura.R1 or TipoFactura.R2 or TipoFactura.R3 or TipoFactura.R4 or TipoFactura.R5 ? UsoSerie.Rectificativa : UsoSerie.Factura, Codigo = codigo, Ejercicio = r.FechaExpedicion.Year,
            Prefijo = codigo.EndsWith(anio, StringComparison.Ordinal) ? codigo[..^anio.Length] : codigo, Digitos = Math.Clamp(r.NumSerie.Length - corte - 1, 1, 9),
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

using System.Security.Cryptography;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Cobros;
using FactuDesk.Dominio.Correcciones;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Impuestos;
using FactuDesk.Dominio.Presupuestos;
using FactuDesk.Dominio.Series;
using FactuDesk.Dominio.Texto;
using FactuDesk.Dominio.Tiempo;

namespace FactuDesk.Aplicacion.Facturas;

public sealed record FacturaEmitida(long Id, string NumSerie, DateOnly Fecha, string ClienteNombre, decimal TotalPagar, long DocumentoId, string NombreArchivo);

/// <summary>De un borrador a una factura emitida. Aquí no hay ventanas: lo que haga falta preguntar se devuelve.</summary>
public sealed class ServicioFacturas(IBaseDatos bd, IReloj reloj, IModuloFiscal fiscal, IGeneradorPdf pdf, EdicionPrograma edicion)
{
    private const int MaximoAdjunto = 20_000_000;

    // ── Consultas ───────────────────────────────────────────────────────────

    public Factura? Obtener(long id) => bd.Leer(s => Cargar(s, id));

    public FacturaResumen? Resumen(long id) => bd.Leer(s => s.Facturas.Resumen(id));

    public IReadOnlyList<FacturaResumen> Listar(FiltroFacturas filtro) => bd.Leer(s => s.Facturas.Listar(filtro, reloj.Hoy));

    public RecuentoFacturas Contar(FiltroFacturas filtro) => bd.Leer(s => s.Facturas.Contar(filtro, reloj.Hoy));

    public IReadOnlyList<int> Ejercicios() => bd.Leer(s => s.Facturas.Ejercicios());

    public byte[]? PdfOriginal(long facturaId) => bd.Leer(s => s.Documentos.OriginalDeFactura(facturaId)?.Contenido);

    public DocumentoGuardado? DocumentoOriginal(long facturaId) => bd.Leer(s => s.Documentos.OriginalDeFactura(facturaId));

    // ── Borradores ──────────────────────────────────────────────────────────

    /// <summary>Factura en blanco para un cliente, con su retención, forma de pago y vencimiento ya puestos. Aún no se guarda.</summary>
    public Factura NuevaPara(long clienteId) => bd.Leer(s => ConCliente(s, new Factura { Uid = Guid.NewGuid() }, clienteId, porDefecto: true));

    /// <summary>Cambia el cliente de un borrador y vuelve a proponer lo que depende de él. Las líneas se conservan.</summary>
    public Factura CambiarCliente(Factura borrador, long clienteId) => bd.Leer(s => Calcular(ConCliente(s, borrador, clienteId, porDefecto: true), s.Catalogos.Tratamientos()));

    /// <summary>Recalcula los importes con lo que hay escrito. No toca la base de datos: se llama a cada tecla.</summary>
    public static Factura Calcular(Factura borrador, IReadOnlyList<TratamientoFiscal> tratamientos)
    {
        ArgumentNullException.ThrowIfNull(borrador);
        return Aplicar(borrador, CalculadoraDocumento.Calcular(borrador.Lineas, Buscador(tratamientos), borrador.PorcentajeRetencion));
    }

    public Factura Guardar(Factura borrador)
    {
        ArgumentNullException.ThrowIfNull(borrador);
        if (!borrador.EsBorrador) throw new ReglaNegocioException("Esta factura ya está emitida: no se puede modificar.");
        return bd.Escribir(s => GuardarEn(s, borrador));
    }

    public void Descartar(long id) => CambiarEstado(id, EstadoFactura.Borrador, EstadoFactura.Descartada, "BORRADOR_DESCARTADO");

    public void RecuperarDescartada(long id) => CambiarEstado(id, EstadoFactura.Descartada, EstadoFactura.Borrador, "BORRADOR_RECUPERADO");

    /// <summary>«Hacer otra igual»: mismo cliente y mismas líneas, con el IVA que esté vigente hoy.</summary>
    public Factura Duplicar(long id) => bd.Leer(s =>
    {
        var original = Cargar(s, id) ?? throw new ReglaNegocioException("Esa factura ya no existe.");
        if (original.EsRectificativa) throw new ReglaNegocioException("Una rectificativa no se copia: corrige la factura que corresponda.");
        var copia = new Factura
        {
            Uid = Guid.NewGuid(), CopiadaDeId = id, ClienteId = original.ClienteId, Lineas = original.Lineas, Observaciones = original.Observaciones, FormaPagoId = original.FormaPagoId,
            PorcentajeRetencion = original.PorcentajeRetencion, SerieId = original.SerieId is { } serie && s.Series.Obtener(serie) is { Activa: true, Predeterminada: false } ? serie : null,
        };
        if (copia.ClienteId is { } c) copia = ConCliente(s, copia, c, porDefecto: true);
        return Calcular(copia with { FormaPagoId = original.FormaPagoId ?? copia.FormaPagoId }, s.Catalogos.Tratamientos());
    });

    public void CambiarNota(long id, string? nota) => bd.Escribir(s => s.Facturas.CambiarNotaInterna(id, string.IsNullOrWhiteSpace(nota) ? null : nota.Trim(), reloj.Ahora));

    // ── Revisar y emitir ────────────────────────────────────────────────────

    /// <summary>Todo lo que hay que mirar antes de emitir. Si alguno impide, no se puede.</summary>
    public IReadOnlyList<AvisoEmision> Revisar(Factura borrador) => bd.Leer(s =>
    {
        var avisos = new List<AvisoEmision>();
        if (PorQueNoSePuedeEmitir(s) is { } motivo) avisos.Add(new(NivelAviso.Impide, "Programa", motivo));
        avisos.AddRange(fiscal.Avisos(s));
        avisos.AddRange(RevisarEn(s, borrador.ClienteId is { } c ? ConCliente(s, borrador, c, porDefecto: false) : borrador));
        if (avisos.All(a => a.Nivel != NivelAviso.Impide))
        {
            avisos.Insert(0, new(NivelAviso.Correcto, "Lineas", "Los importes cuadran"));
            avisos.Insert(0, new(NivelAviso.Correcto, "ClienteNif", "El NIF del cliente es correcto"));
        }

        return avisos;
    });

    /// <summary>El PDF como quedará, marcado como borrador y sin número ni QR.</summary>
    public byte[] VistaPrevia(Factura borrador)
    {
        var documento = bd.Leer(s =>
        {
            var emisor = s.Emisores.Vigente() ?? throw new ReglaNegocioException("Rellena antes tus datos en Configuración.");
            var f = Completar(s, Calcular(borrador.ClienteId is { } c ? ConCliente(s, borrador, c, porDefecto: false) : borrador, s.Catalogos.Tratamientos()), emisor);
            return ComponedorDocumento.DeFactura(s, f, emisor, reloj.Hoy, urlQr: null, "BORRADOR", edicion.EsDePruebas);
        });
        return pdf.Generar(documento);
    }

    /// <summary>
    /// Emite el borrador: número, registro para la AEAT, PDF y factura congelada, en una sola transacción. O todo, o nada.
    /// </summary>
    /// <param name="revisionVista">La revisión que el usuario ha visto en la vista previa. Si ha cambiado después, no se emite a ciegas.</param>
    public FacturaEmitida Emitir(long id, int revisionVista) => bd.Escribir(s =>
    {
        if (PorQueNoSePuedeEmitir(s) is { } motivo) throw new ReglaNegocioException(motivo);
        var borrador = Cargar(s, id) ?? throw new ReglaNegocioException("Ese borrador ya no existe.");
        if (borrador.Estado != EstadoFactura.Borrador) throw new ReglaNegocioException("Esta factura ya está emitida.");
        if (borrador.Revision != revisionVista) throw new ReglaNegocioException("La factura ha cambiado desde que la viste. Revísala otra vez antes de emitirla.");
        if (RevisarEn(s, borrador).Where(a => a.Nivel == NivelAviso.Impide).ToList() is { Count: > 0 } impiden)
            throw new ReglaNegocioException([.. impiden.Select(a => new ErrorDato(a.Campo, a.Texto))]);

        var emisor = s.Emisores.Vigente()!;
        var hoy = reloj.Hoy;
        var serie = SerieParaEmitir(s, borrador, hoy.Year);
        if (s.Facturas.UltimaFecha(serie.Id) is { } ultima && ultima > hoy)
            throw new ReglaNegocioException($"La última factura de esta numeración es del {Formato.Fecha(ultima)}, y hoy es {Formato.Fecha(hoy)}. Comprueba la fecha de tu ordenador.");

        var f = Completar(s, Calcular(borrador, s.Catalogos.Tratamientos()), emisor) with
        {
            SerieId = serie.Id,
            Numero = serie.SiguienteNumero,
            NumSerie = serie.Siguiente,
            FechaExpedicion = hoy,
            EmisorVersionId = emisor.Id,
            Plantilla = ComponedorDocumento.Plantilla,
            FechaOperacion = borrador.FechaOperacion == hoy ? null : borrador.FechaOperacion,
            FechaVencimiento = borrador.FechaVencimiento ?? hoy.AddDays(borrador.DiasVencimiento ?? 0),
            EmitidaEn = reloj.Ahora,
            ActualizadaEn = reloj.Ahora,
        };
        var registro = fiscal.GenerarAlta(s, f, emisor);
        var contenido = pdf.Generar(ComponedorDocumento.DeFactura(s, f, emisor, hoy, registro.UrlQr, marca: null, edicion.EsDePruebas));
        f = f with { HuellaContenido = HuellaContenido.Calcular(f) };

        s.Facturas.Emitir(f, TextoBusqueda(f));
        s.Registros.Insertar(registro);
        var nombre = NombreArchivo(f.NumSerie!, f.Cliente?.Nombre);
        var documento = s.Documentos.Insertar(new DocumentoGuardado
        {
            Clase = ClaseDocumento.Factura, FacturaId = id, NombreArchivo = nombre, Contenido = contenido, Sha256 = Convert.ToHexStringLower(SHA256.HashData(contenido)), CreadoEn = reloj.Ahora,
        });
        Compensar(s, f);
        if (f is { Tipo: TipoFactura.F1, PresupuestoId: { } p } && s.Presupuestos.Obtener(p) is { } presupuesto && presupuesto.PuedePasarA(EstadoPresupuesto.Facturado))
            s.Presupuestos.CambiarEstado(presupuesto with { Estado = EstadoPresupuesto.Facturado, ActualizadoEn = reloj.Ahora });
        foreach (var articulo in f.Lineas.Select(l => l.ArticuloId).OfType<long>().Distinct()) s.Articulos.SumarUso(articulo);
        s.Auditoria.Anotar("FACTURA_EMITIDA", "factura", id, new { f.NumSerie, Total = f.TotalFactura });
        return new FacturaEmitida(id, f.NumSerie!, hoy, f.Cliente?.Nombre ?? "", f.TotalPagar, documento, nombre);
    });

    /// <summary>
    /// A una factura recuperada de Hacienda le falta su PDF: Hacienda no lo tiene. Si el cliente lo pasa, se guarda como original. Una vez, y sin
    /// poder cambiarlo después.
    /// </summary>
    public void AdjuntarPdf(long id, byte[] contenido) => bd.Escribir(s =>
    {
        ArgumentNullException.ThrowIfNull(contenido);
        var f = s.Facturas.Obtener(id) ?? throw new ReglaNegocioException("Esa factura ya no existe.");
        if (f.Procedencia == Procedencia.Propia || s.Documentos.OriginalDeFactura(id) is not null) throw new ReglaNegocioException("Esta factura ya tiene su PDF, y no se cambia.");
        GuardarPdfAjeno(s, f, contenido);
        s.Auditoria.Anotar("PDF_ADJUNTADO", "factura", id, new { f.NumSerie });
    });

    private void GuardarPdfAjeno(ISesion s, Factura f, byte[] contenido)
    {
        if (contenido.Length is 0 or > MaximoAdjunto || !contenido.AsSpan().StartsWith("%PDF-"u8)) throw new ReglaNegocioException("Ese archivo no es un PDF, o es demasiado grande.");
        s.Documentos.Insertar(new DocumentoGuardado { Clase = ClaseDocumento.Factura, FacturaId = f.Id, NombreArchivo = NombreArchivo(f.NumSerie!, f.Cliente?.Nombre), Contenido = contenido, Sha256 = Convert.ToHexStringLower(SHA256.HashData(contenido)), CreadoEn = reloj.Ahora });
    }

    /// <summary>
    /// Trae una factura hecha con otro programa, que es la única forma de corregirla desde este. No se comunica a Hacienda ni gasta números: ya se
    /// emitió en su día. Por eso solo se admite si es de antes de empezar a facturar aquí.
    /// </summary>
    /// <param name="cobrada">Ya se cobró entera. De eso depende que, al corregirla, haya que devolver dinero o se descuente de lo que falta.</param>
    public Factura TraerDeOtroPrograma(Factura factura, string numero, DateOnly fecha, byte[]? pdfOriginal, bool cobrada) => bd.Escribir(s =>
    {
        ArgumentNullException.ThrowIfNull(factura);
        numero = (numero ?? "").Trim();
        if (numero.Length is 0 or > 60 || numero.Any(c => c is < ' ' or > '~' or '"' or '\'' or '<' or '>' or '=')) throw new ReglaNegocioException("Escribe el número tal como aparece en la factura, sin tildes ni comillas.");
        if (fecha > reloj.Hoy) throw new ReglaNegocioException("La fecha de la factura no puede ser posterior a hoy.");
        if (s.Registros.PrimerDia() is { } primero && fecha > primero) throw new ReglaNegocioException($"Con este programa facturas desde el {Formato.Fecha(primero)}, y esa factura es posterior. Si es tuya, tiene que estar en la lista.");
        if (s.Facturas.PorNumero(numero, fecha.Year) is not null) throw new ReglaNegocioException($"Ya tienes una factura con el número {numero} en {fecha.Year}.");
        var tratamientos = s.Catalogos.Tratamientos();
        var f = Calcular(ConCliente(s, factura, factura.ClienteId ?? throw new ReglaNegocioException("Elige el cliente."), porDefecto: false), tratamientos);
        var problemas = ReglasEmision.Revisar(f with { FechaOperacion = null }, CalculadoraDocumento.Calcular(f.Lineas, Buscador(tratamientos), f.PorcentajeRetencion), Buscador(tratamientos), fecha);
        if (problemas.FirstOrDefault(p => p.Nivel == NivelAviso.Impide) is { } falta) throw new ReglaNegocioException(falta.Texto);
        f = f with
        {
            Id = 0,
            Uid = Guid.NewGuid(),
            Procedencia = Procedencia.Importada,
            SerieId = null,
            Numero = null,
            NumSerie = numero,
            FechaExpedicion = fecha,
            FechaOperacion = null,
            FechaVencimiento = fecha,
            EmisorVersionId = (s.Emisores.Vigente() ?? throw new ReglaNegocioException("Rellena antes tus datos en Configuración.")).Id,
            DescripcionOperacion = Normalizador.UnaLinea(string.Join("; ", f.Lineas.Where(l => l.Clase == ClaseLinea.Concepto).Select(l => l.Descripcion)), 500),
            CreadaEn = reloj.Ahora,
            ActualizadaEn = reloj.Ahora,
            EmitidaEn = reloj.Ahora,
        };
        var texto = Normalizador.ParaBuscar($"{f.NumSerie} {f.Cliente?.Nombre} {f.Cliente?.IdNumero} {f.DescripcionOperacion}");
        f = f with { Id = s.Facturas.InsertarBorrador(f with { Impuestos = [] }, texto) };
        s.Facturas.Emitir(f, texto);
        if (pdfOriginal is not null) GuardarPdfAjeno(s, f, pdfOriginal);
        if (cobrada && f.TotalPagar > 0) s.Cobros.Insertar(new Cobro { Uid = Guid.NewGuid(), FacturaId = f.Id, Clase = ClaseCobro.Cobro, Fecha = fecha, Importe = f.TotalPagar, FormaPagoId = f.FormaPagoId, Nota = "Cobrada antes de usar este programa", CreadoEn = reloj.Ahora });
        s.Auditoria.Anotar("FACTURA_DE_OTRO_PROGRAMA", "factura", f.Id, new { f.NumSerie });
        return f;
    });

    /// <summary>Otro ejemplar con la palabra «Duplicado» (ROF, art. 14), por si el cliente ha perdido el suyo.</summary>
    public DocumentoGuardado Duplicado(long id) => bd.Escribir(s =>
    {
        var f = Cargar(s, id);
        if (f is not { Estado: EstadoFactura.Emitida, Procedencia: Procedencia.Propia }) throw new ReglaNegocioException("Solo se hacen duplicados de facturas emitidas con este programa.");
        var emisor = s.Emisores.Version(f.EmisorVersionId!.Value)!;
        var qr = s.Registros.DeFactura(id).Where(r => r.Clase == ClaseRegistro.Alta).Select(r => s.Registros.Obtener(r.RegistroId)?.UrlQr).FirstOrDefault(u => u is not null);
        var contenido = pdf.Generar(ComponedorDocumento.DeFactura(s, f, emisor, f.FechaExpedicion!.Value, qr, "DUPLICADO", edicion.EsDePruebas));
        var d = new DocumentoGuardado
        {
            Clase = ClaseDocumento.Duplicado, FacturaId = id, NombreArchivo = NombreArchivo(f.NumSerie! + " duplicado", f.Cliente?.Nombre), Contenido = contenido,
            Sha256 = Convert.ToHexStringLower(SHA256.HashData(contenido)), CreadoEn = reloj.Ahora,
        };
        s.Auditoria.Anotar("DUPLICADO_GENERADO", "factura", id);
        return d with { Id = s.Documentos.Insertar(d) };
    });

    // ── Piezas compartidas con correcciones y presupuestos ──────────────────

    internal static Factura GuardarEn(ISesion s, Factura borrador, IReloj reloj)
    {
        var f = Calcular(borrador, s.Catalogos.Tratamientos()) with { Cliente = null, Impuestos = [], ActualizadaEn = reloj.Ahora };
        var texto = TextoBusqueda(f with { Cliente = f.ClienteId is { } c && s.Clientes.Obtener(c) is { } cliente ? DatosCliente.De(cliente) : null });
        if (f.Id == 0)
        {
            f = f with { CreadaEn = reloj.Ahora, Uid = f.Uid == Guid.Empty ? Guid.NewGuid() : f.Uid };
            return Cargar(s, s.Facturas.InsertarBorrador(f, texto))!;
        }

        if (!s.Facturas.ActualizarBorrador(f, texto)) throw new ReglaNegocioException("Este borrador se ha cambiado en otra ventana. Ciérralo y vuelve a abrirlo.");
        return Cargar(s, f.Id)!;
    }

    internal static Factura? Cargar(ISesion s, long id) => s.Facturas.Obtener(id) is { } f
        ? f.Estado is EstadoFactura.Borrador or EstadoFactura.Descartada && f.ClienteId is { } c && s.Clientes.Obtener(c) is { } cliente ? f with { Cliente = DatosCliente.De(cliente) } : f
        : null;

    internal static Factura Aplicar(Factura f, ResultadoCalculo r) => f with
    {
        Lineas = r.Lineas,
        Base = r.Base,
        Cuota = r.Cuota,
        Recargo = r.Recargo,
        TotalFactura = r.TotalFactura,
        BaseRetencion = r.BaseRetencion,
        Retencion = r.Retencion,
        Suplidos = r.Suplidos,
        TotalPagar = r.TotalPagar,
        Impuestos = [.. r.Grupos.Select(ComponedorDocumento.Desglosar)],
    };

    internal static Func<long, TratamientoFiscal> Buscador(IReadOnlyList<TratamientoFiscal> tratamientos)
    {
        var porId = tratamientos.ToDictionary(t => t.Id);
        return id => porId.TryGetValue(id, out var t) ? t : throw new ReglaNegocioException("Una línea usa un IVA que ya no existe. Elige otro.");
    }

    internal static string TextoBusqueda(Factura f) => Normalizador.ParaBuscar(string.Join(' ',
        new[] { f.NumSerie, f.Cliente?.Nombre, f.Cliente?.IdNumero }.Concat(f.Lineas.Select(l => l.Descripcion)).Where(t => !string.IsNullOrWhiteSpace(t))));

    /// <summary>«F-2027-0001 Estudio Norte SL.pdf», sin los caracteres que Windows no admite.</summary>
    internal static string NombreArchivo(string numero, string? cliente)
    {
        var texto = string.IsNullOrWhiteSpace(cliente) ? numero : $"{numero} {cliente}";
        var limpio = string.Concat(texto.Select(c => c is '/' or '\\' ? '-' : c < ' ' || "<>:\"|?*".Contains(c, StringComparison.Ordinal) ? ' ' : c));
        limpio = string.Join(' ', limpio.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return (limpio.Length > 90 ? limpio[..90] : limpio).TrimEnd('.', ' ') + ".pdf";
    }

    private Factura GuardarEn(ISesion s, Factura borrador) => GuardarEn(s, borrador, reloj);

    private string? PorQueNoSePuedeEmitir(ISesion s)
    {
        if (s.Emisores.Vigente() is null) return "Rellena antes tus datos en Configuración.";
        if (s.Preferencias().PerfilFiscal.RegimenIva == RegimenIva.NoCubierto) return "Estás en un régimen especial de IVA que este programa no cubre. Puedes hacer borradores, pero no emitir.";
        if (s.Preferencias().ConciliacionDesde is { } desde) return $"Has restaurado una copia del {Formato.Fecha(desde)}. Antes de emitir hay que comprobar qué facturas hiciste después.";
        return fiscal.PorQueNoSePuedeEmitir(s);
    }

    private List<AvisoEmision> RevisarEn(ISesion s, Factura f)
    {
        var tratamientos = s.Catalogos.Tratamientos();
        var calculo = CalculadoraDocumento.Calcular(f.Lineas, Buscador(tratamientos), f.PorcentajeRetencion);
        var avisos = ReglasEmision.Revisar(f, calculo, Buscador(tratamientos), reloj.Hoy).ToList();
        if (f.EsRectificativa) RevisarRectificativa(s, f, calculo, avisos);
        if (f.FechaVencimiento is { } v && v < reloj.Hoy) avisos.Add(new(NivelAviso.Impide, "Vencimiento", "La fecha de vencimiento ya ha pasado. Pon otra."));
        if (f.ClienteId is { } c && s.Clientes.Obtener(c) is { Estado: EstadoCliente.Bloqueado }) avisos.Add(new(NivelAviso.Impide, "Cliente", "Este cliente pidió que se borraran sus datos y está bloqueado."));
        return avisos;
    }

    private static void RevisarRectificativa(ISesion s, Factura f, ResultadoCalculo calculo, List<AvisoEmision> avisos)
    {
        if (string.IsNullOrWhiteSpace(f.MotivoRectificacion)) avisos.Add(new(NivelAviso.Impide, "Motivo", "Explica en pocas palabras por qué se corrige. La ley obliga a ponerlo en la factura."));
        var originales = f.Relaciones.Where(r => r.Clase == ClaseRelacion.Rectifica).Select(r => s.Facturas.Obtener(r.RelacionadaId)).OfType<Factura>().ToList();
        if (originales.Count == 0) avisos.Add(new(NivelAviso.Impide, "Original", "Falta la factura que se corrige."));
        if (originales.Any(o => o.Estado != EstadoFactura.Emitida)) avisos.Add(new(NivelAviso.Impide, "Original", "La factura que se corrige ya no está vigente."));
        if (originales.Any(o => s.Facturas.QueCorrigen(o.Id).Any(r => r.Id != f.Id && s.Facturas.Obtener(r.Id)!.Rectificacion == ModoRectificacion.Sustitucion)))
            avisos.Add(new(NivelAviso.Impide, "Original", "Esta factura ya se sustituyó por otra. Corrige la nueva."));

        var cuotaAntes = f.Rectificacion == ModoRectificacion.Sustitucion ? (f.CuotaRectificada ?? 0) + (f.RecargoRectificado ?? 0) : 0;
        if (f.Cliente is { } c && DecisorCorreccion.SubeElIvaAQuienNoSeLePuedeSubir(c.Tipo, cuotaAntes, calculo.Cuota + calculo.Recargo))
            avisos.Add(new(NivelAviso.Impide, "Lineas", "A quien no es empresa ni profesional no se le puede cobrar después más IVA (Ley 37/1992, art. 89). Ese IVA lo asumes tú: habla con tu asesor."));

        if (f.Rectificacion != ModoRectificacion.Diferencias) return;
        if (calculo.TotalFactura == 0) avisos.Add(new(NivelAviso.Impide, "Lineas", "La corrección es de 0,00 €. Indica qué se devuelve o se descuenta."));
        foreach (var o in originales)
        {
            var yaAbonado = s.Facturas.QueCorrigen(o.Id).Where(r => r.Id != f.Id).Sum(r => r.TotalFactura);
            if (o.TotalFactura > 0 && o.TotalFactura + yaAbonado + calculo.TotalFactura < 0)
                avisos.Add(new(NivelAviso.Impide, "Lineas", $"Se descuenta más de lo facturado: de la {o.NumSerie} quedan {Formato.Euros(o.TotalFactura + yaAbonado)}."));
        }
    }

    /// <summary>Lo que se imprime y se fija: forma de pago, IBAN y descripción para la AEAT.</summary>
    private static Factura Completar(ISesion s, Factura f, DatosEmisor emisor)
    {
        var forma = s.Catalogos.FormasPago().FirstOrDefault(p => p.Id == f.FormaPagoId);
        var descripcion = Normalizador.UnaLinea(string.Join("; ", f.Lineas.Where(l => l.Clase == ClaseLinea.Concepto).Select(l => l.Descripcion)), 500);
        // En módulos la factura es igual; solo cambia la clave de régimen que se comunica (lista L8A de la AEAT).
        var enModulos = s.Preferencias().PerfilFiscal.RegimenIva == RegimenIva.Simplificado;
        return f with
        {
            Impuestos = enModulos ? [.. f.Impuestos.Select(i => i is { ClaveRegimen: "01", Calificacion: "S1" or "S2" } ? i with { ClaveRegimen = "20" } : i)] : f.Impuestos,
            FormaPagoTexto = forma?.TextoFactura,
            IbanTexto = forma is { MuestraIban: true } ? emisor.Iban : null,
            DescripcionOperacion = descripcion.Length == 0 ? null : descripcion,
        };
    }

    private Factura ConCliente(ISesion s, Factura f, long clienteId, bool porDefecto)
    {
        var c = s.Clientes.Obtener(clienteId) ?? throw new ReglaNegocioException("Ese cliente ya no existe.");
        f = f with { ClienteId = c.Id, Cliente = DatosCliente.De(c) };
        if (!porDefecto) return f;
        var preferencias = s.Preferencias();
        var formaId = c.FormaPagoId ?? preferencias.FormaPagoHabitual;
        var forma = s.Catalogos.FormasPago().FirstOrDefault(p => p.Id == formaId);
        return f with
        {
            PorcentajeRetencion = c.LlevaRetencion ? preferencias.PerfilFiscal.PorcentajeRetencion(reloj.Hoy.Year) : 0,
            FormaPagoId = forma?.Id,
            // A un particular se le cobra al momento, salvo que su ficha diga otra cosa.
            DiasVencimiento = c.DiasVencimiento ?? (c.Tipo == TipoCliente.Particular ? 0 : forma?.DiasVencimiento ?? 30),
            FechaVencimiento = null,
        };
    }

    private static Serie SerieParaEmitir(ISesion s, Factura f, int anio)
    {
        var uso = f.EsRectificativa ? UsoSerie.Rectificativa : UsoSerie.Factura;
        if (f.SerieId is not { } id || s.Series.Obtener(id) is not { } elegida || elegida.Uso != uso) return ServicioConfiguracion.SerieDelAnio(s, uso, anio);
        if (elegida.Ejercicio == anio && elegida.Activa) return elegida;

        // Un borrador de diciembre que se emite en enero sigue en la misma serie, pero la del año nuevo.
        if (s.Series.Listar().FirstOrDefault(x => x.Uso == uso && x.Ejercicio == anio && x.Prefijo == elegida.Prefijo && x.Activa) is { } delAnio) return delAnio;
        if (elegida.Predeterminada || !elegida.Activa) return ServicioConfiguracion.SerieDelAnio(s, uso, anio);
        var nueva = elegida with { Id = 0, Ejercicio = anio, Codigo = Serie.ComponerCodigo(elegida.Prefijo, anio), PrimerNumero = 1, SiguienteNumero = 1 };
        return nueva with { Id = s.Series.Insertar(nueva) };
    }

    /// <summary>Ajusta lo que se debe de cada factura al rectificar (docs/DATABASE_DESIGN.md §8.2).</summary>
    private void Compensar(ISesion s, Factura f)
    {
        if (!f.EsRectificativa) return;
        foreach (var r in f.Relaciones.Where(r => r.Clase == ClaseRelacion.Rectifica))
        {
            var original = s.Facturas.Obtener(r.RelacionadaId)!;
            var cobrado = s.Cobros.CobradoDe(original.Id);
            var pendiente = original.TotalPagar - cobrado;
            var c = f.Rectificacion == ModoRectificacion.Sustitucion ? Compensaciones.PorSustitucion(pendiente, cobrado) : Compensaciones.PorDiferencias(f.TotalPagar, pendiente);
            Anotar(original.Id, f.Id, c.EnLaOriginal);
            Anotar(f.Id, original.Id, c.EnLaNueva);
        }

        void Anotar(long factura, long origen, decimal importe)
        {
            if (importe != 0)
                s.Cobros.Insertar(new Cobro { Uid = Guid.NewGuid(), FacturaId = factura, Clase = ClaseCobro.Compensacion, Fecha = reloj.Hoy, Importe = importe, FacturaOrigenId = origen, CreadoEn = reloj.Ahora });
        }
    }

    private void CambiarEstado(long id, EstadoFactura de, EstadoFactura a, string evento) => bd.Escribir(s =>
    {
        var f = s.Facturas.Obtener(id) ?? throw new ReglaNegocioException("Ese borrador ya no existe.");
        if (f.Estado != de) throw new ReglaNegocioException("Solo se puede hacer con un borrador.");
        s.Facturas.CambiarEstadoBorrador(id, a, reloj.Ahora);
        s.Auditoria.Anotar(evento, "factura", id);
    });
}

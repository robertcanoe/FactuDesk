using System.Security.Cryptography;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Documentos;
using FactuDesk.Aplicacion.Facturas;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Impuestos;
using FactuDesk.Dominio.Presupuestos;
using FactuDesk.Dominio.Series;
using FactuDesk.Dominio.Tiempo;

namespace FactuDesk.Aplicacion.Presupuestos;

/// <param name="Avisos">Lo que ha cambiado desde que se hizo el presupuesto.</param>
public sealed record FacturaDePresupuesto(Factura Factura, IReadOnlyList<string> Avisos);

public sealed class ServicioPresupuestos(IBaseDatos bd, IReloj reloj, IGeneradorPdf pdf, EdicionPrograma edicion)
{
    public Presupuesto? Obtener(long id) => bd.Leer(s => s.Presupuestos.Obtener(id));

    public IReadOnlyList<PresupuestoResumen> Listar(VistaPresupuestos vista, string texto = "", long? clienteId = null, int limite = 500) =>
        bd.Leer(s => s.Presupuestos.Listar(vista, texto, clienteId, limite));

    public IReadOnlyDictionary<VistaPresupuestos, int> Contar() => bd.Leer(s => s.Presupuestos.Contar());

    public DocumentoGuardado? UltimoPdf(long id) => bd.Leer(s => s.Documentos.UltimoDePresupuesto(id));

    public Presupuesto NuevoPara(long clienteId) => bd.Leer(s =>
    {
        var c = s.Clientes.Obtener(clienteId) ?? throw new ReglaNegocioException("Ese cliente ya no existe.");
        return new Presupuesto
        {
            Uid = Guid.NewGuid(), ClienteId = c.Id, Fecha = reloj.Hoy, ValidoHasta = reloj.Hoy.AddDays(s.Preferencias().DiasValidezPresupuesto),
            PorcentajeRetencion = c.LlevaRetencion ? s.Preferencias().PerfilFiscal.PorcentajeRetencion(reloj.Hoy.Year) : 0,
        };
    });

    public Presupuesto CambiarCliente(Presupuesto p, long clienteId) => bd.Leer(s =>
    {
        var c = s.Clientes.Obtener(clienteId) ?? throw new ReglaNegocioException("Ese cliente ya no existe.");
        return p with { ClienteId = c.Id, PorcentajeRetencion = c.LlevaRetencion ? s.Preferencias().PerfilFiscal.PorcentajeRetencion(reloj.Hoy.Year) : 0 };
    });

    public static Presupuesto Calcular(Presupuesto p, IReadOnlyList<TratamientoFiscal> tratamientos)
    {
        ArgumentNullException.ThrowIfNull(p);
        return Aplicar(p, Calculo(p, tratamientos));
    }

    public Presupuesto Guardar(Presupuesto p)
    {
        ArgumentNullException.ThrowIfNull(p);
        if (!p.Editable) throw new ReglaNegocioException("Este presupuesto ya está cerrado. Vuelve a abrirlo para cambiarlo.");
        return bd.Escribir(s => GuardarEn(s, p));
    }

    /// <summary>Lo que falta para poder entregarlo.</summary>
    public IReadOnlyList<AvisoEmision> Revisar(Presupuesto p) => bd.Leer(s => Faltas(s, p));

    public byte[] VistaPrevia(Presupuesto p) => pdf.Generar(bd.Leer(s => Componer(s, p, "BORRADOR")));

    /// <summary>
    /// Le pone número la primera vez y guarda el PDF que recibe el cliente. Si se cambia y se vuelve a entregar, es una revisión nueva y la anterior se conserva.
    /// </summary>
    public DocumentoGuardado Entregar(Presupuesto presupuesto) => bd.Escribir(s =>
    {
        if (!presupuesto.Editable) throw new ReglaNegocioException("Este presupuesto ya está cerrado.");
        var faltas = Faltas(s, presupuesto).Where(a => a.Nivel == NivelAviso.Impide).ToList();
        if (faltas.Count > 0) throw new ReglaNegocioException([.. faltas.Select(a => new ErrorDato(a.Campo, a.Texto))]);
        var p = GuardarEn(s, presupuesto);
        if (p.NumSerie is null)
        {
            var serie = ServicioConfiguracion.SerieDelAnio(s, UsoSerie.Presupuesto, reloj.Hoy.Year);
            p = p with { SerieId = serie.Id, Numero = serie.SiguienteNumero, NumSerie = serie.Siguiente };
            s.Series.CambiarSiguiente(serie.Id, serie.SiguienteNumero + 1);
        }

        p = p with { Estado = EstadoPresupuesto.Entregado, RevisionDocumento = p.RevisionDocumento + 1, EmisorVersionId = s.Emisores.Vigente()!.Id, ActualizadoEn = reloj.Ahora };
        var contenido = pdf.Generar(Componer(s, p, marca: null));
        s.Presupuestos.CambiarEstado(p);
        var cliente = s.Clientes.Obtener(p.ClienteId!.Value)!;
        var d = new DocumentoGuardado
        {
            Clase = ClaseDocumento.Presupuesto, PresupuestoId = p.Id, RevisionDoc = p.RevisionDocumento, Contenido = contenido, Sha256 = Convert.ToHexStringLower(SHA256.HashData(contenido)), CreadoEn = reloj.Ahora,
            NombreArchivo = ServicioFacturas.NombreArchivo(p.RevisionDocumento > 1 ? $"{p.NumSerie} rev {p.RevisionDocumento}" : p.NumSerie!, cliente.Nombre),
        };
        s.Auditoria.Anotar("PRESUPUESTO_ENTREGADO", "presupuesto", p.Id, new { p.NumSerie, p.RevisionDocumento });
        return d with { Id = s.Documentos.Insertar(d) };
    });

    public void Aceptar(long id) => Pasar(id, EstadoPresupuesto.Aceptado, "PRESUPUESTO_ACEPTADO");

    public void Rechazar(long id) => Pasar(id, EstadoPresupuesto.Rechazado, "PRESUPUESTO_RECHAZADO");

    /// <summary>Vuelve a «entregado» para poder cambiarlo o porque el cliente se lo ha pensado mejor.</summary>
    public void Reabrir(long id) => Pasar(id, EstadoPresupuesto.Entregado, "PRESUPUESTO_REABIERTO");

    public void Descartar(long id) => Pasar(id, EstadoPresupuesto.Descartado, "PRESUPUESTO_DESCARTADO");

    /// <summary>
    /// Prepara la factura con lo presupuestado. El presupuesto pasa a «facturado» al emitirla, no antes. Si ya había una a medias, devuelve esa.
    /// </summary>
    public FacturaDePresupuesto HacerFactura(long id) => bd.Escribir(s =>
    {
        var p = s.Presupuestos.Obtener(id) ?? throw new ReglaNegocioException("Ese presupuesto ya no existe.");
        if (s.Facturas.DePresupuesto(id) is { } existente)
        {
            var f = ServicioFacturas.Cargar(s, existente)!;
            return f.EsBorrador ? new FacturaDePresupuesto(f, []) : throw new ReglaNegocioException($"Este presupuesto ya está facturado en la {f.NumSerie}.");
        }

        if (p.Estado is not (EstadoPresupuesto.Aceptado or EstadoPresupuesto.Entregado)) throw new ReglaNegocioException("Solo se factura un presupuesto entregado o aceptado.");
        if (p.Estado == EstadoPresupuesto.Entregado)
        {
            p = p with { Estado = EstadoPresupuesto.Aceptado, DecididoEn = reloj.Ahora, ActualizadoEn = reloj.Ahora };
            s.Presupuestos.CambiarEstado(p);
        }

        var avisos = new List<string>();
        var tratamientos = s.Catalogos.Tratamientos();
        var lineas = p.Lineas.Select(l => l.TratamientoId is { } t ? l with { TratamientoId = Vigente(tratamientos, t, avisos) } : l).ToList();
        var c = s.Clientes.Obtener(p.ClienteId!.Value)!;
        var preferencias = s.Preferencias();
        var forma = s.Catalogos.FormasPago().FirstOrDefault(x => x.Id == (c.FormaPagoId ?? preferencias.FormaPagoHabitual));
        var retencion = c.LlevaRetencion ? preferencias.PerfilFiscal.PorcentajeRetencion(reloj.Hoy.Year) : 0;
        if (retencion != p.PorcentajeRetencion) avisos.Add($"La retención es ahora del {Porcentaje.Texto(retencion)}; en el presupuesto era del {Porcentaje.Texto(p.PorcentajeRetencion)}.");
        var borrador = ServicioFacturas.GuardarEn(s, new Factura
        {
            Uid = Guid.NewGuid(), PresupuestoId = id, ClienteId = p.ClienteId, Lineas = lineas, Observaciones = $"Según presupuesto {p.NumSerie}.", PorcentajeRetencion = retencion, FormaPagoId = forma?.Id,
            DiasVencimiento = c.DiasVencimiento ?? (c.Tipo == TipoCliente.Particular ? 0 : forma?.DiasVencimiento ?? 30),
        }, reloj);
        s.Auditoria.Anotar("PRESUPUESTO_A_FACTURA", "presupuesto", id);
        return new FacturaDePresupuesto(borrador, [.. avisos.Distinct()]);
    });

    private void Pasar(long id, EstadoPresupuesto nuevo, string evento) => bd.Escribir(s =>
    {
        var p = s.Presupuestos.Obtener(id) ?? throw new ReglaNegocioException("Ese presupuesto ya no existe.");
        if (!p.PuedePasarA(nuevo)) throw new ReglaNegocioException("Ese cambio no es posible en la situación actual del presupuesto.");
        if (nuevo != EstadoPresupuesto.Facturado && s.Facturas.DePresupuesto(id) is not null) throw new ReglaNegocioException("Hay una factura hecha a partir de este presupuesto. Descarta antes el borrador.");
        s.Presupuestos.CambiarEstado(p with { Estado = nuevo, DecididoEn = nuevo is EstadoPresupuesto.Aceptado or EstadoPresupuesto.Rechazado ? reloj.Ahora : null, ActualizadoEn = reloj.Ahora });
        s.Auditoria.Anotar(evento, "presupuesto", id);
    });

    private Presupuesto GuardarEn(ISesion s, Presupuesto presupuesto)
    {
        var p = Calcular(presupuesto, s.Catalogos.Tratamientos()) with { ActualizadoEn = reloj.Ahora };
        if (p.Id == 0) return s.Presupuestos.Obtener(s.Presupuestos.Insertar(p with { CreadoEn = reloj.Ahora, Uid = p.Uid == Guid.Empty ? Guid.NewGuid() : p.Uid }))!;
        return s.Presupuestos.Actualizar(p) ? s.Presupuestos.Obtener(p.Id)! : throw new ReglaNegocioException("Este presupuesto se ha cambiado en otra ventana. Ciérralo y vuelve a abrirlo.");
    }

    private DocumentoImprimible Componer(ISesion s, Presupuesto p, string? marca)
    {
        var emisor = s.Emisores.Vigente() ?? throw new ReglaNegocioException("Rellena antes tus datos en Configuración.");
        return ComponedorDocumento.DePresupuesto(s, p, Calculo(p, s.Catalogos.Tratamientos()), emisor, p.ClienteId is { } c ? s.Clientes.Obtener(c) : null, marca, edicion.EsDePruebas);
    }

    private List<AvisoEmision> Faltas(ISesion s, Presupuesto p)
    {
        var avisos = new List<AvisoEmision>();
        void Impide(string campo, string texto) => avisos.Add(new(NivelAviso.Impide, campo, texto));
        if (s.Emisores.Vigente() is null) Impide("Programa", "Rellena antes tus datos en Configuración.");
        if (p.ClienteId is null) Impide("Cliente", "Elige el cliente.");
        if (p.Lineas.All(l => l.Clase != ClaseLinea.Concepto)) Impide("Lineas", "Añade al menos un concepto.");
        foreach (var (l, i) in p.Lineas.Select((l, i) => (l, i + 1)))
        {
            if (string.IsNullOrWhiteSpace(l.Descripcion)) Impide("Lineas", $"Línea {i}: falta el concepto.");
            if (l.Clase == ClaseLinea.Concepto && (l.Cantidad is null or 0 || l.Precio is null || l.TratamientoId is null)) Impide("Lineas", $"Línea {i}: falta la cantidad, el precio o el IVA.");
        }

        if (p.ValidoHasta < reloj.Hoy) Impide("Vencimiento", "La fecha de validez ya ha pasado. Pon otra.");
        return avisos;
    }

    private long Vigente(IReadOnlyList<TratamientoFiscal> tratamientos, long id, List<string> avisos)
    {
        var t = tratamientos.First(x => x.Id == id);
        if (t.VigenteEn(reloj.Hoy)) return id;
        var nuevo = tratamientos.FirstOrDefault(x => x.Codigo == t.Codigo && x.VigenteEn(reloj.Hoy));
        avisos.Add(nuevo is null ? $"«{t.Nombre}» ya no está vigente. Elige otro IVA." : $"El IVA ha cambiado: ahora es «{nuevo.Nombre}». Revisa el total.");
        return nuevo?.Id ?? id;
    }

    private static ResultadoCalculo Calculo(Presupuesto p, IReadOnlyList<TratamientoFiscal> tratamientos) =>
        CalculadoraDocumento.Calcular(p.Lineas, ServicioFacturas.Buscador(tratamientos), p.PorcentajeRetencion);

    private static Presupuesto Aplicar(Presupuesto p, ResultadoCalculo r) => p with
    {
        Lineas = r.Lineas,
        Base = r.Base,
        Cuota = r.Cuota,
        Recargo = r.Recargo,
        Total = r.TotalFactura,
        Retencion = r.Retencion,
        Suplidos = r.Suplidos,
        TotalPagar = r.TotalPagar,
    };
}

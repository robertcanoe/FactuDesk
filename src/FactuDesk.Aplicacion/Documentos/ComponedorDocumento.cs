using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Articulos;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Dominio.Identificadores;
using FactuDesk.Dominio.Impuestos;
using FactuDesk.Dominio.Presupuestos;

namespace FactuDesk.Aplicacion.Documentos;

/// <summary>Redacta lo que se imprime. Menciones obligatorias en docs/LEGAL_REQUIREMENTS.md §8.</summary>
internal static class ComponedorDocumento
{
    public const string Plantilla = "A4-2";

    public static DocumentoImprimible DeFactura(
        ISesion s, Factura f, DatosEmisor emisor, DateOnly fecha, string? urlQr, string? marca, bool sinValidez)
    {
        var textos = Lineas(s, f.Lineas);
        return new DocumentoImprimible
        {
            Clase = f.EsRectificativa ? ClaseImprimible.FacturaRectificativa : f.EsSimplificada ? ClaseImprimible.FacturaSimplificada : ClaseImprimible.Factura,
            Numero = f.NumSerie, Marca = marca, Fecha = fecha, FechaOperacion = f.FechaOperacion == fecha ? null : f.FechaOperacion,
            Vencimiento = f.FechaVencimiento ?? (f.DiasVencimiento is { } dias ? fecha.AddDays(dias) : null),
            Emisor = De(emisor), Logo = emisor.Logo, Cliente = f.Cliente is { } c ? De(c) : new Parte(), Lineas = textos,
            Impuestos = [.. f.Impuestos.Select(De)], Base = f.Base, TotalFactura = f.TotalFactura, PorcentajeRetencion = f.PorcentajeRetencion, BaseRetencion = f.BaseRetencion,
            Retencion = f.Retencion, Suplidos = f.Suplidos, TotalPagar = f.TotalPagar, Rectifica = Rectifica(f),
            Menciones = [.. f.Impuestos.Select(i => i.Mencion).OfType<string>().Distinct()], FormaPago = f.FormaPagoTexto, Iban = f.IbanTexto is { } iban ? Iban.Agrupar(iban) : null,
            Observaciones = f.Observaciones, TextoPie = emisor.TextoPie, UrlQr = urlQr, SinValidez = sinValidez,
        };
    }

    public static DocumentoImprimible DePresupuesto(ISesion s, Presupuesto p, ResultadoCalculo r, DatosEmisor emisor, Cliente? cliente, string? marca, bool sinValidez) => new()
    {
        Clase = ClaseImprimible.Presupuesto, Numero = p.NumSerie is { } n && p.RevisionDocumento > 1 ? $"{n} · revisión {p.RevisionDocumento}" : p.NumSerie, Marca = marca, Titulo = p.Titulo,
        Fecha = p.Fecha, ValidoHasta = p.ValidoHasta, Emisor = De(emisor), Logo = emisor.Logo, Cliente = cliente is null ? new Parte() : De(DatosCliente.De(cliente)), Lineas = Lineas(s, r.Lineas),
        Impuestos = [.. r.Grupos.Select(g => De(Desglosar(g)))], Base = r.Base, TotalFactura = r.TotalFactura, PorcentajeRetencion = p.PorcentajeRetencion, BaseRetencion = r.BaseRetencion,
        Retencion = r.Retencion, Suplidos = r.Suplidos, TotalPagar = r.TotalPagar, Observaciones = p.Observaciones, TextoPie = emisor.TextoPie, SinValidez = sinValidez,
    };

    public static DesgloseImpuesto Desglosar(GrupoImpuesto g) => new()
    {
        Impuesto = g.Tratamiento.Impuesto, ClaveRegimen = g.Tratamiento.ClaveRegimen, Calificacion = g.Tratamiento.Calificacion, Exencion = g.Tratamiento.Exencion, Tipo = g.Tratamiento.Tipo,
        PorcentajeRecargo = g.Tratamiento.Recargo, Base = g.Base, Cuota = g.Cuota, Recargo = g.Recargo, Mencion = g.Tratamiento.Mencion, CategoriaEn16931 = g.Tratamiento.CategoriaEn16931,
        MotivoVatex = g.Tratamiento.MotivoVatex,
    };

    private static List<LineaImprimible> Lineas(ISesion s, IReadOnlyList<LineaDocumento> lineas)
    {
        var tratamientos = s.Catalogos.Tratamientos().ToDictionary(t => t.Id);
        var unidades = s.Catalogos.Unidades().ToDictionary(u => u.Codigo, u => u.Abreviatura);
        return [.. lineas.Select(l => l.Clase switch
        {
            ClaseLinea.Texto => new LineaImprimible { Descripcion = l.Descripcion, SoloTexto = true },
            ClaseLinea.Suplido => new LineaImprimible { Descripcion = l.Descripcion, Impuesto = "Suplido", Importe = Formato.Importe(l.Importe) },
            _ => new LineaImprimible
            {
                Descripcion = l.Descripcion, Cantidad = CantidadConUnidad(l, unidades), Precio = Formato.Precio(l.Precio ?? 0), Descuento = l.Descuento == 0 ? "" : Porcentaje.Texto(l.Descuento),
                Impuesto = l.TratamientoId is { } t ? tratamientos[t].Etiqueta : "", Importe = Formato.Importe(l.Importe),
            },
        })];
    }

    private static string CantidadConUnidad(LineaDocumento l, Dictionary<string, string> unidades)
    {
        var cantidad = Formato.Cantidad(l.Cantidad ?? 0);
        return l.UnidadCodigo is null or Unidad.PorDefecto || !unidades.TryGetValue(l.UnidadCodigo, out var abreviatura) ? cantidad : cantidad + Formato.EspacioDuro + abreviatura;
    }

    private static ImpuestoImprimible De(DesgloseImpuesto i) => new(
        i.Exencion is not null ? "Exento de IVA" : i.Calificacion is "N1" or "N2" ? "No sujeto a IVA" : i.Calificacion == "S2" ? "IVA: lo declara el cliente" : "IVA " + Porcentaje.Texto(i.Tipo ?? 0),
        i.Base, i.Calificacion == "S1" ? i.Cuota : null, i.PorcentajeRecargo, i.Recargo);

    private static string? Rectifica(Factura f)
    {
        if (!f.EsRectificativa) return null;
        var originales = string.Join(", ", f.Relaciones.Where(r => r.Clase == ClaseRelacion.Rectifica).Select(r => $"{r.NumSerie} del {Formato.Fecha(r.FechaExpedicion)}"));
        var texto = f.Rectificacion == ModoRectificacion.Sustitucion ? $"Rectifica y sustituye a la factura {originales}." : $"Rectifica la factura {originales}.";
        if (f.Rectificacion == ModoRectificacion.Sustitucion && f.BaseRectificada is { } b)
            texto += $" Importes de la factura sustituida: base {Formato.Euros(b)}, IVA {Formato.Euros((f.CuotaRectificada ?? 0) + (f.RecargoRectificado ?? 0))}.";
        return string.IsNullOrWhiteSpace(f.MotivoRectificacion) ? texto : $"{texto} Motivo: {f.MotivoRectificacion.Trim().TrimEnd('.')}.";
    }

    private static Parte De(DatosEmisor e) => new()
    {
        Nombre = e.NombreFiscal, NombreComercial = e.NombreComercial, Identificacion = "NIF " + e.Nif,
        Direccion = Direccion(e.Direccion, e.CodigoPostal, e.Localidad, e.Provincia, e.Pais), Contacto = [.. new[] { e.Telefono, e.Email, e.Web }.OfType<string>()],
    };

    private static Parte De(DatosCliente c) => new()
    {
        Nombre = c.Nombre, Identificacion = c.IdNumero is null ? null : $"{EtiquetaNumero(c.IdTipo)} {c.IdNumero}", Direccion = Direccion(c.Direccion, c.CodigoPostal, c.Localidad, c.Provincia, c.Pais),
    };

    private static string EtiquetaNumero(string idTipo) => idTipo switch { Cliente.TipoIdNif => "NIF", Cliente.TipoIdNifIva => "NIF-IVA", "03" => "Pasaporte", _ => "N.º de identificación" };

    private static List<string> Direccion(string? calle, string? codigoPostal, string? localidad, string? provincia, string pais)
    {
        var lineas = new List<string>();
        if (!string.IsNullOrWhiteSpace(calle)) lineas.Add(calle);
        var poblacion = string.Join(' ', new[] { codigoPostal, localidad }.Where(t => !string.IsNullOrWhiteSpace(t)));
        if (!string.IsNullOrWhiteSpace(provincia) && provincia != localidad) poblacion += poblacion.Length > 0 ? $" ({provincia})" : provincia;
        if (poblacion.Length > 0) lineas.Add(poblacion);
        if (pais != "ES") lineas.Add(Paises.Nombre(pais));
        return lineas;
    }
}

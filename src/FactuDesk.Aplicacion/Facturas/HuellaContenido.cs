using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using FactuDesk.Dominio.Facturas;

namespace FactuDesk.Aplicacion.Facturas;

/// <summary>
/// Resumen de todo lo que queda fijado al emitir. Si alguien cambiara la base de datos por fuera, dejaría de coincidir.
/// El orden y el formato no se pueden cambiar: invalidaría las facturas anteriores. Una versión nueva usaría otro prefijo.
/// </summary>
internal static class HuellaContenido
{
    public static string Calcular(Factura f)
    {
        var t = new StringBuilder("v1");
        void Poner(params ReadOnlySpan<object?> valores)
        {
            foreach (var v in valores)
            {
                var texto = v switch
                {
                    null => "",
                    decimal d => d.ToString("0.0000", CultureInfo.InvariantCulture),
                    DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    IFormattable x => x.ToString(null, CultureInfo.InvariantCulture),
                    _ => v.ToString()!,
                };
                t.Append('|').Append(texto.Length).Append(':').Append(texto);
            }
        }

        Poner(f.Tipo, f.NumSerie, f.FechaExpedicion, f.FechaOperacion, f.FechaVencimiento, f.EmisorVersionId, f.DescripcionOperacion, f.Observaciones, f.FormaPagoTexto, f.IbanTexto);
        Poner(f.Cliente?.Tipo, f.Cliente?.Nombre, f.Cliente?.IdTipo, f.Cliente?.IdNumero, f.Cliente?.IdPais, f.Cliente?.Direccion, f.Cliente?.CodigoPostal, f.Cliente?.Localidad, f.Cliente?.Provincia, f.Cliente?.Pais);
        Poner(f.Rectificacion, f.MotivoRectificacion, f.BaseRectificada, f.CuotaRectificada, f.RecargoRectificado);
        Poner(f.PorcentajeRetencion, f.Base, f.Cuota, f.Recargo, f.TotalFactura, f.BaseRetencion, f.Retencion, f.Suplidos, f.TotalPagar);
        foreach (var l in f.Lineas) Poner("L", l.Clase, l.Descripcion, l.Cantidad, l.UnidadCodigo, l.Precio, l.Descuento, l.Importe, l.TratamientoId, l.LlevaRetencion ? 1 : 0);
        foreach (var i in f.Impuestos) Poner("I", i.Impuesto, i.ClaveRegimen, i.Calificacion, i.Exencion, i.Tipo, i.PorcentajeRecargo, i.Base, i.Cuota, i.Recargo, i.Mencion);
        foreach (var r in f.Relaciones) Poner("R", r.Clase, r.NumSerie, r.FechaExpedicion);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(t.ToString())));
    }
}

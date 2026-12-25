using System.Globalization;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Impuestos;

namespace FactuDesk.Dominio.Pruebas;

/// <summary>Datos ficticios compartidos.</summary>
internal static class Datos
{
    public static readonly TratamientoFiscal Iva21 = T(1, "IVA_21", "S1", null, 21);
    public static readonly TratamientoFiscal Iva10 = T(2, "IVA_10", "S1", null, 10);
    public static readonly TratamientoFiscal Iva4 = T(3, "IVA_4", "S1", null, 4);
    public static readonly TratamientoFiscal Exento = T(4, "EXENTO", null, "E1", null);
    public static readonly TratamientoFiscal Isp = T(5, "ISP", "S2", null, 0);
    public static readonly TratamientoFiscal Iva21Recargo = T(6, "IVA_21_RE", "S1", null, 21) with { Recargo = 5.2m };
    public static readonly TratamientoFiscal UeServicio = T(7, "UE_SERVICIO", "N2", null, null);
    public static readonly TratamientoFiscal Iva5Antiguo = T(8, "IVA_5", "S1", null, 5) with { VigenteHasta = new DateOnly(2024, 12, 31) };

    private static readonly TratamientoFiscal[] Todos = [Iva21, Iva10, Iva4, Exento, Isp, Iva21Recargo, UeServicio, Iva5Antiguo];

    public static TratamientoFiscal Tratamiento(long id) => Todos.Single(t => t.Id == id);

    public static decimal D(string texto) => decimal.Parse(texto, CultureInfo.InvariantCulture);

    public static LineaDocumento Linea(string cantidad, string precio, TratamientoFiscal t, string descuento = "0", bool retiene = true) => new()
    {
        Descripcion = "Trabajo", Cantidad = D(cantidad), Precio = D(precio), Descuento = D(descuento), TratamientoId = t.Id, LlevaRetencion = retiene,
    };

    public static LineaDocumento Suplido(string importe) => new() { Clase = ClaseLinea.Suplido, Descripcion = "Tasa", Importe = D(importe) };

    public static readonly Cliente Empresa = new()
    {
        Id = 1, Tipo = TipoCliente.Empresa, Nombre = "Estudio Norte SL", IdNumero = "B12345674", Direccion = "C/ Ficticia 2", CodigoPostal = "14001", Localidad = "Córdoba", LlevaRetencion = true,
    };

    public static readonly Cliente Particular = new()
    {
        Id = 2, Tipo = TipoCliente.Particular, Nombre = "Marta Gil Pérez", IdNumero = "12345678Z", Direccion = "C/ Ficticia 3", CodigoPostal = "14001", Localidad = "Córdoba",
    };

    private static TratamientoFiscal T(long id, string codigo, string? calificacion, string? exencion, decimal? tipo) => new()
    {
        Id = id, Codigo = codigo, Nombre = codigo, ClaveRegimen = "01", Calificacion = calificacion, Exencion = exencion, Tipo = tipo,
        VigenteDesde = new DateOnly(2012, 9, 1),
    };
}

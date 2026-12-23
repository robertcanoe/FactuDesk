using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Identificadores;
using FactuDesk.Dominio.Texto;

namespace FactuDesk.Aplicacion.Clientes;

/// <summary>Lee la primera hoja de un Excel, o un CSV, como filas de textos.</summary>
public interface ILectorTablas
{
    IReadOnlyList<IReadOnlyList<string>> Leer(string ruta);
}

/// <param name="Clientes">Los que se añadirían. Aún no se ha guardado nada.</param>
/// <param name="YaEstaban">Con el mismo NIF que uno que ya hay: no se tocan.</param>
public sealed record LecturaClientes(IReadOnlyList<Cliente> Clientes, int YaEstaban, IReadOnlyList<string> Avisos);

/// <summary>Trae clientes de una hoja de cálculo reconociendo las columnas por su nombre. Primero enseña lo que ha entendido; después se guarda.</summary>
public sealed class ImportadorClientes(IBaseDatos bd, ServicioClientes servicio, ILectorTablas lector)
{
    private const int FilasDeCabecera = 10;
    private const int MaximoAvisos = 12;

    private static readonly Dictionary<string, string> Columnas = new(StringComparer.Ordinal)
    {
        ["nombre"] = "nombre", ["razon social"] = "nombre", ["nombre o razon social"] = "nombre", ["nombre fiscal"] = "nombre", ["cliente"] = "nombre", ["empresa"] = "nombre", ["nombre y apellidos"] = "nombre",
        ["apellidos"] = "apellidos", ["nif"] = "nif", ["cif"] = "nif", ["dni"] = "nif", ["nie"] = "nif", ["nif cif"] = "nif", ["cif nif"] = "nif", ["nif/cif"] = "nif", ["cif/nif"] = "nif", ["dni/cif"] = "nif", ["n.i.f."] = "nif", ["documento"] = "nif", ["identificacion"] = "nif",
        ["direccion"] = "direccion", ["domicilio"] = "direccion", ["calle"] = "direccion", ["cp"] = "cp", ["c.p."] = "cp", ["codigo postal"] = "cp", ["cod. postal"] = "cp", ["cod postal"] = "cp",
        ["localidad"] = "localidad", ["poblacion"] = "localidad", ["ciudad"] = "localidad", ["municipio"] = "localidad", ["provincia"] = "provincia",
        ["correo"] = "email", ["email"] = "email", ["e-mail"] = "email", ["mail"] = "email", ["correo electronico"] = "email", ["telefono"] = "telefono", ["tel"] = "telefono", ["tlf"] = "telefono", ["movil"] = "telefono", ["telefono 1"] = "telefono",
        ["observaciones"] = "notas", ["notas"] = "notas", ["comentarios"] = "notas",
    };

    public LecturaClientes Leer(string ruta)
    {
        var filas = lector.Leer(ruta);
        var (cabecera, posiciones) = BuscarCabecera(filas);
        var clientes = new List<Cliente>();
        var avisos = new List<string>();
        var yaEstaban = 0;
        var particulares = 0;
        var vistos = bd.Leer(s => s.Clientes.Listar(new FiltroClientes(Limite: int.MaxValue), DateOnly.MaxValue)).Select(c => Clave(c.IdNumero, c.Nombre)).ToHashSet(StringComparer.Ordinal);
        for (var i = cabecera + 1; i < filas.Count; i++)
        {
            string Dato(string campo) => posiciones.TryGetValue(campo, out var c) && c < filas[i].Count ? filas[i][c].Trim() : "";
            if (filas[i].All(string.IsNullOrWhiteSpace)) continue;
            var nombre = $"{Dato("nombre")} {Dato("apellidos")}".Trim();
            if (nombre.Length == 0)
            {
                avisos.Add($"Fila {i + 1}: no tiene nombre y se salta.");
                continue;
            }

            var nif = Nif.Limpiar(Dato("nif"));
            var notas = Dato("notas");
            if (nif.Length > 0 && !Nif.EsValido(nif))
            {
                avisos.Add($"Fila {i + 1}: el NIF de {nombre} no es correcto. Se guarda sin él y se apunta en las notas.");
                notas = $"NIF por revisar: {Dato("nif")}. {notas}".Trim();
                nif = "";
            }

            var email = Dato("email");
            if (email.Length > 0 && !Cliente.CorreoValido(email))
            {
                avisos.Add($"Fila {i + 1}: el correo de {nombre} no parece correcto y no se guarda.");
                email = "";
            }

            if (!vistos.Add(Clave(nif, nombre)))
            {
                yaEstaban++;
                continue;
            }

            var tipo = TipoPor(nif);
            if (tipo == TipoCliente.Particular && nif.Length > 0) particulares++;
            var cp = Dato("cp") is { Length: 4 } corto && corto.All(char.IsAsciiDigit) ? "0" + corto : Dato("cp"); // Excel se come el cero de «04001»
            if (cp.Length != 5 || !cp.All(char.IsAsciiDigit)) cp = "";
            clientes.Add(new Cliente
            {
                Tipo = tipo, Nombre = Normalizador.UnaLinea(nombre, 120), IdNumero = nif.Length == 0 ? null : nif, Direccion = Vacio(Dato("direccion")), CodigoPostal = Vacio(cp), Localidad = Vacio(Dato("localidad")),
                Provincia = Territorio.DeCodigoPostal(cp) ?? Vacio(Dato("provincia")), Email = Vacio(email), Telefono = Vacio(Dato("telefono")), Observaciones = Vacio(notas),
            });
        }

        if (avisos.Count > MaximoAvisos) avisos = [.. avisos.Take(MaximoAvisos), $"…y {avisos.Count - MaximoAvisos} avisos más parecidos."];
        if (particulares > 0) avisos.Insert(0, "Los que tienen DNI entran como particulares. Si alguno es autónomo, cámbialo en su ficha antes de facturarle.");
        return new LecturaClientes(clientes, yaEstaban, avisos);
    }

    public int Guardar(LecturaClientes leidos)
    {
        ArgumentNullException.ThrowIfNull(leidos);
        foreach (var c in leidos.Clientes) servicio.Guardar(c);
        return leidos.Clientes.Count;
    }

    private static (int Fila, Dictionary<string, int> Posiciones) BuscarCabecera(IReadOnlyList<IReadOnlyList<string>> filas)
    {
        for (var i = 0; i < Math.Min(filas.Count, FilasDeCabecera); i++)
        {
            var posiciones = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var c = 0; c < filas[i].Count; c++)
                if (Columnas.TryGetValue(Normalizador.ParaBuscar(filas[i][c]).TrimEnd(':'), out var campo)) posiciones.TryAdd(campo, c);
            if (posiciones.ContainsKey("nombre")) return (i, posiciones);
        }

        throw new ReglaNegocioException("No encontramos la columna con el nombre de los clientes. Ponle de título «Nombre», y a las demás «NIF», «Dirección», «Código postal», «Localidad», «Correo» y «Teléfono».");
    }

    /// <summary>De un DNI no se sabe si es autónomo. Como particular está más protegido: es lo prudente.</summary>
    private static TipoCliente TipoPor(string nif) => Nif.Clase(nif) switch
    {
        _ when nif.Length == 0 => TipoCliente.Particular,
        ClaseNif.Entidad when nif[0] is 'G' or 'H' or 'R' => TipoCliente.Entidad,
        ClaseNif.Entidad when nif[0] is 'P' or 'Q' or 'S' => TipoCliente.Administracion,
        ClaseNif.Entidad => TipoCliente.Empresa,
        _ => TipoCliente.Particular,
    };

    private static string Clave(string? nif, string nombre) => string.IsNullOrEmpty(nif) ? "n:" + Normalizador.ParaBuscar(nombre) : "i:" + nif;

    private static string? Vacio(string texto) => texto.Length == 0 ? null : texto;
}

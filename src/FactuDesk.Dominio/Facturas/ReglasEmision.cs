using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Identificadores;
using FactuDesk.Dominio.Impuestos;

namespace FactuDesk.Dominio.Facturas;

public enum NivelAviso
{
    /// <summary>Todo correcto; se enseña con una marca verde.</summary>
    Correcto,

    /// <summary>Conviene mirarlo, pero no impide emitir.</summary>
    Atencion,

    /// <summary>No se puede emitir hasta resolverlo.</summary>
    Impide,
}

/// <param name="Campo">A qué parte de la factura lleva el enlace del aviso.</param>
public sealed record AvisoEmision(NivelAviso Nivel, string Campo, string Texto);

/// <summary>Lo que hay que mirar antes de emitir. Evita casi todos los rechazos de la AEAT (docs/LEGAL_REQUIREMENTS.md §6.8).</summary>
public static class ReglasEmision
{
    public const int MaximoGrupos = 12;
    public const int MaximoDiasEntreEmpresas = 60;

    /// <summary>Tipos de IVA que la AEAT admite hoy. El 7,5, el 5 y el 2 % solo valen para fechas de 2022 a 2024.</summary>
    private static readonly decimal[] TiposAdmitidos = [21m, 10m, 4m, 0m];

    public static IReadOnlyList<AvisoEmision> Revisar(
        Factura f, ResultadoCalculo calculo, Func<long, TratamientoFiscal> tratamiento, DateOnly hoy)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(calculo);
        ArgumentNullException.ThrowIfNull(tratamiento);
        var avisos = new List<AvisoEmision>();
        void Impide(string campo, string texto) => avisos.Add(new(NivelAviso.Impide, campo, texto));
        void Atencion(string campo, string texto) => avisos.Add(new(NivelAviso.Atencion, campo, texto));

        RevisarCliente(f, Impide);

        var conceptos = f.Lineas.Where(l => l.Clase == ClaseLinea.Concepto).ToList();
        if (conceptos.Count == 0)
            Impide("Lineas", f.Lineas.Any(l => l.Clase == ClaseLinea.Suplido)
                ? "Una factura no puede llevar solo suplidos: añade al menos un concepto."
                : "Añade al menos un concepto.");
        foreach (var (linea, i) in f.Lineas.Select((l, i) => (l, i + 1)))
        {
            if (string.IsNullOrWhiteSpace(linea.Descripcion)) Impide("Lineas", $"Línea {i}: falta el concepto.");
            if (linea.Clase == ClaseLinea.Suplido && linea.Importe <= 0) Impide("Lineas", $"Línea {i}: el suplido necesita un importe.");
            if (linea.Clase != ClaseLinea.Concepto) continue;
            if (linea.Cantidad is null or 0) Impide("Lineas", $"Línea {i}: falta la cantidad.");
            if (linea.Precio is null) Impide("Lineas", $"Línea {i}: falta el precio.");
            if (linea.TratamientoId is null) Impide("Lineas", $"Línea {i}: elige el IVA.");
        }

        var devengo = f.FechaOperacion ?? hoy;
        var tratamientos = conceptos.Where(l => l.TratamientoId is not null).Select(l => tratamiento(l.TratamientoId!.Value)).Distinct().ToList();
        RevisarImpuestos(f, calculo, tratamientos, devengo, Impide);

        if (devengo > hoy) Impide("FechaOperacion", "La fecha del trabajo no puede ser posterior a hoy.");
        if (devengo < hoy.AddYears(-20)) Impide("FechaOperacion", "La fecha del trabajo es demasiado antigua. Revísala.");
        if (!f.EsRectificativa && FueraDePlazo(f.Cliente?.Tipo, devengo, hoy) is { } plazo) Atencion("FechaOperacion", plazo);

        if (f.Cliente is { Tipo: TipoCliente.Particular } && calculo.Retencion != 0) Impide("Retencion", "Un particular no retiene IRPF. Quita la retención.");
        if (f.Cliente is { Tipo: TipoCliente.Empresa } && f.DiasVencimiento > MaximoDiasEntreEmpresas)
            Atencion("Vencimiento", $"Entre empresas, la ley no permite pactar más de {MaximoDiasEntreEmpresas} días para pagar.");
        if (!f.EsRectificativa && conceptos.Count > 0 && calculo.TotalFactura == 0) Atencion("Lineas", "El total de la factura es 0,00 €. Comprueba los precios.");
        return avisos;
    }

    private static void RevisarCliente(Factura f, Action<string, string> impide)
    {
        if (f.Cliente is not { } c || string.IsNullOrWhiteSpace(c.Nombre))
        {
            if (!f.EsSimplificada) impide("Cliente", "Elige el cliente.");
            return;
        }

        if (f.EsSimplificada) return;
        if (string.IsNullOrWhiteSpace(c.IdNumero)) impide("ClienteNif", $"Falta el NIF de {c.Nombre}.");
        else if (c.IdTipo == Cliente.TipoIdNif && !Nif.EsValido(c.IdNumero)) impide("ClienteNif", $"El NIF de {c.Nombre} no es correcto.");
        else if (c.IdTipo == Cliente.TipoIdNifIva && !NifIva.EsValido(c.IdNumero)) impide("ClienteNif", $"El NIF-IVA de {c.Nombre} no es correcto.");
        if (string.IsNullOrWhiteSpace(c.Direccion)) impide("ClienteDireccion", $"Falta la dirección de {c.Nombre}.");
    }

    private static void RevisarImpuestos(
        Factura f, ResultadoCalculo calculo, List<TratamientoFiscal> tratamientos, DateOnly devengo, Action<string, string> impide)
    {
        foreach (var t in tratamientos.Where(t => !t.VigenteEn(devengo)))
            impide("Lineas", $"«{t.Nombre}» no estaba vigente el {devengo:dd/MM/yyyy}. Elige otro IVA.");
        foreach (var t in tratamientos.Where(t => t is { Calificacion: "S1", Tipo: { } tipo } && !TiposAdmitidos.Contains(tipo)))
            impide("Lineas", $"Hacienda no admite hoy el IVA del {Porcentaje.Texto(t.Tipo!.Value)}.");

        // ROF, art. 16.4: las ventas con recargo van en factura separada.
        var conRecargo = tratamientos.Count(t => t.Recargo is not null);
        if (conRecargo > 0 && conRecargo < tratamientos.Count)
            impide("Lineas", "Las ventas con recargo de equivalencia van en una factura aparte. Sepáralas del resto.");

        if (calculo.Grupos.Count > MaximoGrupos) impide("Lineas", $"Hay más de {MaximoGrupos} clases de IVA distintas en la misma factura.");
        if (!f.EsRectificativa && calculo.Grupos.Any(g => g.Base < 0))
            impide("Lineas", "Una factura no puede quedar en negativo. Para devolver o descontar, usa «Corregir factura».");

        if (f.Cliente is not { } c) return;
        var enUe = c.IdTipo == Cliente.TipoIdNifIva;
        foreach (var t in tratamientos)
        {
            var problema = t.Codigo switch
            {
                "UE_SERVICIO" or "UE_BIENES" when !enUe => $"«{t.Nombre}» exige un cliente identificado con NIF-IVA de otro país.",
                "EXPORTACION" or "FUERA_UE_SERVICIO" when c.IdTipo == Cliente.TipoIdNif || enUe => $"«{t.Nombre}» es para clientes de fuera de la Unión Europea.",
                "ISP" when c.Tipo == TipoCliente.Particular => "El IVA solo lo puede declarar el cliente si es empresa o profesional.",
                _ => null,
            };
            if (problema is not null) impide("Lineas", problema);
        }
    }

    /// <summary>ROF, art. 11: al hacer el trabajo o, si el cliente es empresa o profesional, antes del día 16 del mes siguiente.</summary>
    private static string? FueraDePlazo(TipoCliente? tipo, DateOnly devengo, DateOnly hoy)
    {
        var limite = tipo is TipoCliente.Empresa or TipoCliente.Administracion
            ? new DateOnly(devengo.Year, devengo.Month, 1).AddMonths(1).AddDays(14)
            : devengo;
        return hoy > limite
            ? $"El plazo para esta factura acababa el {limite:dd/MM/yyyy}. Puedes emitirla, pero no esperes más."
            : null;
    }
}

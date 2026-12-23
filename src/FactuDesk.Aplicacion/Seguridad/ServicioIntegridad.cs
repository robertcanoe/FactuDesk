using System.Security.Cryptography;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Facturas;

namespace FactuDesk.Aplicacion.Seguridad;

/// <param name="Problemas">Vacío si todo está bien.</param>
public sealed record ResultadoIntegridad(int Facturas, IReadOnlyList<string> Problemas)
{
    public bool Correcto => Problemas.Count == 0;
}

/// <summary>Repasa que nada se haya cambiado por fuera del programa: facturas, PDF, registros de la AEAT y auditoría.</summary>
public sealed class ServicioIntegridad(IBaseDatos bd, IModuloFiscal fiscal)
{
    public ResultadoIntegridad Comprobar() => bd.Leer(s =>
    {
        var problemas = new List<string>();
        var emitidas = s.Facturas.Emitidas();
        foreach (var id in emitidas)
        {
            var f = s.Facturas.Obtener(id)!;
            if (HuellaContenido.Calcular(f) != f.HuellaContenido) problemas.Add($"El contenido de la factura {f.NumSerie} no es el que se emitió.");
            if (s.Documentos.OriginalDeFactura(id) is { } d && Convert.ToHexStringLower(SHA256.HashData(d.Contenido)) != d.Sha256) problemas.Add($"El PDF de la factura {f.NumSerie} está dañado.");
        }

        problemas.AddRange(s.Copias.Incoherencias().Select(i => $"Factura incompleta: {i}"));
        problemas.AddRange(fiscal.ComprobarCadenas(s));
        if (s.Auditoria.PrimerEventoAlterado() is { } evento) problemas.Add($"El historial de actividad se ha cambiado a partir de la anotación {evento}.");
        return new ResultadoIntegridad(emitidas.Count, problemas);
    });
}

namespace FactuDesk.Dominio.Dinero;

/// <summary>Paso entre <see cref="decimal"/>, que usa el código, y los enteros que guarda la base de datos.</summary>
public static class Escala
{
    public static long ACentimos(decimal euros) => Exacto(euros, 100m);

    public static decimal DeCentimos(long centimos) => centimos / 100m;

    public static long ADiezmilesimas(decimal valor) => Exacto(valor, 10_000m);

    public static decimal DeDiezmilesimas(long valor) => valor / 10_000m;

    public static int APuntosBasicos(decimal porcentaje) => checked((int)Exacto(porcentaje, 100m));

    public static decimal DePuntosBasicos(int puntos) => puntos / 100m;

    private static long Exacto(decimal valor, decimal escala)
    {
        var escalado = valor * escala;
        return escalado == decimal.Truncate(escalado)
            ? decimal.ToInt64(escalado)
            : throw new ArgumentException($"El valor {valor} tiene más decimales de los admitidos.", nameof(valor));
    }
}

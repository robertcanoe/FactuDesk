using System.Reflection;
using System.Runtime.CompilerServices;
using ClosedXML.Excel;
using ClosedXML.Graphics;

namespace FactuDesk.Pruebas;

/// <summary>Trabajar con Excel no debe leer las fuentes de Windows: son cientos y se tarda. En las pruebas, quien lo intente falla.</summary>
public class SinFuentes : DispatchProxy
{
    [ModuleInitializer]
    internal static void Vigilar() => LoadOptions.DefaultGraphicEngine = Create<IXLGraphicEngine, SinFuentes>();

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) => throw new InvalidOperationException($"Se han usado las fuentes del sistema: {targetMethod?.Name}. Usa HojaDeCalculo.");
}

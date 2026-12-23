namespace FactuDesk.Aplicacion.Configuracion;

/// <summary>
/// La edición de pruebas usa otra carpeta de datos y el entorno de pruebas de la AEAT. Lo que sale de ella no tiene validez fiscal y lo dice.
/// Se decide al compilar, no en la configuración: nadie puede cambiarla por error.
/// </summary>
public sealed record EdicionPrograma(bool EsDePruebas, string Version)
{
    public string NombrePrograma => EsDePruebas ? "FactuDesk (pruebas)" : "FactuDesk";
}

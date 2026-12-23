namespace FactuDesk.Aplicacion.Contratos;

/// <summary>¿Una carpeta se sube sola a internet? El programa no guarda nada ahí: los datos de los clientes se quedan en casa.</summary>
public interface INubes
{
    /// <summary>El nombre de la nube que sincroniza esa carpeta, o nulo si ninguna que se conozca.</summary>
    string? QuienSincroniza(string ruta);
}

public interface IImpresora
{
    IReadOnlyList<string> Disponibles();
    string? Predeterminada();

    /// <summary>Imprime a tamaño real. Ajustar a la página podría dejar el QR por debajo del mínimo legal.</summary>
    void Imprimir(byte[] pdf, string trabajo, string? impresora, int ejemplares = 1);
}

/// <summary>No se ha podido imprimir. El mensaje se puede enseñar tal cual.</summary>
public sealed class ImpresionException : Exception
{
    public ImpresionException()
    {
    }

    public ImpresionException(string mensaje) : base(mensaje)
    {
    }

    public ImpresionException(string mensaje, Exception interna) : base(mensaje, interna)
    {
    }
}

/// <summary>Acciones sobre el sistema: abrir un archivo, enseñarlo en su carpeta o preparar un correo.</summary>
public interface IEscritorio
{
    void Abrir(string ruta);
    void EnsenarEnCarpeta(string ruta);
    void PrepararCorreo(string para, string asunto, string mensaje);
}

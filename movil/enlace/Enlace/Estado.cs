using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text.Json;
using FactuDesk.Enlace.Cifrado;
using FactuDesk.Enlace.Contrato;
using FactuDesk.Infraestructura.Seguridad;

namespace FactuDesk.Enlace;

/// <param name="Huella">Del contenido antes de cifrar. Si no cambia, no se vuelve a publicar.</param>
public sealed record PaquetePublicado(int Version, string Suma, string Huella);

/// <summary>Un cobro, o una orden sobre un cobro, que ha llegado del móvil, y qué se hizo con él.</summary>
public sealed record Apuntada
{
    public required Operacion Operacion { get; init; }

    /// <summary>Qué móvil lo envió.</summary>
    public required string Dispositivo { get; init; }
    public required EstadoOperacion Estado { get; init; }
    public MotivoOperacion? Motivo { get; init; }

    /// <summary>Las dudas a las que el usuario ya ha contestado «sí, apúntalo». No se le vuelven a preguntar.</summary>
    public IReadOnlyList<MotivoOperacion> Aceptadas { get; init; } = [];

    /// <summary>En una duda, los cobros que tenía la factura al preguntar. Si al contestar son otros, el usuario respondía a lo que ya no es.</summary>
    public IReadOnlyList<Guid> Vistos { get; init; } = [];
    public required DateTimeOffset En { get; init; }
}

/// <summary>
/// Lo que el Enlace necesita recordar. Es suyo: en la base de datos de FactuDesk no se guarda nada de esto. Lleva la clave de cifrado, así
/// que solo se escribe protegido por Windows.
/// </summary>
public sealed class Estado
{
    public int Formato { get; init; } = 1;
    public required Uri Servidor { get; init; }
    public required Credencial Credencial { get; init; }

    /// <summary>La clave que solo conocen este ordenador y el móvil.</summary>
    public required byte[] Clave { get; set; }

    /// <summary>
    /// Se ha pedido echar a los móviles y estrenar clave, y aún no se ha terminado. Si se corta la luz o la conexión, lo termina la orden siguiente:
    /// mientras tanto no se publica nada ni se conecta a nadie.
    /// </summary>
    public bool ClavePorCambiar { get; set; }
    public Dictionary<string, PaquetePublicado> Paquetes { get; init; } = [];

    /// <summary>Las facturas que se publicaron la última vez, con su número. FactuDesk nunca borra una: si falta alguna, es que se ha restaurado una copia.</summary>
    public Dictionary<Guid, string> Facturas { get; set; } = [];

    /// <summary>Los PDF ya leídos: su nombre, su tamaño y su suma. No cambian nunca, así que no hace falta volver a abrirlos.</summary>
    public Dictionary<string, DocumentoLeido> Documentos { get; init; } = [];

    /// <summary>Por orden de llegada.</summary>
    public List<Apuntada> Operaciones { get; init; } = [];
    public DateTimeOffset? UltimaPublicacion { get; set; }

    /// <summary>Por dónde va el repaso de lo publicado: en cada pasada se comprueba un paquete y un PDF.</summary>
    public int Repaso { get; set; }

    public Apuntada? Buscar(Guid? uid) => Operaciones.FirstOrDefault(a => a.Operacion.Uid == uid);

    public void Cambiar(Apuntada nueva) => Operaciones[Operaciones.FindIndex(a => a.Operacion.Uid == nueva.Operacion.Uid)] = nueva;
}

public sealed record DocumentoLeido(string Nombre, int Tamano, string Suma);

/// <summary>Guarda el estado en una carpeta propia, junto a los datos de FactuDesk pero fuera de ellos.</summary>
public sealed class AlmacenEstado(string carpeta, IProtectorLocal protector)
{
    private string Archivo => Path.Combine(carpeta, "estado.dat");

    public bool Existe => File.Exists(Archivo);

    public Estado? Leer()
    {
        if (!Existe) return null;
        try
        {
            return JsonSerializer.Deserialize<Estado>(protector.Desproteger(File.ReadAllBytes(Archivo)), Serializacion.Opciones);
        }
        catch (Exception e) when (e is CryptographicException or JsonException)
        {
            throw new EnlaceException("Windows no puede abrir los datos del Enlace: son de otro usuario o de otro ordenador. Hay que volver a activarlo: «activar --sustituir».", e);
        }
    }

    public void Guardar(Estado estado)
    {
        Directory.CreateDirectory(carpeta);
        Archivos.EscribirDeUnaVez(Archivo, protector.Proteger(JsonSerializer.SerializeToUtf8Bytes(estado, Serializacion.Opciones)));
    }

    public void Borrar() => File.Delete(Archivo);

    /// <summary>Dos sincronizaciones a la vez se pisarían. La segunda se va sin hacer nada.</summary>
    public IDisposable? Reservar()
    {
        Directory.CreateDirectory(carpeta);
        try
        {
            return new FileStream(Path.Combine(carpeta, "en-marcha"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            return null;
        }
    }
}

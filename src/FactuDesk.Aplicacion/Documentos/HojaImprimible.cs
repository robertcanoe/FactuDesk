namespace FactuDesk.Aplicacion.Documentos;

public enum EstiloBloque
{
    Normal,

    /// <summary>Grande y con letra de ancho fijo, para copiar a mano sin equivocarse.</summary>
    Clave,

    /// <summary>En un recuadro.</summary>
    Aviso,
}

public sealed record BloqueHoja(string? Titulo, string Texto, EstiloBloque Estilo = EstiloBloque.Normal);

/// <summary>Una hoja de texto para imprimir y guardar.</summary>
public sealed record HojaImprimible(string Titulo, string? Subtitulo, IReadOnlyList<BloqueHoja> Bloques, string? Pie = null);

public static class HojaRecuperacion
{
    /// <summary>
    /// La hoja que permite abrir los datos si se rompe el ordenador. Se imprimen dos: una para casa y otra para guardar en otro sitio.
    /// </summary>
    public static HojaImprimible Redactar(string nombre, string clave, DateOnly fecha, int ejemplar) => new(
        "Hoja de recuperación de FactuDesk", $"{nombre} · {Formato.Fecha(fecha)} · Ejemplar {ejemplar} de 2",
        [
            new(null, "Guarda esta hoja como guardas las escrituras de tu casa. Sin ella, si se rompe el ordenador, tus copias de seguridad no se pueden abrir. Nadie más tiene esta clave: ni Hacienda ni quien hizo el programa pueden recuperarla.", EstiloBloque.Aviso),
            new("Tu clave de recuperación", string.Join("   ", clave.Split('-')), EstiloBloque.Clave),
            new("Cómo se usa", "1. Instala FactuDesk en el ordenador nuevo y ábrelo.\n2. Elige «Recuperar mis datos de una copia».\n3. Conecta el USB o el disco donde guardas las copias y elige la más reciente.\n4. Escribe la clave de esta hoja. Da igual con o sin guiones, en mayúsculas o en minúsculas."),
            new("Dónde guardarla", ejemplar == 1
                ? "Este ejemplar es para tu casa. No lo guardes junto al ordenador ni dentro de la misma bolsa que el USB de las copias."
                : "Este ejemplar es para fuera de casa: con un familiar o en una caja de seguridad. En un sitio distinto del USB que guardes fuera. Quien tuviera las dos cosas podría abrir tus datos."),
            new("Si la pierdes", "Mientras el ordenador funcione no pasa nada: imprime otra desde Configuración, Copias de seguridad. Si crees que alguien la ha visto, pide allí una clave nueva. Las copias que ya tenías se siguen abriendo con esta hoja; las siguientes, con la nueva."),
        ],
        "La clave no lleva la letra O ni la I, ni los números 0 y 1.");
}

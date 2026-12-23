using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Articulos;
using FactuDesk.Dominio.Tiempo;

namespace FactuDesk.Aplicacion.Articulos;

public sealed class ServicioArticulos(IBaseDatos bd, IReloj reloj)
{
    public Articulo? Obtener(long id) => bd.Leer(s => s.Articulos.Obtener(id));

    /// <summary>Primero los que empiezan por lo escrito y, entre ellos, los más usados.</summary>
    public IReadOnlyList<Articulo> Buscar(string texto = "", bool archivados = false, int limite = 200) => bd.Leer(s => s.Articulos.Buscar(texto, archivados, limite));

    public Articulo Guardar(Articulo articulo)
    {
        ArgumentNullException.ThrowIfNull(articulo);
        var a = articulo with { Nombre = articulo.Nombre.Trim(), Descripcion = articulo.Descripcion.Trim(), ActualizadoEn = reloj.Ahora };
        ReglaNegocioException.SiHay(a.Validar());
        return bd.Escribir(s =>
        {
            if (a.Id == 0)
            {
                a = a with { Uid = Guid.NewGuid(), CreadoEn = reloj.Ahora };
                return a with { Id = s.Articulos.Insertar(a) };
            }

            s.Articulos.Actualizar(a);
            return a;
        });
    }

    /// <summary>Si aparece en algún documento se archiva; si no, se elimina. Devuelve verdadero si se ha eliminado.</summary>
    public bool QuitarOArchivar(long id) => bd.Escribir(s =>
    {
        if (!s.Articulos.TieneUsos(id))
        {
            s.Articulos.Eliminar(id);
            return true;
        }

        if (s.Articulos.Obtener(id) is { } a) s.Articulos.Actualizar(a with { Archivado = true, ActualizadoEn = reloj.Ahora });
        return false;
    });

    public void Recuperar(long id) => bd.Escribir(s =>
    {
        if (s.Articulos.Obtener(id) is { } a) s.Articulos.Actualizar(a with { Archivado = false, ActualizadoEn = reloj.Ahora });
    });
}

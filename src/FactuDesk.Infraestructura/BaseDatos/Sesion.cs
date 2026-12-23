using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Tiempo;
using Microsoft.Data.Sqlite;

namespace FactuDesk.Infraestructura.BaseDatos;

internal sealed class Sesion : ISesion
{
    public Sesion(SqliteConnection conexion, SqliteTransaction transaccion, IReloj reloj)
    {
        Sql = new Sql(conexion, transaccion);
        Clientes = new RepositorioClientes(Sql);
        Articulos = new RepositorioArticulos(Sql);
        Catalogos = new RepositorioCatalogos(Sql);
        Emisores = new RepositorioEmisores(Sql);
        Series = new RepositorioSeries(Sql);
        Facturas = new RepositorioFacturas(Sql);
        Cobros = new RepositorioCobros(Sql);
        Presupuestos = new RepositorioPresupuestos(Sql);
        Documentos = new RepositorioDocumentos(Sql);
        Registros = new RepositorioRegistros(Sql);
        Correos = new RepositorioCorreos(Sql);
        Ajustes = new RepositorioAjustes(Sql, reloj);
        Auditoria = new RepositorioAuditoria(Sql, reloj);
        Informes = new RepositorioInformes(Sql);
        Copias = new RepositorioCopias(Sql);
    }

    internal Sql Sql { get; }
    public IClientes Clientes { get; }
    public IArticulos Articulos { get; }
    public ICatalogos Catalogos { get; }
    public IEmisores Emisores { get; }
    public ISeries Series { get; }
    public IFacturas Facturas { get; }
    public ICobros Cobros { get; }
    public IPresupuestos Presupuestos { get; }
    public IDocumentos Documentos { get; }
    public IRegistrosFiscales Registros { get; }
    public ICorreos Correos { get; }
    public IAjustes Ajustes { get; }
    public IAuditoria Auditoria { get; }
    public IInformes Informes { get; }
    public IRegistroCopias Copias { get; }
}

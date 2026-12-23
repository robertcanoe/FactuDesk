using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Identificadores;
using FactuDesk.Dominio.Tiempo;

namespace FactuDesk.Aplicacion.Clientes;

/// <param name="Repetido">Otro cliente con el mismo NIF. No impide guardar: puede haber dos obras o dos centros.</param>
public sealed record ClienteGuardado(Cliente Cliente, Cliente? Repetido);

public sealed class ServicioClientes(IBaseDatos bd, IReloj reloj)
{
    public Cliente? Obtener(long id) => bd.Leer(s => s.Clientes.Obtener(id));

    public IReadOnlyList<ClienteResumen> Listar(FiltroClientes filtro) => bd.Leer(s => s.Clientes.Listar(filtro, reloj.Hoy));

    public ClienteResumen? Resumen(long id) => bd.Leer(s => s.Clientes.Resumen(id, reloj.Hoy));

    public IReadOnlyList<ClienteReciente> Recientes(string texto, int limite = 8) => bd.Leer(s => s.Clientes.Recientes(texto, limite));

    public ClienteGuardado Guardar(Cliente cliente)
    {
        ArgumentNullException.ThrowIfNull(cliente);
        var c = cliente with
        {
            Nombre = string.Join(' ', cliente.Nombre.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)),
            IdNumero = string.IsNullOrWhiteSpace(cliente.IdNumero) ? null : Nif.Limpiar(cliente.IdNumero),
            IdPais = cliente.IdTipo switch { Cliente.TipoIdNif => "ES", Cliente.TipoIdNifIva when NifIva.EsValido(cliente.IdNumero) => NifIva.Pais(cliente.IdNumero!)!, _ => cliente.IdPais },
            Direccion = Vacio(cliente.Direccion),
            CodigoPostal = Vacio(cliente.CodigoPostal),
            Localidad = Vacio(cliente.Localidad),
            Provincia = Vacio(cliente.Provincia),
            Email = Vacio(cliente.Email),
            Telefono = Vacio(cliente.Telefono),
            Observaciones = Vacio(cliente.Observaciones),
            LlevaRetencion = cliente.LlevaRetencion && cliente.PuedeRetener,
            ActualizadoEn = reloj.Ahora,
        };
        ReglaNegocioException.SiHay(c.Validar());
        return bd.Escribir(s =>
        {
            if (c.Id == 0)
            {
                c = c with { Uid = Guid.NewGuid(), CreadoEn = reloj.Ahora };
                c = c with { Id = s.Clientes.Insertar(c) };
                s.Auditoria.Anotar("CLIENTE_CREADO", "cliente", c.Id);
            }
            else
            {
                var antes = s.Clientes.Obtener(c.Id) ?? throw new ReglaNegocioException("Ese cliente ya no existe.");
                if (antes.IdNumero != c.IdNumero || antes.Nombre != c.Nombre) c = c with { NifComprobadoEn = null };
                s.Clientes.Actualizar(c);
                s.Auditoria.Anotar("CLIENTE_CAMBIADO", "cliente", c.Id);
            }

            return new ClienteGuardado(c, c.IdNumero is null ? null : s.Clientes.OtroConNumero(c.IdNumero, c.Id));
        });
    }

    /// <summary>Un cliente con documentos no se elimina: se archiva. Devuelve verdadero si se ha eliminado del todo.</summary>
    public bool QuitarOArchivar(long id) => bd.Escribir(s =>
    {
        var c = s.Clientes.Obtener(id) ?? throw new ReglaNegocioException("Ese cliente ya no existe.");
        if (s.Clientes.TieneDocumentos(id))
        {
            s.Clientes.Actualizar(c with { Estado = EstadoCliente.Archivado, ActualizadoEn = reloj.Ahora });
            s.Auditoria.Anotar("CLIENTE_ARCHIVADO", "cliente", id);
            return false;
        }

        s.Clientes.Eliminar(id);
        s.Auditoria.Anotar("CLIENTE_ELIMINADO", "cliente", id);
        return true;
    });

    public void Recuperar(long id) => CambiarEstado(id, EstadoCliente.Activo, "CLIENTE_RECUPERADO");

    /// <summary>
    /// Ha pedido la supresión de sus datos (RGPD, art. 17). Se borra lo que no exige ninguna ley —contacto y notas— y queda bloqueado:
    /// sus facturas hay que conservarlas.
    /// </summary>
    public void Bloquear(long id) => bd.Escribir(s =>
    {
        var c = s.Clientes.Obtener(id) ?? throw new ReglaNegocioException("Ese cliente ya no existe.");
        s.Clientes.Actualizar(c with { Estado = EstadoCliente.Bloqueado, Email = null, EmailAceptadoEn = null, Telefono = null, Observaciones = null, ActualizadoEn = reloj.Ahora });
        s.Auditoria.Anotar("CLIENTE_BLOQUEADO", "cliente", id);
    });

    public void AceptaCorreo(long id, DateOnly desde) => bd.Escribir(s =>
    {
        var c = s.Clientes.Obtener(id) ?? throw new ReglaNegocioException("Ese cliente ya no existe.");
        s.Clientes.Actualizar(c with { EmailAceptadoEn = desde, ActualizadoEn = reloj.Ahora });
        s.Auditoria.Anotar("CLIENTE_ACEPTA_CORREO", "cliente", id);
    });

    private void CambiarEstado(long id, EstadoCliente estado, string evento) => bd.Escribir(s =>
    {
        var c = s.Clientes.Obtener(id) ?? throw new ReglaNegocioException("Ese cliente ya no existe.");
        s.Clientes.Actualizar(c with { Estado = estado, ActualizadoEn = reloj.Ahora });
        s.Auditoria.Anotar(evento, "cliente", id);
    });

    private static string? Vacio(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}

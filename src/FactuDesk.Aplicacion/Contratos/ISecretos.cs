namespace FactuDesk.Aplicacion.Contratos;

/// <summary>Contraseñas que el programa necesita para trabajar solo. Protegidas por Windows y fuera de la base de datos y de las copias.</summary>
public interface ISecretos
{
    string? Leer(string referencia);
    void Guardar(string referencia, string valor);
    void Quitar(string referencia);
}

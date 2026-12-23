using FactuDesk.Dominio.Identificadores;
using FactuDesk.Dominio.Texto;

namespace FactuDesk.Dominio.Pruebas;

public class IdentificadoresPruebas
{
    [Theory]
    [InlineData("12345678Z", ClaseNif.Dni)]
    [InlineData("00000000T", ClaseNif.Dni)]
    [InlineData("89890001K", ClaseNif.Dni)]
    [InlineData("12345678A", ClaseNif.NoValido)]
    [InlineData("1234567Z", ClaseNif.NoValido)]
    [InlineData("X1234567L", ClaseNif.Nie)]
    [InlineData("Y1234567X", ClaseNif.Nie)]
    [InlineData("Z1234567R", ClaseNif.Nie)]
    [InlineData("B12345674", ClaseNif.Entidad)]
    [InlineData("B12345678", ClaseNif.NoValido)]
    [InlineData("H12345674", ClaseNif.Entidad)]
    [InlineData("Q1234567D", ClaseNif.Entidad)]
    [InlineData("Q12345674", ClaseNif.NoValido)]
    [InlineData("  12.345.678-z ", ClaseNif.Dni)]
    [InlineData("", ClaseNif.NoValido)]
    [InlineData(null, ClaseNif.NoValido)]
    [InlineData("I1234567A", ClaseNif.NoValido)]
    [InlineData("1234567８Z", ClaseNif.NoValido)]
    public void Reconoce_cada_clase_de_NIF(string? texto, ClaseNif esperada) => Assert.Equal(esperada, Nif.Clase(texto));

    [Fact]
    public void Se_guarda_limpio() => Assert.Equal("12345678Z", Nif.Limpiar(" 12.345.678-z "));

    [Theory]
    [InlineData("DE123456789", true)]
    [InlineData("DE12345678", false)]
    [InlineData("FR12345678901", true)]
    [InlineData("EL123456789", true)]
    [InlineData("GR123456789", false)]
    [InlineData("RO0123456", false)]
    [InlineData("RO123456", true)]
    [InlineData("pt 123 456 789", true)]
    [InlineData("ESB12345674", false)]
    [InlineData("", false)]
    public void El_NIF_IVA_sigue_la_estructura_de_su_pais(string texto, bool valido) => Assert.Equal(valido, NifIva.EsValido(texto));

    [Fact]
    public void Cubre_los_26_paises_ademas_de_Espana_y_da_su_codigo_ISO()
    {
        Assert.Equal(27, NifIva.Prefijos.Count);
        Assert.Equal("GR", NifIva.Pais("EL123456789"));
        Assert.Equal("DE", NifIva.Pais("DE123456789"));
    }

    [Theory]
    [InlineData("ES91 2100 0418 4502 0005 1332", true)]
    [InlineData("ES91 2100 0418 4502 0005 1333", false)]
    [InlineData("ES91 2100", false)]
    [InlineData("DE89370400440532013000", true)]
    public void Comprueba_el_IBAN(string iban, bool valido) => Assert.Equal(valido, Iban.EsValido(iban));

    [Fact]
    public void El_IBAN_se_imprime_en_grupos_de_cuatro() => Assert.Equal("ES91 2100 0418 4502 0005 1332", Iban.Agrupar("es9121000418450200051332"));

    [Theory]
    [InlineData("  GARCÍA   Núñez ", "garcia nunez")]
    [InlineData("Muñoz & Hijos, S.L.", "munoz & hijos, s.l.")]
    [InlineData(null, "")]
    public void Se_busca_sin_tildes_ni_mayusculas(string? texto, string esperado) => Assert.Equal(esperado, Normalizador.ParaBuscar(texto));

    [Fact]
    public void Un_texto_largo_se_recorta_en_una_linea()
    {
        Assert.Equal("uno dos", Normalizador.UnaLinea("uno\r\n  dos", 500));
        Assert.Equal(10, Normalizador.UnaLinea("abcdefghijklmnop", 10).Length);
        Assert.EndsWith("…", Normalizador.UnaLinea(new string('a', 8) + "😀😀😀", 10), StringComparison.Ordinal);
    }
}

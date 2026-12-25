using System.Globalization;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio;
using FactuDesk.Dominio.Articulos;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Dominio.Identificadores;
using FactuDesk.Dominio.Impuestos;
using FactuDesk.Dominio.Series;
using FactuDesk.Dominio.Tiempo;

namespace FactuDesk.Aplicacion.Configuracion;

/// <summary>Datos del autónomo, impuestos, numeración y formas de pago.</summary>
public sealed class ServicioConfiguracion(IBaseDatos bd, IReloj reloj)
{
    public const int AnchoMaximoLogo = 600;
    private const int MaximoLogo = 2_000_000;

    public DatosEmisor? Emisor() => bd.Leer(s => s.Emisores.Vigente());

    /// <summary>Crea una versión nueva: las facturas ya emitidas siguen con los datos que tenían.</summary>
    public DatosEmisor GuardarEmisor(DatosEmisor datos)
    {
        ArgumentNullException.ThrowIfNull(datos);
        var limpio = datos with
        {
            NombreFiscal = datos.NombreFiscal.Trim(),
            NombreComercial = Vacio(datos.NombreComercial),
            Nif = Nif.Limpiar(datos.Nif),
            Direccion = datos.Direccion.Trim(),
            CodigoPostal = datos.CodigoPostal.Trim(),
            Localidad = datos.Localidad.Trim(),
            Provincia = datos.Provincia.Trim(),
            Telefono = Vacio(datos.Telefono),
            Email = Vacio(datos.Email),
            Web = Vacio(datos.Web),
            Iban = string.IsNullOrWhiteSpace(datos.Iban) ? null : Nif.Limpiar(datos.Iban),
            TextoPie = Vacio(datos.TextoPie),
            CreadoEn = reloj.Ahora,
        };
        var errores = limpio.Validar().ToList();
        if (Territorio.NoCubierto(limpio.Provincia) is { } motivo) errores.Add(new(nameof(DatosEmisor.Provincia), motivo));
        if (limpio.Logo is { Length: > MaximoLogo }) errores.Add(new(nameof(DatosEmisor.Logo), "El logotipo ocupa demasiado. Usa una imagen más pequeña."));
        ReglaNegocioException.SiHay(errores);

        return bd.Escribir(s =>
        {
            if (s.Emisores.Vigente() is { } actual)
            {
                if (actual.Nif != limpio.Nif && s.Facturas.Ejercicios().Count > 0)
                    throw new ReglaNegocioException("Ya hay facturas con otro NIF. Los datos de otra persona necesitan una instalación aparte.");
                if (SonIguales(actual, limpio)) return actual;
            }

            var id = s.Emisores.Insertar(limpio);
            s.Auditoria.Anotar("DATOS_EMISOR_CAMBIADOS", "emisor_version", id);
            return limpio with { Id = id };
        });
    }

    public PerfilFiscal Perfil() => bd.Leer(s => s.Preferencias().PerfilFiscal);

    public void GuardarPerfil(PerfilFiscal perfil)
    {
        ArgumentNullException.ThrowIfNull(perfil);
        if (perfil.AnioInicio is { } anio && (anio < 1950 || anio > reloj.Hoy.Year)) throw new ReglaNegocioException([new(nameof(perfil.AnioInicio), "Revisa el año en que empezaste.")]);
        bd.Escribir(s =>
        {
            s.Preferencias().PerfilFiscal = perfil;
            if (s.Catalogos.Tratamientos().FirstOrDefault(t => t.Codigo == perfil.TratamientoHabitual) is { Visible: false } t) s.Catalogos.CambiarVisibilidad(t.Id, true);
            s.Auditoria.Anotar("PERFIL_FISCAL_CAMBIADO");
        });
    }

    public T Preferencia<T>(Func<Preferencias, T> leer) => bd.Leer(s => leer(s.Preferencias()));

    public void Cambiar(Action<Preferencias> cambio) => bd.Escribir(s => cambio(s.Preferencias()));

    public IReadOnlyList<TratamientoFiscal> Tratamientos(bool soloVisibles = false) =>
        bd.Leer(s => s.Catalogos.Tratamientos()) is var todos && soloVisibles ? [.. todos.Where(t => t.Visible && t.VigenteEn(reloj.Hoy))] : todos;

    public void MostrarTratamiento(long id, bool visible) => bd.Escribir(s =>
    {
        var habitual = s.Preferencias().PerfilFiscal.TratamientoHabitual;
        if (!visible && s.Catalogos.Tratamientos().Any(t => t.Id == id && t.Codigo == habitual)) throw new ReglaNegocioException("Es el IVA que usas casi siempre. Elige antes otro como habitual.");
        s.Catalogos.CambiarVisibilidad(id, visible);
    });

    public IReadOnlyList<Unidad> Unidades() => bd.Leer(s => s.Catalogos.Unidades());

    public IReadOnlyList<FormaPago> FormasPago(bool soloActivas = true) => bd.Leer(s => s.Catalogos.FormasPago()).Where(f => f.Activa || !soloActivas).ToList();

    public void GuardarFormaPago(FormaPago forma)
    {
        ArgumentNullException.ThrowIfNull(forma);
        if (string.IsNullOrWhiteSpace(forma.Nombre)) throw new ReglaNegocioException([new(nameof(forma.Nombre), "Escribe el nombre.")]);
        if (forma.DiasVencimiento is < 0 or > 365) throw new ReglaNegocioException([new(nameof(forma.DiasVencimiento), "Entre 0 y 365 días.")]);
        bd.Escribir(s =>
        {
            if (!forma.Activa && s.Preferencias().FormaPagoHabitual == forma.Id) throw new ReglaNegocioException("Es la forma de pago habitual. Elige antes otra.");
            s.Catalogos.GuardarFormaPago(forma with { Nombre = forma.Nombre.Trim(), TextoFactura = string.IsNullOrWhiteSpace(forma.TextoFactura) ? forma.Nombre.Trim() : forma.TextoFactura.Trim() });
        });
    }

    public IReadOnlyList<Serie> Series() => bd.Leer(s => s.Series.Listar());

    /// <summary>
    /// Prepara la numeración del año. Si ya ha facturado este año con otro programa, la serie empieza en el número siguiente al último.
    /// </summary>
    public void PrepararNumeracion(string prefijo, int ultimaDeEsteAnio) => bd.Escribir(s =>
    {
        var limpio = prefijo.Trim().ToUpperInvariant();
        if (!Serie.PrefijoValido(limpio)) throw new ReglaNegocioException([new(nameof(prefijo), "Solo letras mayúsculas sin tilde, números, guion y barra.")]);
        if (ultimaDeEsteAnio is < 0 or > 999_999) throw new ReglaNegocioException([new(nameof(ultimaDeEsteAnio), "Revisa el número de la última factura.")]);
        var anio = reloj.Hoy.Year;
        var actual = s.Series.Predeterminada(UsoSerie.Factura, anio);
        if (actual is not null && s.Series.Usada(actual.Id))
        {
            if (actual.Prefijo != limpio || actual.SiguienteNumero != ultimaDeEsteAnio + 1) throw new ReglaNegocioException("Ya hay facturas con esta numeración: no se puede cambiar. Crea otra serie.");
            return;
        }

        var nueva = new Serie
        {
            Id = actual?.Id ?? 0, Uso = UsoSerie.Factura, Prefijo = limpio, Ejercicio = anio, Codigo = Serie.ComponerCodigo(limpio, anio),
            PrimerNumero = ultimaDeEsteAnio + 1, SiguienteNumero = ultimaDeEsteAnio + 1, Predeterminada = true,
        };
        ComprobarCodigoLibre(s, nueva);
        if (actual is null) s.Series.Insertar(nueva);
        else s.Series.Actualizar(nueva);
        CrearLasQueFaltan(s, anio);
        s.Auditoria.Anotar("NUMERACION_PREPARADA", null, null, new { nueva.Codigo, nueva.SiguienteNumero });
    });

    /// <summary>Otra serie, por ejemplo para un local o una actividad distinta.</summary>
    public Serie CrearSerie(UsoSerie uso, string prefijo, int primerNumero) => bd.Escribir(s =>
    {
        var limpio = prefijo.Trim().ToUpperInvariant();
        if (!Serie.PrefijoValido(limpio)) throw new ReglaNegocioException([new(nameof(prefijo), "Solo letras mayúsculas sin tilde, números, guion y barra.")]);
        if (primerNumero is < 1 or > 999_999) throw new ReglaNegocioException([new(nameof(primerNumero), "Revisa el primer número.")]);
        var anio = reloj.Hoy.Year;
        var serie = new Serie { Uso = uso, Prefijo = limpio, Ejercicio = anio, Codigo = Serie.ComponerCodigo(limpio, anio), PrimerNumero = primerNumero, SiguienteNumero = primerNumero };
        ComprobarCodigoLibre(s, serie);
        var id = s.Series.Insertar(serie);
        s.Auditoria.Anotar("SERIE_CREADA", "serie", id, new { serie.Codigo });
        return serie with { Id = id };
    });

    public void CambiarSerie(long id, bool predeterminada, bool activa) => bd.Escribir(s =>
    {
        var serie = s.Series.Obtener(id) ?? throw new ReglaNegocioException("Esa numeración ya no existe.");
        if (serie.Predeterminada && !predeterminada) throw new ReglaNegocioException("Siempre tiene que haber una numeración habitual. Marca otra en su lugar.");
        if (!activa && predeterminada) throw new ReglaNegocioException("La numeración habitual no se puede retirar. Marca antes otra.");
        s.Series.Actualizar(serie with { Predeterminada = predeterminada, Activa = activa });
    });

    /// <summary>La serie habitual del año para ese uso. En enero se crea sola, con el prefijo del año anterior.</summary>
    internal static Serie SerieDelAnio(ISesion s, UsoSerie uso, int anio)
    {
        if (s.Series.Predeterminada(uso, anio) is { } serie) return serie;
        CrearLasQueFaltan(s, anio);
        return s.Series.Predeterminada(uso, anio)!;
    }

    /// <summary>Todas las numeraciones que pudieron usarse en un año: las habituales y las demás que seguían en uso el anterior.</summary>
    public static void PrepararAnio(ISesion s, int anio)
    {
        ArgumentNullException.ThrowIfNull(s);
        CrearLasQueFaltan(s, anio);
        var todas = s.Series.Listar();
        foreach (var nueva in todas.Where(x => x.Activa && x.Ejercicio == anio - 1).Select(x => x.EnElAnio(anio) with { Predeterminada = false }))
            if (todas.All(x => x.Codigo != nueva.Codigo)) s.Series.Insertar(nueva);
    }

    /// <summary>El número que llevaría la próxima factura, sin reservarlo.</summary>
    public string ProximoNumero(UsoSerie uso) => bd.Leer(s =>
    {
        var anio = reloj.Hoy.Year;
        return s.Series.Predeterminada(uso, anio) is { } serie ? serie.Siguiente : new Serie { Codigo = Serie.ComponerCodigo(PrefijoHabitual(s, uso, anio), anio) }.Siguiente;
    });

    private static void CrearLasQueFaltan(ISesion s, int anio)
    {
        foreach (var uso in Enum.GetValues<UsoSerie>())
        {
            if (uso == UsoSerie.Simplificada || s.Series.Predeterminada(uso, anio) is not null) continue;
            var prefijo = PrefijoHabitual(s, uso, anio);
            s.Series.Insertar(new Serie { Uso = uso, Prefijo = prefijo, Ejercicio = anio, Codigo = Serie.ComponerCodigo(prefijo, anio), Predeterminada = true });
        }
    }

    private static string PrefijoHabitual(ISesion s, UsoSerie uso, int anio)
    {
        var todas = s.Series.Listar();
        var anterior = todas.Where(x => x.Uso == uso && x.Ejercicio < anio).OrderByDescending(x => x.Ejercicio).ThenByDescending(x => x.Predeterminada).FirstOrDefault();
        var prefijo = anterior?.Prefijo ?? uso switch { UsoSerie.Rectificativa => "R", UsoSerie.Presupuesto => "P", UsoSerie.Simplificada => "T", _ => "F" };

        // Si el usuario ya usa esa letra para otra cosa, se busca una libre: dos series no pueden dar el mismo número.
        while (todas.Any(x => x.Codigo == Serie.ComponerCodigo(prefijo, anio))) prefijo += uso switch { UsoSerie.Rectificativa => "R", UsoSerie.Presupuesto => "P", _ => "F" };
        return prefijo;
    }

    private static void ComprobarCodigoLibre(ISesion s, Serie nueva)
    {
        if (s.Series.Listar().FirstOrDefault(x => x.Codigo == nueva.Codigo && x.Id != nueva.Id) is { } otra)
            throw new ReglaNegocioException([new(nameof(Serie.Prefijo), string.Create(CultureInfo.InvariantCulture, $"Ya existe la numeración {otra.Codigo}."))]);
    }

    private static bool SonIguales(DatosEmisor a, DatosEmisor b) =>
        a with { Id = 0, CreadoEn = default, Logo = null } == b with { Id = 0, CreadoEn = default, Logo = null } && (a.Logo ?? []).AsSpan().SequenceEqual(b.Logo ?? []);

    private static string? Vacio(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}

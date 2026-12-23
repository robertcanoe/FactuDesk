using System.IO.Compression;
using System.Text;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Copias;
using FactuDesk.Infraestructura.BaseDatos;
using FactuDesk.Infraestructura.Copias;
using FactuDesk.Infraestructura.Seguridad;
using FactuDesk.Infraestructura.Sistema;

namespace FactuDesk.Infraestructura.Pruebas;

/// <summary>Un ordenador con su usuario de Windows, sus datos y sus discos.</summary>
internal sealed class Equipo : IDisposable
{
    public Equipo(string usuario = "ana", bool dePruebas = true, string? datos = null, bool estrenar = true)
    {
        Datos = new CarpetaDatos(datos ?? Path.Combine(Carpeta.Ruta, "datos"));
        Protector = new ProtectorDePrueba(usuario);
        Claves = new AlmacenClaves(Datos, Protector);
        Edicion = new EdicionPrograma(dePruebas, "1.0.0");
        Copias = new ServicioCopias(Bd, Claves, Datos, new Nubes(), Edicion, Reloj);
        Almacen = new AlmacenDatos(Datos, Claves, Bd, Copias, Reloj);
        if (!estrenar) return;
        Hoja = Almacen.Crear();
        E = new Entorno(bd: Bd, reloj: Reloj);
    }

    public CarpetaTemporal Carpeta { get; } = new();
    public CarpetaDatos Datos { get; }
    public ProtectorDePrueba Protector { get; }
    public AlmacenClaves Claves { get; }
    public EdicionPrograma Edicion { get; }
    public BaseDatosActual Bd { get; } = new();
    public ServicioCopias Copias { get; }
    public AlmacenDatos Almacen { get; }
    public RelojMovil Reloj { get; } = new();
    public string Hoja { get; } = "";
    public Entorno E { get; } = null!;
    public DateOnly? Restaurada { get; private set; }

    public string Usb(string nombre = "usb")
    {
        var ruta = Carpeta.En(nombre);
        Directory.CreateDirectory(ruta);
        return ruta;
    }

    /// <summary>En Linux ningún disco es extraíble: se marca como tal para probar su comportamiento.</summary>
    public DestinoCopia ConectarUsb(string nombre = "usb")
    {
        var d = Copias.GuardarDestino(Usb(nombre));
        Bd.Escribir(s => s.Copias.GuardarDestino(d with { Tipo = TipoDestino.Usb }));
        return d;
    }

    public void Restaurar(string copia, string hoja) => Copias.Restaurar(copia, hoja, (_, dia) => Restaurada = dia);

    public void Dispose()
    {
        Bd.Dispose();
        Carpeta.Dispose();
    }
}

/// <summary>Un disco que deja de responder cuando se ha escrito una parte.</summary>
internal sealed class DiscoQueFalla(string ruta, int cabe, int error) : MemoryStream
{
    private readonly FileStream _archivo = new(ruta, FileMode.Create, FileAccess.Write, FileShare.None);

    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        if (_archivo.Length + buffer.Length > cabe) throw new IOException("a propósito", error);
        _archivo.Write(buffer);
        _archivo.Flush();
    }

    protected override void Dispose(bool disposing)
    {
        _archivo.Dispose();
        base.Dispose(disposing);
    }
}

public class CopiasPruebas
{
    private static string Hacer(Equipo e)
    {
        var r = e.Copias.Hacer(OrigenCopia.Manual);
        Assert.Empty(r.Problemas);
        return r.Hechas[0].Ruta;
    }

    [Fact]
    public void Se_rompe_el_ordenador_y_se_recupera_todo_en_otro_con_el_USB_y_la_hoja()
    {
        using var viejo = new Equipo();
        viejo.ConectarUsb();
        var f = viejo.E.Emitir(viejo.E.Borrador(viejo.E.Norte, viejo.E.Linea("1", "100")));
        viejo.E.Cobrar(f.Id, "2027-01-15", "50");
        viejo.E.Borrador(viejo.E.Marta, viejo.E.Linea("1", "7"));
        var pdf = viejo.E.Facturas.PdfOriginal(f.Id);
        var copia = Hacer(viejo);
        Assert.StartsWith(viejo.Usb(), copia, StringComparison.Ordinal);
        Assert.Equal("FactuDesk (pruebas) 2027-01-15 1020.copia", Path.GetFileName(copia));

        using var nuevo = new Equipo("otra persona", estrenar: false);
        Assert.Equal(EstadoDatos.SinEstrenar, nuevo.Almacen.Revisar());
        var resumen = ServicioCopias.Leer(copia).Manifiesto;
        Assert.Equal((1, "F-2027-0001", true), (resumen.Facturas, Assert.Single(resumen.UltimosNumeros), resumen.DePruebas));
        nuevo.Restaurar(copia, viejo.Hoja.ToLowerInvariant().Replace("-", " ", StringComparison.Ordinal));
        Assert.Equal(new DateOnly(2027, 1, 15), nuevo.Restaurada);

        using var e = new Entorno(conDatos: false, bd: nuevo.Bd, reloj: nuevo.Reloj);
        Assert.Equal((56m, "Ana Ejemplo Ficticio"), (e.Cobros.Pendiente(f.Id), e.Configuracion.Emisor()!.NombreFiscal)); // 121 − 15 de retención − 50 cobrados
        Assert.Equal(pdf, e.Facturas.PdfOriginal(f.Id));
        Assert.Single(e.Facturas.Listar(new FiltroFacturas { Vista = VistaFacturas.Borradores }));
        Assert.True(e.Integridad.Comprobar().Correcto);

        // En el ordenador nuevo se abre sola, sin volver a pedir la hoja.
        nuevo.Bd.Poner(null);
        Assert.Equal(EstadoDatos.Disponibles, nuevo.Almacen.Revisar());
        nuevo.Almacen.Abrir();
        Assert.Equal("Ana Ejemplo Ficticio", nuevo.Bd.Leer(s => s.Emisores.Vigente())!.NombreFiscal);
    }

    [Fact]
    public void Sin_la_hoja_correcta_la_copia_no_se_abre_ni_se_toca_nada()
    {
        using var e = new Equipo();
        var copia = Hacer(e);
        e.E.Emitir(e.E.Borrador(e.E.Norte, e.E.Linea("1", "100")));
        Assert.Throws<ClaveIncorrectaException>(() => e.Restaurar(copia, ClaveRecuperacion.Generar()));
        Assert.Throws<ClaveIncorrectaException>(() => e.Copias.Comprobar(copia, "mal escrita"));
        Assert.Single(e.E.Facturas.Listar(new FiltroFacturas()));
        Assert.Equal(0, e.Copias.Comprobar(copia, e.Hoja).Manifiesto.Facturas);
    }

    [Fact]
    public void La_copia_no_revela_nada_a_quien_encuentre_el_USB()
    {
        using var e = new Equipo();
        e.E.Emitir(e.E.Borrador(e.E.Norte, e.E.Linea("1", "100", descripcion: "Trabajo confidencial")));
        var contenido = File.ReadAllBytes(Hacer(e));
        var texto = Encoding.Latin1.GetString(contenido) + Encoding.UTF8.GetString(contenido);
        foreach (var secreto in (string[])["Ana Ejemplo", "89890001K", "Estudio Norte", "B12345674", "confidencial", "SQLite format 3", ClaveRecuperacion.Limpiar(e.Hoja), e.Hoja]) Assert.DoesNotContain(secreto, texto, StringComparison.OrdinalIgnoreCase);
        using var zip = new ZipArchive(new MemoryStream(contenido));
        Assert.Equal(["facturacion.db", "manifiesto.json", "clave.json", "LEEME.txt"], zip.Entries.Select(x => x.FullName));
        using var leeme = new StreamReader(zip.GetEntry("LEEME.txt")!.Open());
        Assert.Contains("hoja de recuperación", leeme.ReadToEnd(), StringComparison.Ordinal);
    }

    [Fact]
    public void Restaurar_guarda_antes_lo_que_habia_y_se_puede_volver_atras()
    {
        using var e = new Equipo();
        var antigua = Hacer(e);
        e.Reloj.Poner("2027-01-20");
        e.E.Emitir(e.E.Borrador(e.E.Norte, e.E.Linea("1", "100")));
        e.Restaurar(antigua, e.Hoja);
        Assert.Empty(e.E.Facturas.Listar(new FiltroFacturas()));

        var previa = ServicioCopias.Listar(e.Datos.Copias)[0];
        Assert.Equal((1, new DateOnly(2027, 1, 20)), (previa.Manifiesto.Facturas, DateOnly.FromDateTime(previa.Manifiesto.CreadaEn.Date)));
        e.Restaurar(previa.Ruta, e.Hoja);
        Assert.Single(e.E.Facturas.Listar(new FiltroFacturas()));
        Assert.Equal(["clave.dat", "copias", "facturacion.db", "recuperacion.json", "temporal"], Directory.GetFileSystemEntries(e.Datos.Raiz).Select(Path.GetFileName).Where(n => !n!.EndsWith("-wal", StringComparison.Ordinal) && !n.EndsWith("-shm", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("datos")]
    [InlineData("manifiesto")]
    [InlineData("cortada")]
    [InlineData("otra cosa")]
    public void Una_copia_danada_se_rechaza_y_los_datos_siguen_igual(string dano)
    {
        using var e = new Equipo();
        var copia = Hacer(e);
        e.E.Emitir(e.E.Borrador(e.E.Norte, e.E.Linea("1", "100")));
        var mala = e.Carpeta.En("mala.copia");
        File.Copy(copia, mala);
        switch (dano)
        {
            case "datos":
                Cambiar(mala, "facturacion.db", b => { b[5000] ^= 1; return b; });
                break;
            case "manifiesto":
                Cambiar(mala, "manifiesto.json", b => Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(b).Replace("\"facturas\": 0", "\"facturas\": 9", StringComparison.Ordinal)));
                break;
            case "cortada":
                File.WriteAllBytes(mala, File.ReadAllBytes(copia)[..20_000]);
                break;
            default:
                File.WriteAllText(mala, "hola");
                break;
        }

        Assert.Throws<CopiaException>(() => e.Restaurar(mala, e.Hoja));
        Assert.Single(e.E.Facturas.Listar(new FiltroFacturas()));
        e.E.Emitir(e.E.Borrador(e.E.Norte, e.E.Linea("1", "1"))); // Y se puede seguir trabajando
    }

    [Fact]
    public void Si_la_restauracion_falla_a_mitad_todo_vuelve_a_su_sitio()
    {
        using var viejo = new Equipo();
        var copia = Hacer(viejo);
        using var e = new Equipo("beto");
        e.E.Emitir(e.E.Borrador(e.E.Norte, e.E.Linea("1", "100")));
        Assert.Throws<InvalidOperationException>(() => e.Copias.Restaurar(copia, viejo.Hoja, (_, _) => throw new InvalidOperationException("fallo a propósito")));
        Assert.Single(e.E.Facturas.Listar(new FiltroFacturas()));
        e.Bd.Poner(null);
        Assert.Equal(EstadoDatos.Disponibles, e.Almacen.Revisar());
        e.Almacen.Abrir();
        Assert.Single(e.E.Facturas.Listar(new FiltroFacturas()));
    }

    /// <summary>
    /// Se corta después de cada paso, como si se fuera la luz, y se vuelve a abrir el programa. O todo es lo de antes, o todo es lo de la copia
    /// <b>y consta que hay que comprobar qué se hizo después</b>: sin eso se repetirían números de factura.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)] // Restaurar una copia antigua en el mismo ordenador: la clave de los datos es la misma
    public void Si_se_va_la_luz_en_cualquier_paso_de_la_restauracion_los_datos_estan_enteros(bool mismosDatos)
    {
        using var viejo = new Equipo();
        viejo.E.Emitir(viejo.E.Borrador(viejo.E.Norte, viejo.E.Linea("1", "100")));
        var copia = Hacer(viejo);
        using var otro = mismosDatos ? null : new Equipo();
        var actual = otro ?? viejo;
        for (var i = actual.E.Facturas.Listar(new FiltroFacturas()).Count; i < 3; i++) actual.E.Emitir(actual.E.Borrador(actual.E.Norte, actual.E.Linea("1", "100")));
        var hojaActual = mismosDatos ? viejo.Almacen.CambiarRecuperacion() : actual.Hoja;
        actual.Bd.Poner(null);

        var (antes, despues) = (0, 0);
        for (var corte = 0; ; corte++)
        {
            // Unos datos iguales para cada corte
            using var carpeta = new CarpetaTemporal();
            foreach (var archivo in Directory.GetFiles(actual.Datos.Raiz)) File.Copy(archivo, carpeta.En(Path.GetFileName(archivo)));
            using var e = new Equipo(datos: carpeta.Ruta, estrenar: false);
            var trabajo = Path.Combine(e.Datos.Temporal, "trabajo");
            Directory.CreateDirectory(trabajo);
            var (_, nueva, clave, sobre) = e.Copias.PrepararRestaurada(copia, viejo.Hoja, trabajo, (s, dia) => s.Preferencias().ConciliacionDesde = dia);
            var pasos = e.Copias.PasosDelCambio(nueva, clave, sobre, Path.Combine(e.Datos.Temporal, "anterior-x"));
            if (corte > pasos.Count) break;
            foreach (var paso in pasos.Take(corte)) paso();

            using var otraVez = new Equipo(datos: carpeta.Ruta, estrenar: false);
            Assert.Equal(EstadoDatos.Disponibles, otraVez.Almacen.Revisar());
            otraVez.Almacen.Abrir();
            var (facturas, comprobar, hoja) = otraVez.Bd.Leer(s => (s.Facturas.Emitidas().Count, s.Preferencias().ConciliacionDesde, s.Preferencias().ClaveRecuperacion));
            var esLoDeLaCopia = comprobar is not null;
            Assert.Equal((esLoDeLaCopia ? 1 : 3, esLoDeLaCopia ? viejo.Hoja : hojaActual), (facturas, hoja));
            Assert.Equal(otraVez.Claves.Abrir(), otraVez.Claves.Sobre().Abrir(hoja!)); // La hoja que se imprime es la que abre los datos
            Assert.False(Directory.Exists(otraVez.Datos.Temporal));
            Assert.Equal(["clave.dat", "facturacion.db", "recuperacion.json"], Directory.GetFiles(carpeta.Ruta).Select(a => Path.GetFileName(a)!).Where(a => !a.StartsWith("facturacion.db-", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
            (antes, despues) = esLoDeLaCopia ? (antes, despues + 1) : (antes + 1, despues);
        }

        Assert.True(antes > 0 && despues > 0, $"{antes} con lo de antes y {despues} con lo de la copia");
    }

    /// <summary>Lo mismo, pero el que falla es el disco y el programa sigue abierto.</summary>
    [Fact]
    public void Si_falla_el_disco_en_cualquier_paso_se_sigue_con_los_datos_de_antes()
    {
        using var viejo = new Equipo();
        var copia = Hacer(viejo);
        using var e = new Equipo("beto");
        for (var fallo = 0; ; fallo++)
        {
            var trabajo = Path.Combine(e.Datos.Temporal, $"trabajo{fallo}");
            Directory.CreateDirectory(trabajo);
            var (_, nueva, clave, sobre) = e.Copias.PrepararRestaurada(copia, viejo.Hoja, trabajo, (s, dia) => s.Preferencias().ConciliacionDesde = dia);
            var apartada = Path.Combine(e.Datos.Temporal, $"anterior-{fallo}");
            var pasos = e.Copias.PasosDelCambio(nueva, clave, sobre, apartada);
            if (fallo > pasos.Count) break;
            Assert.Throws<IOException>(() => e.Copias.Cambiar([.. pasos.Take(fallo), () => throw new IOException("a propósito")], nueva, apartada));

            e.E.Emitir(e.E.Borrador(e.E.Norte, e.E.Linea("1", "100"))); // Y se puede seguir trabajando
            Assert.Equal(fallo + 1, e.E.Facturas.Listar(new FiltroFacturas()).Count);
        }

        e.Copias.Comprobar(Hacer(e), e.Hoja);
    }

    [Theory]
    [InlineData(unchecked((int)0x80070070), "no queda espacio")]
    [InlineData(unchecked((int)0x80070037), "se ha desconectado")]
    public void Si_se_llena_el_disco_o_se_quita_el_USB_a_mitad_se_dice_y_las_copias_anteriores_siguen_bien(int error, string motivo)
    {
        using var q = new Equipo();
        q.ConectarUsb();
        var buena = Hacer(q);
        q.E.Emitir(q.E.Borrador(q.E.Norte, q.E.Linea("1", "100")));
        var usb = q.Usb();
        var falla = new ServicioCopias(q.Bd, q.Claves, q.Datos, new Nubes(), q.Edicion, q.Reloj) { Crear = ruta => ruta.StartsWith(usb, StringComparison.Ordinal) ? new DiscoQueFalla(ruta, 20_000, error) : File.Create(ruta) };
        var r = falla.Hacer(OrigenCopia.Automatica);

        Assert.Contains(motivo, Assert.Single(r.Problemas), StringComparison.Ordinal);
        Assert.True(r.SoloEnEsteDisco);
        Assert.StartsWith(q.Datos.Copias, Assert.Single(r.Hechas).Ruta, StringComparison.Ordinal); // Mientras tanto, aquí
        Assert.Equal(["factudesk-destino.txt", Path.GetFileName(buena)], Directory.GetFiles(usb).Select(a => Path.GetFileName(a)!).OrderByDescending(a => a, StringComparer.Ordinal)); // Ni rastro de la que quedó a medias
        q.Copias.Comprobar(buena, q.Hoja);
        q.Copias.Comprobar(r.Hechas[0].Ruta, q.Hoja);
    }

    /// <summary>Un corte de luz justo al cambiar de hoja dejaría en el archivo una clave que nadie ha visto. Las copias siempre se abren con la que se imprime.</summary>
    [Fact]
    public void Las_copias_se_abren_siempre_con_la_hoja_que_imprime_el_programa()
    {
        using var q = new Equipo();
        q.Claves.CambiarRecuperacion(q.Claves.Abrir()); // Y se va la luz antes de anotarla y enseñarla
        q.Copias.Comprobar(Hacer(q), q.Hoja);
        Assert.Equal(q.Claves.Abrir(), q.Claves.Sobre().Abrir(q.Hoja));

        File.Delete(q.Datos.Recuperacion); // Alguien lo ha borrado
        q.Copias.Comprobar(Hacer(q), q.Hoja);

        // O se va al crear los datos, antes de que exista la hoja
        q.Bd.Escribir(s => s.Preferencias().ClaveRecuperacion = null);
        q.Bd.Poner(null);
        q.Almacen.Abrir();
        var hoja = q.Bd.Leer(s => s.Preferencias().ClaveRecuperacion)!;
        Assert.NotEqual(q.Hoja, hoja);
        q.Copias.Comprobar(Hacer(q), hoja);
    }

    [Fact]
    public void Un_USB_que_cambia_de_letra_o_se_turna_con_otro_se_reconoce()
    {
        using var e = new Equipo();
        var a = e.ConectarUsb("usb");
        Assert.NotNull(e.Copias.Localizar(a));

        // Se cambia el USB por otro que recibe la misma letra.
        Directory.Move(e.Usb(), e.Carpeta.En("en-el-cajon"));
        Assert.Null(e.Copias.Localizar(a));
        var b = e.ConectarUsb("usb");
        Assert.NotEqual(a.Id, b.Id);
        Assert.Null(e.Copias.Localizar(a));
        Assert.NotNull(e.Copias.Localizar(b));

        e.E.Emitir(e.E.Borrador(e.E.Norte, e.E.Linea("1", "100")));
        var r = e.Copias.Hacer(OrigenCopia.Automatica);
        Assert.Equal((1, 0, false), (r.Hechas.Count, r.Problemas.Count, r.SoloEnEsteDisco)); // Que falte el otro es lo normal: se turnan
        Assert.Equal(b.Id, e.Copias.GuardarDestino(e.Usb()).Id); // Elegir la misma carpeta otra vez no crea otro destino
    }

    [Fact]
    public void Si_el_USB_no_esta_se_guarda_aqui_y_se_dice()
    {
        using var e = new Equipo();
        e.ConectarUsb();
        Directory.Delete(e.Usb(), true);
        var r = e.Copias.Hacer(OrigenCopia.Automatica);
        Assert.True(r is { Correcta: true, SoloEnEsteDisco: true });
        Assert.Contains("no está conectado", Assert.Single(r.Problemas), StringComparison.Ordinal);
        Assert.StartsWith(e.Datos.Copias, r.Hechas.Single().Ruta, StringComparison.Ordinal);
        Assert.False(e.Bd.Leer(s => s.Copias.Ultimas(1))[0].Correcta); // Queda anotado para avisar en Inicio
    }

    /// <summary>Quien conecta el USB al día siguiente no tiene que acordarse de nada más.</summary>
    [Fact]
    public void La_copia_que_se_quedo_aqui_sale_sola_cuando_vuelve_el_USB()
    {
        using var e = new Equipo();
        e.ConectarUsb();
        e.E.Emitir(e.E.Borrador(e.E.Norte, e.E.Linea("1", "100")));
        var usb = e.Usb();
        Directory.Move(usb, e.Carpeta.En("en-el-cajon"));
        Assert.True(e.Copias.Hacer(OrigenCopia.Automatica).SoloEnEsteDisco);
        Assert.Null(e.Bd.Leer(s => s.Copias.UltimaEnDestino()));
        Assert.False(e.Copias.Toca(alCerrar: true)); // Nada ha cambiado y sigue sin estar

        Directory.Move(e.Carpeta.En("en-el-cajon"), usb);
        Assert.True(e.Copias.Toca(alCerrar: true));
        Assert.False(e.Copias.Toca(alCerrar: false)); // Si está pero falla, no se insiste a cada rato
        e.Reloj.Ahora = e.Reloj.Ahora.AddHours(2);
        Assert.True(e.Copias.Toca(alCerrar: false));
        Assert.False(e.Copias.Hacer(OrigenCopia.Automatica).SoloEnEsteDisco);
        Assert.NotNull(e.Bd.Leer(s => s.Copias.UltimaEnDestino()));
        Assert.False(e.Copias.Toca(alCerrar: true));
    }

    [Fact]
    public void Una_carpeta_que_se_sube_a_internet_no_se_acepta()
    {
        using var e = new Equipo();
        foreach (var nube in (string[])["OneDrive", "OneDrive - Empresa SL", "Dropbox", "Google Drive"])
            Assert.Contains("se quedan contigo", e.Copias.PorQueNoVale(e.Carpeta.En(nube, "copias")), StringComparison.Ordinal);
        Assert.Throws<CopiaException>(() => e.Copias.GuardarDestino(e.Carpeta.En("Dropbox")));
        Assert.Throws<CopiaException>(() => e.Copias.Hacer(OrigenCopia.Manual, e.Carpeta.En("Dropbox")));
        Assert.Null(e.Copias.PorQueNoVale(e.Carpeta.En("Mis copias")));
        Assert.NotNull(e.Copias.PorQueNoVale("relativa"));
        Assert.NotNull(e.Copias.PorQueNoVale(e.Datos.BaseDatos)); // Es un archivo
    }

    [Fact]
    public void Las_copias_de_pruebas_y_las_reales_no_se_mezclan()
    {
        using var pruebas = new Equipo();
        using var real = new Equipo(dePruebas: false);
        Assert.Contains("versión de pruebas", Assert.Throws<CopiaException>(() => real.Restaurar(Hacer(pruebas), pruebas.Hoja)).Message, StringComparison.Ordinal);
        Assert.Contains("datos reales", Assert.Throws<CopiaException>(() => pruebas.Restaurar(Hacer(real), real.Hoja)).Message, StringComparison.Ordinal);
        Assert.StartsWith("FactuDesk 2027", Path.GetFileName(Hacer(real)), StringComparison.Ordinal);
    }

    [Fact]
    public void Solo_se_copia_si_ha_cambiado_algo_y_cuando_toca()
    {
        using var e = new Equipo();
        Assert.True(e.Copias.Toca(alCerrar: true));
        Hacer(e);
        Assert.False(e.Copias.Toca(alCerrar: true));
        e.E.Borrador(e.E.Marta, e.E.Linea("1", "7"));
        Assert.True(e.Copias.Toca(alCerrar: true));
        Assert.False(e.Copias.Toca(alCerrar: false));
        e.Reloj.Ahora = e.Reloj.Ahora.AddHours(25);
        Assert.True(e.Copias.Toca(alCerrar: false));
        e.E.Configuracion.Cambiar(p => p.FrecuenciaCopia = FrecuenciaCopia.CadaSemana);
        Assert.False(e.Copias.Toca(alCerrar: true));
        e.Reloj.Ahora = e.Reloj.Ahora.AddDays(7);
        Assert.True(e.Copias.Toca(alCerrar: false));
        e.E.Configuracion.Cambiar(p => p.FrecuenciaCopia = FrecuenciaCopia.Nunca);
        Assert.False(e.Copias.Toca(alCerrar: true));
    }

    [Fact]
    public void Se_conservan_7_diarias_4_semanales_12_mensuales_y_todas_las_anuales()
    {
        var hoy = new DateTimeOffset(2030, 12, 31, 20, 0, 0, TimeSpan.FromHours(1));
        var fechas = Enumerable.Range(0, 365 * 4).SelectMany(d => new[] { hoy.AddDays(-d), hoy.AddDays(-d).AddHours(-5) }).ToList();
        var sobran = ServicioCopias.ASobrar(fechas).ToHashSet();
        var quedan = fechas.Where((_, i) => !sobran.Contains(i)).ToList();
        Assert.Contains(hoy, quedan);
        Assert.Equal(7, quedan.Count(f => (hoy - f).TotalDays < 7));
        Assert.Equal(4, quedan.Select(f => f.Year).Distinct().Count());
        Assert.InRange(quedan.Count, 20, 26);
        Assert.Equal(quedan.Count, quedan.Where((_, i) => !ServicioCopias.ASobrar(quedan).Contains(i)).Count()); // Repetirlo no borra más
        Assert.Empty(ServicioCopias.ASobrar([]));
    }

    [Fact]
    public void Al_limpiar_no_se_tocan_las_copias_de_otros()
    {
        using var e = new Equipo();
        using var otro = new Equipo("otro");
        var usb = e.ConectarUsb();
        var ajena = otro.Copias.Hacer(OrigenCopia.Manual, e.Usb()).Hechas.First(h => h.Ruta.StartsWith(e.Usb(), StringComparison.Ordinal)).Ruta;
        File.WriteAllText(Path.Combine(e.Usb(), "FactuDesk (pruebas) 2020-01-01 1000.copia"), "no es mía");
        for (var i = 0; i < 12; i++)
        {
            e.Reloj.Ahora = e.Reloj.Ahora.AddMinutes(90);
            Hacer(e);
        }

        Assert.True(File.Exists(ajena));
        Assert.True(File.Exists(Path.Combine(e.Usb(), "FactuDesk (pruebas) 2020-01-01 1000.copia")));
        Assert.InRange(ServicioCopias.Listar(e.Usb()).Count(c => c.Ruta != ajena), 1, 3); // De tantas en el mismo día queda la última de cada día
        Assert.NotNull(usb);
    }

    [Fact]
    public void La_copia_recien_hecha_no_se_borra_aunque_se_haya_atrasado_el_reloj()
    {
        using var e = new Equipo();
        e.ConectarUsb();
        Hacer(e);
        e.Reloj.Ahora = e.Reloj.Ahora.AddHours(-1); // Iba adelantado y se ha puesto en hora
        Assert.True(File.Exists(Hacer(e)));
    }

    /// <summary>Se restaura por error una copia vieja: lo único que tiene las últimas facturas es una copia hecha antes ese mismo día.</summary>
    [Fact]
    public void Una_copia_con_mas_facturas_que_la_ultima_no_se_borra()
    {
        using var e = new Equipo();
        e.ConectarUsb();
        var vieja = Hacer(e);
        e.Reloj.Ahora = e.Reloj.Ahora.AddDays(1);
        e.E.Emitir(e.E.Borrador(e.E.Norte, e.E.Linea("1", "100")));
        e.Restaurar(vieja, e.Hoja);
        for (var i = 0; i < 3; i++)
        {
            e.Reloj.Ahora = e.Reloj.Ahora.AddHours(1);
            Hacer(e);
        }

        Assert.Equal([0, 1, 0], ServicioCopias.Listar(e.Usb()).Select(c => c.Manifiesto.Facturas)); // La última, la que tiene la factura y la vieja
        Assert.Contains(ServicioCopias.Listar(e.Datos.Copias), c => c.Manifiesto.Facturas == 1);
    }

    [Fact]
    public void Dos_copias_en_el_mismo_minuto_no_se_pisan()
    {
        using var e = new Equipo();
        e.ConectarUsb();
        var a = Hacer(e);
        var b = Hacer(e);
        Assert.NotEqual(a, b);
        Assert.EndsWith("1020 (2).copia", b, StringComparison.Ordinal);
    }

    [Fact]
    public void Unos_datos_danados_no_se_tocan_y_se_puede_restaurar_encima()
    {
        using var e = new Equipo();
        var copia = Hacer(e);
        e.Bd.Poner(null);
        var bytes = File.ReadAllBytes(e.Datos.BaseDatos);
        for (var i = 8192; i < bytes.Length; i += 512) bytes[i] ^= 0xFF;
        File.WriteAllBytes(e.Datos.BaseDatos, bytes);
        Assert.Equal(EstadoDatos.Disponibles, e.Almacen.Revisar());
        Assert.Throws<DatosDanadosException>(e.Almacen.Abrir);
        Assert.Equal(bytes, File.ReadAllBytes(e.Datos.BaseDatos));

        e.Restaurar(copia, e.Hoja);
        Assert.NotNull(e.E.Configuracion.Emisor());
        Assert.Single(Directory.GetDirectories(e.Datos.Copias, "Datos anteriores *")); // Los dañados se guardan aparte
    }

    [Fact]
    public void Si_Windows_pierde_la_clave_basta_la_hoja()
    {
        using var e = new Equipo();
        e.Bd.Poner(null);
        using var mismoDisco = new Equipo("ana reinstalada", datos: e.Datos.Raiz, estrenar: false);
        Assert.Equal(EstadoDatos.FaltaLaClave, mismoDisco.Almacen.Revisar());
        Assert.Throws<ClaveIncorrectaException>(() => mismoDisco.Almacen.AbrirConRecuperacion(ClaveRecuperacion.Generar()));
        mismoDisco.Almacen.AbrirConRecuperacion(e.Hoja);
        Assert.NotNull(mismoDisco.Bd.Leer(s => s.Emisores.Vigente()));
    }

    [Fact]
    public void Con_una_hoja_nueva_las_copias_viejas_se_abren_con_la_vieja()
    {
        using var e = new Equipo();
        var antes = Hacer(e);
        e.E.Configuracion.Cambiar(p => p.HojaComprobada = true);
        var nueva = e.Almacen.CambiarRecuperacion();
        Assert.False(e.E.Configuracion.Preferencia(p => p.HojaComprobada));
        e.Reloj.Poner("2027-01-16");
        var despues = Hacer(e);
        e.Copias.Comprobar(antes, e.Hoja);
        e.Copias.Comprobar(despues, nueva);
        Assert.Throws<ClaveIncorrectaException>(() => e.Copias.Comprobar(despues, e.Hoja));
    }

    private static void Cambiar(string zip, string entrada, Func<byte[], byte[]> cambio)
    {
        using var z = ZipFile.Open(zip, ZipArchiveMode.Update);
        var e = z.GetEntry(entrada)!;
        byte[] contenido;
        using (var flujo = e.Open())
        using (var m = new MemoryStream())
        {
            flujo.CopyTo(m);
            contenido = m.ToArray();
        }

        e.Delete();
        using var nuevo = z.CreateEntry(entrada).Open();
        nuevo.Write(cambio(contenido));
    }

    /// <summary>
    /// Si algún día no hubiera FactuDesk, las facturas se tienen que poder abrir igual. Lo hace otro programa, en otro lenguaje y con otras
    /// bibliotecas, siguiendo docs/RECUPERACION.md. Necesita Python: solo se ejecuta donde está preparado (variable PYTHON_COPIAS).
    /// </summary>
    [Fact]
    public async Task Una_copia_se_abre_sin_el_programa_con_la_hoja()
    {
        var python = Environment.GetEnvironmentVariable("PYTHON_COPIAS");
        Assert.SkipUnless(python is not null, "Falta PYTHON_COPIAS");
        using var q = new Equipo();
        q.E.Emitir("2027-01-15", q.E.Norte, [q.E.Linea("1", "100")]);
        q.Copias.GuardarDestino(q.Usb());
        var copia = q.Copias.Hacer(OrigenCopia.Manual).Hechas[0].Ruta;
        var programa = Path.Combine(AppContext.BaseDirectory, "../../../../../herramientas/abrir_copia.py");

        async Task<(int Codigo, string Texto)> AbrirAsync(string clave, string salida)
        {
            var orden = new System.Diagnostics.ProcessStartInfo(python!, [programa, copia, salida]) { RedirectStandardOutput = true, RedirectStandardError = true };
            orden.Environment["CLAVE_RECUPERACION"] = clave;
            using var p = System.Diagnostics.Process.Start(orden)!;
            var texto = await p.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken) + await p.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
            await p.WaitForExitAsync(TestContext.Current.CancellationToken);
            return (p.ExitCode, texto);
        }

        var salida = q.Carpeta.En("abierta");
        var (codigo, texto) = await AbrirAsync(q.Hoja.ToLowerInvariant(), salida);
        Assert.True(codigo == 0, texto);
        Assert.Contains("1 facturas", texto, StringComparison.Ordinal);
        Assert.StartsWith("SQLite format 3", Encoding.ASCII.GetString(await File.ReadAllBytesAsync(Path.Combine(salida, "facturacion-sin-cifrar.db"), TestContext.Current.CancellationToken))[..15], StringComparison.Ordinal);
        Assert.Contains("F-2027-0001", File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(salida, "pdf", "2027")))), StringComparison.Ordinal);
        Assert.Single(Directory.GetFiles(Path.Combine(salida, "hacienda")));
        Assert.Contains("no abre esta copia", (await AbrirAsync("AAAAA-AAAAA-AAAAA-AAAAA-AAAAA", q.Carpeta.En("no"))).Texto, StringComparison.Ordinal);
    }
}

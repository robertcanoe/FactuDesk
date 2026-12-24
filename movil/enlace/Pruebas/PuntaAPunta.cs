using FactuDesk.Aplicacion.Cobros;
using FactuDesk.Dominio.Cobros;
using FactuDesk.Enlace.Cifrado;
using FactuDesk.Infraestructura.BaseDatos;

namespace FactuDesk.Enlace.Pruebas;

/// <summary>
/// La mitad del ordenador en la prueba de la cadena entera; la otra mitad es la app. Las lanza movil/punta-a-punta.sh, por orden, con el servidor ya en
/// marcha: <c>PUNTA_A_PUNTA</c> es la carpeta de trabajo, <c>SERVIDOR</c> su dirección y <c>CLAVE_INSTALACION</c> su clave.
/// </summary>
public class PuntaAPunta
{
    private static string Carpeta => Environment.GetEnvironmentVariable("PUNTA_A_PUNTA") ?? throw new InvalidOperationException("Se lanza con movil/punta-a-punta.sh");

    private static string Servidor => Environment.GetEnvironmentVariable("SERVIDOR")!;

    /// <summary>Cómo ve el móvil al servidor. Desde un emulador no es la misma dirección.</summary>
    private static string VistoDesdeElMovil => Environment.GetEnvironmentVariable("SERVIDOR_DESDE_EL_MOVIL") ?? Servidor;

    private static string Datos => Path.Combine(Carpeta, "FactuDeskPruebasDatos");

    private readonly ConsolaDePrueba _consola = new() { Clave = Environment.GetEnvironmentVariable("CLAVE_INSTALACION") ?? ServidorDePrueba.ClaveInstalacion };
    private readonly RelojMovil _reloj = new() { Ahora = new(2027, 4, 30, 10, 0, 0, TimeSpan.FromHours(2)) };

    private async Task<string> OrdenAsync(params string[] args)
    {
        var salida = await new Ordenes(new EntornoEnlace { CarpetaLocal = Carpeta, Protector = Ordenador.Protector, Consola = _consola, Reloj = _reloj, EntrePreguntas = TimeSpan.FromMilliseconds(200) })
            .EjecutarAsync(args, TestContext.Current.CancellationToken);
        var texto = _consola.Tomar();
        TestContext.Current.SendDiagnosticMessage($"{string.Join(' ', args)}\n{texto}");
        Assert.Equal(0, salida);
        return texto;
    }

    [Fact(Explicit = true)]
    public async Task Uno_FactuDesk_publica_y_ensena_el_codigo()
    {
        // Los datos los hace el código congelado de FactuDesk, con sus PDF de verdad
        using (var e = Escenarios.JuegoDeDatos(new Infraestructura.Pdf.GeneradorPdf()))
        {
            var (ruta, clave) = e.Copiar();
            Directory.CreateDirectory(Datos);
            File.Move(ruta, Path.Combine(Datos, "facturacion.db"));
            File.WriteAllBytes(Path.Combine(Datos, "clave.dat"), Ordenador.Protector.Proteger(clave));
        }

        await OrdenAsync("activar", Servidor + "/", "--sustituir");
        await EnsenarCodigoAsync();
    }

    /// <summary>Suelto, para probar con un móvil de verdad: otro código, con lo que dejó publicado el primer paso.</summary>
    [Fact(Explicit = true)]
    public Task Suelto_Ensena_otro_codigo() => EnsenarCodigoAsync();

    /// <summary>Suelto, para probar con un móvil de verdad: recoge los cobros que se hayan apuntado en él.</summary>
    [Fact(Explicit = true)]
    public async Task Suelto_Recoge_lo_que_haya()
    {
        await OrdenAsync("sincronizar");
        await OrdenAsync("estado");
    }

    private async Task EnsenarCodigoAsync()
    {
        File.Delete(Path.Combine(Carpeta, "codigo.txt"));
        // «emparejar» se queda esperando al móvil. Aquí se deja el código escrito para que lo lea él
        _consola.AlVerElQr = qr =>
        {
            var c = CodigoConexion.Leer(qr);
            File.WriteAllText(Path.Combine(Carpeta, "codigo.txt"), c with { Servidor = new Uri(VistoDesdeElMovil) } is var visto ? visto.Texto : "");
            return Task.CompletedTask;
        };
        using var limite = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var emparejar = new Ordenes(new EntornoEnlace { CarpetaLocal = Carpeta, Protector = Ordenador.Protector, Consola = _consola, Reloj = _reloj, EntrePreguntas = TimeSpan.FromMilliseconds(200) }).EjecutarAsync(["emparejar"], limite.Token);
        while (!File.Exists(Path.Combine(Carpeta, "codigo.txt"))) await Task.Delay(50, TestContext.Current.CancellationToken);
        await limite.CancelAsync(); // El código sigue valiendo diez minutos aunque se cierre la ventana
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => emparejar);
    }

    /// <summary>FactuDesk, con los datos que dejó el paso anterior.</summary>
    private Entorno Abrir()
    {
        var bd = new BaseDatosSqlite(Path.Combine(Datos, "facturacion.db"), Ordenador.Protector.Desproteger(File.ReadAllBytes(Path.Combine(Datos, "clave.dat"))), _reloj);
        return new Entorno(conDatos: false, bd: bd, reloj: _reloj);
    }

    [Fact(Explicit = true)]
    public async Task Dos_FactuDesk_tiene_los_cobros_que_se_apuntaron_en_el_movil()
    {
        Assert.Contains("2 órdenes nuevas del móvil", await OrdenAsync("sincronizar"), StringComparison.Ordinal);
        Assert.Contains("Móviles conectados", await OrdenAsync("estado"), StringComparison.Ordinal);
        using var e = Abrir();
        foreach (var (numero, importe, queda) in new[] { ("F-2027-0008", 100m, 430m), ("F-2027-0003", 256m, 0m) })
        {
            var f = e.Factura(numero);
            var cobro = Assert.Single(e.Cobros.De(f.Id), c => c.Referencia == "Apuntado en el móvil");
            Assert.Equal((importe, ClaseCobro.Cobro, queda), (cobro.Importe, cobro.Clase, f.Pendiente));
        }

        Assert.Equal(837m, e.Pendiente()); // Los 1.193,00 de antes, menos los dos cobros
        Assert.True(e.Integridad.Comprobar().Correcto);
    }

    [Fact(Explicit = true)]
    public async Task Tres_Quita_el_cobro_deshecho_y_pregunta_por_el_que_ya_constaba()
    {
        // Mientras el móvil lo apuntaba, alguien lo ha cobrado también en la ventana de FactuDesk
        using (var e = Abrir()) e.Cobros.Registrar(new PeticionCobro(Guid.NewGuid(), e.Factura("F-2027-0007").Id, 407, new(2027, 4, 30), 1), confirmado: true);
        var salida = await OrdenAsync("sincronizar");
        Assert.Contains("2 órdenes nuevas del móvil", salida, StringComparison.Ordinal);
        Assert.Contains("1 cobro espera una respuesta en el móvil", salida, StringComparison.Ordinal);
        using var despues = Abrir();
        Assert.Equal((530m, 0m, 530m), (despues.Factura("F-2027-0008").Pendiente, despues.Factura("F-2027-0007").Pendiente, despues.Pendiente()));
    }

    [Fact(Explicit = true)]
    public async Task Cuatro_Con_la_respuesta_no_cambia_ningun_importe()
    {
        Assert.Contains("1 orden nueva del móvil", await OrdenAsync("sincronizar"), StringComparison.Ordinal);
        Assert.DoesNotContain("respuesta", await OrdenAsync("estado"), StringComparison.Ordinal);
        Assert.Contains("Todo al día", await OrdenAsync("sincronizar"), StringComparison.Ordinal);
        using var e = Abrir();
        Assert.Equal(407m, Assert.Single(e.Cobros.De(e.Factura("F-2027-0007").Id)).Importe);
        Assert.True(Assert.Single(e.Cobros.De(e.Factura("F-2027-0008").Id)).Anulado);
        Assert.Equal(530m, e.Pendiente());
        Assert.True(e.Integridad.Comprobar().Correcto);
    }
}

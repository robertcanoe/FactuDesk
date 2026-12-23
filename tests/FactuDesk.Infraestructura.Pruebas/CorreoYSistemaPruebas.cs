using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using FactuDesk.Aplicacion.Configuracion;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Aplicacion.Correo;
using FactuDesk.Infraestructura.Correo;
using FactuDesk.Infraestructura.Pdf;
using FactuDesk.Infraestructura.Sistema;
using MimeKit;

namespace FactuDesk.Infraestructura.Pruebas;

/// <summary>Servidor SMTP mínimo, en este mismo equipo, para comprobar qué sale de verdad por el cable.</summary>
internal sealed class ServidorSmtp : IDisposable
{
    private readonly TcpListener _escucha = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _fin = new();

    public ServidorSmtp()
    {
        Certificado = CertificadosDePrueba.Propio("localhost");
        _escucha.Start();
        _ = Task.Run(async () =>
        {
            while (!_fin.IsCancellationRequested) _ = Atender(await _escucha.AcceptTcpClientAsync(_fin.Token));
        });
    }

    public System.Security.Cryptography.X509Certificates.X509Certificate2 Certificado { get; }
    public int Puerto => ((IPEndPoint)_escucha.LocalEndpoint).Port;
    public bool TlsDirecto { get; init; } = true;
    public bool OfreceStartTls { get; init; } = true;
    public string Contrasena { get; init; } = "secreta";
    public bool RechazaDestino { get; init; }
    public bool SeCortaTrasRecibir { get; init; }
    public List<string> EnClaro { get; } = [];
    public List<MimeMessage> Recibidos { get; } = [];

    public CuentaCorreo Cuenta => new() { Servidor = "localhost", Puerto = Puerto, Seguridad = TlsDirecto ? SeguridadCorreo.Tls : SeguridadCorreo.Starttls, Usuario = "ana@ejemplo.example", RemitenteNombre = "Ana Ejemplo", RemitenteEmail = "ana@ejemplo.example" };

    public EnviadorSmtp Enviador => new((_, c, _, _) => c?.GetCertHashString() == Certificado.Thumbprint);

    public void Dispose()
    {
        _fin.Cancel();
        _escucha.Dispose();
        _fin.Dispose();
        Certificado.Dispose();
    }

    private async Task Atender(TcpClient conexion)
    {
        using (conexion)
        {
            Stream flujo = conexion.GetStream();
            var cifrado = false;
            async Task Cifrar()
            {
                var tls = new SslStream(flujo);
                await tls.AuthenticateAsServerAsync(Certificado);
                (flujo, cifrado) = (tls, true);
            }

            if (TlsDirecto) await Cifrar();
            async Task Decir(string t) => await flujo.WriteAsync(Encoding.ASCII.GetBytes(t + "\r\n"));
            await Decir("220 hola");
            while (await Linea(flujo) is { } l)
            {
                if (!cifrado) EnClaro.Add(l);
                if (l.StartsWith("EHLO", StringComparison.Ordinal)) await Decir(cifrado ? "250-localhost\r\n250 AUTH PLAIN" : OfreceStartTls ? "250-localhost\r\n250 STARTTLS" : "250 localhost");
                else if (l == "STARTTLS")
                {
                    await Decir("220 adelante");
                    await Cifrar();
                }
                else if (l.StartsWith("AUTH PLAIN ", StringComparison.Ordinal)) await Decir(Encoding.UTF8.GetString(Convert.FromBase64String(l[11..])).EndsWith("\0" + Contrasena, StringComparison.Ordinal) ? "235 ok" : "535 no");
                else if (l.StartsWith("RCPT", StringComparison.Ordinal) && RechazaDestino) await Decir("550 no existe");
                else if (l == "DATA")
                {
                    await Decir("354 dale");
                    var texto = new StringBuilder();
                    while (await Linea(flujo) is { } d && d != ".") texto.Append(d.StartsWith("..", StringComparison.Ordinal) ? d[1..] : d).Append("\r\n");
                    using var m = new MemoryStream(Encoding.Latin1.GetBytes(texto.ToString()));
                    lock (Recibidos) Recibidos.Add(MimeMessage.Load(m));
                    if (SeCortaTrasRecibir) return;
                    await Decir("250 recibido");
                }
                else if (l == "QUIT")
                {
                    await Decir("221 adios");
                    return;
                }
                else await Decir("250 ok");
            }
        }
    }

    private static async Task<string?> Linea(Stream flujo)
    {
        var bytes = new List<byte>();
        var uno = new byte[1];
        while (true)
        {
            int n;
            try
            {
                n = await flujo.ReadAsync(uno);
            }
            catch (IOException)
            {
                return null;
            }

            if (n == 0) return null;
            if (uno[0] == '\n') return Encoding.Latin1.GetString([.. bytes]).TrimEnd('\r');
            bytes.Add(uno[0]);
        }
    }
}

internal sealed class SecretosEnMemoria : ISecretos
{
    public Dictionary<string, string> Todos { get; } = [];
    public string? Leer(string referencia) => Todos.GetValueOrDefault(referencia);
    public void Guardar(string referencia, string valor) => Todos[referencia] = valor;
    public void Quitar(string referencia) => Todos.Remove(referencia);
}

public class CorreoPruebas
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Envia_la_factura_guardada_y_deja_constancia(bool tlsDirecto)
    {
        using var servidor = new ServidorSmtp { TlsDirecto = tlsDirecto };
        using var e = new Entorno();
        var secretos = new SecretosEnMemoria();
        var correo = new ServicioCorreo(e.Bd, e.Reloj, secretos, servidor.Enviador);
        e.Clientes.Guardar(e.Norte with { Email = "admin@norte.example" });
        var f = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));

        Assert.False(correo.PrepararFactura(f.Id).HayCuenta);
        await correo.ConfigurarAsync(servidor.Cuenta, "secreta", Ct);
        Assert.Empty(servidor.Recibidos); // Comprobar la cuenta no manda nada
        var p = correo.PrepararFactura(f.Id);
        Assert.Equal(("admin@norte.example", "Factura F-2027-0001", true, true, false), (p.Para, p.Asunto, p.HayCuenta, p.PreguntarConsentimiento, p.ExigeConsentimiento));
        Assert.Contains("de 106,00\u00A0€", p.Mensaje, StringComparison.Ordinal);

        var r = await correo.EnviarAsync(p.DocumentoId, p.Para, null, p.Asunto, p.Mensaje + "\n¡Ñandú!", Ct);
        Assert.Equal(EstadoCorreo.Enviado, r.Estado);
        var m = Assert.Single(servidor.Recibidos);
        Assert.Equal(("Ana Ejemplo", "admin@norte.example", "Factura F-2027-0001"), (m.From.Mailboxes.Single().Name, m.To.Mailboxes.Single().Address, m.Subject));
        Assert.Contains("¡Ñandú!", m.TextBody, StringComparison.Ordinal);
        var adjunto = (MimePart)m.Attachments.Single();
        using var contenido = new MemoryStream();
        await adjunto.Content!.DecodeToAsync(contenido, Ct);
        Assert.Equal("F-2027-0001 Estudio Norte SL.pdf", adjunto.FileName);
        Assert.Equal(e.Facturas.PdfOriginal(f.Id), contenido.ToArray());
        Assert.Equal(EstadoCorreo.Enviado, correo.DeFactura(f.Id).Single().Estado);

        // La contraseña no pasa en claro ni se guarda en la base de datos.
        Assert.DoesNotContain(servidor.EnClaro, l => l.Contains("AUTH", StringComparison.Ordinal));
        Assert.Equal("secreta", secretos.Leer("correo"));
        correo.Quitar();
        Assert.Null(secretos.Leer("correo"));
    }

    [Fact]
    public async Task Sin_cifrado_no_se_entrega_la_contrasena()
    {
        using var servidor = new ServidorSmtp { TlsDirecto = false, OfreceStartTls = false };
        var error = await Assert.ThrowsAsync<CorreoException>(() => servidor.Enviador.ProbarAsync(servidor.Cuenta, "secreta", Ct));
        Assert.Contains("no permite una conexión cifrada", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(servidor.EnClaro, l => l.StartsWith("AUTH", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Un_servidor_con_un_certificado_cualquiera_no_se_acepta()
    {
        using var servidor = new ServidorSmtp();
        var error = await Assert.ThrowsAsync<CorreoException>(() => new EnviadorSmtp().ProbarAsync(servidor.Cuenta, "secreta", Ct)); // Con la espera de verdad: Windows puede tardar en comprobar el certificado
        Assert.Contains("conexión segura", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Los_fallos_se_explican_y_uno_dudoso_no_se_repite_solo()
    {
        using var e = new Entorno();
        var f = e.Emitir(e.Borrador(e.Norte, e.Linea("1", "100")));
        async Task<CorreoEnvio> Enviar(ServidorSmtp s)
        {
            var secretos = new SecretosEnMemoria { Todos = { ["correo"] = "secreta" } };
            e.Bd.Escribir(x => { x.Correos.GuardarCuenta(s.Cuenta); return true; });
            return await new ServicioCorreo(e.Bd, e.Reloj, secretos, s.Enviador).EnviarAsync(f.DocumentoId, "a@b.example", null, "Hola", "x", Ct);
        }

        using var sinContrasena = new ServidorSmtp { Contrasena = "otra" };
        Assert.Contains("usuario o la contraseña", (await Assert.ThrowsAsync<CorreoException>(() => sinContrasena.Enviador.ProbarAsync(sinContrasena.Cuenta, "secreta", Ct))).Message, StringComparison.Ordinal);
        using var rechaza = new ServidorSmtp { RechazaDestino = true };
        Assert.Equal((EstadoCorreo.Error, true), (await Enviar(rechaza) is var r ? (r.Estado, r.Error!.Contains("no acepta la dirección", StringComparison.Ordinal)) : default));
        using var corta = new ServidorSmtp { SeCortaTrasRecibir = true };
        Assert.Equal((EstadoCorreo.Dudoso, true), (await Enviar(corta) is var d ? (d.Estado, d.Error!.Contains("No sabemos si llegó", StringComparison.Ordinal)) : default));
        Assert.Single(corta.Recibidos);
        var apagado = new ServidorSmtp();
        apagado.Dispose();
        Assert.Equal(MotivoCorreo.SinConexion, (await Assert.ThrowsAsync<CorreoException>(() => new EnviadorSmtp { EsperaMilisegundos = 3000 }.ProbarAsync(new CuentaCorreo { Servidor = "localhost", Puerto = 1, Usuario = "a" }, "x", Ct))).Motivo);
    }

    [Fact]
    public void Lo_que_se_abre_en_otro_programa_no_consta_como_enviado()
    {
        using var e = new Entorno();
        var correo = new ServicioCorreo(e.Bd, e.Reloj, new SecretosEnMemoria(), new EnviadorSmtp());
        e.Clientes.Guardar(e.Marta with { Email = "marta@ejemplo.example" });
        var f = e.Emitir(e.Borrador(e.Marta, e.Linea("1", "100")));
        Assert.True(correo.PrepararFactura(f.Id).ExigeConsentimiento);
        e.Clientes.AceptaCorreo(e.Marta.Id, e.Reloj.Hoy);
        Assert.False(correo.PrepararFactura(f.Id).PreguntarConsentimiento);
        correo.AnotarAbierto(f.DocumentoId, "marta@ejemplo.example", "x", "y");
        Assert.Equal(EstadoCorreo.Abierto, correo.DeFactura(f.Id).Single().Estado);

        e.Bd.Escribir(s => s.Correos.Insertar(new CorreoEnvio { DocumentoId = f.DocumentoId, Destinatario = "a@b.example", Asunto = "x", CreadoEn = e.Reloj.Ahora }));
        correo.RevisarInterrumpidos(); // Lo que quedó a medias al cerrarse de golpe
        Assert.Equal(EstadoCorreo.Dudoso, correo.DeFactura(f.Id)[^1].Estado);
    }

    [Fact]
    public void El_enlace_de_correo_admite_tildes_y_no_se_pasa_de_largo()
    {
        Assert.Equal("mailto:a@b.example?subject=Factura%20n.%C2%BA%201%20%26%202&body=Hola%3A%0D%0Aadi%C3%B3s", EscritorioDelSistema.Mailto("a@b.example", "Factura n.º 1 & 2", "Hola:\nadiós"));
        Assert.True(EscritorioDelSistema.Mailto("a@b.example", "x", new string('ñ', 5000)).Length <= 1900);
    }
}

public class SistemaPruebas
{
    [Fact]
    public void Los_PDF_se_guardan_por_anios_sin_pisar_nada()
    {
        using var c = new CarpetaTemporal();
        var carpeta = new CarpetaFacturas(() => c.Ruta);
        var ruta = carpeta.Guardar(2027, "F-2027-0001 Uno SL.pdf", [1]);
        Assert.Equal(c.En("2027", "F-2027-0001 Uno SL.pdf"), ruta);
        Assert.Equal(ruta, carpeta.Guardar(2027, "F-2027-0001 Uno SL.pdf", [1])); // El mismo no se repite
        Assert.Equal(c.En("2027", "F-2027-0001 Uno SL (2).pdf"), carpeta.Guardar(2027, "F-2027-0001 Uno SL.pdf", [2]));
        Assert.Equal([1], File.ReadAllBytes(ruta));
        Assert.Equal([1], carpeta.Buscar(2027, "F-2027-0001")!);
        Assert.Null(carpeta.Buscar(2027, "F-2027-000"));
        Assert.Null(carpeta.Buscar(2020, "F-2027-0001"));
        Assert.EndsWith("Facturas", new CarpetaFacturas(() => null).Raiz, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("OneDrive", "OneDrive")]
    [InlineData("OneDrive - Mi Empresa", "OneDrive")]
    [InlineData("dropbox", "Dropbox")]
    [InlineData("Facturas", null)]
    [InlineData("OneDriver", null)]
    public void Reconoce_las_carpetas_de_las_nubes(string nombre, string? nube)
    {
        using var c = new CarpetaTemporal();
        Assert.Equal(nube, new Nubes().QuienSincroniza(c.En(nombre, "dentro", "no existe aún")));
    }

    /// <summary>Registra una carpeta igual que OneDrive y comprueba que el programa lo nota, se llame como se llame. Solo en Windows.</summary>
    [Fact]
    [SupportedOSPlatform("windows")]
    public void Windows_dice_si_a_una_carpeta_la_sincroniza_una_nube()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Solo en Windows");
        using var c = new CarpetaTemporal();
        var carpeta = Directory.CreateDirectory(c.En("Mis cosas")).FullName;
        var aparte = Directory.CreateDirectory(c.En("Aparte")).FullName;
        Assert.Null(new Nubes().QuienSincroniza(carpeta));
        var (nombre, version) = (Marshal.StringToHGlobalUni("Nube de prueba"), Marshal.StringToHGlobalUni("1.0"));
        try
        {
            var registro = new CF_SYNC_REGISTRATION { StructSize = Marshal.SizeOf<CF_SYNC_REGISTRATION>(), ProviderName = nombre, ProviderVersion = version, ProviderId = Guid.NewGuid() };
            var normas = new CF_SYNC_POLICIES { StructSize = Marshal.SizeOf<CF_SYNC_POLICIES>(), Hydration = 2, Population = 2 }; // Todo descargado
            var resultado = CfRegisterSyncRoot(carpeta, ref registro, ref normas, 0);
            Assert.SkipUnless(resultado == 0, $"Este Windows no deja registrar una nube: 0x{resultado:X8}");
            Assert.Equal("una nube", new Nubes().QuienSincroniza(carpeta));
            Assert.Equal("una nube", new Nubes().QuienSincroniza(Path.Combine(carpeta, "Facturas", "2027")));
            Assert.Null(new Nubes().QuienSincroniza(aparte));
            Assert.Equal(0, CfUnregisterSyncRoot(carpeta));
            Assert.Null(new Nubes().QuienSincroniza(carpeta));
        }
        finally
        {
            Marshal.FreeHGlobal(nombre);
            Marshal.FreeHGlobal(version);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CF_SYNC_REGISTRATION
    {
        public int StructSize;
        public nint ProviderName;
        public nint ProviderVersion;
        public nint SyncRootIdentity;
        public int SyncRootIdentityLength;
        public nint FileIdentity;
        public int FileIdentityLength;
        public Guid ProviderId;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CF_SYNC_POLICIES
    {
        public int StructSize;
        public int Hydration;
        public int Population;
        public int InSync;
        public int HardLink;
        public int PlaceholderManagement;
    }

    [DllImport("cldapi", CharSet = CharSet.Unicode)]
    private static extern int CfRegisterSyncRoot(string ruta, ref CF_SYNC_REGISTRATION registro, ref CF_SYNC_POLICIES normas, int opciones);

    [DllImport("cldapi", CharSet = CharSet.Unicode)]
    private static extern int CfUnregisterSyncRoot(string ruta);

    [Theory]
    [InlineData("programador", "A05", "763")]
    [InlineData("fontanero", null, null)]
    [InlineData("fontanería", "A03", "5042")]
    [InlineData("abogado", "A05", "731")]
    [InlineData("763", "A05", "763")]
    public void Se_encuentra_la_actividad_por_su_nombre(string texto, string? codigo, string? numero)
    {
        var halladas = Epigrafes.Buscar(texto);
        if (codigo is null) Assert.NotEmpty(halladas);
        else Assert.Contains(halladas, e => e.Codigo == codigo && e.Numero == numero);
        Assert.Empty(Epigrafes.Buscar("  "));
    }

    /// <summary>Imprime de verdad en «Microsoft Print to PDF», abre lo impreso y mide el QR. Solo en Windows.</summary>
    [Fact]
    [SupportedOSPlatform("windows")]
    public void En_papel_el_QR_mide_lo_que_exige_la_ley()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Solo en Windows");
        const string impresora = "Microsoft Print to PDF";
        var disponibles = new ImpresoraWindows().Disponibles();
        Assert.SkipUnless(disponibles.Contains(impresora), $"Falta «{impresora}». Hay: {string.Join(", ", disponibles)}");
        using var c = new CarpetaTemporal();
        var salida = c.En("impreso.pdf");
        new ImpresoraWindows { ImprimirEnArchivo = salida }.Imprimir(new GeneradorPdf().Generar(PdfPruebas.Ejemplo(60)), "Prueba", impresora);
        for (var i = 0; i < 100 && !(File.Exists(salida) && new FileInfo(salida).Length > 0 && Abre(salida)); i++) Thread.Sleep(200);
        using var impreso = new PdfAbierto(File.ReadAllBytes(salida));
        Assert.InRange(impreso.Paginas, 3, 6);
        var qr = PdfPruebas.LeerQr(impreso.Dibujar(0, 200), 200);
        Assert.InRange(qr.Lado, 34, 36);
        Assert.InRange(qr.X + (qr.Lado / 2), 102, 108);
        Assert.Contains("ValidarQR", qr.Texto, StringComparison.Ordinal);

        static bool Abre(string ruta)
        {
            try
            {
                using var p = new PdfAbierto(File.ReadAllBytes(ruta));
                return p.Paginas > 0;
            }
            catch (Exception e) when (e is IOException or PdfDanadoException)
            {
                return false;
            }
        }
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public void Una_impresora_que_no_existe_se_explica()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Solo en Windows");
        Assert.Contains("No encontramos la impresora", Assert.Throws<ImpresionException>(() => new ImpresoraWindows().Imprimir(new GeneradorPdf().Generar(PdfPruebas.Ejemplo()), "x", "No existe")).Message, StringComparison.Ordinal);
    }
}

public class RegistroErroresPruebas
{
    [Theory]
    [InlineData("El NIF 12345678Z no vale", "El NIF [número] no vale")]
    [InlineData("No se encuentra «Marta Gil»", "No se encuentra «…»")]
    [InlineData("Could not find file 'C:\\Users\\ana\\datos.db'", "Could not find file «…»")]
    [InlineData("C:\\Users\\ana\\FactuDeskDatos\\x", "C:\\Users\\[usuario]\\FactuDeskDatos\\x")]
    [InlineData("rechazado marta@ejemplo.example ahora", "rechazado [correo] ahora")]
    [InlineData("la F-2027-0014 de 1.234,56 €", "la [número] de [número] €")]
    [InlineData("cuenta ES91 2100 0418 4502 0005 1332", "cuenta [número]")]
    [InlineData("timeout after 30 s", "timeout after 30 s")]
    public void No_deja_datos_personales(string mensaje, string anotado) => Assert.Equal(anotado, RegistroErrores.Tachar(mensaje));

    [Fact]
    public void Anota_el_fallo_y_hace_un_informe_sin_la_base_de_datos()
    {
        using var carpeta = new CarpetaTemporal();
        var registro = new RegistroErrores(carpeta.En("registros"), "1.0.0");
        try
        {
            throw new InvalidOperationException("Falla con marta@ejemplo.example", new IOException("disco \"USB de Ana\""));
        }
        catch (InvalidOperationException e)
        {
            registro.Anotar("Prueba", e);
        }

        registro.GuardarInforme(carpeta.En("informe.zip"));
        using var zip = System.IO.Compression.ZipFile.OpenRead(carpeta.En("informe.zip"));
        Assert.Equal(2, zip.Entries.Count);
        using var lector = new StreamReader(zip.Entries.First(x => x.Name.EndsWith(".log", StringComparison.Ordinal)).Open());
        var texto = lector.ReadToEnd();
        Assert.Contains("InvalidOperationException", texto, StringComparison.Ordinal);
        Assert.Contains(nameof(Anota_el_fallo_y_hace_un_informe_sin_la_base_de_datos), texto, StringComparison.Ordinal);
        Assert.DoesNotContain("marta", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("USB de Ana", texto, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"[\\/](Users|home)[\\/][^\[]", texto); // Ni la carpeta del usuario en la lista de llamadas
    }
}

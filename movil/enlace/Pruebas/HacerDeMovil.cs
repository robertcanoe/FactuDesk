using FactuDesk.Enlace.Cifrado;
using FactuDesk.Enlace.Contrato;
using ZXing;

namespace FactuDesk.Enlace.Pruebas;

/// <summary>
/// La mitad del móvil en la prueba del instalador, que hace <c>comprobar-instalador.ps1</c> en un Windows de verdad. <c>TRABAJO</c> es la carpeta por la
/// que se hablan: el código se lee de <c>codigo.txt</c> o, como haría la cámara, de una foto de la pantalla, <c>pantalla.png</c>.
/// </summary>
public class HacerDeMovil
{
    private static string Carpeta => Environment.GetEnvironmentVariable("TRABAJO") ?? throw new InvalidOperationException("Se lanza con movil/enlace/comprobar-instalador.ps1");

    [Fact(Explicit = true)]
    public async Task Se_conecta_apunta_un_cobro_y_espera_la_respuesta()
    {
        var ct = TestContext.Current.CancellationToken;
        var escrito = Path.Combine(Carpeta, "codigo.txt");
        var texto = File.Exists(escrito) ? await File.ReadAllTextAsync(escrito, ct) : LeerDeLaPantalla(Path.Combine(Carpeta, "pantalla.png"));
        using var movil = new MovilDePrueba(CodigoConexion.Leer(texto));
        await movil.RegistrarAsync();
        await movil.DescargarAsync();
        var factura = movil.Facturas.Values.First(f => f.APagar - f.Cobrado > 1000);
        var debia = movil.Pendiente;
        var cobro = await movil.EnviarAsync(movil.Cobro(factura.Numero, "10", factura.Fecha.ToString("yyyy-MM-dd", null)));
        await File.WriteAllTextAsync(Path.Combine(Carpeta, "enviado.txt"), factura.Numero, ct);

        // Entretanto, en el ordenador se puede instalar otra versión, apagar o lo que sea: el cobro tiene que llegar, y una sola vez
        for (var fin = DateTime.UtcNow.AddMinutes(8); !movil.Respuestas.ContainsKey(cobro.Uid); await movil.DescargarAsync())
        {
            Assert.True(DateTime.UtcNow < fin, "El ordenador no ha recogido el cobro");
            await Task.Delay(2000, ct);
        }

        Assert.Equal(EstadoOperacion.Aplicada, movil.Respuestas[cobro.Uid].Estado);
        Assert.Equal(debia - 1000, movil.Pendiente);
        Assert.Single(movil.Facturas[factura.Numero].Cobros, c => c.DelMovil);
    }

    private static string LeerDeLaPantalla(string foto)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(6, 1)) throw new PlatformNotSupportedException("Las fotos de la pantalla son de Windows.");
        using var imagen = new System.Drawing.Bitmap(foto);
        var puntos = new byte[imagen.Width * imagen.Height];
        for (var y = 0; y < imagen.Height; y++) for (var x = 0; x < imagen.Width; x++) puntos[y * imagen.Width + x] = (byte)(255 * imagen.GetPixel(x, y).GetBrightness());
        var lector = new BarcodeReaderGeneric { Options = { PossibleFormats = [BarcodeFormat.QR_CODE], TryHarder = true } };
        var fuente = new RGBLuminanceSource(puntos, imagen.Width, imagen.Height, RGBLuminanceSource.BitmapFormat.Gray8);
        return (lector.Decode(fuente) ?? lector.DecodeMultiple(fuente)?.FirstOrDefault())?.Text ?? throw new InvalidOperationException("En la pantalla no se ve ningún código que se pueda leer.");
    }
}

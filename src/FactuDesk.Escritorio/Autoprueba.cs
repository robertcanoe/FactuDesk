using System.Diagnostics;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Articulos;
using FactuDesk.Dominio.Clientes;
using FactuDesk.Dominio.Documentos;
using FactuDesk.Dominio.Emisor;
using FactuDesk.Escritorio.Modelos;
using FactuDesk.Infraestructura.Pdf;

namespace FactuDesk.Escritorio;

/// <summary>
/// «FactuDesk.exe --autoprueba carpeta»: comprueba que lo instalado funciona en este ordenador, con datos inventados y en esa carpeta, sin
/// tocar los de verdad. Ejercita lo que depende de Windows: el cifrado, el PDF, las copias y la ventana. Con una segunda carpeta, instala además
/// la versión más nueva que haya en ella y repite la comprobación.
/// </summary>
internal static class Autoprueba
{
    private static readonly TimeSpan Maximo = TimeSpan.FromMinutes(2);

    public static int Ejecutar(string carpeta, string? versiones)
    {
        var informe = new List<string>();
        var cronometro = Stopwatch.StartNew();
        void Bien(string que) => informe.Add($"[bien] {cronometro.ElapsedMilliseconds,6} ms  {que}");
        try
        {
            Directory.CreateDirectory(carpeta);
            var edicion = Arranque.LeerEdicion();
            informe.Add($"{edicion.NombrePrograma} {edicion.Version} · {Environment.OSVersion} · {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}");
            using var p = new Programa(Arranque.CrearEntorno(edicion, Path.Combine(carpeta, "datos")) with { CarpetaFacturas = Path.Combine(carpeta, "Facturas") });
            Bien($"Estado de los datos: {p.Almacen.Revisar()}");
            var clave = p.Almacen.Crear();
            Bien("Base de datos cifrada creada, con la clave protegida por Windows");
            RellenarDatos(p);
            var factura = p.Facturas.Guardar(p.Facturas.NuevaPara(p.Clientes.Recientes("")[0].Id) with { Lineas = [new LineaDocumento { Descripcion = "Autoprueba", Cantidad = 2, Precio = 50, UnidadCodigo = Unidad.PorDefecto, TratamientoId = p.Configuracion.Tratamientos().First(t => t.Codigo == "IVA_21").Id }] });
            var pdf = edicion.EsDePruebas ? p.Facturas.PdfOriginal(p.Facturas.Emitir(factura.Id, factura.Revision).Id)! : p.Facturas.VistaPrevia(factura);
            Bien($"{(edicion.EsDePruebas ? "Factura emitida" : "Vista previa")}: PDF de {pdf.Length / 1024} KB");
            using (var abierto = new PdfAbierto(pdf)) Bien($"PDF leído y dibujado: {abierto.Dibujar(0, 96).Bgra.Length} bytes");
            var copias = Path.Combine(carpeta, "copias");
            Directory.CreateDirectory(copias);
            p.Copias.GuardarDestino(copias);
            var copia = p.Copias.Hacer(OrigenCopia.Manual);
            if (!copia.Correcta) throw new InvalidOperationException(string.Join(" ", copia.Problemas));
            p.Restaurar(copia.Hechas[0].Ruta, clave);
            Bien("Copia hecha, comprobada y restaurada");
            p.Configuracion.Cambiar(x => (x.AsistenteTerminado, x.ConciliacionDesde) = (true, null));
            if (!p.Integridad.Comprobar().Correcto) throw new InvalidOperationException("La comprobación de integridad ha fallado.");
            Bien("Integridad comprobada");
            Bien($"Marca de esta instalación: {(File.Exists(Path.Combine(p.Entorno.CarpetaPrograma, "instalacion.id")) ? "correcta" : throw new InvalidOperationException("No se ha creado la marca de instalación."))}");
            Bien($"Impresoras: {p.Entorno.Impresora.Disponibles().Count} · Certificados: {p.Entorno.Certificados.Disponibles().Count}");
            Bien($"Excel de facturas: {p.Exportador.Excel(p.Informes.Facturas(new FiltroFacturas())).Length / 1024} KB");
            AbrirVentana(p);
            Bien("Ventana abierta y dibujada");
            if (versiones is not null)
            {
                informe.Add($"Versión nueva: {p.Entorno.Actualizador.BuscarAsync(versiones).GetAwaiter().GetResult() ?? throw new InvalidOperationException("No hay ninguna versión más nueva.")}");
                Terminar(carpeta, informe, 0);
                p.Entorno.Actualizador.InstalarAsync(versiones, "--autoprueba", carpeta + "-despues").GetAwaiter().GetResult(); // No vuelve
            }

            informe.Add("CORRECTO");
            return Terminar(carpeta, informe, 0);
        }
        catch (Exception e)
        {
            informe.Add($"[MAL] {e}");
            return Terminar(carpeta, informe, 1);
        }
    }

    internal static void RellenarDatos(Programa p)
    {
        p.Configuracion.GuardarEmisor(new DatosEmisor { NombreFiscal = "Ana Ejemplo Ficticio", Nif = "89890001K", Direccion = "Calle Inventada, 1", CodigoPostal = "14001", Localidad = "Córdoba", Provincia = "Córdoba" });
        p.Configuracion.GuardarPerfil(new PerfilFiscal { Actividad = "A05", Epigrafe = "763" });
        p.Configuracion.PrepararNumeracion("F", 0);
        p.Clientes.Guardar(new Cliente { Tipo = TipoCliente.Empresa, Nombre = "Cliente Ficticio SL", IdNumero = "B12345674", Direccion = "Avenida Imaginaria, 2", CodigoPostal = "14002", Localidad = "Córdoba", Provincia = "Córdoba" });
    }

    private static void AbrirVentana(Programa p)
    {
        var modelo = default(ModeloVentana);
        var correcto = false;
        Exception? fallo = null;
        Arranque.Configurar().AfterSetup(_ =>
        {
            if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime vida) return;
            var ventana = new Vistas.VentanaPrincipal();
            modelo = new ModeloVentana(p, new Sistema.ArchivosDeVentana(ventana));
            ventana.DataContext = modelo;
            vida.MainWindow = ventana;
            var limite = DateTime.UtcNow + Maximo;
            ventana.Opened += async (_, _) =>
            {
                try
                {
                    await modelo.ArrancarAsync();
                    while (modelo.Principal?.Pagina is not ModeloInicio { Cargado: true } && DateTime.UtcNow < limite) await Task.Delay(100);
                    correcto = modelo.Principal?.Pagina is ModeloInicio { Cargado: true, Error: null };
                }
                catch (Exception e)
                {
                    fallo = e;
                }

                Dispatcher.UIThread.Post(() => vida.Shutdown(), DispatcherPriority.Background);
            };
        }).StartWithClassicDesktopLifetime([]);
        if (!correcto) throw new InvalidOperationException("La ventana no ha llegado a mostrar Inicio.", fallo);
    }

    private static int Terminar(string carpeta, List<string> informe, int codigo)
    {
        File.WriteAllLines(Path.Combine(carpeta, "autoprueba.txt"), informe);
        return codigo;
    }
}

using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using FactuDesk.Aplicacion.Contratos;
using FactuDesk.Dominio.Facturas;
using FactuDesk.Escritorio.Modelos;

namespace FactuDesk.Escritorio.Pruebas;

/// <summary>
/// Pulsa y escribe al azar durante un rato, como un niño con el ordenador de su padre. Encuentra lo que a nadie se le ocurre probar. Tarda, y
/// solo se ejecuta si se pide: «SEMILLA=7 PASOS=400 dotnet run --project tests/FactuDesk.Escritorio.Pruebas -- -explicit only». Con la misma
/// semilla se repiten los mismos pasos.
/// </summary>
public class AlAzarPruebas
{
    private static readonly string[] Textos = ["", "abc", "0", "-5", "7", "1.234,56", "3*14,95", "99999999999", "15/1", "31/2/2027", "ayer", "12345678Z", "B12345674", "ana@ejemplo.example", "España ñandú", "';--", "<b>&\"", "=1+1", "😀", new string('x', 700), "1234", "Diseño"];

    /// <summary>Lo que escribiría una persona, para llegar más lejos.</summary>
    private static readonly Dictionary<string, string[]> Razonables = new()
    {
        ["NIF"] = ["12345678Z", "B12345674", "87654321X", "B11111119"], ["Nombre o razón social"] = ["Cliente al azar", "Otra Empresa SL"], ["Dirección"] = ["C/ Inventada, 3"], ["Código postal"] = ["14001"], ["Localidad"] = ["Córdoba"],
        ["Provincia"] = ["Córdoba"], ["Correo"] = ["ana@ejemplo.example"], ["Concepto"] = ["Trabajo", "Diseño web"], ["Cantidad"] = ["1", "2", "0,5"], ["Precio"] = ["10", "99,95", "1500"], ["Precio sin IVA"] = ["10", "99,95", "1500"],
        ["Importe"] = ["1", "50", "100000"], ["Fecha"] = ["hoy", "ayer", "15/5"], ["Explícalo en pocas palabras"] = ["Una equivocación"], ["Nombre"] = ["Servicio al azar"],
    };

    private static readonly (Key Tecla, RawInputModifiers Con)[] Teclas =
    [
        (Key.Escape, RawInputModifiers.None), (Key.Escape, RawInputModifiers.None), (Key.Enter, RawInputModifiers.None), (Key.Tab, RawInputModifiers.None), (Key.Down, RawInputModifiers.None), (Key.N, RawInputModifiers.Control),
        (Key.B, RawInputModifiers.Control), (Key.Enter, RawInputModifiers.Control), (Key.P, RawInputModifiers.Control), (Key.F1, RawInputModifiers.None), (Key.Delete, RawInputModifiers.None),
    ];

    [AvaloniaFact(Explicit = true)]
    public async Task Pulsar_y_escribir_al_azar_no_rompe_nada()
    {
        var (semilla, pasos) = (Numero("SEMILLA", 1), Numero("PASOS", 300));
        var azar = new Random(semilla);
        await using var e = await Muestrario.ConMedioAnoAsync();
        await e.AbrirAsync();
        Directory.CreateDirectory(e.En("azar"));
        var hecho = new List<string>();
        try
        {
            for (var i = 0; i < pasos; i++)
            {
                e.Archivos.Respuestas.Clear();
                e.Archivos.Respuestas.Enqueue(azar.Next(4) switch { 0 => null, 1 => e.En("azar"), 2 => e.En("azar", $"{i}.xlsx"), _ => e.En("no existe", "x.pdf") });
                hecho.Add(await PasoAsync(e, azar));
                Assert.False(e.SeLee("Algo no ha ido bien"), "Ha salido un error inesperado");
                if (i % 25 == 0) e.Reloj.Ahora = e.Reloj.Ahora.AddHours(azar.Next(1, 60));
            }

            await e.P.Fondo.PararAsync();
            var integridad = e.P.Integridad.Comprobar();
            Assert.True(integridad.Correcto, string.Join(" ", integridad.Problemas));
            Assert.Empty(e.P.Bd.Leer(s => s.Copias.Incoherencias()));
            TestContext.Current.TestOutputHelper?.WriteLine($"Emitidas: {e.P.Facturas.Contar(new FiltroFacturas()).Todas}. Clientes: {e.P.Clientes.Listar(new FiltroClientes()).Count}.");
            foreach (var anio in e.P.Facturas.Listar(new FiltroFacturas { Limite = 10_000 }).Where(f => f.Procedencia == Procedencia.Propia).GroupBy(f => f.NumSerie![..^5]))
                Assert.Equal(Enumerable.Range(1, anio.Count()), anio.Select(f => int.Parse(f.NumSerie![^4..], CultureInfo.InvariantCulture)).Order());
            // Los únicos fallos del registro son los de guardar en los sitios imposibles que se le han dado
            var fallos = Anotado(e).Split('\n').Where(l => l.Contains("Exception (", StringComparison.Ordinal) || l.Contains("Exception:", StringComparison.Ordinal)).ToList();
            Assert.All(fallos, l => Assert.True(((string[])["UnauthorizedAccessException", "DirectoryNotFoundException", "FileNotFoundException", "System.IO.IOException"]).Any(x => l.Contains(x, StringComparison.Ordinal)), l));
        }
        catch (Exception x)
        {
            e.Captura($"azar-{semilla}");
            throw new InvalidOperationException($"Semilla {semilla}, paso {hecho.Count}. Últimos: {string.Join(" → ", hecho.TakeLast(12))}. En pantalla: {e.Texto.Replace('\n', '|')[..Math.Min(600, e.Texto.Length)]}. Registro: {Anotado(e)}", x);
        }
    }

    private static async Task<string> PasoAsync(Escenario e, Random azar)
    {
        T? Uno<T>(List<T> de) where T : class => de.Count == 0 ? null : de[azar.Next(de.Count)];
        var suerte = azar.Next(100);
        if (suerte < 18 && Uno([.. e.Visibles<TextBox>(t => t.IsEffectivelyEnabled && !t.IsReadOnly)]) is { } caja)
        {
            var texto = azar.Next(3) > 0 && Razonables.TryGetValue(e.Nombre(caja), out var buenos) ? buenos[azar.Next(buenos.Length)] : Textos[azar.Next(Textos.Length)];
            caja.BringIntoView();
            caja.Focus();
            await e.CalmaAsync();
            caja.SelectAll();
            if (texto.Length == 0) await e.TeclaAsync(Key.Delete);
            else e.Teclear(texto);
            await e.CalmaAsync();
            return $"escribir «{texto[..Math.Min(12, texto.Length)]}» en {e.Nombre(caja)}";
        }

        if (suerte < 26 && Uno([.. e.Visibles<ComboBox>(c => c.IsEffectivelyEnabled && c.ItemCount > 0)]) is { } lista)
        {
            lista.SelectedIndex = azar.Next(lista.ItemCount);
            await e.CalmaAsync();
            return $"elegir {lista.SelectedIndex} en {e.Nombre(lista)}";
        }

        if (suerte < 36)
        {
            var (tecla, con) = Teclas[azar.Next(Teclas.Length)];
            await e.TeclaAsync(tecla, con);
            return $"{(con == RawInputModifiers.Control ? "Ctrl+" : "")}{tecla}";
        }

        if (suerte < 42 && !e.M.HayDialogo) return await FacturarAsync(e, azar);

        if (suerte < 56 && Uno([.. e.Visibles<Button>(b => b.IsEffectivelyEnabled && b.Classes.Contains("principal"))]) is { } principal)
        {
            var rotulo = e.Nombre(principal);
            await e.PulsarAsync(principal);
            return $"pulsar «{rotulo}»";
        }

        if (Uno([.. e.Visibles<Control>(c => c is Button or ToggleButton or ListBoxItem or MenuItem && c.IsEffectivelyEnabled && c.Bounds is { Width: > 0, Height: > 0 })]) is not { } boton) return "nada";
        var nombre = e.Nombre(boton);
        await e.PulsarAsync(boton);
        return $"pulsar «{nombre}»";
    }

    /// <summary>Una factura de principio a fin, desde donde se esté. Si algo la para a mitad, ahí se queda: el paso siguiente seguirá desde allí.</summary>
    private static async Task<string> FacturarAsync(Escenario e, Random azar)
    {
        await e.TeclaAsync(Key.N, RawInputModifiers.Control);
        if (e.Pagina is not ModeloEditor { EligiendoCliente: true } || e.Visibles<ListBoxItem>(i => i.DataContext is FilaClienteReciente).ToList() is not { Count: > 0 } clientes) return "facturar: no se llega al cliente";
        await e.PulsarAsync(clientes[azar.Next(clientes.Count)]);
        for (var linea = 0; linea <= azar.Next(3); linea++)
        {
            if (linea > 0) await e.PulsarAsync("Añadir línea");
            if (e.Visibles<TextBox>(t => e.Nombre(t) == "Precio sin IVA").Count() <= linea) return "facturar: sin líneas";
            await e.EscribirAsync("Concepto", "Trabajo", linea);
            await e.EscribirAsync("Precio sin IVA", Razonables["Precio"][azar.Next(3)], linea);
        }

        await e.TeclaAsync(Key.Enter, RawInputModifiers.Control);
        if (azar.Next(4) == 0) return "facturar: hasta la vista previa";
        await e.TeclaAsync(Key.Enter, RawInputModifiers.Control);
        return $"facturar: acaba en {e.Pagina.GetType().Name}";
    }

    private static string Anotado(Escenario e) => Directory.Exists(e.En("datos", "registros")) ? string.Concat(Directory.GetFiles(e.En("datos", "registros")).Select(File.ReadAllText)) : "";

    private static int Numero(string variable, int siNo) => int.TryParse(Environment.GetEnvironmentVariable(variable), out var n) ? n : siNo;
}

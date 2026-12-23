using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using FactuDesk.Escritorio.Modelos;
using FactuDesk.Infraestructura.Seguridad;

namespace FactuDesk.Escritorio.Pruebas;

/// <summary>
/// docs/PRUEBA_AISLADA.md, paso a paso y sin certificado: lo que la guía manda escribir y lo que dice que sale. Si una de las dos cosas cambia, falla.
/// </summary>
public class GuiaPruebas
{
    private static readonly string Guia = File.ReadAllText(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../docs/PRUEBA_AISLADA.md"))).Replace("AAAA", "2027", StringComparison.Ordinal);

    /// <summary>Un texto que está en la guía.</summary>
    private static string G(string texto)
    {
        Assert.Contains(texto, Guia);
        return texto;
    }

    private static void Sale(Escenario e, params string[] textos) => Assert.All(textos, t => Assert.True(e.SeLee(G(t)), $"No se lee «{t}» en:\n{e.Texto}"));

    private static Task PulsarAsync(Escenario e, string texto) => e.PulsarAsync(G(texto));

    private static async Task RellenarAsync(Escenario e, params (string Campo, string Valor)[] datos)
    {
        foreach (var (campo, valor) in datos) await e.EscribirAsync(campo, G(valor));
    }

    private static async Task EmitirAsync(Escenario e, string numero, string boton = "Emitir factura")
    {
        await PulsarAsync(e, "Vista previa y emitir");
        await e.PulsarAsync(boton);
        await Escenario.HastaAsync(() => e.SeLee($"Emitida y guardada: {G(numero)}"));
        await e.PulsarAsync("Cerrar");
    }

    private static async Task AbrirFacturaAsync(Escenario e, string numero)
    {
        await e.IrAAsync(G("Facturas"));
        await Escenario.HastaAsync(() => e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura f && f.Numero == numero).Any());
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaFactura f && f.Numero == numero).Single());
        await Escenario.HastaAsync(() => e.Pagina.Titulo == G(numero));
    }

    [AvaloniaFact]
    public async Task La_guia_de_la_prueba_aislada_dice_lo_que_sale()
    {
        var carpeta = Path.Combine(Path.GetTempPath(), "factudesk-guia-" + Guid.NewGuid().ToString("N"));
        try
        {
            string clave;
            await using (var e = await new Escenario(carpeta: carpeta).AbrirAsync())
            {
                clave = await AsistenteAsync(e);
                e.Reloj.Ahora = e.Reloj.Ahora.AddHours(1); // La copia de al salir es más nueva que la del asistente
                await FacturasAsync(e);
                await LoDemasAsync(e);
                await CopiaAsync(e, clave);
                Assert.True(await e.M.DespedirseAsync());
                Assert.Equal((0, 0), (e.Aeat.Envios, e.Aeat.Consultas)); // Sin certificado no se habla con nadie
            }

            Directory.Delete(Path.Combine(carpeta, "datos"), recursive: true);
            await using var nuevo = await new Escenario(carpeta: carpeta).AbrirAsync();
            await PulsarAsync(nuevo, "Recuperar mis datos de una copia");
            nuevo.Archivos.Respuestas.Enqueue(nuevo.En("copias"));
            await PulsarAsync(nuevo, "Buscar en un USB o carpeta");
            await nuevo.EscribirAsync("Clave de recuperación", clave);
            await PulsarAsync(nuevo, "Recuperar mis datos");
            await Escenario.HastaAsync(() => nuevo.SeLee("Has restaurado una copia"));
            Assert.Equal(["F-2027-0001", "F-2027-0002", "F-2027-0003", "R-2027-0001"], nuevo.P.Facturas.Listar(new()).Select(f => f.NumSerie).Order(StringComparer.Ordinal));
            await AbrirFacturaAsync(nuevo, "F-2027-0001");
            Sale(nuevo, "112,00 €");
            Assert.NotNull(nuevo.P.Conciliacion.Pendiente); // No deja emitir
        }
        finally
        {
            Directory.Delete(carpeta, recursive: true);
        }
    }

    private static async Task<string> AsistenteAsync(Escenario e)
    {
        await PulsarAsync(e, "Empezar de cero");
        Sale(e, "Tus datos", "Edición de pruebas: nada de lo que hagas aquí tiene validez");
        await RellenarAsync(e, ("Nombre y apellidos", "Ana Ejemplo Ficticio"), ("NIF", "89890001K"), ("Dirección", "Calle Inventada, 1"), ("Código postal", "14001"), ("Localidad", "Córdoba"), ("Correo", "ana@ejemplo.example"), ("IBAN", "ES91 2100 0418 4502 0005 1332"));
        await PulsarAsync(e, "Siguiente");

        Sale(e, "Cómo tributas");
        await RellenarAsync(e, ("¿A qué te dedicas?", "programador"));
        await Escenario.HastaAsync(() => e.Visibles<AutoCompleteBox>().First().IsDropDownOpen);
        await e.TeclaAsync(Key.Down);
        await e.TeclaAsync(Key.Enter);
        await PulsarAsync(e, "Sí: soy profesional (diseño, asesoría, formación, arte…)");
        await RellenarAsync(e, ("¿En qué año empezaste?", "2015"));
        Sale(e, "15 %");
        await PulsarAsync(e, "Siguiente");

        Sale(e, "Numeración");
        await PulsarAsync(e, "No, esta será la primera");
        Sale(e, "Tu próxima factura será la F-2027-0001");
        await PulsarAsync(e, "Siguiente");
        Sale(e, "Hacienda", "No hay ningún certificado digital");
        await PulsarAsync(e, "Siguiente");

        Sale(e, "Copias de seguridad");
        Directory.CreateDirectory(e.En("copias"));
        e.Archivos.Respuestas.Enqueue(e.En("copias"));
        await PulsarAsync(e, "Elegir el USB o la carpeta");
        e.Archivos.Respuestas.Enqueue(e.En("hojas.pdf"));
        await PulsarAsync(e, "No tengo impresora");
        Assert.True(File.Exists(e.En("hojas.pdf")));
        var clave = e.P.Configuracion.Preferencia(p => p.ClaveRecuperacion)!;
        var grupos = ClaveRecuperacion.Grupos(clave);
        foreach (var titulo in e.Visibles<TextBox>().Select(t => AutomationProperties.GetName(t) ?? "").Where(t => t.StartsWith("Escribe el ", StringComparison.Ordinal)).ToList())
            await e.EscribirAsync(titulo, grupos[Array.FindIndex(["primer", "segundo", "tercer", "cuarto", "quinto"], o => titulo.Contains(o, StringComparison.Ordinal))]);
        await PulsarAsync(e, "Comprobar");
        Sale(e, "Hoja guardada y comprobada");
        await PulsarAsync(e, "Siguiente");
        await PulsarAsync(e, "Crear mi primera factura");
        return clave;
    }

    private static async Task FacturasAsync(Escenario e)
    {
        await PulsarAsync(e, "Cliente nuevo");
        await PulsarAsync(e, "Empresa o autónomo");
        await RellenarAsync(e, ("Nombre o razón social", "Estudio Norte SL"), ("NIF", "B12345674"), ("Dirección", "C/ Ficticia, 2"), ("Código postal", "14001"), ("Localidad", "Córdoba"));
        await PulsarAsync(e, "Este cliente me retiene IRPF");
        await e.PulsarAsync("Guardar");
        await RellenarAsync(e, ("Concepto", "Diseño web"), ("Cantidad", "2"), ("Precio sin IVA", "100"));
        Sale(e, "200,00 €", "42,00 €", "−30,00 €", "212,00 €");
        await EmitirAsync(e, "F-2027-0001", G("Emitir factura"));
        Sale(e, "1 por comunicar");
        Assert.Single(Directory.GetFiles(e.En("Facturas", "2027"), "F-2027-0001*.pdf"));

        await e.IrAAsync(G("Inicio"));
        await PulsarAsync(e, "Nueva factura");
        await PulsarAsync(e, "Cliente nuevo");
        await PulsarAsync(e, "Particular");
        await RellenarAsync(e, ("Nombre o razón social", "Marta Gil Pérez"), ("NIF", "12345678Z"), ("Dirección", "C/ Ficticia, 3"), ("Código postal", "14001"), ("Localidad", "Córdoba"));
        await e.PulsarAsync("Guardar");
        await RellenarAsync(e, ("Concepto", "Silla"));
        await e.PulsarAsync(e.Visibles<Button>(b => AutomationProperties.GetName(b) == "Más acciones de esta línea").Single());
        await PulsarAsync(e, "Escribir el precio con IVA…");
        await RellenarAsync(e, ("Precio final, con IVA del 21 %", "121"));
        await e.PulsarAsync("Usar este precio");
        Sale(e, "100,00 €", "21,00 €", "121,00 €");
        Assert.False(e.SeLee("Retención"), e.Texto);
        await EmitirAsync(e, "F-2027-0002");

        await AbrirFacturaAsync(e, "F-2027-0001");
        await PulsarAsync(e, "Registrar cobro");
        await RellenarAsync(e, ("Importe", "100"));
        await e.PulsarAsync("Registrar");
        await Escenario.HastaAsync(() => e.SeLee(G("112,00 €")));

        await AbrirFacturaAsync(e, "F-2027-0002");
        await e.PulsarAsync("Más acciones");
        await PulsarAsync(e, "Corregir…");
        await PulsarAsync(e, "El cliente devuelve algo, le hago un descuento o se cancela");
        await e.EscribirAsync("Explícalo en pocas palabras", "La devuelve");
        await e.PulsarAsync("Continuar");
        Sale(e, "−121,00 €");
        await EmitirAsync(e, "R-2027-0001", "Emitir factura rectificativa");
        Assert.Equal(0m, e.P.Cobros.Pendiente(e.P.Facturas.Listar(new()).Single(f => f.NumSerie == "F-2027-0002").Id));
    }

    private static async Task LoDemasAsync(Escenario e)
    {
        await e.IrAAsync(G("Presupuestos"));
        await PulsarAsync(e, "Hacer el primero");
        await PulsarAsync(e, "Estudio Norte SL");
        await RellenarAsync(e, ("Concepto", "Rediseño"), ("Precio sin IVA", "300"));
        await PulsarAsync(e, "Vista previa y entregar");
        await PulsarAsync(e, "Entregar presupuesto");
        await Escenario.HastaAsync(() => e.Pagina is ModeloDetallePresupuesto { Presupuesto: not null, Paginas.Count: > 0 });
        await e.CalmaAsync();
        await PulsarAsync(e, "Aceptado");
        await Escenario.HastaAsync(() => e.SePuedePulsar("Hacer factura"));
        await PulsarAsync(e, "Hacer factura");
        Sale(e, "318,00 €");
        await EmitirAsync(e, "F-2027-0003");

        // Equivocarse a propósito
        await e.IrAAsync(G("Inicio"));
        await PulsarAsync(e, "Nueva factura");
        await PulsarAsync(e, "Cliente nuevo");
        await PulsarAsync(e, "Particular");
        await RellenarAsync(e, ("NIF", "12345678A"));
        Assert.True(e.SeLee("Este NIF no es correcto"), e.Texto);
        await e.PulsarAsync("Cancelar");
        await PulsarAsync(e, "Estudio Norte SL");
        await e.EscribirAsync("Concepto", "Sin precio");
        await PulsarAsync(e, "Otro día");
        await RellenarAsync(e, ("Día en que se hizo el trabajo", "31/2"));
        await PulsarAsync(e, "Vista previa y emitir");
        Assert.True(e.SeLee("Escribe qué día se hizo el trabajo"), e.Texto);
        await e.PulsarAsync("Hoy");
        await PulsarAsync(e, "Vista previa y emitir");
        await Escenario.HastaAsync(() => e.Pagina is ModeloVistaPrevia { Revisado: true });
        Assert.False(e.SePuedePulsar("Emitir factura"));
        Assert.True(e.SeLee("precio"), e.Texto);

        await e.IrAAsync(G("Informes"));
        await PulsarAsync(e, "IVA");
        await Escenario.HastaAsync(() => e.SePuedePulsar(G("Exportar a Excel")));
        Sale(e, "500,00 €", "105,00 €");
    }

    private static async Task CopiaAsync(Escenario e, string clave)
    {
        await e.IrAAsync(G("Configuración"));
        await PulsarAsync(e, "Copias de seguridad");
        await PulsarAsync(e, "Comprobar una copia…");
        await Escenario.HastaAsync(() => e.Visibles<ListBoxItem>(i => i.DataContext is FilaCopia).Any());
        await e.PulsarAsync(e.Visibles<ListBoxItem>(i => i.DataContext is FilaCopia).First());
        await e.EscribirAsync("Clave de recuperación", clave);
        await e.PulsarAsync("Comprobar");
        await Escenario.HastaAsync(() => e.SeLee(G("Esta copia está entera y se abre con tu hoja")));
        await e.PulsarAsync("Cerrar");
    }
}

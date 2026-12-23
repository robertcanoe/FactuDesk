using Avalonia.Controls;
using Avalonia.Controls.Templates;
using FactuDesk.Escritorio.Modelos;

namespace FactuDesk.Escritorio.Vistas;

/// <summary>Qué vista dibuja cada modelo. Una tabla a la vista, sin buscar nada por el nombre.</summary>
public sealed class SelectorVistas : IDataTemplate
{
    public bool Match(object? data) => data is Modelo or ModeloPrincipal;

    public Control? Build(object? param) => param switch
    {
        ModeloPrincipal => new VistaPrincipal(),
        ModeloAsistente => new VistaAsistente(),
        ModeloDatosCerrados => new VistaDatosCerrados(),
        ModeloBloqueo => new VistaBloqueo(),
        ModeloInicio => new VistaInicio(),
        ModeloFacturas => new VistaFacturas(),
        ModeloEditor => new VistaEditor(),
        ModeloVistaPrevia => new VistaVistaPrevia(),
        ModeloDetalleFactura => new VistaDetalleFactura(),
        ModeloClientes => new VistaClientes(),
        ModeloFichaCliente => new VistaFichaCliente(),
        ModeloPresupuestos => new VistaPresupuestos(),
        ModeloDetallePresupuesto => new VistaDetallePresupuesto(),
        ModeloArticulos => new VistaArticulos(),
        ModeloInformes => new VistaInformes(),
        ModeloConfiguracion => new VistaConfiguracion(),
        ModeloMisDatos => new VistaMisDatos(),
        ModeloImpuestos => new VistaImpuestos(),
        ModeloNumeracion => new VistaNumeracion(),
        ModeloFormasPago => new VistaFormasPago(),
        ModeloHacienda => new VistaHacienda(),
        ModeloCorreo => new VistaCorreo(),
        ModeloCopias => new VistaCopias(),
        ModeloSeguridad => new VistaSeguridad(),
        ModeloHistorial => new VistaHistorial(),
        ModeloVersion => new VistaVersion(),
        ModeloConciliacion => new VistaConciliacion(),
        DialogoConfirmar => new VistaConfirmar(),
        DialogoCliente => new VistaDialogoCliente(),
        DialogoArticulo => new VistaDialogoArticulo(),
        DialogoElegirArticulo => new VistaElegirArticulo(),
        DialogoPrecioConIva => new VistaPrecioConIva(),
        DialogoCobro => new VistaCobro(),
        DialogoCorregir => new VistaCorregir(),
        DialogoCorreo => new VistaEnviarCorreo(),
        DialogoCuentaCorreo => new VistaCuentaCorreo(),
        DialogoImprimir => new VistaImprimir(),
        DialogoEmitida => new VistaEmitida(),
        DialogoRestaurar => new VistaRestaurar(),
        DialogoImportarClientes => new VistaImportarClientes(),
        DialogoDeclaracion => new VistaDeclaracion(),
        DialogoAyuda => new VistaAyuda(),
        _ => null,
    };
}

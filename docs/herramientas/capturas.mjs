// Renueva las imágenes de la documentación y la portada, con las pantallas que dibujan las pruebas. Todos los datos son inventados.
//
//   CAPTURAS=carpeta ESCALA=2 dotnet run --project tests/FactuDesk.Escritorio.Pruebas
//   node docs/herramientas/capturas.mjs carpeta
import { join } from 'node:path'
import { estudio, imagen, marco } from './estudio.mjs'

const RAIZ = join(import.meta.dirname, '../..')
const carpeta = process.argv[2]
if (!carpeta) throw new Error('Falta la carpeta con las pantallas que han dibujado las pruebas.')

/** Nombre en la documentación: el de la prueba. Las que enseñan rutas o claves de una prueba no se usan. */
const PANTALLAS = {
  inicio: '01-inicio',
  facturas: '02-facturas',
  editor: '23-editor',
  'vista-previa': '24-vista-previa',
  'no-se-puede-emitir': '28-no-se-puede-emitir',
  detalle: '26-detalle',
  cobro: '31-cobro-parcial',
  corregir: '34-corregir',
  correo: '40-correo-sin-cuenta',
  clientes: '03-clientes',
  'me-deben': '43-me-deben',
  ficha: '44-ficha',
  'cliente-nuevo': '22-cliente-nuevo',
  presupuestos: '04-presupuestos',
  presupuesto: '39-presupuesto-entregado',
  productos: '05-articulos',
  informes: '06-informes',
  configuracion: '07-configuracion',
  hacienda: '14-hacienda',
  'por-revisar': '37-hacienda-rechaza',
  bienvenida: '50-bienvenida',
  'tus-datos': '51-tus-datos',
  tributas: '52-como-tributas',
  numeracion: '53-numeracion',
  ayuda: '71-ayuda',
}

/** Las de la app salen de su propia documentación: aquí solo se les pone el marco. */
const MOVIL = { 'movil-inicio': 'inicio', 'movil-factura': 'factura', 'movil-cobro': 'cobro' }

const { pintar, cerrar } = await estudio(join(RAIZ, 'docs/img'))
const icono = imagen(join(RAIZ, 'src/FactuDesk.Escritorio/Recursos/factudesk.png'))
const pantalla = (nombre) => imagen(join(carpeta, `${PANTALLAS[nombre]}.png`))
const movil = (nombre, ancho) => marco({ tipo: 'movil' }, imagen(join(RAIZ, `movil/docs/img/${MOVIL[nombre]}.png`)), ancho)

/** La pantalla dentro de una ventana. La barra es un dibujo: la de verdad la pone Windows. */
const ventana = (nombre, ancho) => {
  const u = ancho / 1280
  return `<div style="width:${ancho}px;overflow:hidden;border:1px solid #c5ccd6;border-radius:${10 * u}px;background:#fff">
    <div style="display:flex;align-items:center;gap:${9 * u}px;height:${34 * u}px;padding:0 ${16 * u}px 0 ${11 * u}px;background:#eef1f5;color:#3b4552;font:500 ${13.5 * u}px Outfit">
      <img src="${icono}" width="${18 * u}" height="${18 * u}">FactuDesk (pruebas)
      <svg style="margin-left:auto" width="${112 * u}" height="${11 * u}" viewBox="0 0 112 11" fill="none" stroke="#3b4552"><path d="M1 5.5h10M51.5 1.5h8v8h-8zM101 1l9 9m0-9-9 9"/></svg>
    </div>
    <img src="${pantalla(nombre)}" style="display:block;width:100%">
  </div>`
}

for (const nombre of Object.keys(PANTALLAS)) {
  await pintar(nombre, ventana(nombre, 1280), { ancho: 1300, alto: 860, escala: 1.25, calidad: 0.86 })
}

for (const nombre of Object.keys(MOVIL)) {
  await pintar(nombre, movil(nombre, 408), { ancho: 440, alto: 960, escala: 1.4 })
}

for (const [tema, tinta, fondo] of [
  ['light', '#10233d', 'radial-gradient(900px 720px at 92% 8%, #cfe2f8 0%, #fff0 70%), linear-gradient(125deg, #f8fafd, #e3ecf7)'],
  ['dark', '#f2f6fb', 'radial-gradient(1000px 760px at 92% 4%, #1f5fa6 0%, #0000 70%), linear-gradient(125deg, #0b1524, #12243d)'],
]) {
  const puesta = (html, x, y) => `<div style="position:absolute;left:${x}px;top:${y}px;filter:drop-shadow(0 26px 36px ${tema === 'dark' ? '#000a' : '#10233d47'})">${html}</div>`
  await pintar(
    `portada-${tema}`,
    `<div style="position:relative;width:1600px;height:900px;border-radius:36px;overflow:hidden;color:${tinta};background:${fondo}">
      <div style="position:absolute;left:90px;top:200px">
        <img src="${icono}" width="150" height="150" style="display:block">
        <h1 style="margin:30px 0 18px;font-size:104px;font-weight:700;line-height:1;letter-spacing:-.02em">FactuDesk</h1>
        <p style="font-size:38px;line-height:1.32;opacity:.88">Facturas y presupuestos<br>en el ordenador, y los cobros<br>también en el móvil</p>
      </div>
      ${puesta(ventana('inicio', 800), 660, 76)}${puesta(ventana('vista-previa', 580), 716, 418)}${puesta(movil('movil-inicio', 268), 1262, 236)}
    </div>`,
  )
}
await cerrar()

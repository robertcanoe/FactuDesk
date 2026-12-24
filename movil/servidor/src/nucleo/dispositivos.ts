import type { Orden } from './basedatos.ts';
import { HUELLA, ID, leerJson, parametro } from './entrada.ts';
import { ErrorApi } from './errores.ts';
import { type Contexto, json } from './tipos.ts';
import { huella } from './utiles.ts';

const MINUTOS_CODIGO = 10;
const MAXIMO_CODIGOS = 5;
const MAXIMO_MOVILES = 5;
const CODIGO = /^[A-Za-z0-9_-]{22}$/;
const NOMBRE = /^[A-Za-z0-9+/]{40,680}={0,2}$/; // Un sobre cifrado, en base 64

/** Lo que se borra al vaciar el servidor. Las filas de los aparatos se quedan, como revocadas: así se enteran y borran sus datos. */
export const VACIAR = (ahora: string): Orden[] => [
  ['DELETE FROM operacion'],
  ['DELETE FROM documento'],
  ['DELETE FROM paquete'],
  ['DELETE FROM emparejamiento'],
  [`UPDATE dispositivo SET revocado_en = ? WHERE papel = 'MOVIL' AND revocado_en IS NULL`, ahora],
];

/** Da de alta el ordenador con la clave de instalación. Si ya hay otro, hay que pedir expresamente sustituirlo, y se empieza de cero. */
export async function alta({ bd, peticion, ahora }: Contexto): Promise<Response> {
  const p = await leerJson(peticion, { id: ID, huella: HUELLA, sustituir: 'boolean' }, ['sustituir']);
  const momento = ahora().toISOString();
  const [actual] = await bd.filas(`SELECT id, huella FROM dispositivo WHERE papel = 'ORDENADOR' AND revocado_en IS NULL`);
  if (actual && actual['id'] === p.id && actual['huella'] === p.huella) return json({ id: p.id, papel: 'ORDENADOR' }); // Se repite porque no llegó la respuesta
  if (actual && !p.sustituir) throw new ErrorApi('YA_HAY_ORDENADOR');
  await insertar(bd.escribir(
    // No se les echa: ha cambiado el ordenador. El móvil conserva los cobros que apuntó, para enviárselos al nuevo. Sin pedirlo no se quita a otro
    // ordenador, tampoco si se ha dado de alta hace un instante: entonces choca con «un_solo_ordenador»
    [`UPDATE dispositivo SET revocado_en = ?, sustituido = 1 WHERE revocado_en IS NULL AND (papel = 'MOVIL' OR ? = 1)`, momento, p.sustituir ? 1 : 0],
    ...VACIAR(momento),
    [`INSERT INTO dispositivo (id, papel, huella, creado_en) VALUES (?, 'ORDENADOR', ?, ?)`, p.id, p.huella, momento],
  ));
  return json({ id: p.id, papel: 'ORDENADOR' }, 201);
}

/** El ordenador deja la huella de un código que enseñará en un QR. El código en sí no lo ve el servidor hasta que se usa. */
export async function crearEmparejamiento({ bd, peticion, ahora }: Contexto): Promise<Response> {
  const p = await leerJson(peticion, { huella: HUELLA });
  const momento = ahora();
  const caduca = new Date(momento.getTime() + MINUTOS_CODIGO * 60_000).toISOString();
  const [, creado] = await insertar(bd.escribir(
    ['DELETE FROM emparejamiento WHERE caduca_en <= ?', momento.toISOString()],
    ['INSERT INTO emparejamiento (huella, caduca_en) SELECT ?, ? WHERE (SELECT count(*) FROM emparejamiento WHERE usado_por IS NULL) < ?', p.huella, caduca, MAXIMO_CODIGOS],
  ));
  if (creado !== 1) throw new ErrorApi('DEMASIADAS_PETICIONES', { espera: MINUTOS_CODIGO * 60 });
  return json({ caducaEn: caduca }, 201);
}

/** El móvil se registra con el código. Repetirlo con la misma credencial vale, por si se cortó la conexión; con otra, no. */
export async function registrarMovil({ bd, peticion, ahora }: Contexto): Promise<Response> {
  const p = await leerJson(peticion, { codigo: CODIGO, id: ID, huella: HUELLA, nombre: NOMBRE });
  const momento = ahora().toISOString();
  const codigo = await huella(p.codigo);
  const yaEra = async () => (await bd.filas(`SELECT 1 AS si FROM emparejamiento e JOIN dispositivo d ON d.id = e.usado_por WHERE e.huella = ? AND d.id = ? AND d.huella = ? AND d.revocado_en IS NULL`, codigo, p.id, p.huella)).length > 0;
  if (await yaEra()) return json({ id: p.id, papel: 'MOVIL' });

  // Todo se mira dentro de la misma transacción que lo cambia: si llegan varios móviles a la vez con el mismo código, solo entra uno
  const [entra] = await insertar(bd.escribir(
    [`INSERT INTO dispositivo (id, papel, huella, nombre, creado_en) SELECT ?, 'MOVIL', ?, ?, ? WHERE EXISTS (SELECT 1 FROM emparejamiento WHERE huella = ? AND usado_por IS NULL AND caduca_en > ?)
        AND (SELECT count(*) FROM dispositivo WHERE papel = 'MOVIL' AND revocado_en IS NULL) < ?`,
      p.id, p.huella, p.nombre, momento, codigo, momento, MAXIMO_MOVILES],
    ['UPDATE emparejamiento SET usado_por = ? WHERE huella = ? AND usado_por IS NULL AND EXISTS (SELECT 1 FROM dispositivo WHERE id = ? AND huella = ?)', p.id, codigo, p.id, p.huella],
  ));
  if (entra !== 1) {
    if (await yaEra()) return json({ id: p.id, papel: 'MOVIL' });
    const [libre] = await bd.filas('SELECT 1 AS si FROM emparejamiento WHERE huella = ? AND usado_por IS NULL AND caduca_en > ?', codigo, momento);
    throw libre ? new ErrorApi('DEMASIADOS_MOVILES', { maximo: MAXIMO_MOVILES }) : new ErrorApi('CODIGO_NO_VALIDO');
  }

  return json({ id: p.id, papel: 'MOVIL' }, 201);
}

export async function listarDispositivos({ bd }: Contexto): Promise<Response> {
  const filas = await bd.filas('SELECT id, papel, nombre, creado_en, ultimo_acceso, revocado_en FROM dispositivo ORDER BY creado_en, id');
  return json({ dispositivos: filas.map((f) => ({ id: f['id'], papel: f['papel'], nombre: f['nombre'], creadoEn: f['creado_en'], ultimoAcceso: f['ultimo_acceso'], revocadoEn: f['revocado_en'] })) });
}

export const quienSoy = async ({ quien }: Contexto): Promise<Response> => json({ id: quien.id, papel: quien.papel });

/** El ordenador desconecta cualquiera; un móvil, solo a sí mismo. No se borra la fila: el aparato tiene que enterarse de que se le ha echado. */
export async function revocar({ bd, quien, parametros, ahora }: Contexto): Promise<Response> {
  const pedido = parametros['id'] === 'yo' ? quien.id : parametro(parametros, 'id', ID);
  if (quien.papel !== 'ORDENADOR' && pedido !== quien.id) throw new ErrorApi('SIN_PERMISO');
  const [existe] = await bd.filas('SELECT 1 AS si FROM dispositivo WHERE id = ?', pedido);
  if (!existe) throw new ErrorApi('NO_EXISTE');
  await bd.escribir(['UPDATE dispositivo SET revocado_en = ? WHERE id = ? AND revocado_en IS NULL', ahora().toISOString(), pedido]);
  return new Response(null, { status: 204 });
}

/** Un identificador o una huella que ya existen no son un fallo del servidor: es que la petición no vale. */
async function insertar<T>(escritura: Promise<T>): Promise<T> {
  try {
    return await escritura;
  } catch (e) {
    if (/dispositivo\.papel/.test(String(e))) throw new ErrorApi('YA_HAY_ORDENADOR');
    if (/UNIQUE|constraint/i.test(String(e))) throw new ErrorApi('PETICION_NO_VALIDA', { motivo: 'Ese identificador ya está en uso.' });
    throw e;
  }
}

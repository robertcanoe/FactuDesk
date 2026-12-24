import { VACIAR } from './dispositivos.ts';
import { entero, ID_DOCUMENTO, leerSobre, MAXIMO_OPERACION, NOMBRE_PAQUETE, parametro, UID } from './entrada.ts';
import { ErrorApi } from './errores.ts';
import { type Contexto, json } from './tipos.ts';
import { aBase64, deBase64 } from './utiles.ts';

const MAXIMO_VERSION = 2_147_483_647;
const MAXIMO_SIN_RECOGER = 1_000;

/** Se mira al escribir, no solo al llegar: a un aparato desconectado no le vale haber empezado antes. */
const SIGUE_CONECTADO = 'EXISTS (SELECT 1 FROM dispositivo WHERE id = ? AND revocado_en IS NULL)';

const sobre = (contenido: unknown, cabeceras: Record<string, string>): Response =>
  new Response(deBase64(String(contenido)) as BodyInit, { headers: { 'Content-Type': 'application/octet-stream', ...cabeceras } });

// ── Paquetes: lo que publica el ordenador ───────────────────────────────────

export async function listarPaquetes({ bd }: Contexto): Promise<Response> {
  const filas = await bd.filas('SELECT nombre, version, suma, tamano, publicado_en FROM paquete ORDER BY nombre');
  return json({ paquetes: filas.map((f) => ({ nombre: f['nombre'], version: f['version'], suma: f['suma'], tamano: f['tamano'], publicadoEn: f['publicado_en'] })) });
}

export async function leerPaquete({ bd, parametros }: Contexto): Promise<Response> {
  const [f] = await bd.filas('SELECT version, suma, contenido FROM paquete WHERE nombre = ?', parametro(parametros, 'nombre', NOMBRE_PAQUETE));
  if (!f) throw new ErrorApi('NO_EXISTE');
  return sobre(f['contenido'], { 'X-Version': String(f['version']), 'X-Suma': String(f['suma']) });
}

/** Solo admite una versión mayor que la que hay: ni un ordenador restaurado ni un reenvío pueden hacer retroceder los datos. */
export async function publicarPaquete({ bd, peticion, parametros, quien, ahora }: Contexto): Promise<Response> {
  const nombre = parametro(parametros, 'nombre', NOMBRE_PAQUETE);
  const version = entero(peticion.headers.get('X-Version'), 0, 1, MAXIMO_VERSION);
  if (version === 0) throw new ErrorApi('PETICION_NO_VALIDA', { motivo: 'Falta la versión.' });
  const { contenido, suma } = await leerSobre(peticion);
  const [cambia] = await bd.escribir([
    `INSERT INTO paquete (nombre, version, suma, tamano, contenido, publicado_en) SELECT ?, ?, ?, ?, ?, ? WHERE ${SIGUE_CONECTADO}
       ON CONFLICT (nombre) DO UPDATE SET version = excluded.version, suma = excluded.suma, tamano = excluded.tamano, contenido = excluded.contenido, publicado_en = excluded.publicado_en
       WHERE excluded.version > paquete.version`,
    nombre, version, suma, contenido.length, aBase64(contenido), ahora().toISOString(), quien.id,
  ]);
  if (cambia === 1) return json({ nombre, version }, 201);
  const [hay] = await bd.filas('SELECT version, suma FROM paquete WHERE nombre = ?', nombre);
  if (hay?.['version'] === version && hay['suma'] === suma) return json({ nombre, version }); // Se repite porque no llegó la respuesta
  throw new ErrorApi('VERSION_ANTIGUA', { version: hay?.['version'] });
}

export async function borrarPaquete({ bd, parametros }: Contexto): Promise<Response> {
  await bd.escribir(['DELETE FROM paquete WHERE nombre = ?', parametro(parametros, 'nombre', NOMBRE_PAQUETE)]);
  return new Response(null, { status: 204 });
}

// ── Documentos: los PDF ─────────────────────────────────────────────────────

export async function listarDocumentos({ bd, url }: Contexto): Promise<Response> {
  const limite = entero(url.searchParams.get('limite'), 500, 1, 1_000);
  const despues = url.searchParams.get('despues') ?? '';
  if (despues !== '' && !ID_DOCUMENTO.test(despues)) throw new ErrorApi('PETICION_NO_VALIDA', { motivo: 'La dirección no es válida.', campo: 'despues' });
  const filas = await bd.filas('SELECT id, suma, tamano FROM documento WHERE id > ? ORDER BY id LIMIT ?', despues, limite + 1);
  return json({ documentos: filas.slice(0, limite).map((f) => ({ id: f['id'], suma: f['suma'], tamano: f['tamano'] })), hayMas: filas.length > limite });
}

export async function leerDocumento({ bd, parametros }: Contexto): Promise<Response> {
  const [f] = await bd.filas('SELECT suma, contenido FROM documento WHERE id = ?', parametro(parametros, 'id', ID_DOCUMENTO));
  if (!f) throw new ErrorApi('NO_EXISTE');
  return sobre(f['contenido'], { 'X-Suma': String(f['suma']) });
}

/** Un documento no cambia nunca. Para corregirlo hay que retirarlo antes. */
export async function subirDocumento({ bd, peticion, parametros, quien, ahora }: Contexto): Promise<Response> {
  const id = parametro(parametros, 'id', ID_DOCUMENTO);
  const { contenido, suma } = await leerSobre(peticion);
  const [nuevo] = await bd.escribir([`INSERT INTO documento (id, suma, tamano, contenido, publicado_en) SELECT ?, ?, ?, ?, ? WHERE ${SIGUE_CONECTADO} ON CONFLICT (id) DO NOTHING`, id, suma, contenido.length, aBase64(contenido), ahora().toISOString(), quien.id]);
  if (nuevo === 1) return json({ id }, 201);
  const [hay] = await bd.filas('SELECT suma FROM documento WHERE id = ?', id);
  if (hay?.['suma'] === suma) return json({ id });
  throw new ErrorApi('CONTENIDO_DISTINTO');
}

export async function borrarDocumento({ bd, parametros }: Contexto): Promise<Response> {
  await bd.escribir(['DELETE FROM documento WHERE id = ?', parametro(parametros, 'id', ID_DOCUMENTO)]);
  return new Response(null, { status: 204 });
}

// ── Operaciones: los cobros que apunta el móvil ─────────────────────────────

/**
 * El móvil lo repite hasta estar seguro de que ha llegado. Cien veces la misma operación es una operación. Mientras el ordenador no recoja, cada móvil
 * puede dejar mil: son meses de trabajo, y quien robe una credencial no llena la base de datos. Las demás esperan en el móvil.
 */
export async function dejarOperacion({ bd, peticion, parametros, quien, ahora }: Contexto): Promise<Response> {
  const uid = parametro(parametros, 'uid', UID);
  const { contenido, suma } = await leerSobre(peticion, MAXIMO_OPERACION);
  const [nueva] = await bd.escribir([
    `INSERT INTO operacion (uid, dispositivo_id, suma, contenido, recibida_en) SELECT ?, ?, ?, ?, ? WHERE ${SIGUE_CONECTADO} AND (SELECT count(*) FROM operacion WHERE dispositivo_id = ?) < ? ON CONFLICT (uid) DO NOTHING`,
    uid, quien.id, suma, aBase64(contenido), ahora().toISOString(), quien.id, quien.id, MAXIMO_SIN_RECOGER,
  ]);
  const [hay] = await bd.filas('SELECT numero, dispositivo_id, suma FROM operacion WHERE uid = ?', uid);
  if (!hay) throw new ErrorApi('SIN_SITIO');
  if (hay['suma'] !== suma || hay['dispositivo_id'] !== quien.id) throw new ErrorApi('CONTENIDO_DISTINTO');
  return json({ uid, numero: hay['numero'] }, nueva === 1 ? 201 : 200);
}

export async function recogerOperaciones({ bd, url }: Contexto): Promise<Response> {
  const desde = entero(url.searchParams.get('desde'), 0, 0, Number.MAX_SAFE_INTEGER);
  const limite = entero(url.searchParams.get('limite'), 100, 1, 200);
  const filas = await bd.filas('SELECT numero, uid, dispositivo_id, contenido, recibida_en FROM operacion WHERE numero > ? ORDER BY numero LIMIT ?', desde, limite + 1);
  return json({
    operaciones: filas.slice(0, limite).map((f) => ({ numero: f['numero'], uid: f['uid'], dispositivo: f['dispositivo_id'], recibidaEn: f['recibida_en'], contenido: f['contenido'] })),
    hayMas: filas.length > limite,
  });
}

export async function limpiarOperaciones({ bd, url }: Contexto): Promise<Response> {
  const hasta = entero(url.searchParams.get('hasta'), -1, 0, Number.MAX_SAFE_INTEGER);
  if (hasta < 0) throw new ErrorApi('PETICION_NO_VALIDA', { motivo: 'Falta «hasta».' });
  const [n] = await bd.escribir(['DELETE FROM operacion WHERE numero <= ?', hasta]);
  return json({ borradas: n ?? 0 });
}

export async function borrarTodo({ bd, ahora }: Contexto): Promise<Response> {
  await bd.escribir(...VACIAR(ahora().toISOString()));
  return new Response(null, { status: 204 });
}

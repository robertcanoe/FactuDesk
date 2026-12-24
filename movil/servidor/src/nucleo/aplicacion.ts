import { migrar } from './basedatos.ts';
import { type CodigoError, ErrorApi, ERRORES } from './errores.ts';
import { RUTAS } from './rutas.ts';
import type { Contexto, Entorno, Identidad, Papel } from './tipos.ts';
import { huella, iguales } from './utiles.ts';

const CABECERAS = {
  'Cache-Control': 'no-store',
  'X-Content-Type-Options': 'nosniff',
  'Strict-Transport-Security': 'max-age=31536000',
  'Referrer-Policy': 'no-referrer',
  'Content-Security-Policy': "default-src 'none'",
};

const CREDENCIAL = /^Bearer ([A-Za-z0-9_-]{22})\.([A-Za-z0-9_-]{43})$/;
const MINIMO_CLAVE = 32;
const ANOTAR_ACCESO_CADA = 60 * 60_000;

/** Las bases de datos que ya se han puesto al día. Cada copia del programa lo mira una vez, al recibir a alguien. */
const alDia = new WeakSet<object>();

const patrones = RUTAS.map((r) => ({ r, patron: new URLPattern({ pathname: r.ruta }) }));

/** Recibe una petición y contesta. No sabe si corre en Cloudflare o en Node. */
export async function atender(entorno: Entorno, peticion: Request, origen: string): Promise<Response> {
  try {
    return conCabeceras(await encaminar(entorno, peticion, origen));
  } catch (e) {
    if (e instanceof ErrorApi) return conCabeceras(respuestaError(e.codigo, e.datos));
    // Sin la dirección ni el contenido: solo qué ha fallado
    console.error('Error interno:', e instanceof Error ? e.message : 'desconocido');
    const codigo = codigoDe(String(e));
    if (codigo === 'SIN_PREPARAR') alDia.delete(entorno.bd); // Alguien ha borrado las tablas. En la petición siguiente se vuelven a crear
    return conCabeceras(respuestaError(codigo, codigo === 'LIMITE_DIARIO' ? { espera: hastaMedianoche(entorno.ahora()) } : {}));
  }
}

/** Lo que la base de datos dice con palabras. Las de los límites son las de D1: https://developers.cloudflare.com/d1/observability/debug-d1/ */
function codigoDe(fallo: string): CodigoError {
  if (/daily row (read|write) limit/i.test(fallo)) return 'LIMITE_DIARIO';
  if (/maximum DB size|maximum account storage|database or disk is full/i.test(fallo)) return 'SIN_SITIO';
  return /no such table/i.test(fallo) ? 'SIN_PREPARAR' : 'ERROR_INTERNO';
}

/** Segundos hasta las 00:00 UTC, cuando Cloudflare pone a cero lo gastado. Si acaban de dar, es que se está retrasando: unos minutos. */
function hastaMedianoche(ahora: Date): number {
  const van = Math.floor((ahora.getTime() / 1000) % 86_400);
  return van < 15 * 60 ? 5 * 60 : 86_400 - van;
}

async function encaminar(entorno: Entorno, peticion: Request, origen: string): Promise<Response> {
  const url = new URL(peticion.url);
  const queEncajan = patrones.flatMap(({ r, patron }) => {
    const m = patron.exec({ pathname: url.pathname });
    return m ? [{ r, parametros: m.pathname.groups as Record<string, string> }] : [];
  });
  if (queEncajan.length === 0) throw new ErrorApi('NO_EXISTE');
  const elegida = queEncajan.find(({ r }) => r.metodo === peticion.method);
  if (!elegida) throw new ErrorApi('METODO_NO_ADMITIDO', { admitidos: queEncajan.map(({ r }) => r.metodo) });

  const { r, parametros } = elegida;
  const contexto: Contexto = { ...entorno, peticion, url, parametros, origen, quien: { id: '', papel: 'MOVIL' } };
  try {
    if (r.permiso === 'CUALQUIERA') return await r.hacer(contexto);
    if (!alDia.has(entorno.bd)) {
      await migrar(entorno.bd);
      alDia.add(entorno.bd);
    }

    if (r.permiso === 'CODIGO') return await r.hacer(contexto);
    if (r.permiso === 'INSTALACION') {
      await exigirClaveInstalacion(entorno, peticion);
      return await r.hacer(contexto);
    }

    const quien = await identificar(entorno, peticion);
    if (!r.permiso.includes(quien.papel)) throw new ErrorApi('SIN_PERMISO');
    return await r.hacer({ ...contexto, quien });
  } catch (e) {
    if (!(e instanceof ErrorApi) || (e.codigo !== 'CREDENCIAL_NO_VALIDA' && e.codigo !== 'CODIGO_NO_VALIDO')) throw e;
    // Solo se frena a quien falla: desde la misma conexión a internet puede estar llamando quien sí tiene credencial
    const ahora = entorno.ahora().getTime();
    const espera = entorno.limitador.espera(origen, ahora);
    if (espera > 0) throw new ErrorApi('DEMASIADAS_PETICIONES', { espera });
    entorno.limitador.anotarFallo(origen, ahora);
    throw e;
  }
}

async function identificar({ bd, ahora }: Entorno, peticion: Request): Promise<Identidad> {
  const cabecera = peticion.headers.get('Authorization');
  if (!cabecera) throw new ErrorApi('SIN_CREDENCIAL');
  const [, id, secreto] = CREDENCIAL.exec(cabecera) ?? [];
  if (!id || !secreto) throw new ErrorApi('CREDENCIAL_NO_VALIDA');
  const [fila] = await bd.filas('SELECT papel, huella, ultimo_acceso, revocado_en, sustituido FROM dispositivo WHERE id = ?', id);
  // Se calcula la huella también si el aparato no existe, para no tardar menos en ese caso
  if (!iguales(await huella(secreto), String(fila?.['huella'] ?? '')) || !fila) throw new ErrorApi('CREDENCIAL_NO_VALIDA');
  if (fila['revocado_en']) throw new ErrorApi(fila['sustituido'] ? 'ORDENADOR_SUSTITUIDO' : 'DISPOSITIVO_REVOCADO');

  const momento = ahora();
  if (momento.getTime() - Date.parse(String(fila['ultimo_acceso'] ?? 0)) > ANOTAR_ACCESO_CADA || !fila['ultimo_acceso'])
    // Es solo informativo. Si hoy ya no se puede escribir, que al menos se pueda leer
    await bd.escribir(['UPDATE dispositivo SET ultimo_acceso = ? WHERE id = ?', momento.toISOString(), id]).catch(() => undefined);
  return { id, papel: fila['papel'] as Papel };
}

async function exigirClaveInstalacion(entorno: Entorno, peticion: Request): Promise<void> {
  const claveInstalacion = entorno.claveInstalacion?.trim(); // Al pegarla en el panel es fácil que lleve detrás un espacio o un salto de línea
  if (!claveInstalacion || claveInstalacion.length < MINIMO_CLAVE) throw new ErrorApi('SIN_PREPARAR');
  const cabecera = peticion.headers.get('Authorization');
  if (!cabecera) throw new ErrorApi('SIN_CREDENCIAL');
  if (!iguales(await huella(cabecera), await huella(`Bearer ${claveInstalacion}`))) throw new ErrorApi('CREDENCIAL_NO_VALIDA');
}

function respuestaError(codigo: CodigoError, datos: Record<string, unknown> = {}): Response {
  const [estado, titulo] = ERRORES[codigo];
  const r = new Response(JSON.stringify({ status: estado, codigo, title: titulo, ...datos }), { status: estado, headers: { 'Content-Type': 'application/problem+json; charset=utf-8' } });
  if (codigo === 'DEMASIADAS_PETICIONES' || codigo === 'LIMITE_DIARIO') r.headers.set('Retry-After', String(datos['espera'] ?? 60));
  if (codigo === 'METODO_NO_ADMITIDO') r.headers.set('Allow', (datos['admitidos'] as string[]).join(', '));
  if (estado === 401) r.headers.set('WWW-Authenticate', 'Bearer');
  return r;
}

function conCabeceras(r: Response): Response {
  for (const [k, v] of Object.entries(CABECERAS)) r.headers.set(k, v);
  return r;
}

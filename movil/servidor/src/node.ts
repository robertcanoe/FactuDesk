import { createServer, type IncomingMessage, type Server, type ServerResponse } from 'node:http';
import { Readable } from 'node:stream';
import { pipeline } from 'node:stream/promises';
import { atender } from './nucleo/aplicacion.ts';
import { migrar } from './nucleo/basedatos.ts';
import type { Entorno } from './nucleo/tipos.ts';
import { Limitador } from './nucleo/utiles.ts';
import { BaseDatosSqlite } from './sqlite.ts';

/** Pone un servidor HTTP de Node delante del núcleo. El HTTPS lo pone quien esté delante: Caddy, nginx… */
export function servir(entorno: Entorno, trasProxy = false): Server {
  const servidor = createServer((entra, sale) => void contestar(entorno, entra, sale, trasProxy).catch(() => sale.destroy()));
  servidor.requestTimeout = 60_000;
  servidor.headersTimeout = 15_000;
  servidor.maxHeadersCount = 50;
  return servidor;
}

async function contestar(entorno: Entorno, entra: IncomingMessage, sale: ServerResponse, trasProxy: boolean): Promise<void> {
  const metodo = entra.method ?? 'GET';
  const cabeceras = new Headers();
  for (const [k, v] of Object.entries(entra.headers)) if (v !== undefined) cabeceras.set(k, Array.isArray(v) ? v.join(', ') : v);
  const conCuerpo = metodo !== 'GET' && metodo !== 'HEAD';
  const peticion = new Request(new URL(entra.url ?? '/', 'http://servidor'), { method: metodo, headers: cabeceras, ...(conCuerpo ? { body: cuerpoDe(entra), duplex: 'half' } : {}) } as RequestInit);
  const reenviado = trasProxy ? entra.headers['x-forwarded-for'] : undefined;
  const origen = (Array.isArray(reenviado) ? reenviado[0] : reenviado)?.split(',').at(-1)?.trim() ?? entra.socket.remoteAddress ?? 'desconocido';
  const respuesta = await atender(entorno, peticion, origen);
  if (!entra.complete) desechar(entra);
  sale.writeHead(respuesta.status, Object.fromEntries(respuesta.headers));
  if (respuesta.body) await pipeline(Readable.fromWeb(respuesta.body as never), sale);
  else sale.end();
}

/** El cuerpo, leído solo a medida que alguien lo pide: a quien no trae credencial no se le lee nada. */
function cuerpoDe(entra: IncomingMessage): ReadableStream<Uint8Array> {
  return new ReadableStream<Uint8Array>({
    start(c) {
      entra.on('data', (trozo: Uint8Array) => {
        c.enqueue(trozo);
        entra.pause();
      });
      entra.once('end', () => c.close());
      entra.once('error', (e) => c.error(e));
      entra.pause();
    },
    pull: () => void entra.resume(),
  }, { highWaterMark: 0 });
}

/** Lo que quede por llegar de una petición ya contestada se tira. Si se cortara, quien envía no llegaría a leer por qué se le ha rechazado. */
function desechar(entra: IncomingMessage): void {
  let quedan = 8 * 1024 * 1024;
  entra.removeAllListeners('data').removeAllListeners('end').on('data', (trozo: Uint8Array) => {
    quedan -= trozo.byteLength;
    if (quedan < 0) entra.destroy();
  });
  entra.resume();
}

if (import.meta.main) {
  const { CLAVE_INSTALACION, DATOS = 'buzon.db', PUERTO = '8080', DIRECCION = '127.0.0.1', TRAS_PROXY } = process.env;
  if (!CLAVE_INSTALACION || CLAVE_INSTALACION.length < 32) {
    console.error('Falta CLAVE_INSTALACION, de al menos 32 caracteres al azar.');
    process.exit(1);
  }

  const bd = new BaseDatosSqlite(DATOS);
  await migrar(bd);
  const servidor = servir({ bd, claveInstalacion: CLAVE_INSTALACION, ahora: () => new Date(), limitador: new Limitador() }, TRAS_PROXY === 'si');
  servidor.listen(Number(PUERTO), DIRECCION, () => {
    const a = servidor.address();
    console.log(`Buzón en marcha en http://${DIRECCION}:${typeof a === 'object' ? a?.port : PUERTO}`);
  });
  for (const s of ['SIGINT', 'SIGTERM'] as const) process.once(s, () => servidor.close(() => bd.cerrar()));
}

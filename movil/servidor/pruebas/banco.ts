import { mkdtempSync, readdirSync, readFileSync, rmSync } from 'node:fs';
import { createCipheriv, randomBytes, randomUUID } from 'node:crypto';
import type { AddressInfo } from 'node:net';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import type { D1Database } from '@cloudflare/workers-types';
import { type BaseDatos, migrar } from '../src/nucleo/basedatos.ts';
import { huella, Limitador, sumaHex } from '../src/nucleo/utiles.ts';
import { servir } from '../src/node.ts';
import { BaseDatosSqlite } from '../src/sqlite.ts';

export const CLAVE_INSTALACION = 'clave-de-instalacion-inventada-para-pruebas';

export interface Banco {
  readonly nombre: string;
  readonly url: string;

  /** Adelanta el reloj del servidor. Solo en Node: el de Cloudflare es el de verdad. */
  avanzar?(minutos: number): void;

  /** Todo lo que hay guardado, para buscar en ello lo que no debería estar. */
  volcar(): Promise<string>;
  cerrar(): Promise<void>;
}

/** @param clave Lo que hay escrito en el panel como clave de instalación. */
export async function bancoNode(clave = CLAVE_INSTALACION): Promise<Banco & Required<Pick<Banco, 'avanzar'>>> {
  const carpeta = mkdtempSync(join(tmpdir(), 'buzon-'));
  const bd = new BaseDatosSqlite(join(carpeta, 'buzon.db'));
  await migrar(bd);
  let adelanto = 0;
  const servidor = servir({ bd, claveInstalacion: clave, ahora: () => new Date(Date.now() + adelanto), limitador: new Limitador() }, true);
  await new Promise<void>((listo) => servidor.listen(0, '127.0.0.1', listo));
  return {
    nombre: 'Node',
    url: `http://127.0.0.1:${(servidor.address() as AddressInfo).port}`,
    avanzar: (minutos) => void (adelanto += minutos * 60_000),
    volcar: async () => readdirSync(carpeta).map((a) => readFileSync(join(carpeta, a)).toString('latin1')).join('\n'),
    cerrar: async () => {
      servidor.closeAllConnections();
      await new Promise((listo) => servidor.close(listo));
      bd.cerrar();
      rmSync(carpeta, { recursive: true });
    },
  };
}

/** El motor de Cloudflare (workerd) y su base de datos D1, en este ordenador y sin cuenta. */
export async function bancoCloudflare(entrada = '../src/cloudflare.ts', inspector?: number): Promise<Banco & { bd(): Promise<D1Database> }> {
  const { convertV4MiniflareOptions, Miniflare } = await import('miniflare');
  const { build } = await import('esbuild');
  const hecho = await build({ entryPoints: [new URL(entrada, import.meta.url).pathname], bundle: true, format: 'esm', write: false, external: ['node:*'], logLevel: 'error' });
  const mf = new Miniflare(convertV4MiniflareOptions({
    modules: [{ type: 'ESModule', path: 'cloudflare.js', contents: hecho.outputFiles[0]!.text }], compatibilityDate: '2026-12-01', compatibilityFlags: ['nodejs_compat'], d1Databases: ['BD'],
    bindings: { CLAVE_INSTALACION }, host: '127.0.0.1', port: 0, ...(inspector ? { inspectorPort: inspector } : {}),
  }));
  const url = (await mf.ready).origin;
  return {
    nombre: 'Cloudflare',
    url,
    bd: () => mf.getD1Database('BD') as unknown as Promise<D1Database>,
    volcar: async () => {
      const bd = await mf.getD1Database('BD');
      const tablas = ['dispositivo', 'emparejamiento', 'paquete', 'documento', 'operacion'];
      return (await Promise.all(tablas.map(async (t) => JSON.stringify((await bd.prepare(`SELECT * FROM ${t}`).all()).results)))).join('\n');
    },
    cerrar: () => mf.dispose(),
  };
}

/** Lo que tarda en ir y volver una pregunta a la base de datos cuando está en otro sitio. Sin eso, dos peticiones a la vez no llegan a cruzarse. */
export function conRed(bd: BaseDatos, ms = 12): BaseDatos {
  const esperar = () => new Promise((listo) => setTimeout(listo, ms));
  const lento = async <T>(hacer: () => Promise<T>): Promise<T> => {
    await esperar();
    const r = await hacer();
    await esperar();
    return r;
  };
  return { filas: (...a) => lento(() => bd.filas(...a)), escribir: (...a) => lento(() => bd.escribir(...a)) };
}

/** Un sobre de verdad, con una clave que se tira: el servidor no puede abrirlo. */
export function sobre(contenido: string | Uint8Array): Uint8Array {
  const nonce = randomBytes(12);
  const c = createCipheriv('aes-256-gcm', randomBytes(32), nonce);
  return Buffer.concat([Buffer.from('FDM1'), nonce, c.update(contenido), c.final(), c.getAuthTag()]);
}

export interface Credencial {
  readonly id: string;
  readonly secreto: string;
}

export const nuevaCredencial = (): Credencial => ({ id: randomBytes(16).toString('base64url'), secreto: randomBytes(32).toString('base64url') });
export const uid = (): string => randomUUID();

interface Opciones {
  /** Desde qué dirección llama. Si no se dice, cada vez desde una distinta. */
  desde?: string;
  credencial?: Credencial | string | undefined;
  json?: unknown;
  sobre?: Uint8Array | undefined;
  cabeceras?: Record<string, string>;
}

/** Quien llama al servidor en las pruebas. */
export class Cliente {
  readonly #banco: Banco;
  readonly #enviar: (p: Request) => Promise<Response>;

  /** @param enviar Cómo llega la petición al servidor. Si no se dice, por la red. */
  constructor(banco: Banco, enviar: (p: Request) => Promise<Response> = fetch) {
    [this.#banco, this.#enviar] = [banco, enviar];
  }

  async pedir(metodo: string, ruta: string, { credencial, json, sobre: s, cabeceras = {}, desde = `10.${randomBytes(3).join('.')}` }: Opciones = {}): Promise<Response> {
    const h: Record<string, string> = { 'X-Forwarded-For': desde, 'CF-Connecting-IP': desde, ...cabeceras };
    if (credencial) h['Authorization'] = typeof credencial === 'string' ? credencial : `Bearer ${credencial.id}.${credencial.secreto}`;
    if (json !== undefined) h['Content-Type'] = 'application/json';
    if (s && !('X-Suma' in h)) h['X-Suma'] = await sumaHex(s);
    const cuerpo = json !== undefined ? JSON.stringify(json) : (s as BodyInit | undefined);
    return this.#enviar(new Request((this.#banco.url || 'https://buzon.example') + ruta, { method: metodo, headers: h, ...(cuerpo !== undefined ? { body: cuerpo } : {}) }));
  }

  async alta(c = nuevaCredencial(), extra: object = {}): Promise<{ credencial: Credencial; respuesta: Response }> {
    const respuesta = await this.pedir('POST', '/v1/alta', { credencial: `Bearer ${CLAVE_INSTALACION}`, json: { id: c.id, huella: await huella(c.secreto), ...extra } });
    return { credencial: c, respuesta };
  }

  async codigo(ordenador: Credencial): Promise<string> {
    const codigo = randomBytes(16).toString('base64url');
    const r = await this.pedir('POST', '/v1/emparejamientos', { credencial: ordenador, json: { huella: await huella(codigo) } });
    if (r.status !== 201) throw new Error(`No se ha creado el código: ${r.status} ${await r.text()}`);
    return codigo;
  }

  async registrar(codigo: string, c = nuevaCredencial(), nombre = 'Samsung de Ana'): Promise<{ credencial: Credencial; respuesta: Response }> {
    const respuesta = await this.pedir('POST', '/v1/dispositivos', { json: { codigo, id: c.id, huella: await huella(c.secreto), nombre: Buffer.from(sobre(nombre)).toString('base64') } });
    return { credencial: c, respuesta };
  }

  /** Un ordenador dado de alta y un móvil conectado. */
  async pareja(): Promise<{ ordenador: Credencial; movil: Credencial }> {
    const { credencial: ordenador, respuesta } = await this.alta();
    if (respuesta.status !== 201) throw new Error(`No se ha dado de alta: ${respuesta.status} ${await respuesta.text()}`);
    return { ordenador, movil: await this.movil(ordenador) };
  }

  async movil(ordenador: Credencial): Promise<Credencial> {
    const { credencial, respuesta } = await this.registrar(await this.codigo(ordenador));
    if (respuesta.status !== 201) throw new Error(`No se ha conectado: ${respuesta.status} ${await respuesta.text()}`);
    return credencial;
  }
}

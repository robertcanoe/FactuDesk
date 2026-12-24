import { Buffer } from 'node:buffer';
import { ErrorApi } from './errores.ts';
import { sumaHex } from './utiles.ts';

export const MAXIMO_SOBRE = 1_000_000; // Cabe en una fila de D1 (2 MB) una vez en base 64, y guardarlo no pasa de los 10 ms de cálculo del plan gratuito
export const MAXIMO_OPERACION = 8_192;
const MAXIMO_JSON = 4_096;

export const ID = /^[A-Za-z0-9_-]{22}$/;
export const HUELLA = /^[A-Za-z0-9_-]{43}$/;
export const UID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/;
export const NOMBRE_PAQUETE = /^[a-z][a-z0-9-]{0,39}$/;
export const ID_DOCUMENTO = /^[A-Za-z0-9-]{1,60}$/;
const CABECERA_SOBRE = [0x46, 0x44, 0x4d, 0x31]; // «FDM1»

/** Lee el cuerpo sin fiarse de lo que diga que ocupa. */
export async function leerCuerpo(peticion: Request, maximo: number): Promise<Uint8Array> {
  const dicho = peticion.headers.get('Content-Length');
  if (Number(dicho ?? 0) > maximo) throw new ErrorApi('DEMASIADO_GRANDE', { maximo });
  // Con el tamaño por delante, HTTP no deja pasar ni un byte más. Leerlo de una vez gasta la mitad de cálculo, que es lo que más escasea
  if (dicho && /^\d+$/.test(dicho)) return new Uint8Array(await peticion.arrayBuffer());

  const trozos: Uint8Array[] = [];
  let total = 0;
  if (peticion.body) {
    for await (const trozo of peticion.body as unknown as AsyncIterable<Uint8Array>) {
      total += trozo.byteLength;
      if (total > maximo) throw new ErrorApi('DEMASIADO_GRANDE', { maximo });
      trozos.push(trozo);
    }
  }

  return Buffer.concat(trozos);
}

/** Un sobre cifrado y su suma. No se puede mirar dentro: solo se comprueba que tiene forma de sobre y que ha llegado entero. */
export async function leerSobre(peticion: Request, maximo = MAXIMO_SOBRE): Promise<{ contenido: Uint8Array; suma: string }> {
  const contenido = await leerCuerpo(peticion, maximo);
  if (contenido.length < 32 || CABECERA_SOBRE.some((b, i) => contenido[i] !== b)) throw new ErrorApi('PETICION_NO_VALIDA', { motivo: 'El contenido no es un sobre cifrado.' });
  const suma = await sumaHex(contenido);
  const dicha = peticion.headers.get('X-Suma');
  if (dicha && dicha !== suma) throw new ErrorApi('PETICION_NO_VALIDA', { motivo: 'La suma no coincide: ha llegado incompleto.' });
  return { contenido, suma };
}

/** Un objeto JSON con exactamente los campos esperados, cada uno con su forma. */
export async function leerJson<T extends Record<string, RegExp | 'boolean'>>(peticion: Request, forma: T, opcionales: readonly (keyof T)[] = []): Promise<{ [K in keyof T]: T[K] extends 'boolean' ? boolean : string }> {
  let datos: unknown;
  try {
    datos = JSON.parse(new TextDecoder('utf-8', { fatal: true }).decode(await leerCuerpo(peticion, MAXIMO_JSON)));
  } catch (e) {
    if (e instanceof ErrorApi) throw e;
    throw new ErrorApi('PETICION_NO_VALIDA', { motivo: 'No es JSON.' });
  }

  if (typeof datos !== 'object' || datos === null || Array.isArray(datos)) throw new ErrorApi('PETICION_NO_VALIDA', { motivo: 'Se esperaba un objeto.' });
  const objeto = datos as Record<string, unknown>;
  for (const campo of Object.keys(objeto)) if (!(campo in forma)) throw new ErrorApi('PETICION_NO_VALIDA', { motivo: 'Sobra un campo.', campo: campo.slice(0, 40) });
  for (const [campo, debe] of Object.entries(forma)) {
    const valor = objeto[campo];
    if (valor === undefined && opcionales.includes(campo)) continue;
    if (debe === 'boolean' ? typeof valor !== 'boolean' : typeof valor !== 'string' || !debe.test(valor)) throw new ErrorApi('PETICION_NO_VALIDA', { motivo: 'Falta un campo o no es válido.', campo });
  }

  return objeto as never;
}

export function parametro(parametros: Record<string, string>, nombre: string, forma: RegExp): string {
  const valor = parametros[nombre] ?? '';
  if (!forma.test(valor)) throw new ErrorApi('PETICION_NO_VALIDA', { motivo: 'La dirección no es válida.', campo: nombre });
  return valor;
}

export function entero(texto: string | null, porDefecto: number, minimo: number, maximo: number): number {
  if (texto === null) return porDefecto;
  const n = /^\d{1,15}$/.test(texto) ? Number(texto) : NaN;
  if (!(n >= minimo && n <= maximo)) throw new ErrorApi('PETICION_NO_VALIDA', { motivo: 'Un número no es válido.' });
  return n;
}

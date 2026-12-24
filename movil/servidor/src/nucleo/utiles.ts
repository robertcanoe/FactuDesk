import { Buffer } from 'node:buffer';

/** SHA-256 en base 64 para URL, sin relleno: 43 caracteres. Es la huella con la que se guardan secretos y códigos. */
export async function huella(texto: string): Promise<string> {
  return Buffer.from(await crypto.subtle.digest('SHA-256', Buffer.from(texto, 'utf8'))).toString('base64url');
}

export async function sumaHex(contenido: Uint8Array): Promise<string> {
  return Buffer.from(await crypto.subtle.digest('SHA-256', contenido as BufferSource)).toString('hex');
}

export const aBase64 = (b: Uint8Array): string => Buffer.from(b.buffer, b.byteOffset, b.byteLength).toString('base64');
export const deBase64 = (t: string): Uint8Array => Buffer.from(t, 'base64');

/** Compara sin que el tiempo que tarda diga por dónde se diferencian. */
export function iguales(a: string, b: string): boolean {
  let d = a.length ^ b.length;
  for (let i = 0; i < a.length; i++) d |= a.charCodeAt(i) ^ b.charCodeAt(i % Math.max(b.length, 1));
  return d === 0;
}

/** Frena a quien prueba credenciales o códigos desde una misma dirección. Es una ayuda: con 256 bits al azar, adivinar no es viable. */
export class Limitador {
  readonly #fallos = new Map<string, { n: number; hasta: number }>();
  readonly #maximo: number;
  readonly #ventana: number;

  constructor(maximo = 20, ventanaMs = 10 * 60_000) {
    this.#maximo = maximo;
    this.#ventana = ventanaMs;
  }

  /** Segundos que faltan para poder volver a intentarlo. Cero, si se puede ya. */
  espera(quien: string, ahora: number): number {
    const f = this.#fallos.get(quien);
    if (!f || f.hasta <= ahora) return 0;
    return f.n >= this.#maximo ? Math.ceil((f.hasta - ahora) / 1000) : 0;
  }

  anotarFallo(quien: string, ahora: number): void {
    const f = this.#fallos.get(quien);
    if (f && f.hasta > ahora) f.n++;
    else this.#fallos.set(quien, { n: 1, hasta: ahora + this.#ventana });
    if (this.#fallos.size > 5_000) for (const [k, v] of this.#fallos) if (v.hasta <= ahora || this.#fallos.size > 5_000) this.#fallos.delete(k);
  }
}

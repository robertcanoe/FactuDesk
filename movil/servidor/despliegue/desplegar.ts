/**
 * Publica el servidor en Cloudflare, o no toca nada. Antes comprueba que la cuenta sigue en el plan gratuito: en uno de pago, pasarse de un
 * límite cuesta dinero en lugar de parar. Lo ejecuta el conector de Cloudflare, que pone la cuenta y el permiso (../../docs/ALOJAMIENTO.md).
 */
export interface Cloudflare {
  request(o: { method: 'GET' | 'POST' | 'PUT' | 'DELETE'; path: string; body?: unknown }): Promise<{ result: unknown }>;
}

export interface Encargo {
  readonly cuenta: string;
  readonly nombre: string;
  readonly compatibility_date: string;
  readonly compatibility_flags: readonly string[];
  readonly programa: string;

  /** SHA-256 del programa. Si por el camino ha cambiado una letra, no se sube. */
  readonly suma: string;

  /** Lo que va delante de «.workers.dev». Solo se usa si la cuenta aún no tiene. No debe decir de quién es. */
  readonly subdominio: string;

  /** La clave de instalación. Si no se da, se conserva la que hubiera. */
  readonly clave?: string;
}

interface Base {
  uuid: string;
  name: string;
  jurisdiction: string | null;
}

// Lo que contesta Cloudflare, comprobado en una cuenta gratuita el 24-12-2026
const SOLO_EN_EL_DE_PAGO = /"code":\s*100328\b/; // «CPU limits are not supported for the Free plan»
const R2_SIN_ACTIVAR = /"code":\s*10042\b/; // «Please enable R2 through the Cloudflare Dashboard»
const SIN_SUBDOMINIO = /"code":\s*10007\b/;
const SIN_PERMISO = /HTTP 403\b/;

export async function desplegar(cloudflare: Cloudflare, e: Encargo): Promise<object> {
  const cuenta = `/accounts/${e.cuenta}`;
  const programas = `${cuenta}/workers/scripts`;
  const pedir = async <T>(method: 'GET' | 'POST' | 'PUT' | 'DELETE', path: string, body?: unknown): Promise<T> => (await cloudflare.request({ method, path, ...(body === undefined ? {} : { body }) })).result as T;
  /** Lo que se espera que falle, y cómo. Si no falla, o falla por otra cosa, no es lo que se creía. */
  const falla = async (esperado: RegExp, hacer: () => Promise<unknown>): Promise<boolean> => {
    try {
      await hacer();
      return false;
    } catch (x) {
      if (esperado.test(String(x))) return true;
      throw x;
    }
  };
  const subir = (nombre: string, programa: string, datos: object) => {
    const f = new FormData();
    f.append('metadata', new Blob([JSON.stringify({ main_module: 'servidor.js', compatibility_date: e.compatibility_date, observability: { enabled: false }, ...datos })], { type: 'application/json' }));
    f.append('servidor.js', new Blob([programa], { type: 'application/javascript+module' }), 'servidor.js');
    return pedir('PUT', `${programas}/${nombre}`, f);
  };

  if ((await sumaDe(e.programa)) !== e.suma) throw new Error('El programa no ha llegado entero. No se ha subido nada.');

  // ── 1. Que no pueda costar dinero ──
  let suscripciones: { price?: number }[] = [];
  await falla(SIN_PERMISO, async () => (suscripciones = await pedir('GET', `${cuenta}/subscriptions`))); // Sin permiso para verlas quedan las otras dos
  if (suscripciones.some((s) => (s.price ?? 0) > 0)) throw new Error('La cuenta paga por algo. No se ha subido nada.');
  if (!(await falla(R2_SIN_ACTIVAR, () => pedir('GET', `${cuenta}/r2/buckets`)))) throw new Error('R2 está activado, y para eso hace falta un método de pago. No se ha subido nada.');
  const sonda = `${e.nombre}-sonda`;
  if (!(await falla(SOLO_EN_EL_DE_PAGO, () => subir(sonda, 'export default { fetch: () => new Response() }', { limits: { cpu_ms: 50 } })))) {
    await pedir('DELETE', `${programas}/${sonda}`);
    throw new Error('La cuenta está en el plan de pago de Workers. No se ha subido nada.');
  }

  // ── 2. Los datos, en la Unión Europea. Solo se puede elegir al crear la base ──
  let base = (await pedir<Base[]>('GET', `${cuenta}/d1/database`)).find((b) => b.name === e.nombre);
  base = await pedir<Base>('GET', `${cuenta}/d1/database/${(base ?? (await pedir<Base>('POST', `${cuenta}/d1/database`, { name: e.nombre, jurisdiction: 'eu' }))).uuid}`);
  if (base.jurisdiction !== 'eu') throw new Error('La base de datos no está en la UE. No se ha subido nada.');

  // ── 3. El programa, y una sola dirección por la que entrar ──
  let subdominio = e.subdominio;
  if (await falla(SIN_SUBDOMINIO, async () => ({ subdomain: subdominio } = await pedir<{ subdomain: string }>('GET', `${cuenta}/workers/subdomain`)))) await pedir('PUT', `${cuenta}/workers/subdomain`, { subdomain: subdominio });
  await subir(e.nombre, e.programa, {
    compatibility_flags: e.compatibility_flags, keep_bindings: ['secret_text'],
    bindings: [{ type: 'd1', name: 'BD', id: base.uuid }, ...(e.clave ? [{ type: 'secret_text', name: 'CLAVE_INSTALACION', text: e.clave }] : [])],
  });
  await pedir('POST', `${programas}/${e.nombre}/subdomain`, { enabled: true, previews_enabled: false });

  // ── 4. Lo que ha quedado, leído de vuelta ──
  const ajustes = await pedir<{ bindings: { type: string; name: string }[]; observability?: { enabled: boolean } }>('GET', `${programas}/${e.nombre}/settings`);
  const entradas = await pedir<{ enabled: boolean; previews_enabled: boolean }>('GET', `${programas}/${e.nombre}/subdomain`);
  const quedado = {
    direccion: `https://${e.nombre}.${subdominio}.workers.dev`,
    base: { id: base.uuid, jurisdiccion: base.jurisdiction },
    usa: ajustes.bindings.map((b) => `${b.type} ${b.name}`).sort(),
    registros: ajustes.observability?.enabled ?? false,
    entradas: { enabled: entradas.enabled, previews_enabled: entradas.previews_enabled },
    programadas: ((await pedir<{ schedules: unknown[] }>('GET', `${programas}/${e.nombre}/schedules`)).schedules ?? []).length,
    programas: (await pedir<{ id: string }[]>('GET', programas)).map((p) => p.id),
  };
  const deMas = quedado.usa.filter((u) => u !== 'd1 BD' && u !== 'secret_text CLAVE_INSTALACION');
  if (deMas.length > 0 || !quedado.usa.includes('d1 BD') || quedado.registros || !entradas.enabled || entradas.previews_enabled || quedado.programadas > 0) throw new Error(`Se ha subido, pero no ha quedado como debía: ${JSON.stringify(quedado)}`);
  return quedado;
}

const sumaDe = async (texto: string): Promise<string> => [...new Uint8Array(await crypto.subtle.digest('SHA-256', new TextEncoder().encode(texto)))].map((b) => b.toString(16).padStart(2, '0')).join('');

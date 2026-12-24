import assert from 'node:assert/strict';
import { describe, it } from 'node:test';
import { type Cloudflare, desplegar, type Encargo } from '../despliegue/desplegar.ts';
import { configuracion, preparar } from '../despliegue/preparar.ts';

const error = (estado: number, codigo: number, mensaje: string) => new Error(`Cloudflare API error: returned HTTP ${estado}.\n{ "success": false, "errors": [ { "code": ${codigo}, "message": "${mensaje}" } ] }`);

/** Imita la API con las respuestas que da en una cuenta gratuita recién creada, y apunta todo lo que se le pide. */
function cuenta(cambios: { suscripciones?: readonly object[]; r2?: boolean; dePago?: boolean; jurisdiccion?: string; deMas?: object; previas?: boolean; programadas?: readonly object[]; registros?: boolean } = {}) {
  const pedido: string[] = [];
  const subido: Record<string, { datos: Record<string, unknown>; programa: string }> = {};
  let base: object | undefined = cambios.jurisdiccion ? { uuid: 'b', name: 'factudesk-movil', jurisdiction: cambios.jurisdiccion } : undefined;
  let subdominio: string | undefined;
  let entradas: object = { enabled: false, previews_enabled: true }; // Lo que hay si nadie dice nada
  const cloudflare: Cloudflare = {
    async request({ method, path, body }) {
      const que = `${method} ${path.replace('/accounts/c', '')}`;
      pedido.push(que);
      const nombre = /scripts\/([^/]+)/.exec(path)?.[1] ?? '';
      if (que === 'GET /subscriptions') {
        if (cambios.suscripciones) return { result: cambios.suscripciones };
        throw error(403, 10000, 'Authentication error');
      }
      if (que === 'GET /r2/buckets') {
        if (cambios.r2) return { result: { buckets: [] } };
        throw error(403, 10042, 'Please enable R2 through the Cloudflare Dashboard.');
      }
      if (que.startsWith('PUT /workers/scripts/')) {
        const datos = JSON.parse(await ((body as FormData).get('metadata') as Blob).text()) as Record<string, unknown>;
        if (datos['limits'] && !cambios.dePago) throw error(400, 100328, 'CPU limits are not supported for the Free plan.');
        subido[nombre] = { datos, programa: await ((body as FormData).get('servidor.js') as Blob).text() };
        return { result: {} };
      }
      if (que.startsWith('DELETE /workers/scripts/')) return { result: void delete subido[nombre] };
      if (que === 'GET /d1/database') return { result: base ? [base] : [] };
      if (que === 'POST /d1/database') return { result: (base = { uuid: 'b', ...(body as object) }) };
      if (que.startsWith('GET /d1/database/')) return { result: base };
      if (que === 'PUT /workers/subdomain') return { result: void (subdominio = (body as { subdomain: string }).subdomain) };
      if (que === 'GET /workers/subdomain') {
        if (subdominio) return { result: { subdomain: subdominio } };
        throw error(404, 10007, 'You do not have a workers.dev subdomain.');
      }
      if (que.endsWith('/settings')) return { result: { bindings: [...(subido[nombre]!.datos['bindings'] as object[]), ...(cambios.deMas ? [cambios.deMas] : [])], observability: cambios.registros ? { enabled: true } : subido[nombre]!.datos['observability'] } };
      if (que.endsWith('/schedules')) return { result: { schedules: cambios.programadas ?? [] } };
      if (que.endsWith('/subdomain')) return { result: method === 'POST' ? (entradas = { ...(body as object), ...(cambios.previas ? { previews_enabled: true } : {}) }) : entradas };
      if (que === 'GET /workers/scripts') return { result: Object.keys(subido).map((id) => ({ id })) };
      throw new Error(`No se esperaba ${que}`);
    },
  };
  return { cloudflare, pedido, subido };
}

const { programa, suma, orden } = await preparar();
const { name: nombre, compatibility_date, compatibility_flags } = configuracion();
const encargo: Encargo = { cuenta: 'c', nombre, compatibility_date, compatibility_flags, programa, suma, subdominio: 'buzon-prueba', clave: 'x'.repeat(43) };

describe('Publicar en Cloudflare', () => {
  it('En una cuenta gratuita: los datos en la UE, una sola dirección y nada más', async () => {
    const c = cuenta();
    assert.deepEqual(await desplegar(c.cloudflare, encargo), {
      direccion: 'https://factudesk-movil.buzon-prueba.workers.dev', base: { id: 'b', jurisdiccion: 'eu' }, usa: ['d1 BD', 'secret_text CLAVE_INSTALACION'], registros: false,
      entradas: { enabled: true, previews_enabled: false }, programadas: 0, programas: ['factudesk-movil'],
    });
    assert.equal(c.subido[nombre]!.programa, programa);
    assert.ok(!('limits' in c.subido[nombre]!.datos));
    // De lo que se paga solo se mira, y nunca se toca
    assert.deepEqual(c.pedido.filter((p) => /subscriptions|billing|r2/.test(p)), ['GET /subscriptions', 'GET /r2/buckets']);
  });

  it('La segunda vez conserva la clave, la base de datos y la dirección', async () => {
    const c = cuenta();
    await desplegar(c.cloudflare, encargo);
    c.pedido.length = 0;
    const { clave: _, ...sinClave } = encargo;
    const r = (await desplegar(c.cloudflare, { ...sinClave, subdominio: 'otro' })) as { direccion: string };
    assert.equal(r.direccion, 'https://factudesk-movil.buzon-prueba.workers.dev');
    assert.deepEqual(c.subido[nombre]!.datos['keep_bindings'], ['secret_text']);
    assert.ok(!c.pedido.includes('POST /d1/database') && !c.pedido.includes('PUT /workers/subdomain'));
  });

  for (const [que, cambios, mensaje] of [
    ['tiene el plan de pago de Workers', { dePago: true }, /plan de pago/],
    ['paga por otra cosa', { suscripciones: [{ price: 0 }, { price: 5 }] }, /paga por algo/],
    ['tiene R2 activado', { r2: true }, /método de pago/],
    ['ya tenía la base de datos fuera de la UE', { jurisdiccion: 'us' }, /no está en la UE/],
  ] as const)
    it(`Si la cuenta ${que}, no sube nada`, async () => {
      const c = cuenta(cambios);
      await assert.rejects(desplegar(c.cloudflare, encargo), mensaje);
      assert.deepEqual(c.subido, {});
    });

  for (const [que, cambios] of [
    ['algo más conectado', { deMas: { type: 'r2_bucket', name: 'OTRO' } }],
    ['direcciones de prueba abiertas', { previas: true }],
    ['una tarea programada', { programadas: [{ cron: '* * * * *' }] }],
    ['los registros encendidos', { registros: true }],
  ] as const)
    it(`Si queda con ${que}, lo dice`, async () => assert.rejects(desplegar(cuenta(cambios).cloudflare, encargo), /no ha quedado como debía/));

  it('Si el programa llega cambiado, no toca la cuenta', async () => {
    const c = cuenta();
    await assert.rejects(desplegar(c.cloudflare, { ...encargo, programa: programa.replace('DELETE', 'delete') }), /no ha llegado entero/);
    assert.deepEqual(c.pedido, []);
  });

  it('Lo que se le da al conector hace eso mismo', async () => {
    const c = cuenta();
    const ejecutar = new Function('cloudflare', 'accountId', `return (${orden})();`) as (c: Cloudflare, id: string) => Promise<{ direccion: string }>;
    assert.match((await ejecutar(c.cloudflare, 'c')).direccion, /^https:\/\/factudesk-movil\.buzon-[a-z2-9]{8}\.workers\.dev$/);
    assert.equal(c.subido[nombre]!.programa, programa);
  });
});

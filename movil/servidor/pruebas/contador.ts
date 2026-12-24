import type { D1Database, D1PreparedStatement, D1Result, ExportedHandler } from '@cloudflare/workers-types';
import servidor from '../src/cloudflare.ts';

/** El servidor de verdad, que además dice en cada respuesta las filas que ha leído y escrito. Es lo que cuenta Cloudflare. */
export interface Gasto {
  leidas: number;
  escritas: number;
  tamano: number;
}

const gasto: Gasto = { leidas: 0, escritas: 0, tamano: 0 };
const deVerdad = new WeakMap<object, D1PreparedStatement>();

function anotar<T>(r: D1Result<T>): D1Result<T> {
  gasto.leidas += r.meta.rows_read;
  gasto.escritas += r.meta.rows_written;
  gasto.tamano = r.meta.size_after;
  return r;
}

function orden(o: D1PreparedStatement): D1PreparedStatement {
  const contada = { bind: (...v: unknown[]) => orden(o.bind(...v)), all: async () => anotar(await o.all()) } as unknown as D1PreparedStatement;
  deVerdad.set(contada, o);
  return contada;
}

const contar = (bd: D1Database): D1Database =>
  ({ prepare: (sql: string) => orden(bd.prepare(sql)), batch: async (ordenes: D1PreparedStatement[]) => (await bd.batch(ordenes.map((o) => deVerdad.get(o)!))).map(anotar) }) as unknown as D1Database;

export default {
  async fetch(peticion, ajustes) {
    Object.assign(gasto, { leidas: 0, escritas: 0 });
    const r = (await servidor.fetch(peticion, { ...ajustes, BD: contar(ajustes.BD) })) as Response;
    r.headers.set('X-Gasto', JSON.stringify(gasto));
    return r as never;
  },
} satisfies ExportedHandler<{ BD: D1Database; CLAVE_INSTALACION?: string }>;

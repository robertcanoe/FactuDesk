import type { D1Database, ExportedHandler } from '@cloudflare/workers-types';
import { atender } from './nucleo/aplicacion.ts';
import type { BaseDatos, Fila, Orden, Valor } from './nucleo/basedatos.ts';
import { Limitador } from './nucleo/utiles.ts';

/** D1 es SQLite detrás de una API: el mismo SQL. Un lote es una transacción. */
class BaseDatosD1 implements BaseDatos {
  readonly #bd: D1Database;

  constructor(bd: D1Database) {
    this.#bd = bd;
  }

  async filas(sql: string, ...valores: Valor[]): Promise<Fila[]> {
    return (await this.#bd.prepare(sql).bind(...valores).all<Fila>()).results;
  }

  async escribir(...ordenes: Orden[]): Promise<number[]> {
    const hechas = await this.#bd.batch(ordenes.map(([sql, ...valores]) => this.#bd.prepare(sql).bind(...valores)));
    return hechas.map((r) => r.meta.changes);
  }
}

interface Ajustes {
  BD: D1Database;
  CLAVE_INSTALACION?: string;
}

// Duran lo que dure esta copia del programa. El freno es una ayuda, no la defensa
const limitador = new Limitador();
let bd: BaseDatosD1 | undefined;

export default {
  fetch: (peticion, ajustes) =>
    atender({ bd: (bd ??= new BaseDatosD1(ajustes.BD)), claveInstalacion: ajustes.CLAVE_INSTALACION, ahora: () => new Date(), limitador }, peticion as unknown as Request, peticion.headers.get('CF-Connecting-IP') ?? 'desconocido') as never,
} satisfies ExportedHandler<Ajustes>;

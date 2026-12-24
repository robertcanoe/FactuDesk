import { DatabaseSync } from 'node:sqlite';
import type { BaseDatos, Fila, Orden, Valor } from './nucleo/basedatos.ts';

/** SQLite en un archivo, para Node. */
export class BaseDatosSqlite implements BaseDatos {
  readonly #bd: DatabaseSync;

  constructor(ruta: string) {
    this.#bd = new DatabaseSync(ruta);
    this.#bd.exec('PRAGMA journal_mode = WAL; PRAGMA synchronous = FULL; PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000; PRAGMA secure_delete = ON;');
  }

  async filas(sql: string, ...valores: Valor[]): Promise<Fila[]> {
    return this.#bd.prepare(sql).all(...valores) as Fila[];
  }

  async escribir(...ordenes: Orden[]): Promise<number[]> {
    this.#bd.exec('BEGIN IMMEDIATE');
    try {
      const cambios = ordenes.map(([sql, ...valores]) => Number(this.#bd.prepare(sql).run(...valores).changes));
      this.#bd.exec('COMMIT');
      return cambios;
    } catch (e) {
      if (this.#bd.isTransaction) this.#bd.exec('ROLLBACK'); // Con el disco lleno, SQLite ya la ha deshecho él
      throw e;
    }
  }

  cerrar(): void {
    this.#bd.close();
  }
}

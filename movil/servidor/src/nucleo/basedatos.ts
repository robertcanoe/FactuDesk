/** Lo poco que el servidor necesita de una base de datos. Lo cumplen D1, en Cloudflare, y SQLite, en Node. */
export type Valor = string | number | null;
export type Fila = Record<string, Valor>;
export type Orden = readonly [sql: string, ...valores: Valor[]];

export interface BaseDatos {
  filas(sql: string, ...valores: Valor[]): Promise<Fila[]>;

  /** Varias órdenes en una sola transacción: o todas o ninguna. Devuelve cuántas filas ha cambiado cada una. */
  escribir(...ordenes: Orden[]): Promise<number[]>;
}

/**
 * Cambios del esquema, en orden. Uno ya publicado no se toca: se añade otro.
 * Todo lo que hay en «contenido» y en «nombre» va cifrado con una clave que el servidor no tiene.
 */
export const MIGRACIONES: readonly (readonly string[])[] = [
  [
    `CREATE TABLE dispositivo (
       id            TEXT PRIMARY KEY,
       papel         TEXT NOT NULL CHECK (papel IN ('ORDENADOR', 'MOVIL')),
       huella        TEXT NOT NULL UNIQUE,
       nombre        TEXT,
       creado_en     TEXT NOT NULL,
       ultimo_acceso TEXT,
       revocado_en   TEXT,
       sustituido    INTEGER NOT NULL DEFAULT 0 CHECK (sustituido IN (0, 1))
     ) STRICT`,
    // Solo un ordenador a la vez: es quien tiene la verdad
    `CREATE UNIQUE INDEX un_solo_ordenador ON dispositivo (papel) WHERE papel = 'ORDENADOR' AND revocado_en IS NULL`,
    `CREATE TABLE emparejamiento (
       huella    TEXT PRIMARY KEY,
       caduca_en TEXT NOT NULL,
       usado_por TEXT REFERENCES dispositivo (id)
     ) STRICT`,
    `CREATE TABLE paquete (
       nombre       TEXT PRIMARY KEY,
       version      INTEGER NOT NULL CHECK (version >= 1),
       suma         TEXT NOT NULL,
       tamano       INTEGER NOT NULL,
       contenido    TEXT NOT NULL,
       publicado_en TEXT NOT NULL
     ) STRICT`,
    `CREATE TABLE documento (
       id           TEXT PRIMARY KEY,
       suma         TEXT NOT NULL,
       tamano       INTEGER NOT NULL,
       contenido    TEXT NOT NULL,
       publicado_en TEXT NOT NULL
     ) STRICT`,
    // AUTOINCREMENT: un número no se repite aunque se borre la operación. Pedir «desde la 41» no se salta ninguna
    `CREATE TABLE operacion (
       numero         INTEGER PRIMARY KEY AUTOINCREMENT,
       uid            TEXT NOT NULL UNIQUE,
       dispositivo_id TEXT NOT NULL REFERENCES dispositivo (id),
       suma           TEXT NOT NULL,
       contenido      TEXT NOT NULL,
       recibida_en    TEXT NOT NULL
     ) STRICT`,
  ],
];

/** Crea o cambia lo que falte. Así no hay que ejecutar nada a mano, ni al montar el servidor ni al publicar una versión nueva. */
export async function migrar(bd: BaseDatos, migraciones = MIGRACIONES): Promise<void> {
  for (let v = await versionDe(bd); v < migraciones.length; v++) {
    try {
      await bd.escribir(['CREATE TABLE IF NOT EXISTS esquema (version INTEGER PRIMARY KEY) STRICT'], ['INSERT INTO esquema (version) VALUES (?)', v + 1], ...migraciones[v]!.map((sql): Orden => [sql]));
    } catch (e) {
      // Si dos peticiones llegan a la vez, la segunda choca con la clave de «esquema» y no hace nada a medias: ya lo ha hecho la otra
      if ((await versionDe(bd)) <= v) throw e;
    }
  }
}

/** Solo lee: se mira a menudo, y si hoy ya no se puede escribir, lo publicado se tiene que poder seguir leyendo. */
async function versionDe(bd: BaseDatos): Promise<number> {
  try {
    return Number((await bd.filas('SELECT coalesce(max(version), 0) AS v FROM esquema'))[0]?.['v'] ?? 0);
  } catch (e) {
    if (/no such table/i.test(String(e))) return 0;
    throw e;
  }
}

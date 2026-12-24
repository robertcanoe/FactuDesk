import type { BaseDatos } from './basedatos.ts';
import type { Limitador } from './utiles.ts';

export type Papel = 'ORDENADOR' | 'MOVIL';

/** Quién puede usar una ruta. Es un dato, no código repartido: una prueba recorre la tabla entera. */
export type Permiso = 'CUALQUIERA' | 'INSTALACION' | 'CODIGO' | readonly Papel[];

export interface Identidad {
  readonly id: string;
  readonly papel: Papel;
}

export interface Entorno {
  readonly bd: BaseDatos;

  /** La que se escribe al montar el servidor para dar de alta el ordenador. Al menos 32 caracteres. */
  readonly claveInstalacion: string | undefined;
  readonly ahora: () => Date;
  readonly limitador: Limitador;
}

export interface Contexto extends Entorno {
  readonly peticion: Request;
  readonly url: URL;
  readonly parametros: Record<string, string>;

  /** Solo existe en las rutas que piden una credencial. */
  readonly quien: Identidad;

  /** De dónde viene, para frenar a quien prueba códigos. No se guarda en ningún sitio. */
  readonly origen: string;
}

export interface Ruta {
  readonly metodo: 'GET' | 'POST' | 'PUT' | 'DELETE';
  readonly ruta: string;
  readonly permiso: Permiso;
  hacer(c: Contexto): Promise<Response>;
}

export function json(datos: unknown, estado = 200): Response {
  return new Response(JSON.stringify(datos), { status: estado, headers: { 'Content-Type': 'application/json; charset=utf-8' } });
}

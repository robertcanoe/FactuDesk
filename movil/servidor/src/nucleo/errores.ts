/** Códigos que entienden la app y el Enlace. Están en contrato/openapi.yaml y una prueba comprueba que coinciden. */
export const ERRORES = {
  PETICION_NO_VALIDA: [400, 'La petición no está bien formada.'],
  SIN_CREDENCIAL: [401, 'Falta la credencial.'],
  CREDENCIAL_NO_VALIDA: [401, 'La credencial no vale.'],
  DISPOSITIVO_REVOCADO: [401, 'Este aparato se ha desconectado.'],
  ORDENADOR_SUSTITUIDO: [401, 'Ahora hay otro ordenador: hay que volver a conectarse.'],
  SIN_PERMISO: [403, 'Este aparato no puede hacer eso.'],
  NO_EXISTE: [404, 'No existe.'],
  METODO_NO_ADMITIDO: [405, 'Aquí no se puede hacer eso.'],
  VERSION_ANTIGUA: [409, 'Ya hay una versión igual o más nueva.'],
  CONTENIDO_DISTINTO: [409, 'Ya existe, con otro contenido.'],
  YA_HAY_ORDENADOR: [409, 'Ya hay un ordenador dado de alta.'],
  DEMASIADOS_MOVILES: [409, 'Hay demasiados móviles conectados. Desconecta alguno.'],
  CODIGO_NO_VALIDO: [410, 'El código no vale, ha caducado o ya se ha usado.'],
  DEMASIADO_GRANDE: [413, 'Ocupa demasiado.'],
  DEMASIADAS_PETICIONES: [429, 'Demasiados intentos. Espera un poco.'],
  ERROR_INTERNO: [500, 'Algo ha fallado en el servidor.'],
  SIN_PREPARAR: [503, 'El servidor está a medio montar.'],
  LIMITE_DIARIO: [503, 'El servidor ha llegado a su límite gratuito de hoy. Vuelve a funcionar solo a medianoche, hora universal.'],
  SIN_SITIO: [507, 'En el servidor no cabe nada más.'],
} as const satisfies Record<string, readonly [number, string]>;

export type CodigoError = keyof typeof ERRORES;

export class ErrorApi extends Error {
  readonly codigo: CodigoError;
  readonly datos: Record<string, unknown>;

  constructor(codigo: CodigoError, datos: Record<string, unknown> = {}) {
    super(codigo);
    this.codigo = codigo;
    this.datos = datos;
  }
}

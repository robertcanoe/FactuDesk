import { borrarDocumento, borrarPaquete, borrarTodo, dejarOperacion, leerDocumento, leerPaquete, limpiarOperaciones, listarDocumentos, listarPaquetes, publicarPaquete, recogerOperaciones, subirDocumento } from './buzon.ts';
import { alta, crearEmparejamiento, listarDispositivos, quienSoy, registrarMovil, revocar } from './dispositivos.ts';
import { json, type Ruta } from './tipos.ts';

export const VERSION_API = 1;
export const VERSION = '0.2.0';

const LOS_DOS = ['ORDENADOR', 'MOVIL'] as const;
const ORDENADOR = ['ORDENADOR'] as const;
const MOVIL = ['MOVIL'] as const;

/** Todo lo que se puede pedir, y quién. No hay ninguna operación que emita, cambie o numere facturas: el servidor no sabe que existen. */
export const RUTAS: readonly Ruta[] = [
  { metodo: 'GET', ruta: '/v1/estado', permiso: 'CUALQUIERA', hacer: async () => json({ servicio: 'factudesk-movil', api: VERSION_API, version: VERSION }) },
  { metodo: 'POST', ruta: '/v1/alta', permiso: 'INSTALACION', hacer: alta },

  { metodo: 'POST', ruta: '/v1/emparejamientos', permiso: ORDENADOR, hacer: crearEmparejamiento },
  { metodo: 'POST', ruta: '/v1/dispositivos', permiso: 'CODIGO', hacer: registrarMovil },
  { metodo: 'GET', ruta: '/v1/dispositivos', permiso: ORDENADOR, hacer: listarDispositivos },
  { metodo: 'GET', ruta: '/v1/dispositivos/yo', permiso: LOS_DOS, hacer: quienSoy },
  { metodo: 'DELETE', ruta: '/v1/dispositivos/:id', permiso: LOS_DOS, hacer: revocar },

  { metodo: 'GET', ruta: '/v1/paquetes', permiso: LOS_DOS, hacer: listarPaquetes },
  { metodo: 'GET', ruta: '/v1/paquetes/:nombre', permiso: LOS_DOS, hacer: leerPaquete },
  { metodo: 'PUT', ruta: '/v1/paquetes/:nombre', permiso: ORDENADOR, hacer: publicarPaquete },
  { metodo: 'DELETE', ruta: '/v1/paquetes/:nombre', permiso: ORDENADOR, hacer: borrarPaquete },

  { metodo: 'GET', ruta: '/v1/documentos', permiso: ORDENADOR, hacer: listarDocumentos },
  { metodo: 'GET', ruta: '/v1/documentos/:id', permiso: LOS_DOS, hacer: leerDocumento },
  { metodo: 'PUT', ruta: '/v1/documentos/:id', permiso: ORDENADOR, hacer: subirDocumento },
  { metodo: 'DELETE', ruta: '/v1/documentos/:id', permiso: ORDENADOR, hacer: borrarDocumento },

  { metodo: 'PUT', ruta: '/v1/operaciones/:uid', permiso: MOVIL, hacer: dejarOperacion },
  { metodo: 'GET', ruta: '/v1/operaciones', permiso: ORDENADOR, hacer: recogerOperaciones },
  { metodo: 'DELETE', ruta: '/v1/operaciones', permiso: ORDENADOR, hacer: limpiarOperaciones },

  { metodo: 'DELETE', ruta: '/v1/datos', permiso: ORDENADOR, hacer: borrarTodo },
];

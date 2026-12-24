import { randomBytes } from 'node:crypto';
import { bancoCloudflare, Cliente, type Credencial, sobre, uid } from './banco.ts';

/**
 * Cuánto cálculo gasta cada petición en el motor de Cloudflare: `npm run medir`. El plan gratuito da 10 ms, y es el único límite que se queda justo.
 * No es una prueba, porque depende del ordenador. En Cloudflare son del orden del doble: el 24-12-2026, 2,4 ms con 60 KB y 7,2 ms con 500 KB.
 */
const VECES = 40;
const CADA = 50; // microsegundos entre muestra y muestra
const PUERTO = 9_333;

interface Perfil {
  nodes: { id: number; callFrame: { functionName: string } }[];
  samples: number[];
  timeDeltas: number[];
}

const banco = await bancoCloudflare(undefined, PUERTO);
const c = new Cliente(banco);
const { ordenador, movil } = await c.pareja();

const programas = (await (await fetch(`http://127.0.0.1:${PUERTO}/json`)).json()) as { id: string; webSocketDebuggerUrl: string }[];
const inspector = new WebSocket(programas.find((p) => p.id.startsWith('core:user'))!.webSocketDebuggerUrl);
await new Promise((listo) => (inspector.onopen = listo));
const esperan = new Map<number, (r: { profile?: Perfil }) => void>();
inspector.onmessage = (m) => {
  const { id, result } = JSON.parse(String(m.data)) as { id: number; result: { profile?: Perfil } };
  esperan.get(id)?.(result);
};
const mandar = (method: string, params = {}) =>
  new Promise<{ profile?: Perfil }>((listo) => {
    const id = esperan.size + 1;
    esperan.set(id, listo);
    inspector.send(JSON.stringify({ id, method, params }));
  });
await mandar('Profiler.enable');
await mandar('Profiler.setSamplingInterval', { interval: CADA });

async function medir(que: string, metodo: string, ruta: () => string, credencial: Credencial, contenido?: Uint8Array): Promise<void> {
  await mandar('Profiler.start');
  for (let i = 0; i < VECES; i++) {
    const r = await c.pedir(metodo, ruta(), { credencial, sobre: contenido });
    if (!r.ok) throw new Error(`${que}: ${r.status}`);
    await r.arrayBuffer();
  }
  const { nodes, samples, timeDeltas } = (await mandar('Profiler.stop')).profile!;
  const parado = new Set(nodes.filter((n) => n.callFrame.functionName === '(idle)').map((n) => n.id));
  // Un hueco largo entre dos muestras es espera, no cálculo
  const total = samples.reduce((suma, nodo, i) => suma + (parado.has(nodo) || timeDeltas[i]! > CADA * 20 ? 0 : timeDeltas[i]!), 0);
  console.log(`${que.padEnd(24)} ${(total / VECES / 1000).toFixed(1).padStart(5)} ms`);
}

await medir('Mirar si hay novedades', 'GET', () => '/v1/paquetes', movil);
await medir('Enviar un cobro', 'PUT', () => `/v1/operaciones/${uid()}`, movil, sobre(randomBytes(300)));
for (const kb of [60, 170, 480]) {
  let ultimo = '';
  await medir(`Guardar ${kb} KB`, 'PUT', () => (ultimo = `/v1/documentos/${uid()}`), ordenador, sobre(randomBytes(kb * 1024)));
  await medir(`Leer ${kb} KB`, 'GET', () => ultimo, movil);
}
inspector.close();
await banco.cerrar();

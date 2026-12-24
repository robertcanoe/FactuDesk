import { createHash, randomInt } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { build } from 'esbuild';

/**
 * Escribe lo que hay que darle a «execute», del conector de Cloudflare: el programa ya reducido, y quien lo publica.
 * `npm run -s preparar-despliegue`. La clave de instalación no se escribe nunca en un archivo: se añade a mano, o en el panel.
 */
const aqui = (ruta: string) => new URL(ruta, import.meta.url);
const juntar = async (entrada: string, opciones: object): Promise<string> =>
  (await build({ entryPoints: [aqui(entrada).pathname], bundle: true, minify: true, write: false, external: ['node:*'], logLevel: 'error', ...opciones })).outputFiles[0]!.text.trim();

export const configuracion = (): { name: string; compatibility_date: string; compatibility_flags: string[] } => JSON.parse(readFileSync(aqui('../wrangler.jsonc'), 'utf8').replace(/^\s*\/\/.*$/gm, ''));

export async function preparar(): Promise<{ programa: string; suma: string; orden: string }> {
  // Los espacios de las órdenes SQL no hacen nada, y así ocupa menos
  const programa = (await juntar('../src/cloudflare.ts', { format: 'esm' })).replace(/`[^`$]*\bCREATE TABLE\b[^`$]*`/g, (sql) => sql.replace(/\s+/g, ' '));
  const suma = createHash('sha256').update(programa).digest('hex');
  const { name, compatibility_date, compatibility_flags } = configuracion();
  const subdominio = 'buzon-' + Array.from({ length: 8 }, () => 'abcdefghjkmnpqrstuvwxyz23456789'[randomInt(31)]).join('');
  const encargo = JSON.stringify({ nombre: name, compatibility_date, compatibility_flags, programa, suma, subdominio });
  return { programa, suma, orden: `async () => {\n${await juntar('./desplegar.ts', { format: 'iife', globalName: 'D' })}\nreturn D.desplegar(cloudflare, { cuenta: accountId, ...${encargo} });\n}` };
}

if (import.meta.main) console.log((await preparar()).orden);

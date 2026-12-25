import assert from 'node:assert/strict';
import { randomBytes } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { before, describe, it } from 'node:test';
import { atender } from '../src/nucleo/aplicacion.ts';
import type { BaseDatos } from '../src/nucleo/basedatos.ts';
import { huella, Limitador } from '../src/nucleo/utiles.ts';
import { bancoCloudflare, Cliente, type Credencial, nuevaCredencial, sobre, uid } from './banco.ts';
import type { Gasto } from './contador.ts';

/** El plan gratuito, leído en su documentación el 24-12-2026: developers.cloudflare.com/workers/platform/limits, /d1/platform/pricing y /d1/platform/limits. */
const AL_DIA = { peticiones: 100_000, leidas: 5_000_000, escritas: 100_000 };
const TAMANO = 500_000_000;

describe('El plan gratuito', () => {
  it('La configuración solo usa lo que no puede costar dinero', () => {
    const config = JSON.parse(readFileSync(new URL('../wrangler.jsonc', import.meta.url), 'utf8').replace(/^\s*\/\/.*$/gm, '')) as Record<string, unknown>;
    // Lista cerrada: cualquier otra cosa (R2, colas, IA, contenedores, dominios…) obliga a pararse aquí y mirar lo que cuesta
    assert.deepEqual(Object.keys(config).sort(), ['$schema', 'compatibility_date', 'compatibility_flags', 'd1_databases', 'main', 'name', 'observability', 'preview_urls', 'workers_dev']);
    assert.deepEqual((config['d1_databases'] as object[]).map((b) => Object.keys(b).sort()), [['binding', 'database_id', 'database_name']]);
    assert.deepEqual([config['workers_dev'], config['preview_urls'], config['observability']], [true, false, { enabled: false }]);
  });

  describe('Un día de uso cabe de sobra', () => {
    // Dos años de mil facturas, cinco años de listas: mucho más de lo que hace un autónomo
    const PDF = 2_000;
    const LISTAS = ['clientes', 'cobros-movil', 'facturas-2023', 'facturas-2024', 'facturas-2025', 'facturas-2026', 'facturas-2027', 'presupuestos-2025', 'presupuestos-2026', 'presupuestos-2027', 'resumen'];
    const gastos: Record<string, Gasto & { peticiones: number }> = {};
    let bytesPorPdf = 0;

    before(async () => {
      const banco = await bancoCloudflare('contador.ts');
      const c = new Cliente(banco);
      const { ordenador, movil } = await c.pareja();
      let version = 0;
      const gastar = async (que: string, quien: Credencial, ...peticiones: [metodo: string, ruta: string, contenido?: Uint8Array][]) => {
        const suma = { peticiones: 0, leidas: 0, escritas: 0, tamano: 0 };
        for (const [metodo, ruta, contenido] of peticiones) {
          const r = await c.pedir(metodo, ruta, { credencial: quien, sobre: contenido, cabeceras: { 'X-Version': String(++version) } });
          assert.ok(r.ok, `${metodo} ${ruta}: ${r.status}`);
          await r.arrayBuffer();
          const g = JSON.parse(r.headers.get('X-Gasto')!) as Gasto;
          suma.peticiones++;
          suma.leidas += g.leidas;
          suma.escritas += g.escritas;
          suma.tamano = g.tamano;
        }
        gastos[que] = suma;
        return suma;
      };
      const lista = sobre(randomBytes(20_000));
      const pdf = sobre(randomBytes(58_500));
      const publicar = (nombre: string): [string, string, Uint8Array] => ['PUT', `/v1/paquetes/${nombre}`, lista];
      const subir = (): [string, string, Uint8Array] => ['PUT', `/v1/documentos/${uid()}`, pdf];

      await gastar('las listas por primera vez', ordenador, ...LISTAS.map(publicar));
      const antes = (await gastar('un PDF', ordenador, subir())).tamano;
      bytesPorPdf = ((await gastar('veinte PDF', ordenador, ...Array.from({ length: 20 }, subir))).tamano - antes) / 20;
      await (await banco.bd()).prepare(`WITH RECURSIVE n(i) AS (SELECT 1 UNION ALL SELECT i + 1 FROM n WHERE i < ?) INSERT INTO documento SELECT printf('relleno-%05d', i), 'x', 1, 'x', 'x' FROM n`).bind(PDF - 21).run();

      const mirar: [string, string][] = [['GET', '/v1/operaciones?desde=0'], ['GET', '/v1/documentos?limite=1000'], ['GET', '/v1/documentos?limite=1000&despues=relleno-00900'], ['GET', '/v1/paquetes'],
        ['GET', '/v1/paquetes/clientes'], ['GET', '/v1/documentos/relleno-00001']]; // Los dos últimos, para comprobar que siguen enteros
      await gastar('el ordenador pasa y no hay nada', ordenador, ...mirar, publicar('resumen'));
      await gastar('el ordenador pasa y hay cambios', ordenador, ...mirar, subir(), subir(), publicar('clientes'), publicar('facturas-2027'), publicar('presupuestos-2027'), publicar('cobros-movil'), publicar('resumen'), ['DELETE', '/v1/operaciones?hasta=0']);
      await gastar('el móvil mira y no hay nada', movil, ['GET', '/v1/paquetes']);
      await gastar('el móvil mira y hay cambios', movil, ['GET', '/v1/paquetes'], ...['clientes', 'facturas-2027', 'presupuestos-2027', 'cobros-movil', 'resumen'].map((n): [string, string] => ['GET', `/v1/paquetes/${n}`]), ['GET', '/v1/paquetes']);
      await gastar('un cobro', movil, ['PUT', `/v1/operaciones/${uid()}`, sobre('un cobro')]);
      await gastar('ver un PDF', movil, ['GET', '/v1/documentos/relleno-00001']);
      await banco.cerrar();
    });

    /**
     * Cuántas veces pasa cada cosa. El Enlace pasa ocho veces cada hora, porque la tarea de Windows tiene dos relojes: uno desde que se programó y otro desde
     * que se entra en la cuenta. La app mira cada minuto si está abierta, y cada tres horas si no.
     */
    const dias: Record<string, [masDe: number, veces: Record<string, number>]> = {
      'Un día normal: ordenador diez horas y app abierta una': [
        5, { 'el ordenador pasa y no hay nada': 74, 'el ordenador pasa y hay cambios': 6, 'el móvil mira y no hay nada': 60, 'el móvil mira y hay cambios': 14, 'un cobro': 5, 'ver un PDF': 20 },
      ],
      'El primer día: se publica todo': [
        10, { 'las listas por primera vez': 1, 'un PDF': PDF, 'el ordenador pasa y no hay nada': 192, 'el móvil mira y hay cambios': 20, 'ver un PDF': 100 },
      ],
      'Un día imposible: todo encendido 24 horas con cinco móviles, y cambios en cada pasada': [
        30, { 'el ordenador pasa y hay cambios': 192, 'el móvil mira y no hay nada': 5 * 1_440, 'el móvil mira y hay cambios': 5 * 96, 'un cobro': 1_000, 'ver un PDF': 5_000 },
      ],
    };
    for (const [dia, [maximo, veces]] of Object.entries(dias)) {
      it(dia, (t) => {
        const total = { peticiones: 0, leidas: 0, escritas: 0 };
        for (const [que, n] of Object.entries(veces)) for (const k of ['peticiones', 'leidas', 'escritas'] as const) total[k] += gastos[que]![k] * n;
        for (const k of ['peticiones', 'leidas', 'escritas'] as const) {
          const parte = (total[k] / AL_DIA[k]) * 100;
          t.diagnostic(`${k}: ${total[k].toLocaleString('es')} de ${AL_DIA[k].toLocaleString('es')} (${parte.toFixed(1)} %)`);
          assert.ok(parte < maximo, `${k}: ${parte.toFixed(1)} %`);
        }
      });
    }

    it('Dos años de PDF ocupan menos de la mitad de la base de datos', (t) => {
      t.diagnostic(`${PDF} PDF: ${Math.round((PDF * bytesPorPdf) / 1e6)} MB de ${TAMANO / 1e6} (${Math.round(bytesPorPdf / 1000)} KB cada uno)`);
      assert.ok(PDF * bytesPorPdf < TAMANO / 2);
    });
  });

  describe('Si se llega a un límite, se para y lo dice', () => {
    const yo = nuevaCredencial();
    /** Una base de datos que falla con las palabras exactas de D1. */
    const pedir = async (metodo: string, ruta: string, falla: { leer?: string; escribir?: string }, cuerpo?: Uint8Array, momento = '2027-03-01T21:30:00Z') => {
      const bd: BaseDatos = {
        async filas(sql) {
          if (falla.leer) throw new Error(falla.leer);
          if (sql.includes('FROM esquema')) return [{ v: 99 }];
          return sql.includes('FROM dispositivo') ? [{ papel: 'ORDENADOR', huella: await huella(yo.secreto), ultimo_acceso: null, revocado_en: null, sustituido: 0 }] : [];
        },
        async escribir(...ordenes) {
          if (falla.escribir) throw new Error(falla.escribir);
          return ordenes.map(() => 1);
        },
      };
      const peticion = new Request(`https://buzon.example${ruta}`, { method: metodo, headers: { Authorization: `Bearer ${yo.id}.${yo.secreto}` }, ...(cuerpo ? { body: cuerpo as BodyInit } : {}) });
      const r = await atender({ bd, claveInstalacion: undefined, ahora: () => new Date(momento), limitador: new Limitador() }, peticion, '10.0.0.1');
      return { estado: r.status, espera: r.headers.get('Retry-After'), ...((await r.json()) as { codigo?: string; espera?: number }) };
    };
    const diario = (que: 'read' | 'write') => `D1_ERROR: Your account has exceeded D1's free tier daily row ${que} limit. Upgrade to a paid plan or wait until tomorrow (midnight UTC) to continue. See https://developers.cloudflare.com/d1/platform/limits/ for more details.`;

    it('El de lecturas de hoy, con lo que falta hasta medianoche', async () => {
      const r = await pedir('GET', '/v1/paquetes', { leer: diario('read') });
      assert.deepEqual([r.estado, r.codigo, r.espera], [503, 'LIMITE_DIARIO', 9_000]);
    });

    it('Recién pasada la medianoche, Cloudflare puede tardar en ponerlo a cero: no manda esperar un día entero', async () => {
      assert.equal((await pedir('GET', '/v1/paquetes', { leer: diario('read') }, undefined, '2027-03-02T00:00:08Z')).espera, 300);
      assert.equal((await pedir('GET', '/v1/paquetes', { leer: diario('read') }, undefined, '2027-03-02T00:15:00Z')).espera, 85_500);
    });

    it('El de escrituras de hoy, pero lo publicado se sigue pudiendo leer', async () => {
      const falla = { escribir: diario('write') };
      assert.equal((await pedir('PUT', '/v1/documentos/uno', falla, sobre('x'))).codigo, 'LIMITE_DIARIO');
      assert.equal((await pedir('GET', '/v1/paquetes', falla)).estado, 200);
    });

    it('El de espacio', async () => {
      for (const escribir of ['D1_ERROR: Exceeded maximum DB size.', "D1_ERROR: Your account has exceeded D1's maximum account storage limit, please contact Cloudflare to raise your limit", 'database or disk is full']) {
        const r = await pedir('PUT', '/v1/documentos/uno', { escribir }, sobre('x'));
        assert.deepEqual([r.estado, r.codigo], [507, 'SIN_SITIO']);
      }
    });
  });
});

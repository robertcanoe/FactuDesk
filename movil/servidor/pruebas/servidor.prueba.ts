import assert from 'node:assert/strict';
import { randomBytes } from 'node:crypto';
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { DatabaseSync } from 'node:sqlite';
import { after, before, beforeEach, describe, it } from 'node:test';
import { atender } from '../src/nucleo/aplicacion.ts';
import { type BaseDatos, type Fila, migrar, MIGRACIONES, type Orden } from '../src/nucleo/basedatos.ts';
import { RUTAS } from '../src/nucleo/rutas.ts';
import { servir } from '../src/node.ts';
import type { Entorno } from '../src/nucleo/tipos.ts';
import { huella, Limitador } from '../src/nucleo/utiles.ts';
import { BaseDatosSqlite } from '../src/sqlite.ts';
import { type Banco, bancoCloudflare, bancoNode, Cliente, CLAVE_INSTALACION, conRed, type Credencial, nuevaCredencial, sobre, uid } from './banco.ts';

const codigoDe = async (r: Response): Promise<string> => ((await r.json()) as { codigo: string }).codigo;
const bytes = async (r: Response): Promise<Buffer> => Buffer.from(await r.arrayBuffer());

/** Las mismas pruebas en los dos sitios donde puede vivir: si uno se comporta distinto, se nota aquí. */
for (const crear of [bancoNode, bancoCloudflare]) {
  describe(crear === bancoNode ? 'En Node' : 'En el motor de Cloudflare', () => {
    let banco: Banco;
    let c: Cliente;

    beforeEach(async () => {
      banco = await crear();
      c = new Cliente(banco);
    });
    // Cada prueba cierra el suyo: ninguna depende de lo que dejó otra
    const prueba = (nombre: string, hacer: () => Promise<void>) =>
      it(nombre, async () => {
        try {
          await hacer();
        } finally {
          await banco.cerrar();
        }
      });

    prueba('Cada ruta contesta solo a quien debe', async () => {
      const { ordenador, movil } = await c.pareja();
      const revocado = await c.movil(ordenador);
      assert.equal((await c.pedir('DELETE', `/v1/dispositivos/${revocado.id}`, { credencial: ordenador })).status, 204);
      const quienes = {
        nadie: undefined,
        'la clave de instalación': `Bearer ${CLAVE_INSTALACION}`,
        'un secreto cambiado': { ...movil, secreto: nuevaCredencial().secreto },
        'otro tipo de credencial': 'Basic YW5hOmFuYQ==',
        revocado,
        MOVIL: movil,
        ORDENADOR: ordenador,
      } satisfies Record<string, Credencial | string | undefined>;
      let comprobadas = 0;
      for (const r of RUTAS) {
        // Lo que vacía el servidor se deja para el final, en su propia prueba
        if (r.ruta === '/v1/datos' || r.ruta === '/v1/alta') continue;
        for (const [quien, credencial] of Object.entries(quienes)) {
          const ruta = r.ruta.replace(':nombre', 'no-existe').replace(':uid', uid()).replace(':id', r.ruta.startsWith('/v1/dispositivos') ? nuevaCredencial().id : 'no-existe');
          const estado = (await c.pedir(r.metodo, ruta, { credencial, ...(r.metodo === 'PUT' ? { sobre: sobre('x') } : r.metodo === 'POST' ? { json: {} } : {}) })).status;
          const abierta = r.permiso === 'CUALQUIERA' || r.permiso === 'CODIGO';
          const puede = abierta || (Array.isArray(r.permiso) && (r.permiso as string[]).includes(quien));
          const que = `${r.metodo} ${r.ruta} con ${quien}: ${estado}`;
          if (puede) assert.ok(estado !== 401 && (estado !== 403 || r.ruta === '/v1/dispositivos/:id'), que);
          else assert.equal(estado, quien === 'MOVIL' || quien === 'ORDENADOR' ? 403 : 401, que);
          comprobadas++;
        }
      }

      assert.equal(comprobadas, (RUTAS.length - 2) * 7);
      for (const credencial of [undefined, movil, revocado]) assert.ok([401, 403].includes((await c.pedir('DELETE', '/v1/datos', { credencial })).status));
      for (const credencial of [undefined, movil, ordenador, 'Bearer otra-clave']) assert.equal((await c.pedir('POST', '/v1/alta', { credencial, json: {} })).status, 401);
      assert.equal((await c.pedir('GET', '/v1/dispositivos/yo', { credencial: ordenador })).status, 200);
    });

    prueba('Solo hay un ordenador, y para cambiarlo hay que pedirlo', async () => {
      const { ordenador, movil } = await c.pareja();
      const echado = await c.movil(ordenador);
      await c.pedir('DELETE', `/v1/dispositivos/${echado.id}`, { credencial: ordenador });
      await c.pedir('PUT', '/v1/paquetes/resumen', { credencial: ordenador, sobre: sobre('x'), cabeceras: { 'X-Version': '1' } });
      assert.equal((await c.alta(ordenador)).respuesta.status, 200, 'Repetirla porque no llegó la respuesta no cambia nada');
      const otro = await c.alta();
      assert.deepEqual([otro.respuesta.status, await codigoDe(otro.respuesta)], [409, 'YA_HAY_ORDENADOR']);
      assert.equal((await c.pedir('GET', '/v1/paquetes/resumen', { credencial: movil })).status, 200);

      const nuevo = await c.alta(nuevaCredencial(), { sustituir: true });
      assert.equal(nuevo.respuesta.status, 201);
      for (const viejo of [ordenador, movil]) assert.equal(await codigoDe(await c.pedir('GET', '/v1/dispositivos/yo', { credencial: viejo })), 'ORDENADOR_SUSTITUIDO', 'No es lo mismo que echarlo');
      assert.equal(await codigoDe(await c.pedir('GET', '/v1/dispositivos/yo', { credencial: echado })), 'DISPOSITIVO_REVOCADO', 'A quien ya se había echado, se le sigue diciendo');
      assert.deepEqual(await (await c.pedir('GET', '/v1/paquetes', { credencial: nuevo.credencial })).json(), { paquetes: [] });
    });

    prueba('Un código de emparejamiento vale una vez', async () => {
      const { credencial: ordenador } = await c.alta();
      const codigo = await c.codigo(ordenador);
      const uno = await c.registrar(codigo);
      assert.equal(uno.respuesta.status, 201);
      assert.equal((await c.registrar(codigo, uno.credencial)).respuesta.status, 200, 'El mismo móvil puede repetirlo si se cortó la conexión');
      const otro = await c.registrar(codigo);
      assert.deepEqual([otro.respuesta.status, await codigoDe(otro.respuesta)], [410, 'CODIGO_NO_VALIDO']);
      assert.equal((await c.registrar(randomBytes(16).toString('base64url'))).respuesta.status, 410, 'Uno inventado no vale');
      assert.equal((await c.pedir('GET', '/v1/dispositivos/yo', { credencial: otro.credencial })).status, 401);
    });

    prueba('Si dos móviles usan el mismo código a la vez, entra uno', async () => {
      const { credencial: ordenador } = await c.alta();
      const codigo = await c.codigo(ordenador);
      const todos = await Promise.all(Array.from({ length: 12 }, () => c.registrar(codigo)));
      assert.equal(todos.filter((t) => t.respuesta.status === 201).length, 1);
      const { dispositivos } = (await (await c.pedir('GET', '/v1/dispositivos', { credencial: ordenador })).json()) as { dispositivos: { papel: string }[] };
      assert.equal(dispositivos.filter((d) => d.papel === 'MOVIL').length, 1);
    });

    prueba('No se conectan más de cinco móviles, y desconectar uno deja sitio', async () => {
      const { credencial: ordenador } = await c.alta();
      const moviles: Credencial[] = [];
      for (let i = 0; i < 5; i++) moviles.push(await c.movil(ordenador));
      const sexto = await c.registrar(await c.codigo(ordenador));
      assert.equal(await codigoDe(sexto.respuesta), 'DEMASIADOS_MOVILES');
      await c.pedir('DELETE', `/v1/dispositivos/${moviles[0]!.id}`, { credencial: ordenador });
      await c.movil(ordenador);
    });

    prueba('Un aparato desconectado deja de entrar en la petición siguiente', async () => {
      const { ordenador, movil } = await c.pareja();
      const segundo = await c.movil(ordenador);
      assert.equal((await c.pedir('DELETE', `/v1/dispositivos/${segundo.id}`, { credencial: movil })).status, 403, 'Un móvil no echa a otro');
      assert.equal((await c.pedir('DELETE', '/v1/dispositivos/yo', { credencial: segundo })).status, 204, 'Pero sí se va él');
      assert.equal(await codigoDe(await c.pedir('GET', '/v1/paquetes', { credencial: segundo })), 'DISPOSITIVO_REVOCADO');
      const cuando = async () => {
        await c.pedir('DELETE', `/v1/dispositivos/${movil.id}`, { credencial: ordenador });
        return ((await (await c.pedir('GET', '/v1/dispositivos', { credencial: ordenador })).json()) as { dispositivos: { id: string; revocadoEn: string }[] }).dispositivos.find((d) => d.id === movil.id)!.revocadoEn;
      };
      assert.equal(await cuando(), await cuando(), 'Repetirlo no cambia cuándo se le echó');
      for (const [m, r, s] of [['GET', '/v1/paquetes', undefined], ['PUT', `/v1/operaciones/${uid()}`, sobre('x')]] as const) assert.equal(await codigoDe(await c.pedir(m, r, { credencial: movil, sobre: s })), 'DISPOSITIVO_REVOCADO');
    });

    prueba('Un paquete solo avanza de versión, y se lee como se publicó', async () => {
      const { ordenador, movil } = await c.pareja();
      const publicar = (version: number, s: Uint8Array) => c.pedir('PUT', '/v1/paquetes/facturas-2027', { credencial: ordenador, sobre: s, cabeceras: { 'X-Version': String(version) } });
      const uno = sobre(randomBytes(120_000));
      const dos = sobre('dos');
      assert.equal((await publicar(3, uno)).status, 201);
      const leido = await c.pedir('GET', '/v1/paquetes/facturas-2027', { credencial: movil });
      assert.deepEqual([leido.headers.get('X-Version'), leido.headers.get('Content-Type')], ['3', 'application/octet-stream']);
      assert.ok((await bytes(leido)).equals(uno));
      assert.equal((await publicar(3, uno)).status, 200, 'Repetir la misma no molesta');
      for (const [v, s] of [[3, dos], [2, dos]] as const) {
        const r = await publicar(v, s);
        assert.equal(r.status, 409);
        assert.deepEqual(await r.json(), { status: 409, codigo: 'VERSION_ANTIGUA', title: 'Ya hay una versión igual o más nueva.', version: 3 });
      }

      assert.equal((await publicar(4, dos)).status, 201);
      const { paquetes } = (await (await c.pedir('GET', '/v1/paquetes', { credencial: movil })).json()) as { paquetes: Record<string, unknown>[] };
      assert.deepEqual(paquetes.map((p) => [p['nombre'], p['version'], p['tamano']]), [['facturas-2027', 4, dos.length]]);
      await c.pedir('DELETE', '/v1/paquetes/facturas-2027', { credencial: ordenador });
      assert.equal((await c.pedir('GET', '/v1/paquetes/facturas-2027', { credencial: movil })).status, 404);
    });

    prueba('Si algo falla a mitad de un cambio, no queda nada cambiado', async () => {
      const { ordenador, movil } = await c.pareja();
      await c.pedir('PUT', '/v1/paquetes/resumen', { credencial: ordenador, sobre: sobre('x'), cabeceras: { 'X-Version': '1' } });
      await c.pedir('PUT', `/v1/operaciones/${uid()}`, { credencial: movil, sobre: sobre('un cobro') });
      // El alta echa a todos, lo vacía y al final choca, porque ese identificador ya existe
      const { respuesta } = await c.alta({ id: ordenador.id, secreto: nuevaCredencial().secreto }, { sustituir: true });
      assert.equal(respuesta.status, 400);
      assert.equal((await c.pedir('GET', '/v1/paquetes/resumen', { credencial: movil })).status, 200);
      assert.equal(((await (await c.pedir('GET', '/v1/operaciones', { credencial: ordenador })).json()) as { operaciones: unknown[] }).operaciones.length, 1);
    });

    prueba('Un ordenador que se despide no deja su sitio ocupado', async () => {
      const { ordenador } = await c.pareja();
      assert.equal((await c.pedir('DELETE', '/v1/dispositivos/yo', { credencial: ordenador })).status, 204);
      assert.equal((await c.alta()).respuesta.status, 201, 'Sin pedir que se sustituya a nadie');
    });

    prueba('Al vaciarlo o cambiar de ordenador, el código que hubiera a la vista deja de valer', async () => {
      const { credencial: ordenador } = await c.alta();
      const uno = await c.codigo(ordenador);
      await c.pedir('DELETE', '/v1/datos', { credencial: ordenador });
      assert.equal(await codigoDe((await c.registrar(uno)).respuesta), 'CODIGO_NO_VALIDO');
      const dos = await c.codigo(ordenador);
      await c.alta(nuevaCredencial(), { sustituir: true });
      assert.equal(await codigoDe((await c.registrar(dos)).respuesta), 'CODIGO_NO_VALIDO');
    });

    prueba('Publicar muchas versiones a la vez deja la mayor', async () => {
      const { ordenador } = await c.pareja();
      const versiones = Array.from({ length: 30 }, (_, i) => i + 1).sort(() => Math.random() - 0.5);
      await Promise.all(versiones.map((v) => c.pedir('PUT', '/v1/paquetes/clientes', { credencial: ordenador, sobre: sobre(`v${v}`), cabeceras: { 'X-Version': String(v) } })));
      assert.equal((await c.pedir('GET', '/v1/paquetes/clientes', { credencial: ordenador })).headers.get('X-Version'), '30');
    });

    prueba('Un PDF no se puede cambiar, y la lista va por páginas', async () => {
      const { ordenador, movil } = await c.pareja();
      const pdf = sobre(randomBytes(60_000));
      const id = uid();
      assert.equal((await c.pedir('PUT', `/v1/documentos/${id}`, { credencial: ordenador, sobre: pdf })).status, 201);
      assert.equal((await c.pedir('PUT', `/v1/documentos/${id}`, { credencial: ordenador, sobre: pdf })).status, 200);
      assert.equal(await codigoDe(await c.pedir('PUT', `/v1/documentos/${id}`, { credencial: ordenador, sobre: sobre('otro') })), 'CONTENIDO_DISTINTO');
      assert.ok((await bytes(await c.pedir('GET', `/v1/documentos/${id}`, { credencial: movil }))).equals(pdf));

      const mas = await Promise.all(Array.from({ length: 24 }, async () => {
        const otro = `${uid()}-r2`;
        await c.pedir('PUT', `/v1/documentos/${otro}`, { credencial: ordenador, sobre: sobre('x') });
        return otro;
      }));
      const vistos: string[] = [];
      for (let despues = '', hayMas = true; hayMas; ) {
        const p = (await (await c.pedir('GET', `/v1/documentos?limite=10&despues=${despues}`, { credencial: ordenador })).json()) as { documentos: { id: string }[]; hayMas: boolean };
        vistos.push(...p.documentos.map((d) => d.id));
        [despues, hayMas] = [vistos.at(-1)!, p.hayMas];
      }

      assert.deepEqual(vistos, [id, ...mas].sort());
    });

    prueba('Cien envíos a la vez del mismo cobro guardan uno', async () => {
      const { ordenador, movil } = await c.pareja();
      const cobro = sobre('un cobro');
      const id = uid();
      const estados = await Promise.all(Array.from({ length: 100 }, async () => (await c.pedir('PUT', `/v1/operaciones/${id}`, { credencial: movil, sobre: cobro })).status));
      assert.equal(estados.filter((e) => e === 201).length, 1);
      assert.equal(estados.filter((e) => e === 200).length, 99);
      const { operaciones } = (await (await c.pedir('GET', '/v1/operaciones', { credencial: ordenador })).json()) as { operaciones: { uid: string; dispositivo: string; contenido: string }[] };
      assert.equal(operaciones.length, 1);
      assert.deepEqual([operaciones[0]!.uid, operaciones[0]!.dispositivo], [id, movil.id]);
      assert.ok(Buffer.from(operaciones[0]!.contenido, 'base64').equals(cobro));

      assert.equal(await codigoDe(await c.pedir('PUT', `/v1/operaciones/${id}`, { credencial: movil, sobre: sobre('otro importe') })), 'CONTENIDO_DISTINTO');
      const otro = await c.movil(ordenador);
      assert.equal(await codigoDe(await c.pedir('PUT', `/v1/operaciones/${id}`, { credencial: otro, sobre: cobro })), 'CONTENIDO_DISTINTO', 'Tampoco desde otro móvil');
    });

    prueba('El ordenador recoge los cobros por orden, sin saltarse ninguno, y borra los antiguos', async () => {
      const { ordenador, movil } = await c.pareja();
      const enviados: string[] = [];
      for (let i = 0; i < 25; i++) {
        const id = uid();
        await c.pedir('PUT', `/v1/operaciones/${id}`, { credencial: movil, sobre: sobre(String(i)) });
        enviados.push(id);
      }

      const recogidos: { uid: string; numero: number }[] = [];
      for (let desde = 0, hayMas = true; hayMas; ) {
        const p = (await (await c.pedir('GET', `/v1/operaciones?limite=10&desde=${desde}`, { credencial: ordenador })).json()) as { operaciones: { uid: string; numero: number }[]; hayMas: boolean };
        recogidos.push(...p.operaciones);
        [desde, hayMas] = [recogidos.at(-1)!.numero, p.hayMas];
      }

      assert.deepEqual(recogidos.map((o) => o.uid), enviados);
      // Mientras el ordenador trabaja puede llegar otro: solo se borra hasta donde se pide
      assert.deepEqual(await (await c.pedir('DELETE', `/v1/operaciones?hasta=${recogidos[9]!.numero}`, { credencial: ordenador })).json(), { borradas: 10 });
      assert.equal(((await (await c.pedir('GET', '/v1/operaciones', { credencial: ordenador })).json()) as { operaciones: { uid: string }[] }).operaciones[0]!.uid, enviados[10]);
      const ultimo = recogidos.at(-1)!.numero;
      assert.deepEqual(await (await c.pedir('DELETE', `/v1/operaciones?hasta=${ultimo}`, { credencial: ordenador })).json(), { borradas: 15 });
      const r = (await (await c.pedir('PUT', `/v1/operaciones/${uid()}`, { credencial: movil, sobre: sobre('después') })).json()) as { numero: number };
      assert.ok(r.numero > ultimo, 'Los números no se repiten aunque se borre');
    });

    prueba('Borrar todo lo borra todo, y el ordenador puede volver a empezar', async () => {
      const { ordenador, movil } = await c.pareja();
      await c.pedir('PUT', '/v1/paquetes/resumen', { credencial: ordenador, sobre: sobre('x'), cabeceras: { 'X-Version': '7' } });
      await c.pedir('PUT', `/v1/documentos/${uid()}`, { credencial: ordenador, sobre: sobre('x') });
      await c.pedir('PUT', `/v1/operaciones/${uid()}`, { credencial: movil, sobre: sobre('x') });
      assert.equal((await c.pedir('DELETE', '/v1/datos', { credencial: ordenador })).status, 204);
      const leer = async (r: string) => (await c.pedir('GET', r, { credencial: ordenador })).json();
      assert.deepEqual(await leer('/v1/paquetes'), { paquetes: [] });
      assert.deepEqual(await leer('/v1/documentos'), { documentos: [], hayMas: false });
      assert.deepEqual(await leer('/v1/operaciones'), { operaciones: [], hayMas: false });
      assert.equal(await codigoDe(await c.pedir('GET', '/v1/paquetes', { credencial: movil })), 'DISPOSITIVO_REVOCADO', 'El móvil se entera y borra sus datos');
      assert.equal((await c.pedir('PUT', '/v1/paquetes/resumen', { credencial: ordenador, sobre: sobre('y'), cabeceras: { 'X-Version': '1' } })).status, 201);
    });

    prueba('En lo guardado no hay nada legible, ni ninguna credencial', async () => {
      const { credencial: ordenador } = await c.alta();
      const codigo = await c.codigo(ordenador);
      const { credencial: movil } = await c.registrar(codigo, nuevaCredencial(), 'Samsung de Ana Ejemplo');
      const secretos = ['Reformas Sur SL', '12345678Z', '48400', '484,00', 'Samsung de Ana Ejemplo', 'marta@ejemplo.example'];
      const datos = JSON.stringify(secretos);
      await c.pedir('PUT', '/v1/paquetes/clientes', { credencial: ordenador, sobre: sobre(datos), cabeceras: { 'X-Version': '1' } });
      await c.pedir('PUT', `/v1/documentos/${uid()}`, { credencial: ordenador, sobre: sobre(datos) });
      await c.pedir('PUT', `/v1/operaciones/${uid()}`, { credencial: movil, sobre: sobre(datos) });
      const todo = await banco.volcar();
      assert.ok(todo.includes(movil.id) && todo.includes(await huella(movil.secreto)), 'El volcado es de verdad');
      for (const s of [...secretos, codigo, movil.secreto, ordenador.secreto, CLAVE_INSTALACION]) {
        // También en base 64, que es como se guarda, en sus tres alineaciones
        const formas = [s, ...[0, 1, 2].map((d) => Buffer.from('x'.repeat(d) + s).toString('base64').slice(d === 0 ? 0 : d + 1, -4))].filter((f) => f.length >= 5);
        for (const f of formas) assert.ok(!todo.includes(f), `Se lee «${f}»`);
      }
    });

    prueba('Lo mal formado se rechaza y nunca rompe el servidor', async () => {
      const { ordenador, movil } = await c.pareja();
      const v = { 'X-Version': '1' };
      const casos: [string, string, Parameters<Cliente['pedir']>[2], number][] = [
        ['PUT', '/v1/paquetes/resumen', { credencial: ordenador, sobre: new Uint8Array(40), cabeceras: v }, 400],
        ['PUT', '/v1/paquetes/resumen', { credencial: ordenador, sobre: sobre('x').slice(0, 20), cabeceras: v }, 400],
        ['PUT', '/v1/paquetes/resumen', { credencial: ordenador, sobre: sobre('x'), cabeceras: { ...v, 'X-Suma': '0'.repeat(64) } }, 400],
        ['PUT', '/v1/paquetes/resumen', { credencial: ordenador, sobre: sobre('x') }, 400],
        ...['0', '-1', '1.5', 'uno', '99999999999', ''].map((x) => ['PUT', '/v1/paquetes/resumen', { credencial: ordenador, sobre: sobre('x'), cabeceras: { 'X-Version': x } }, 400] as [string, string, object, number]),
        ['PUT', '/v1/paquetes/Con_May%C3%BAsculas', { credencial: ordenador, sobre: sobre('x'), cabeceras: v }, 400],
        ['PUT', '/v1/paquetes/..%2F..%2Fetc', { credencial: ordenador, sobre: sobre('x'), cabeceras: v }, 400],
        ['PUT', `/v1/paquetes/${'a'.repeat(41)}`, { credencial: ordenador, sobre: sobre('x'), cabeceras: v }, 400],
        ['PUT', '/v1/paquetes/resumen', { credencial: ordenador, sobre: sobre(new Uint8Array(500_000)), cabeceras: v }, 413],
        ['PUT', '/v1/operaciones/1', { credencial: movil, sobre: sobre('x') }, 400],
        ['PUT', `/v1/operaciones/${uid()}`, { credencial: movil, sobre: new Uint8Array([...sobre('x').slice(0, 4), ...new Uint8Array(8_189)]) }, 413],
        ['GET', "/v1/operaciones?desde=1'%20OR%201=1", { credencial: ordenador }, 400],
        ['GET', '/v1/operaciones?limite=100000', { credencial: ordenador }, 400],
        ['GET', "/v1/documentos?despues=';DROP%20TABLE%20paquete", { credencial: ordenador }, 400],
        ['DELETE', '/v1/operaciones', { credencial: ordenador }, 400],
        ['POST', '/v1/emparejamientos', { credencial: ordenador, json: [] }, 400],
        ['POST', '/v1/emparejamientos', { credencial: ordenador, json: { huella: 1 } }, 400],
        ['POST', '/v1/emparejamientos', { credencial: ordenador, json: { huella: 'A'.repeat(43), papel: 'ORDENADOR' } }, 400],
        ['POST', '/v1/emparejamientos', { credencial: ordenador, json: { huella: 'x'.repeat(5_000) } }, 413],
        ['POST', '/v1/dispositivos', { json: { codigo: 'A'.repeat(22), id: 'corto', huella: 'B'.repeat(43), nombre: 'Ana' } }, 400],
        ['PATCH', '/v1/paquetes/resumen', { credencial: ordenador }, 405],
        ['OPTIONS', '/v1/paquetes', {}, 405],
        ['GET', '/', {}, 404],
        ['GET', '/v1/facturas', { credencial: movil }, 404],
        ['POST', '/v1/facturas', { credencial: ordenador, json: {} }, 404],
      ];
      const justo = new Uint8Array([...sobre('x').slice(0, 4), ...new Uint8Array(8_188)]);
      assert.equal((await c.pedir('PUT', `/v1/operaciones/${uid()}`, { credencial: movil, sobre: justo })).status, 201, '8.192 bytes caben');
      for (const [metodo, ruta, opciones, estado] of casos) {
        const r = await c.pedir(metodo, ruta, opciones);
        assert.equal(r.status, estado, `${metodo} ${ruta.slice(0, 60)}`);
        assert.match(r.headers.get('Content-Type') ?? '', /^application\/problem\+json/);
      }

      for (let i = 0; i < 40; i++) {
        const r = await c.pedir('PUT', '/v1/paquetes/resumen', { credencial: ordenador, sobre: randomBytes(1 + Math.floor(Math.random() * 300)), cabeceras: v });
        assert.equal(r.status, 400);
      }

      assert.deepEqual(await (await c.pedir('GET', '/v1/paquetes', { credencial: ordenador })).json(), { paquetes: [] });
    });

    prueba('Un sobre que llega a trozos y sin decir cuánto ocupa se guarda igual, y se corta si se pasa', async () => {
      const { ordenador } = await c.pareja();
      const aTrozos = (contenido: Uint8Array) =>
        fetch(`${banco.url}/v1/documentos/a-trozos`, {
          method: 'PUT', duplex: 'half', headers: { Authorization: `Bearer ${ordenador.id}.${ordenador.secreto}` },
          body: new ReadableStream({
            start(s) {
              for (let i = 0; i < contenido.length; i += 50_000) s.enqueue(contenido.slice(i, i + 50_000));
              s.close();
            },
          }),
        } as RequestInit);
      assert.equal((await aTrozos(sobre(new Uint8Array(500_000)))).status, 413);
      const cabe = sobre(randomBytes(499_900));
      assert.equal((await aTrozos(cabe)).status, 201);
      assert.deepEqual(await bytes(await c.pedir('GET', '/v1/documentos/a-trozos', { credencial: ordenador })), cabe);
    });

    prueba('Ninguna respuesta se queda en cachés ni sirve a una página web ajena', async () => {
      const { movil } = await c.pareja();
      for (const [ruta, credencial] of [['/v1/estado', undefined], ['/v1/paquetes', movil], ['/v1/paquetes', undefined], ['/nada', undefined]] as const) {
        const r = await c.pedir('GET', ruta, { credencial, cabeceras: { Origin: 'https://otra.example' } });
        assert.deepEqual([r.headers.get('Cache-Control'), r.headers.get('X-Content-Type-Options'), r.headers.get('Access-Control-Allow-Origin')], ['no-store', 'nosniff', null], ruta);
        assert.match(r.headers.get('Strict-Transport-Security') ?? '', /max-age=\d{8}/);
        assert.equal(r.headers.get('Content-Security-Policy'), "default-src 'none'");
        if (r.status === 401) assert.equal(r.headers.get('WWW-Authenticate'), 'Bearer');
      }
    });
  });
}

describe('Con la base de datos lejos, como en Cloudflare', () => {
  /** El servidor sin nada delante. Todas las peticiones de un grupo salen a la vez, y se cruzan. */
  async function lejos() {
    const bd = new DatabaseSync(':memory:');
    bd.exec('PRAGMA foreign_keys = ON');
    const local: BaseDatos = {
      filas: async (sql, ...v) => bd.prepare(sql).all(...v) as Fila[],
      async escribir(...ordenes) {
        bd.exec('BEGIN IMMEDIATE');
        try {
          const n = ordenes.map(([sql, ...v]) => Number(bd.prepare(sql).run(...v).changes));
          bd.exec('COMMIT');
          return n;
        } catch (e) {
          if (bd.isTransaction) bd.exec('ROLLBACK');
          throw e;
        }
      },
    };
    const entorno: Entorno = { bd: conRed(local), claveInstalacion: CLAVE_INSTALACION, ahora: () => new Date(), limitador: new Limitador(1_000) };
    const c = new Cliente({ nombre: 'lejos', url: '', volcar: async () => '', cerrar: async () => undefined }, (p) => atender(entorno, p, '10.0.0.1'));
    return { c, bd };
  }

  it('Dos altas a la vez, sin pedir sustituir a nadie: entra una', async () => {
    const { c } = await lejos();
    const [uno, dos] = await Promise.all([c.alta(), c.alta()]);
    assert.deepEqual([uno.respuesta.status, dos.respuesta.status].sort(), [201, 409]);
    const [gana, pierde] = uno.respuesta.status === 201 ? [uno, dos] : [dos, uno];
    assert.equal(await codigoDe(pierde.respuesta), 'YA_HAY_ORDENADOR');
    assert.equal((await c.pedir('GET', '/v1/paquetes', { credencial: gana.credencial })).status, 200);
  });

  it('Doce móviles con el mismo código: entra uno', async () => {
    const { c, bd } = await lejos();
    const { credencial: ordenador } = await c.alta();
    const codigo = await c.codigo(ordenador);
    const todos = await Promise.all(Array.from({ length: 12 }, () => c.registrar(codigo)));
    assert.equal(todos.filter((t) => t.respuesta.status === 201).length, 1);
    assert.equal(bd.prepare(`SELECT count(*) AS n FROM dispositivo WHERE papel = 'MOVIL'`).get()!['n'], 1);
  });

  it('Los topes de códigos y de móviles también valen si llegan todos juntos', async () => {
    const { c, bd } = await lejos();
    const { credencial: ordenador } = await c.alta();
    const intentos = await Promise.allSettled(Array.from({ length: 9 }, () => c.codigo(ordenador)));
    const codigos = intentos.flatMap((i) => (i.status === 'fulfilled' ? [i.value] : []));
    assert.equal(codigos.length, 5);
    await c.registrar(codigos.pop()!);
    codigos.push(...(await Promise.all([c.codigo(ordenador)])));
    const seis = [...codigos, await c.codigo(ordenador).catch(() => '')].filter(Boolean);
    const r = await Promise.all(seis.map((k) => c.registrar(k)));
    assert.ok(r.filter((x) => x.respuesta.status === 201).length <= 4, 'Ya había uno, y caben cinco');
    assert.equal(bd.prepare(`SELECT count(*) AS n FROM dispositivo WHERE papel = 'MOVIL' AND revocado_en IS NULL`).get()!['n'], 5);
  });

  it('A quien se echa a mitad de una petición, ya no se le guarda nada', async () => {
    const { c, bd } = await lejos();
    const { ordenador, movil } = await c.pareja();
    // El cobro pasa el control, y mientras viaja hasta la base de datos se desconecta el móvil
    const cobro = c.pedir('PUT', `/v1/operaciones/${uid()}`, { credencial: movil, sobre: sobre('tarde') });
    await new Promise((listo) => setTimeout(listo, 40));
    bd.prepare('UPDATE dispositivo SET revocado_en = ? WHERE id = ?').run(new Date().toISOString(), movil.id);
    const estado = (await cobro).status;
    const guardados = bd.prepare('SELECT count(*) AS n FROM operacion').get()!['n'];
    assert.ok(estado === 201 ? guardados === 1 : guardados === 0, `${estado} y ${guardados}`);
    assert.equal(await codigoDe(await c.pedir('PUT', `/v1/operaciones/${uid()}`, { credencial: movil, sobre: sobre('x') })), 'DISPOSITIVO_REVOCADO');

    // Lo mismo, con todas las escrituras: la credencial era buena al llegar y ya no lo es al escribir
    const entorno = { bd: { filas: async (sql: string) => (sql.includes('esquema') ? [{ v: 99 }] : [{ papel: 'ORDENADOR', huella: await huella(ordenador.secreto), ultimo_acceso: new Date().toISOString(), revocado_en: null, sustituido: 0 }]), escribir: async (...o: Orden[]) => (dichas.push(...o), o.map(() => 1)) }, claveInstalacion: undefined, ahora: () => new Date(), limitador: new Limitador() };
    const dichas: Orden[] = [];
    for (const ruta of ['/v1/paquetes/resumen', '/v1/documentos/uno']) await atender(entorno, new Request(`https://x${ruta}`, { method: 'PUT', headers: { Authorization: `Bearer ${ordenador.id}.${ordenador.secreto}`, 'X-Version': '1' }, body: sobre('x') as BodyInit }), '10.0.0.1');
    assert.equal(dichas.length, 2);
    for (const [sql, ...valores] of dichas) assert.ok(/WHERE EXISTS \(SELECT 1 FROM dispositivo WHERE id = \? AND revocado_en IS NULL\)/.test(sql) && valores.includes(ordenador.id), sql);
  });

  it('Un móvil no puede dejar más de mil cobros sin que se recojan', async () => {
    const { c, bd } = await lejos();
    const { ordenador, movil } = await c.pareja();
    const poner = bd.prepare('INSERT INTO operacion (uid, dispositivo_id, suma, contenido, recibida_en) VALUES (?, ?, ?, ?, ?)');
    for (let i = 0; i < 999; i++) poner.run(uid(), movil.id, 'x', 'x', 'x');
    const dejar = (credencial: Credencial) => c.pedir('PUT', `/v1/operaciones/${uid()}`, { credencial, sobre: sobre('x') });
    assert.equal((await dejar(movil)).status, 201);
    const llena = await dejar(movil);
    assert.deepEqual([llena.status, await codigoDe(llena)], [507, 'SIN_SITIO'], 'Con ese error, la app lo guarda y lo vuelve a intentar');
    assert.equal((await dejar(await c.movil(ordenador))).status, 201, 'A otro móvil no le afecta');
    await c.pedir('DELETE', `/v1/operaciones?hasta=${1_000_000}`, { credencial: ordenador });
    assert.equal((await dejar(movil)).status, 201, 'Y al recogerlos vuelve a haber sitio');
  });

  it('Una versión nueva cambia la base de datos sola, una vez, aunque lleguen varios a la vez', async () => {
    const bd = new DatabaseSync(':memory:');
    let escrituras = 0;
    const base = conRed({
      filas: async (sql, ...v) => bd.prepare(sql).all(...v) as Fila[],
      async escribir(...ordenes) {
        bd.exec('BEGIN IMMEDIATE');
        try {
          const n = ordenes.map(([sql, ...v]) => Number(bd.prepare(sql).run(...v).changes));
          bd.exec('COMMIT');
          escrituras++;
          return n;
        } catch (e) {
          bd.exec('ROLLBACK');
          throw e;
        }
      },
    });
    await Promise.all([migrar(base), migrar(base), migrar(base)]);
    assert.equal(escrituras, 1);
    const siguiente = [...MIGRACIONES, ['ALTER TABLE paquete ADD COLUMN nota TEXT']];
    await Promise.all([migrar(base, siguiente), migrar(base, siguiente)]);
    await migrar(base, siguiente);
    assert.equal(escrituras, 2);
    assert.equal(bd.prepare('SELECT max(version) AS v FROM esquema').get()!['v'], MIGRACIONES.length + 1);
    await assert.rejects(migrar(base, [...siguiente, ['ESTO NO ES SQL']]), /syntax/i);
    assert.equal(bd.prepare('SELECT max(version) AS v FROM esquema').get()!['v'], MIGRACIONES.length + 1, 'Si falla, se queda como estaba');
  });
});

it('En el motor de Cloudflare, el primero que llega con una credencial crea las tablas. Quien solo pregunta si funciona, no', async () => {
  const banco = await bancoCloudflare();
  try {
    const tablas = async () => (await (await banco.bd()).prepare(`SELECT count(*) AS n FROM sqlite_master WHERE name = 'dispositivo'`).first<{ n: number }>())!.n;
    const c = new Cliente(banco);
    assert.equal((await c.pedir('GET', '/v1/estado')).status, 200);
    assert.equal(await tablas(), 0);
    assert.equal(await codigoDe(await c.pedir('GET', '/v1/paquetes', { credencial: nuevaCredencial() })), 'CREDENCIAL_NO_VALIDA');
    assert.equal(await tablas(), 1);
    // Si alguien las borra en el panel, la siguiente petición lo dice, y la otra las vuelve a crear
    const bd = await banco.bd();
    for (const t of ['operacion', 'emparejamiento', 'documento', 'paquete', 'dispositivo', 'esquema']) await bd.prepare(`DROP TABLE ${t}`).run();
    assert.equal(await codigoDe(await c.pedir('GET', '/v1/paquetes', { credencial: nuevaCredencial() })), 'SIN_PREPARAR');
    assert.equal((await c.alta()).respuesta.status, 201);
  } finally {
    await banco.cerrar();
  }
});

it('La clave de instalación vale aunque al pegarla en el panel se cuele un salto de línea', async () => {
  const banco = await bancoNode(`${CLAVE_INSTALACION}\n`);
  try {
    assert.equal((await new Cliente(banco).alta()).respuesta.status, 201);
  } finally {
    await banco.cerrar();
  }
});

it('Un fallo se anota sin decir quién llamaba ni con qué credencial', async (t) => {
  const anotado = t.mock.method(console, 'error', () => undefined);
  const yo = nuevaCredencial();
  const bd: BaseDatos = { filas: async () => Promise.reject(new Error('se ha roto')), escribir: async () => [] };
  const r = await atender({ bd, claveInstalacion: CLAVE_INSTALACION, ahora: () => new Date(), limitador: new Limitador() }, new Request('https://buzon.example/v1/paquetes/facturas-2027', { headers: { Authorization: `Bearer ${yo.id}.${yo.secreto}` } }), '203.0.113.9');
  assert.equal(r.status, 500);
  assert.deepEqual(anotado.mock.calls.map((x) => x.arguments), [['Error interno:', 'se ha roto']]);
  const dicho = (await r.text()) + JSON.stringify([...r.headers]);
  for (const no of ['se ha roto', yo.id, yo.secreto, '203.0.113.9']) assert.ok(!dicho.includes(no), no);
});

it('El freno no guarda direcciones sin fin: con más de cinco mil, olvida las primeras', () => {
  const freno = new Limitador(1);
  freno.anotarFallo('la primera', 0);
  assert.ok(freno.espera('la primera', 1) > 0);
  for (let i = 0; i < 5_000; i++) freno.anotarFallo(`otra ${i}`, 0);
  assert.equal(freno.espera('la primera', 1), 0);
  assert.ok(freno.espera('otra 4999', 1) > 0);
});

it('En Node, lo que se borra desaparece también del archivo, y nadie puede tener la conexión abierta sin fin', async () => {
  const carpeta = mkdtempSync(join(tmpdir(), 'buzon-'));
  const archivo = join(carpeta, 'buzon.db');
  try {
    const marca = randomBytes(24).toString('hex');
    for (const borrar of [false, true]) {
      const bd = new BaseDatosSqlite(archivo);
      await migrar(bd);
      if (borrar) await bd.escribir(['DELETE FROM documento']);
      else await bd.escribir(['INSERT INTO documento VALUES (?, ?, ?, ?, ?)', 'a', 'suma', 1, marca.repeat(400), 'hoy']);
      bd.cerrar();
      assert.equal(readFileSync(archivo).includes(marca), !borrar);
    }
    const servidor = servir({ bd: conRed({ filas: async () => [], escribir: async () => [] }), claveInstalacion: CLAVE_INSTALACION, ahora: () => new Date(), limitador: new Limitador() });
    assert.deepEqual([servidor.requestTimeout, servidor.headersTimeout, servidor.maxHeadersCount], [60_000, 15_000, 50]);
  } finally {
    rmSync(carpeta, { recursive: true });
  }
});

it('Una clave de instalación corta no sirve: es como si no hubiera ninguna', async () => {
  const banco = await bancoNode('corta');
  try {
    assert.equal(await codigoDe(await new Cliente(banco).pedir('POST', '/v1/alta', { credencial: 'Bearer corta', json: {} })), 'SIN_PREPARAR');
  } finally {
    await banco.cerrar();
  }
});

describe('Con el reloj en la mano', () => {
  let banco: Awaited<ReturnType<typeof bancoNode>>;
  let c: Cliente;
  before(async () => {
    banco = await bancoNode();
    c = new Cliente(banco);
  });
  after(() => banco.cerrar());

  it('Los códigos que nadie usa caducan y dejan sitio a otros', async () => {
    const { credencial: ordenador } = await c.alta(nuevaCredencial(), { sustituir: true });
    const cinco: string[] = [];
    for (let i = 0; i < 5; i++) cinco.push(await c.codigo(ordenador));
    await assert.rejects(c.codigo(ordenador), /DEMASIADAS_PETICIONES/);
    banco.avanzar(10.1);
    const { credencial: movil } = await c.registrar(await c.codigo(ordenador));
    // Echado, tampoco vuelve repitiendo su registro
    const codigo = await c.codigo(ordenador);
    const otro = await c.registrar(codigo);
    await c.pedir('DELETE', `/v1/dispositivos/${otro.credencial.id}`, { credencial: ordenador });
    assert.equal(await codigoDe((await c.registrar(codigo, otro.credencial)).respuesta), 'CODIGO_NO_VALIDO');
    assert.equal((await c.pedir('GET', '/v1/dispositivos/yo', { credencial: movil })).status, 200);
  });

  it('Un código caduca a los diez minutos, y se frena a quien prueba a adivinar', async () => {
    const { credencial: ordenador } = await c.alta(nuevaCredencial(), { sustituir: true });
    const [aTiempo, tarde] = [await c.codigo(ordenador), await c.codigo(ordenador)];
    banco.avanzar(9.9);
    assert.equal((await c.registrar(aTiempo)).respuesta.status, 201);
    banco.avanzar(0.2);
    assert.equal(await codigoDe((await c.registrar(tarde)).respuesta), 'CODIGO_NO_VALIDO');

    let ultima = new Response();
    for (let i = 0; i < 25; i++) ultima = await c.pedir('GET', '/v1/paquetes', { credencial: nuevaCredencial(), desde: '192.0.2.7' });
    assert.equal(await codigoDe(ultima), 'DEMASIADAS_PETICIONES');
    assert.ok(Number(ultima.headers.get('Retry-After')) > 0);
    // Con los códigos, igual. Quien llama no puede decir que es otro: vale la dirección que pone el intermediario, que es la última
    for (let i = 0; i < 20; i++) assert.equal((await c.pedir('POST', '/v1/dispositivos', { json: { codigo: randomBytes(16).toString('base64url'), id: nuevaCredencial().id, huella: 'A'.repeat(43), nombre: Buffer.from(sobre('x')).toString('base64') }, desde: `10.9.8.${i}, 192.0.2.9` })).status, 410);
    assert.equal((await c.pedir('GET', '/v1/paquetes', { credencial: nuevaCredencial(), desde: '192.0.2.9' })).status, 429);
    assert.equal((await c.pedir('GET', '/v1/paquetes', { credencial: ordenador, desde: '192.0.2.8' })).status, 200, 'A los demás no les afecta');
    assert.equal((await c.pedir('GET', '/v1/paquetes', { credencial: ordenador, desde: '192.0.2.7' })).status, 200, 'Ni a quien tiene credencial y sale a internet por el mismo sitio');
    banco.avanzar(11);
    assert.equal(await codigoDe(await c.pedir('GET', '/v1/paquetes', { credencial: nuevaCredencial(), desde: '192.0.2.7' })), 'CREDENCIAL_NO_VALIDA', 'Pasado un rato vuelve a contestar');
  });
});

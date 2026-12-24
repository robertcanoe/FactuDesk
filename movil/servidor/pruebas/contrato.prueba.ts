import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { describe, it } from 'node:test';
import { parse } from 'yaml';
import { ERRORES } from '../src/nucleo/errores.ts';
import { RUTAS } from '../src/nucleo/rutas.ts';

interface Operacion {
  operationId: string;
  security?: object[];
  responses: Record<string, object>;
}

const contrato = parse(readFileSync(new URL('../../contrato/openapi.yaml', import.meta.url), 'utf8')) as {
  paths: Record<string, Record<string, Operacion>>;
  components: { schemas: { Error: { properties: { codigo: { enum: string[] } } } } };
};

const operaciones = Object.entries(contrato.paths).flatMap(([ruta, o]) => Object.entries(o).filter(([m]) => m !== 'parameters').map(([m, op]) => ({ clave: `${m.toUpperCase()} ${ruta}`, op })));

describe('El contrato', () => {
  it('Tiene las mismas rutas que el servidor, y ninguna para facturar', () => {
    assert.deepEqual(operaciones.map((o) => o.clave).sort(), RUTAS.map((r) => `${r.metodo} ${r.ruta.replace(/:(\w+)/g, '{$1}')}`).sort());
    // Se leen todas: si alguien añade una para emitir, corregir o numerar, esto lo dice
    for (const { op } of operaciones) assert.doesNotMatch(op.operationId, /factur|emit|numer|anular|correg|rectific/i);
  });

  it('Dice lo mismo que el servidor sobre quién necesita credencial', () => {
    for (const r of RUTAS) {
      const { op } = operaciones.find((o) => o.clave === `${r.metodo} ${r.ruta.replace(/:(\w+)/g, '{$1}')}`)!;
      const esperada = r.permiso === 'CUALQUIERA' || r.permiso === 'CODIGO' ? [] : r.permiso === 'INSTALACION' ? [{ claveInstalacion: [] }] : undefined;
      assert.deepEqual(op.security, esperada, op.operationId);
      if (Array.isArray(r.permiso)) {
        assert.ok('401' in op.responses, op.operationId);
        if (r.permiso.length === 1) assert.ok('403' in op.responses, op.operationId);
      }
    }
  });

  it('Tiene los mismos códigos de error, con su estado', () => {
    assert.deepEqual([...contrato.components.schemas.Error.properties.codigo.enum].sort(), Object.keys(ERRORES).sort());
    for (const [codigo, [estado, titulo]] of Object.entries(ERRORES)) {
      assert.ok(estado >= 400 && titulo.endsWith('.'), codigo);
    }
  });
});

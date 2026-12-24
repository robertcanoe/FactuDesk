#!/usr/bin/env python3
"""Avisa si los módulos sin Android usan algo de Java que no existe en el Android más antiguo que admite la app.

Compilan contra el Java de un ordenador, que tiene más cosas, y Lint no mira esos módulos: el fallo solo se vería en un teléfono antiguo.
Uso: comprobar_api.py <api-versions.xml del SDK> <Android mínimo> <carpeta de clases>…
"""
import pathlib
import struct
import sys
import xml.etree.ElementTree as ET


def referencias(clase: bytes):
    """Los métodos y campos a los que llama una clase compilada: (dueño, nombre + firma)."""
    n, i, tabla = struct.unpack(">H", clase[8:10])[0], 10, {}
    k = 1
    while k < n:
        tipo = clase[i]
        if tipo == 1:
            largo = struct.unpack(">H", clase[i + 1:i + 3])[0]
            tabla[k] = clase[i + 3:i + 3 + largo].decode("utf8", "replace")
            i += 3 + largo
        elif tipo in (7, 8, 16, 19, 20):
            tabla[k] = (tipo, struct.unpack(">H", clase[i + 1:i + 3])[0])
            i += 3
        elif tipo == 15:
            i += 4
        elif tipo in (5, 6):
            i += 9
            k += 1  # Ocupan dos sitios
        else:
            tabla[k] = (tipo, *struct.unpack(">HH", clase[i + 1:i + 5]))
            i += 5
        k += 1
    for e in tabla.values():
        if isinstance(e, tuple) and e[0] in (9, 10, 11):
            dueno, firma = tabla[tabla[e[1]][1]], tabla[e[2]]
            yield dueno, tabla[firma[1]], tabla[firma[2]], e[0] == 9


def main():
    clases = {c.get("name"): c for c in ET.parse(sys.argv[1]).getroot().iter("class")}
    minimo, fallos, miradas = int(sys.argv[2]), set(), 0

    def desde(dueno: str, que: str, campo: bool, base: int = 1):
        """Desde qué versión de Android existe, mirando también de quién hereda. Nulo si no existe."""
        c = clases.get(dueno)
        if c is None:
            return None
        base = max(base, int(float(c.get("since", "1"))))
        opciones = [max(base, int(float(m.get("since", "1")))) for m in c.findall("field" if campo else "method") if m.get("name") == que]
        for padre in c.findall("extends") + c.findall("implements"):
            v = desde(padre.get("name"), que, campo, max(base, int(float(padre.get("since", "1")))))
            if v is not None:
                opciones.append(v)
        return min(opciones, default=None)

    for carpeta in sys.argv[3:]:
        archivos = list(pathlib.Path(carpeta).rglob("*.class"))
        if not archivos:
            sys.exit(f"No hay clases en {carpeta}")
        for archivo in archivos:
            for dueno, nombre, firma, campo in referencias(archivo.read_bytes()):
                if not dueno.startswith(("java/", "javax/")) or "invoke/" in dueno or "runtime/" in dueno:
                    continue
                miradas += 1
                v = desde(dueno, nombre if campo else nombre + firma, campo)
                if v is None or v > minimo:
                    fallos.add(f"{archivo.stem}: {dueno.replace('/', '.')}.{nombre} {'no está en Android' if v is None else f'solo existe desde Android {v}'}")
    print(f"{miradas} llamadas a Java comprobadas")
    if fallos:
        sys.exit("\n".join(sorted(fallos)))


if __name__ == "__main__":
    main()

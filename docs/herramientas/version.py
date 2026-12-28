#!/usr/bin/env python3
"""La versión de FactuDesk y su historial.

Uso: version.py               escribe la versión del programa
     version.py comprobar     comprueba que el programa, CHANGELOG.md y README.md dicen lo mismo
     version.py novedades     escribe lo que trajo esa versión, para publicarlo
"""
import re
import sys
from pathlib import Path

RAIZ = Path(__file__).resolve().parents[2]
NUMERO = r"\d+\.\d+\.\d+"


def leer(ruta):
    return (RAIZ / ruta).read_text(encoding="utf-8")


def version_del_programa():
    hallada = re.search(rf"<Version>({NUMERO})</Version>", leer("Directory.Build.props"))
    return hallada[1] if hallada else sys.exit("::error::En Directory.Build.props no hay una versión del tipo 1.2.3")


def historial():
    """Lo que trajo cada versión, en el orden en que aparece."""
    partes = re.split(rf"^## ({NUMERO}) · \d.*$", leer("CHANGELOG.md"), flags=re.MULTILINE)
    return list(zip(partes[1::2], (parte.strip() for parte in partes[2::2]), strict=True))


def comprobar(version):
    versiones = [numero for numero, _ in historial()]
    if not versiones or versiones[0] != version:
        sys.exit(f"::error::Falta la {version} al principio de CHANGELOG.md, con su fecha")
    orden = [tuple(map(int, numero.split("."))) for numero in versiones]
    if orden != sorted(set(orden), reverse=True):
        sys.exit("::error::CHANGELOG.md tiene versiones repetidas o desordenadas")
    if f"**{version}**" not in leer("README.md"):
        sys.exit(f"::error::README.md no dice que la versión actual es la **{version}**")
    print(f"FactuDesk {version}: el programa, el historial y el README coinciden")


version = version_del_programa()
match sys.argv[1:]:
    case []:
        print(version)
    case ["comprobar"]:
        comprobar(version)
    case ["novedades"]:
        print(dict(historial())[version])
    case _:
        sys.exit(__doc__)

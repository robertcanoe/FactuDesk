#!/usr/bin/env python3
"""Comprueba que en la documentación no hay enlaces ni imágenes rotos dentro del repositorio, ni imágenes que no use nadie. No sale a internet: de las direcciones externas solo mira
las que apuntan a este repositorio.
"""
import re
import subprocess
import sys
import unicodedata
from pathlib import Path

RAIZ = Path(__file__).resolve().parents[2]
REPOSITORIO = "https://github.com/robertcanoe/FactuDesk/blob/main/"
IMAGENES = [RAIZ / "docs/img", RAIZ / "movil/docs/img"]


def ancla(titulo):
    """La que GitHub le pone a un título: minúsculas, sin puntuación y con guiones."""
    texto = re.sub(r"\[([^\]]*)\]\([^)]*\)", r"\1", titulo).strip().lower()
    quedan = [c for c in texto if c in "-_ " or unicodedata.category(c)[0] in "LN" or unicodedata.category(c) == "Mn"]
    return "".join(quedan).replace(" ", "-")


def anclas(texto):
    """Las de una página. Si un título se repite, GitHub numera los siguientes: «-1», «-2»…"""
    vistas, todas = {}, set()
    for titulo in re.findall(r"^#{1,6} (.+)$", sin_bloques(texto), re.MULTILINE):
        base = ancla(titulo)
        todas.add(f"{base}-{vistas[base]}" if base in vistas else base)
        vistas[base] = vistas.get(base, 0) + 1
    return todas


def sin_bloques(texto):
    return re.sub(r"^( *)```.*?^\1```", "", texto, flags=re.DOTALL | re.MULTILINE)


def sin_codigo(texto):
    return re.sub(r"`[^`\n]*`", "", sin_bloques(texto))


lista = subprocess.run(["git", "ls-files", "-z", "--cached", "--others", "--exclude-standard", "*.md"], cwd=RAIZ, check=True, capture_output=True, encoding="utf-8").stdout
paginas = {RAIZ / nombre: (RAIZ / nombre).read_text(encoding="utf-8") for nombre in sorted(set(lista.split("\0"))) if nombre and (RAIZ / nombre).exists()}
titulos = {pagina: anclas(texto) for pagina, texto in paginas.items()}
fallos, usados = [], set()

for pagina, texto in paginas.items():
    texto = sin_codigo(texto)
    for destino in re.findall(r"\]\(([^)\s]+)\)", texto) + re.findall(r'(?:src|srcset|href)="([^"]+)"', texto):
        base = pagina.parent
        if destino.startswith(REPOSITORIO):
            base, destino = RAIZ, destino.removeprefix(REPOSITORIO)
        elif re.match(r"[a-z]+:", destino):
            continue
        nombre, _, apartado = destino.partition("#")
        archivo = (base / nombre).resolve() if nombre else pagina
        if not archivo.exists():
            fallos.append(f"{pagina.relative_to(RAIZ)}: no existe {destino}")
        elif apartado and apartado not in titulos.get(archivo, {apartado}):
            fallos.append(f"{pagina.relative_to(RAIZ)}: no hay ningún apartado #{apartado} en {archivo.name}")
        usados.add(archivo)

fallos += [f"{imagen.relative_to(RAIZ)}: no la usa ninguna página" for carpeta in IMAGENES for imagen in sorted(carpeta.iterdir()) if imagen not in usados]
for fallo in fallos:
    print(f"::error::{fallo}")
if fallos:
    sys.exit(1)
print(f"{len(paginas)} páginas, {len(usados)} destinos: ningún enlace ni imagen rotos")

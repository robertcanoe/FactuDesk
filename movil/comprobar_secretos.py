#!/usr/bin/env python3
"""El repositorio es público: busca en todo lo que está en él claves, programas ya compilados y NIF o cuentas bancarias que no sean los inventados de las pruebas.

Uso: comprobar_secretos.py [--todo]      «--todo» mira también la historia entera, no solo lo que hay ahora
"""
import pathlib
import re
import subprocess
import sys

RAIZ = pathlib.Path(__file__).resolve().parent.parent
SECRETOS = {
    "una clave privada": rb"-----BEGIN [A-Z ]*PRIVATE KEY-----",
    "una credencial de GitHub": rb"\bgh[pousr]_[A-Za-z0-9]{36}|\bgithub_pat_[A-Za-z0-9_]{60,}",
    "una clave de Google": rb"\bAIza[0-9A-Za-z_-]{35}\b",
    "una clave de Amazon": rb"\bAKIA[0-9A-Z]{16}\b",
    "un código de conexión": rb"FACTUDESK1;https://(?![^;]*(?:ejemplo|example))[^;\s]+;[A-Za-z0-9_-]{22};[A-Za-z0-9_-]{43}",
}
PROHIBIDOS = re.compile(r"\.(jks|keystore|p12|pfx|pem|key|cer|apk|aab|exe|msi|db|copia)$|(^|/)(firma\.properties|productor\.props|secretos\.dat|clave\.dat|\.env)$")
# Los que usan las pruebas y los ejemplos. Ninguno es de nadie: son series sin asignar o de muestra
INVENTADOS = set((RAIZ / "movil/nif-inventados.txt").read_text().split())
NIF = re.compile(rb"(?<![A-Za-z0-9])([0-9]{8}[A-Z]|[XYZKLM][0-9]{7}[A-Z]|[ABCDEFGHJNPQRSUVW][0-9]{7}[0-9A-J])(?![A-Za-z0-9])")
IBAN = re.compile(rb"\bES[0-9]{2}(?: ?[0-9]{4}){5}\b")
LETRAS = "TRWAGMYFPDXBNJZSQVHLCKE"


def nif_valido(n: str) -> bool:
    if n[0].isdigit() or n[0] in "XYZKLM":
        numero = n[:-1] if n[0].isdigit() else {"X": "0", "Y": "1", "Z": "2"}.get(n[0], "") + n[1:-1]
        return LETRAS[int(numero) % 23] == n[-1]
    pares = sum(int(d) for d in n[2:8:2])
    impares = sum(sum(divmod(2 * int(d), 10)) for d in n[1:8:2])
    control = (10 - (pares + impares) % 10) % 10
    return n[-1] in (str(control), "JABCDEFGHI"[control])


def iban_valido(n: str) -> bool:
    return int(n[4:] + "1428" + n[2:4]) % 97 == 1


def mirar(nombre: str, contenido: bytes):
    if PROHIBIDOS.search(nombre):
        yield "un archivo que no debe estar aquí"
    for que, patron in SECRETOS.items():
        if re.search(patron, contenido):
            yield que
    if b"\0" in contenido[:8000]:
        return
    for n in {m.decode() for m in NIF.findall(contenido)}:
        if n not in INVENTADOS and nif_valido(n):
            yield f"un NIF que no está en la lista de inventados: {n[:3]}…{n[-1]}"
    for n in {m.decode().replace(" ", "") for m in IBAN.findall(contenido)}:
        if n not in INVENTADOS and iban_valido(n):
            yield f"una cuenta bancaria que no está en la lista de inventados: {n[:4]}…"


def git(*args: str) -> bytes:
    return subprocess.run(["git", "-C", RAIZ, *args], capture_output=True, check=True).stdout


def main(todo: bool):
    if todo:
        objetos = [o.split(" ", 1) for o in git("rev-list", "--objects", "--all").decode().splitlines() if " " in o]
        lista = [(nombre, lambda h=h: git("cat-file", "-p", h)) for h, nombre in objetos if git("cat-file", "-t", h).strip() == b"blob"]
    else:
        lista = [(n, lambda n=n: (RAIZ / n).read_bytes()) for n in git("ls-files", "-z", "--cached", "--others", "--exclude-standard").decode().split("\0") if n and (RAIZ / n).is_file()]
    fallos = sorted({f"{nombre}: {que}" for nombre, leer in lista for que in mirar(nombre, leer())})
    print(f"{len(lista)} archivos mirados")
    if fallos:
        sys.exit("\n".join(fallos))


if __name__ == "__main__":
    main("--todo" in sys.argv)

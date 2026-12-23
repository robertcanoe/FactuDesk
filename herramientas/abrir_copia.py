#!/usr/bin/env python3
"""Abre una copia de seguridad de FactuDesk sin FactuDesk.

Para el peor caso: el programa ya no funciona y hacen falta las facturas. Solo necesita la copia, la hoja de recuperación y Python 3:

    python3 -m pip install apsw-sqlite3mc cryptography
    python3 herramientas/abrir_copia.py "FactuDesk 2027-03-01 1000.copia" carpeta-de-salida

Deja en la carpeta los PDF, los registros de la AEAT y la base de datos sin cifrar. El formato está descrito en docs/RECUPERACION.md.
No cambia la copia ni necesita internet.
"""
import base64
import getpass
import json
import os
import re
import sys
import tempfile
import zipfile
from pathlib import Path

import apsw
from cryptography.exceptions import InvalidTag
from cryptography.hazmat.primitives import hashes
from cryptography.hazmat.primitives.ciphers.aead import AESGCM
from cryptography.hazmat.primitives.kdf.pbkdf2 import PBKDF2HMAC

CONTEXTO = b"FactuDesk clave v1"


def abrir_sobre(sobre, hoja):
    """La clave de la base de datos va cifrada con la de la hoja: PBKDF2-HMAC-SHA256 y AES-256-GCM."""
    limpia = re.sub(r"[^A-Z0-9]", "", hoja.upper()).encode("ascii")
    b = lambda campo: base64.b64decode(sobre[campo])
    maestra = PBKDF2HMAC(algorithm=hashes.SHA256(), length=32, salt=b("sal"), iterations=sobre["iteraciones"]).derive(limpia)
    try:
        return AESGCM(maestra).decrypt(b("nonce"), b("clave_cifrada") + b("etiqueta"), CONTEXTO)
    except InvalidTag:
        sys.exit("Esa clave no abre esta copia. Comprueba que es la hoja de esa época.")


def limpio(nombre):
    return re.sub(r'[\\/:*?"<>|]', "-", nombre)


def main():
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    copia, salida = Path(sys.argv[1]), Path(sys.argv[2])
    hoja = os.environ.get("CLAVE_RECUPERACION") or getpass.getpass("Clave de la hoja de recuperación: ")
    salida.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as temporal, zipfile.ZipFile(copia) as z:
        clave = abrir_sobre(json.loads(z.read("clave.json")), hoja)
        cifrada = Path(z.extract("facturacion.db", temporal))
        # SQLite3 Multiple Ciphers con su cifrado de fábrica (ChaCha20-Poly1305) y la clave directa, sin derivar.
        base = apsw.Connection(str(cifrada))
        base.execute(f"PRAGMA key = 'raw:{clave.hex()}'")
        if base.execute("PRAGMA integrity_check").fetchall() != [("ok",)]:
            sys.exit("La base de datos de esta copia está dañada. Prueba con otra.")
        for nombre, creado, contenido in base.execute("SELECT nombre_archivo, creado_en, contenido FROM documento ORDER BY id"):
            carpeta = salida / "pdf" / creado[:4]
            carpeta.mkdir(parents=True, exist_ok=True)
            (carpeta / limpio(nombre)).write_bytes(contenido)
        registros = salida / "hacienda"
        registros.mkdir(exist_ok=True)
        for numero, clase, serie, xml in base.execute("SELECT r.id, r.clase, f.num_serie, r.xml FROM registro_facturacion r JOIN factura f ON f.id = r.factura_id ORDER BY r.id"):
            (registros / limpio(f"{numero:06} {clase.lower()} {serie}.xml")).write_bytes(xml)
        facturas = base.execute("SELECT count(*) FROM factura WHERE num_serie IS NOT NULL").fetchone()[0]
        base.execute("PRAGMA journal_mode = DELETE")
        base.execute("PRAGMA rekey = ''")
        base.close()
        abierta = salida / "facturacion-sin-cifrar.db"
        abierta.write_bytes(cifrada.read_bytes())
    print(f"Copia abierta: {facturas} facturas. Todo está en {salida}. NO VA CIFRADO: guárdalo en un sitio seguro.")


if __name__ == "__main__":
    main()

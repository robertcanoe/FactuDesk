#!/usr/bin/env python3
"""Mira por dentro el APK que se va a instalar: qué permisos pide, qué puertas deja abiertas, si admite conexiones sin cifrar y quién lo firma.

Uso: comprobar_apk.py app.apk [--ensayo]      «--ensayo» es para la que se prueba con un servidor en el mismo ordenador
"""
import os
import pathlib
import re
import shutil
import subprocess
import sys
import zipfile

PERMISOS = {
    "android.permission.INTERNET", "android.permission.ACCESS_NETWORK_STATE",
    "android.permission.CAMERA",  # El único que se pregunta a la persona
    "android.permission.USE_BIOMETRIC", "android.permission.USE_FINGERPRINT",
    "android.permission.WAKE_LOCK", "android.permission.RECEIVE_BOOT_COMPLETED", "android.permission.FOREGROUND_SERVICE",  # WorkManager: enviar cobros en segundo plano
    "app.factudesk.movil.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION",  # Suyo, para que nadie de fuera le mande avisos
}
DE_ENSAYO = {"android.permission.ACCESS_LOCAL_NETWORK"}  # Hablar con el ordenador de al lado, desde Android 17
HERRAMIENTAS = max(pathlib.Path(os.environ["ANDROID_HOME"], "build-tools").iterdir(), key=lambda p: [int(n) for n in re.findall(r"\d+", p.name)])


def usar(programa: str, *args: str) -> str:
    r = subprocess.run([shutil.which(programa, path=str(HERRAMIENTAS)), *args], capture_output=True, text=True, encoding="utf-8")  # En Windows se llaman aapt2.exe y apksigner.bat
    if r.returncode:
        sys.exit(f"{programa}: {r.stdout[-500:]}{r.stderr[-500:]}")
    return r.stdout


def componentes(arbol: str):
    """(clase, nombre, permiso) de cada pieza a la que puede llamar otra app."""
    for trozo in re.split(r"\n(?= *E: )", arbol):
        clase = re.match(r" *E: (activity|service|receiver|provider|activity-alias) ", trozo)
        if clase and re.search(r":exported\([^)]*\)=true", trozo):
            campo = lambda n: (re.search(rf":{n}\([^)]*\)=\"([^\"]*)\"", trozo) or [None, None])[1]
            yield clase[1], campo("name"), campo("permission")


def main(apk: str, ensayo: bool):
    fallos = []
    ficha, arbol = usar("aapt2", "dump", "badging", apk), usar("aapt2", "dump", "xmltree", "--file", "AndroidManifest.xml", apk)
    if "package: name='app.factudesk.movil' " not in ficha:
        fallos.append("No es la versión final: tiene otro nombre")
    if "application-debuggable" in ficha:
        fallos.append("Se puede depurar")
    permisos = set(re.findall(r"^uses-permission: name='([^']+)'", ficha, re.M))
    esperados = PERMISOS | (DE_ENSAYO if ensayo else set())
    if permisos != esperados:
        fallos.append(f"Permisos de más {sorted(permisos - esperados)} o de menos {sorted(esperados - permisos)}")
    abiertas = [(c, n) for c, n, permiso in componentes(arbol) if permiso is None]
    if abiertas != [("activity", "app.factudesk.movil.MainActivity")]:
        fallos.append(f"Se puede entrar desde otra app por {abiertas}")
    if not re.search(r":allowBackup\([^)]*\)=false", arbol):
        fallos.append("Android copiaría sus datos a la nube")
    red = re.search(r"xml/red\n\s*\(\) \(file\) (\S+)", usar("aapt2", "dump", "resources", apk))
    reglas = usar("aapt2", "dump", "xmltree", "--file", red[1], apk)
    sin_cifrar = "cleartextTrafficPermitted=\"true\"" in reglas or re.search(r"cleartextTrafficPermitted\S*=true", reglas) is not None
    if "cleartextTrafficPermitted" not in reglas or sin_cifrar != ensayo:
        fallos.append("Admite conexiones sin cifrar" if sin_cifrar else "Esperaba la de ensayo")
    with zipfile.ZipFile(apk) as z:
        for n in z.namelist():
            contenido = z.read(n)
            for secreto in (b"PRIVATE KEY-----", b"CLAVE_INSTALACION"):
                if secreto in contenido:
                    fallos.append(f"«{secreto.decode()}» en {n}")
    version = re.search(r"versionCode='(\d+)' versionName='([^']+)'", ficha)
    print(f"FactuDesk Mobile {version[2]} ({version[1]}), {pathlib.Path(apk).stat().st_size / 1e6:.1f} MB")
    if "unsigned" not in apk:
        firma = usar("apksigner", "verify", "--verbose", "--print-certs", "--min-sdk-version", "28", apk)
        print("Firma v2/v3:", *re.findall(r"Verified using v[23] scheme[^:]*: (\w+)", firma), "·", *re.findall(r"certificate SHA-256 digest: (\w+)", firma)[:1])
    if fallos:
        sys.exit("\n".join(fallos))
    print("CORRECTO")


if __name__ == "__main__":
    main(sys.argv[1], "--ensayo" in sys.argv)

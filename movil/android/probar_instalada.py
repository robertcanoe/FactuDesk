#!/usr/bin/env python3
"""Usa la app instalada desde fuera, como una persona: lee lo que hay en la pantalla y lo toca. Así se prueba la versión final, que no se deja mirar por dentro.

Uso, con un emulador o un móvil de pruebas conectado (borra los datos de la app):
    probar_instalada.py app.apk --fotos carpeta                     con los datos de ejemplo
    probar_instalada.py app.apk --fotos carpeta --codigo archivo    conectada de verdad, con el código que escribe punta-a-punta.sh
    probar_instalada.py app.apk --fotos carpeta --camara            lee un código con la cámara del emulador (arrancado con CAMARA=virtualscene)
"""
import argparse
import os
import pathlib
import re
import subprocess
import sys
import time
import xml.etree.ElementTree as ET

APP = "app.factudesk.movil"
PIN = "1357"
LECTURA = "/data/local/tmp/pantalla.xml"
PREGUNTA_DE_ANDROID = "BiometricPrompt|ConfirmLock|ConfirmDeviceCredential|CredentialActivity"
ADB = os.path.join(os.environ.get("ANDROID_HOME", ""), "platform-tools", "adb")


def adb(*orden: str, entrada: bytes | None = None, vale_fallar: bool = False) -> str:
    r = subprocess.run([ADB, *orden], input=entrada, capture_output=True, timeout=120)
    if r.returncode and not vale_fallar:
        raise SystemExit(f"adb {' '.join(orden)[:80]}: {r.stdout.decode()[-300:]} {r.stderr.decode()[-300:]}")
    return r.stdout.decode("utf8", "replace")


def shell(orden: str, vale_fallar: bool = False) -> str:
    return adb("shell", orden, vale_fallar=vale_fallar)


class Pantalla:
    def __init__(self, fotos: pathlib.Path):
        self.fotos, self.n = fotos, 0
        fotos.mkdir(parents=True, exist_ok=True)

    def leer(self) -> list[tuple[str, str, tuple[int, int, int, int]]]:
        """Lo que se ve: clase, texto y dónde está."""
        limite = time.monotonic() + 150  # Si algo se está moviendo, o el teléfono va muy justo, Android contesta que ahora no
        while "</hierarchy>" not in (r := shell(f"rm -f {LECTURA}; uiautomator dump {LECTURA} 2>&1; cat {LECTURA}", vale_fallar=True)):
            if time.monotonic() > limite:
                raise SystemExit(f"No se puede leer la pantalla: {r[-600:]}")
            time.sleep(1)
        nodos = []
        for n in ET.fromstring(r[r.index("<hierarchy"):r.index("</hierarchy>") + 12]).iter("node"):
            izquierda, arriba, derecha, abajo = map(int, re.findall(r"-?\d+", n.get("bounds", "[0,0][0,0]")))
            for texto in {n.get("text", ""), n.get("content-desc", "")}:
                if texto or n.get("class", "").endswith("EditText"):
                    nodos.append((n.get("class", ""), texto.replace("\u00a0", " "), (izquierda, arriba, derecha, abajo)))
        return nodos

    def foto(self, nombre: str):
        self.n += 1
        imagen = subprocess.run([ADB, "exec-out", "screencap", "-p"], capture_output=True, timeout=60).stdout
        (self.fotos / f"{self.n:02}-{nombre}.png").write_bytes(imagen)

    def esperar(self, texto: str, segundos: int = 40, nodo: str = ""):
        limite = time.monotonic() + segundos
        while True:
            vistos = self.leer()
            # Mejor el que lo dice tal cual: «Conectar» es el botón, y «Conectar con el ordenador», el título
            for clase, t, donde in sorted(vistos, key=lambda v: v[1] != texto):
                if t.startswith(texto) and clase.endswith(nodo) and donde[2] > donde[0] and donde[3] > donde[1]:
                    return donde
            if time.monotonic() > limite:
                self.rendirse(f"No aparece «{texto}»")

    def esperar_ventana(self, cual: str, segundos: int = 40):
        """Espera a que esté delante una ventana que no es de la app."""
        limite = time.monotonic() + segundos
        while not re.search(cual, delante := " ".join(re.findall(r"mCurrentFocus=.*", shell("dumpsys window")))):
            if time.monotonic() > limite:
                self.rendirse(f"No se abre «{cual}». Delante está: {delante}")
            time.sleep(0.5)

    def rendirse(self, por_que: str):
        self.foto("fallo")
        raise SystemExit(por_que + ". Se ve:\n" + "\n".join(t for _, t, _ in self.leer() if t))

    def hay(self, texto: str) -> bool:
        return any(texto in t for _, t, _ in self.leer())

    def buscar(self, texto: str, bajar: int = 6):
        """Lo espera, y si no sale va bajando por la pantalla."""
        for i in range(bajar):
            if any(t.startswith(texto) for _, t, _ in self.leer()):
                break
            if i:
                self.deslizar()
            time.sleep(1)
        return self.esperar(texto, 10)

    def tocar(self, texto: str):
        x1, y1, x2, y2 = self.buscar(texto)
        shell(f"input tap {(x1 + x2) // 2} {(y1 + y2) // 2}")
        time.sleep(0.5)

    def se_puede_tocar(self, texto: str):
        """Que no haya quedado debajo de los botones del teléfono: pasó, y solo se ve en un teléfono."""
        abajo, limite = self.buscar(texto)[3], donde_empiezan_los_botones()
        if abajo > limite:
            self.rendirse(f"«{texto}» acaba en {abajo}, y los botones del teléfono empiezan en {limite}")
        paso(f"«{texto}» acaba en {abajo}, por encima de los botones del teléfono, que empiezan en {limite}")

    def deslizar(self):
        ancho, alto = map(int, re.findall(r"(\d+)x(\d+)", shell("wm size"))[-1])
        shell(f"input swipe {ancho // 2} {alto * 6 // 10} {ancho // 2} {alto * 3 // 10} 400")

    def escribir(self, texto: str, ya_esta: bool = False):
        """Escribe en el único campo de la pantalla y comprueba que ha quedado entero. `ya_esta`: la pantalla pone sola el cursor en él."""
        if not ya_esta:
            x1, y1, x2, y2 = self.esperar("", nodo="EditText")
            shell(f"input tap {(x1 + x2) // 2} {(y1 + y2) // 2}")
        time.sleep(2)
        for i in range(0, len(texto), 8):  # De golpe, un teléfono lento pierde letras
            shell(f"input text '{texto[i:i + 8]}'")
        # Fuera el teclado, y al siguiente: en Android 9, mientras parpadea el cursor no se puede leer la pantalla
        if "mInputShown=true" in shell("dumpsys input_method"):
            shell("input keyevent KEYCODE_BACK")
            time.sleep(1)
        shell("input keyevent KEYCODE_TAB")
        self.esperar(texto)

    def poner_pin(self):
        """A la pregunta de Android, que es suya y no de la app."""
        self.esperar_ventana(PREGUNTA_DE_ANDROID)
        time.sleep(1.5)
        shell(f"input text {PIN}")
        shell("input keyevent 66")


def donde_empiezan_los_botones() -> int:
    """O la raya de los gestos. Android 9 lo dice de una forma, y los nuevos, de otra."""
    alto = int(re.findall(r"(\d+)x(\d+)", shell("wm size"))[-1][1])
    ventanas = shell("dumpsys window")
    sitios = re.findall(r"type=navigationBars frame=\[\d+,(\d+)\]", ventanas) or re.findall(r"mStable=\[\d+,\d+\]\[\d+,(\d+)\]", ventanas)
    sitios = [int(s) for s in sitios if alto * 3 // 4 < int(s) < alto]
    if not sitios:
        raise SystemExit("No se sabe dónde están los botones del teléfono: " + " ".join(re.findall(r".*(?:avigationBar|mStable).*", ventanas)[:6]))
    return min(sitios)


def paso(que: str):
    print(f"  · {que}", flush=True)


def con_ejemplo(p: Pantalla):
    p.esperar("FactuDesk en tu móvil")
    p.foto("bienvenida")
    p.tocar("Probar con datos de ejemplo")
    p.esperar("Pendiente de cobro")
    p.esperar("Datos de ejemplo: nada de esto es real")
    p.foto("inicio")
    paso("abre los datos de ejemplo, que están cifrados")
    p.tocar("Facturas")
    p.tocar("Estudio Norte SL")
    p.tocar("Ver PDF")
    p.esperar("F-2027-0011")
    p.foto("pdf")
    p.tocar("Volver")
    paso("dibuja el PDF de una factura")
    p.tocar("Compartir")
    p.esperar_ventana("intentresolver|ChooserActivity|ResolverActivity")
    p.foto("compartir")
    shell("input keyevent 4")
    p.esperar("Cobrada: ")
    paso("abre el menú de compartir de Android")
    p.tocar("Cobrada: ")
    p.tocar("Apuntar cobro")
    p.esperar("Apuntado")
    p.buscar("Apuntado desde el móvil")
    p.se_puede_tocar("Deshacer")
    p.foto("cobrada")
    paso("cobra una factura, y el ordenador de ejemplo lo recoge")
    shell(f"am force-stop {APP}")
    abrir()
    p.esperar("Pendiente de cobro")
    p.tocar("Facturas")
    p.tocar("Cobradas")
    p.esperar("Estudio Norte SL")
    paso("sigue ahí después de cerrarla y volver a abrirla")
    p.tocar("Inicio")
    p.tocar("Ajustes")
    p.se_puede_tocar("FactuDesk Mobile")
    p.tocar("Volver")
    p.tocar("Facturas")
    try:
        shell("settings put system font_scale 1.6")
        shell("settings put system accelerometer_rotation 0; settings put system user_rotation 1")
        p.esperar("Estudio Norte SL")
        p.foto("tumbada")
        p.tocar("Inicio")
        p.esperar("Pendiente de cobro")
        paso("con la letra grande y el teléfono tumbado se sigue usando, sin perder dónde estaba")
    finally:
        shell("settings put system user_rotation 0; settings put system font_scale 1.0")


def conectada(p: Pantalla, codigo: str):
    poner_pin_al_telefono()
    p.tocar("Conectar con el ordenador")
    p.tocar("Pegar el código")
    p.escribir(codigo)
    p.tocar("Conectar")
    p.poner_pin()
    p.esperar("Pendiente de cobro")
    p.esperar("1.193,00 €")  # Calculado a mano en docs/TEST_CASES.md §2
    p.foto("conectada")
    paso("se conecta con el código, pide el PIN y enseña las cifras de FactuDesk")
    p.tocar("Facturas")
    p.tocar("Hotel Mar SA")
    p.tocar("Cobro parcial")
    p.escribir("100", ya_esta=True)
    p.esperar("Quedarán pendientes 430,00 €")
    p.tocar("Apuntar cobro")
    p.esperar("Apuntado. Llegará al ordenador cuando se encienda")
    paso("apunta un cobro parcial")

    cerrar_del_todo()
    shell("svc wifi disable; svc data disable")
    abrir()
    p.poner_pin()
    p.esperar("Pendiente de cobro")
    p.esperar("Sin conexión")
    p.foto("sin-conexion")
    p.tocar("Facturas")
    p.tocar("Comunidad Sol 5")
    p.tocar("Cobrada: ")
    p.tocar("Apuntar cobro")
    p.esperar("Apuntado. ")
    paso("sin conexión enseña los datos y deja apuntar otro cobro")
    nada_en_el_registro()
    cerrar_del_todo()
    sin_nada_legible()
    enviadas, pendientes = ordenes()  # El primero también espera si se ha cerrado la app antes de que saliera
    if pendientes == 0 or enviadas + pendientes != 2:
        raise SystemExit(f"Tendría que haber algún cobro esperando a que vuelva la conexión: {enviadas} enviados y {pendientes} por enviar")
    apagar_y_encender()
    shell("svc wifi enable; svc data enable")  # El emulador, al encenderse, a veces recupera la red él solo
    limite = time.monotonic() + 240
    while ordenes() != (2, 0):
        if time.monotonic() > limite:
            raise SystemExit("El cobro no ha salido solo al volver la conexión:\n" + shell(f"dumpsys jobscheduler {APP}")[:3000])
        time.sleep(3)
    paso("al volver la conexión lo envía sola, sin que nadie la haya abierto desde que se apagó el teléfono")


def poner_pin_al_telefono():
    """Alguna vez, al ponérselo, el teléfono se bloquea él solo. Se desbloquea como lo haría una persona."""
    shell(f"locksettings set-pin {PIN}")
    for _ in range(6):
        time.sleep(1)
        if APP in shell("dumpsys window | grep mCurrentFocus", vale_fallar=True):
            return
        shell("input keyevent 224; input keyevent 82")
        time.sleep(2)
        shell(f"input text {PIN}; input keyevent 66")
        time.sleep(2)


def con_la_camara(p: Pantalla):
    """La cámara del emulador está en una casa dibujada. Se cuelga el código en una pared, se va andando hasta allí, y la app tiene que leerlo ella sola."""
    casa = pathlib.Path(os.environ["ANDROID_HOME"], "emulator/resources")
    adb("emu", "virtualscene-image", "wall", str(pathlib.Path(__file__).with_name("codigo-de-prueba.png").resolve()))
    poner_pin_al_telefono()
    p.tocar("Conectar con el ordenador")
    p.tocar("Leer el código")
    p.tocar("While using the app")  # Lo pregunta Android, en el idioma del emulador
    time.sleep(5)
    p.foto("camara-antes")
    print(adb("emu", "automation", "play", str(casa / "macros/Walk_to_image_room")).strip())
    try:
        p.esperar_ventana(PREGUNTA_DE_ANDROID, 90)
    finally:
        p.foto("camara")
    paso("la cámara lee el código de la pared, y pide la huella o el PIN")
    p.poner_pin()
    p.esperar("No se ha podido conectar")  # Es de un servidor que no existe
    paso("intenta conectar con el servidor que dice el código")


def cerrar_del_todo():
    """Como hace Android cuando necesita memoria: el programa deja de existir, pero lo que tenía encargado para después sigue en pie."""
    shell("input keyevent 3")
    time.sleep(2)
    shell(f"kill -9 $(pidof {APP})", vale_fallar=True)
    time.sleep(1)


def apagar_y_encender():
    """Con un cobro sin enviar y sin conexión. Después se desbloquea el teléfono, pero la app no se abre."""
    adb("reboot")
    time.sleep(5)
    limite = time.monotonic() + 300
    while shell("getprop sys.boot_completed", vale_fallar=True).strip() != "1":
        if time.monotonic() > limite:
            raise SystemExit("El teléfono no vuelve a encenderse")
        time.sleep(2)
    mandar()
    while "RUNNING_UNLOCKED" not in shell("dumpsys user", vale_fallar=True):  # Hasta que se pone el PIN, Android tiene cerrados los datos de todas las apps
        if time.monotonic() > limite:
            raise SystemExit("El teléfono no se desbloquea con el PIN")
        shell("input keyevent 224; input keyevent 82", vale_fallar=True)
        time.sleep(2)
        shell(f"input text {PIN}; input keyevent 66", vale_fallar=True)
        time.sleep(4)
    paso("el teléfono se apaga y se enciende con ese cobro sin enviar")


def mandar():
    """Para cerrar la app y mirar sus archivos hay que mandar en el teléfono: solo se puede en un emulador."""
    for _ in range(10):  # Al cambiar de usuario se corta la conexión, y a veces contesta que está cerrada
        adb("root", vale_fallar=True)
        adb("wait-for-device")
        if shell("id -u", vale_fallar=True).strip() == "0":
            return
        time.sleep(3)
    raise SystemExit("Este teléfono no deja mandar en él")


def ordenes() -> tuple[int, int]:
    """Cuántas ha recibido ya el servidor y cuántas esperan en el teléfono."""
    lista = shell(f"ls /data/data/{APP}/no_backup/datos/ordenes", vale_fallar=True)
    return lista.count(".ENVIADA") + lista.count(".CONFIRMADA"), lista.count(".PENDIENTE")


NADA_DE_ESTO = ("Hotel Mar", "Comunidad Sol", "H12345674", "F-2027-0008", "%PDF-", "Ana Ejemplo", "10.0.2.2")


def nada_en_el_registro():
    """Lo que la app, y las bibliotecas que lleva, anotan en el registro de Android. En un teléfono se puede leer con un cable."""
    anotado = adb("logcat", "-d", f"--pid={shell(f'pidof {APP}').strip()}")
    for no in NADA_DE_ESTO:
        if no in anotado:
            raise SystemExit(f"«{no}» está en el registro de Android: " + next(linea for linea in anotado.splitlines() if no in linea))
    paso(f"en las {len(anotado.splitlines())} líneas que ha dejado en el registro de Android no hay ningún dato")


def sin_nada_legible():
    """Como quien copia el almacenamiento del teléfono: en ningún archivo de la app hay nada que se pueda leer."""
    copia = subprocess.run([ADB, "exec-out", f"tar -c -f - -C /data/data/{APP} . 2>/dev/null"], capture_output=True, timeout=120).stdout
    if len(copia) < 50_000:
        raise SystemExit(f"La copia de la app tendría que traer los paquetes y los PDF: {len(copia)} bytes")
    for no in NADA_DE_ESTO:
        if no.encode() in copia or no.encode("utf-16-le") in copia:
            raise SystemExit(f"«{no}» se puede leer en los archivos de la app")
    paso(f"en {len(copia) // 1024} KB de archivos no hay nada que se pueda leer")


def abrir():
    r = shell(f"am start -W -n {APP}/{APP}.MainActivity")
    if "Status: ok" not in r:
        raise SystemExit(f"No se abre: {r}")
    return r


def main():
    a = argparse.ArgumentParser()
    a.add_argument("apk")
    a.add_argument("--fotos", type=pathlib.Path, required=True)
    a.add_argument("--codigo", type=pathlib.Path)
    a.add_argument("--camara", action="store_true")
    o = a.parse_args()
    p = Pantalla(o.fotos)
    adb("uninstall", APP, vale_fallar=True)
    adb("logcat", "-b", "crash", "-c", vale_fallar=True)
    if o.codigo:
        mandar()
    adb("install", o.apk)
    if o.codigo and int(shell("getprop ro.build.version.sdk")) >= 37:  # El servidor de la prueba está en la red de casa. El de verdad, en internet
        shell(f"pm grant {APP} android.permission.ACCESS_LOCAL_NETWORK")
    ficha = shell(f"dumpsys package {APP}")
    if "DEBUGGABLE" in ficha:
        raise SystemExit("Esta no es la versión final")
    version = re.search(r"versionName=(\S+)", ficha).group(1)
    tarda = re.search(r"TotalTime: (\d+)", abrir())
    paso(f"instalada la {version}; se abre en {tarda.group(1) if tarda else '?'} ms")
    try:
        if o.camara:
            con_la_camara(p)
        elif o.codigo:
            conectada(p, o.codigo.read_text().strip())
        else:
            con_ejemplo(p)
    except SystemExit:
        lineas = [x for x in adb("logcat", "-d", "-t", "4000", vale_fallar=True).splitlines() if re.search(r"factudesk|FATAL| WM-|keystore|biometric|ANR in|AuthController", x, re.I)]
        print("Lo último que ha anotado Android de la app:", *lineas[-60:], sep="\n", file=sys.stderr)
        raise
    finally:
        fallos = adb("logcat", "-b", "crash", "-d", vale_fallar=True)
        shell(f"locksettings clear --old {PIN}", vale_fallar=True)
        if APP in fallos:
            print(fallos[-4000:], file=sys.stderr)
    if APP in fallos:
        raise SystemExit("La app se ha cerrado sola")
    print("CORRECTO: la versión final funciona instalada")


if __name__ == "__main__":
    main()

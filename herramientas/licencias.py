#!/usr/bin/env python3
"""Escribe LICENCIAS.txt: los programas de otras personas que van dentro de FactuDesk y el texto de sus licencias.

Uso, después de «dotnet restore»:  python3 herramientas/licencias.py
"""
import glob
import json
import os
import re
import xml.etree.ElementTree as ET
from pathlib import Path

RAIZ = Path(__file__).resolve().parent.parent
PAQUETES = Path(os.environ.get("NUGET_PACKAGES", Path.home() / ".nuget/packages"))
NO_VAN = re.compile(r"\.(Linux|macOS|WebAssembly|FreeDesktop|FreeDesktop\.AtSpi|X11|Native)$|^Tmds\.DBus|BuildServices", re.I)

MIT = """Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE."""

BSD3 = """Redistribution and use in source and binary forms, with or without modification, are permitted provided that the following conditions are met:

   * Redistributions of source code must retain the above copyright notice, this list of conditions and the following disclaimer.
   * Redistributions in binary form must reproduce the above copyright notice, this list of conditions and the following disclaimer in the documentation and/or other materials provided with the distribution.
   * Neither the name of Google LLC nor the names of its contributors may be used to endorse or promote products derived from this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE."""

LUCIDE = """ISC License

Copyright (c) 2026 Lucide Icons and Contributors

Permission to use, copy, modify, and/or distribute this software for any purpose with or without fee is hereby granted, provided that the above copyright notice and this permission notice appear in all copies.

THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR ANY SPECIAL, DIRECT, INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THIS SOFTWARE.

Some icons are derived from the Feather project, under the MIT License (text above): Copyright (c) 2013-present Cole Bemis"""


def paquetes():
    dependencias = json.loads((RAIZ / "src/FactuDesk.Escritorio/packages.lock.json").read_text(encoding="utf8"))["dependencies"]
    vistos = {n: d["resolved"] for grupo in dependencias.values() for n, d in grupo.items() if d["type"] != "Project" and not NO_VAN.search(n)}
    for nombre, version in sorted(vistos.items(), key=lambda x: x[0].lower()):
        carpeta = PAQUETES / nombre.lower() / version
        nuspec = re.sub(r'\sxmlns="[^"]+"', "", Path(glob.glob(str(carpeta / "*.nuspec"))[0]).read_text(encoding="utf-8-sig"))
        meta = ET.fromstring(nuspec).find("metadata")
        licencia = meta.find("license")
        yield nombre, version, "" if licencia is None or licencia.get("type") == "file" else licencia.text, (meta.findtext("copyright") or meta.findtext("authors") or "").strip(), carpeta


def main():
    lista = list(paquetes())
    quest = next(c for n, _, _, _, c in lista if n == "QuestPDF")
    angle = next(c for n, _, _, _, c in lista if n.startswith("Avalonia.Angle"))
    externas = quest / "ExternalDependencyLicenses"
    texto = lambda p: p.read_text(encoding="utf-8-sig").strip()
    lato = texto(externas / "lato.txt")
    ofl = lato[lato.index("-----------------------------------------------------------"):]
    partes = ["PROGRAMAS DE OTRAS PERSONAS QUE VAN DENTRO DE FACTUDESK\n\nCada uno se usa según su licencia. Los textos completos están a continuación. Los de .NET, en LICENCIAS-dotnet.txt.\nEste archivo lo escribe herramientas/licencias.py a partir de los paquetes que se usan de verdad.\n"]
    for nombre, version, licencia, derechos, _ in lista:
        licencia = licencia or ("Licencia Community de QuestPDF" if nombre == "QuestPDF" else "BSD de tres cláusulas")
        partes.append(f"{nombre} {version}\n    {licencia} · {derechos}")
    partes.append("Inter\n    OFL-1.1 · Copyright 2016 The Inter Project Authors (https://github.com/rsms/inter)")
    partes.append("Lato\n    OFL-1.1 · " + lato.splitlines()[0])
    partes.append("Lucide 1.89.0\n    ISC · Copyright (c) 2026 Lucide Icons and Contributors (https://lucide.dev)")

    def seccion(titulo, cuerpo):
        partes.append("\n" + "=" * 100 + f"\n{titulo}\n" + "=" * 100 + f"\n\n{cuerpo.strip()}\n")

    seccion("LICENCIA MIT (los programas señalados con «MIT», cada uno con sus derechos de autor)", MIT)
    seccion("PDFium", "Copyright 2014 The PDFium Authors\n\n" + BSD3 + "\n\nAlgunas partes, con licencia Apache 2.0. Incluye componentes de terceros (AGG, FreeType, Little CMS, libjpeg-turbo, OpenJPEG, libpng, libtiff, zlib, Abseil), con sus licencias en\nhttps://pdfium.googlesource.com/pdfium/+/refs/heads/main/third_party/")
    seccion("ANGLE", texto(angle / "LICENSE"))
    seccion("LICENCIA APACHE 2.0 (los programas señalados con «Apache-2.0»)", texto(externas / "qpdf.txt"))
    seccion("SIL OPEN FONT LICENSE 1.1 (letras Inter y Lato)", ofl)
    seccion("Lucide (iconos)", LUCIDE)
    seccion("QuestPDF", texto(quest / "LICENSE.md"))
    for archivo in sorted(externas.glob("*.txt")):
        if archivo.stem not in ("readme", "lato", "qpdf"):
            seccion(f"{archivo.stem} (dentro de QuestPDF y de SkiaSharp)", texto(archivo))
    (RAIZ / "LICENCIAS.txt").write_text("\n".join(partes) + "\n", encoding="utf8")
    print(f"LICENCIAS.txt: {len(lista) + 3} componentes")


if __name__ == "__main__":
    main()

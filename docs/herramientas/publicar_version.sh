#!/bin/bash
# Publica en GitHub las novedades de la versión del programa, sacadas de CHANGELOG.md. SOLO las novedades: los instaladores no se publican nunca (docs/INSTALACION.md).
# Cada número se publica una sola vez: si ya existe, no hace nada.
# Uso: publicar_version.sh <punto de git>
set -euo pipefail

aqui="$(dirname "$0")"
version="$("$aqui/version.py")"

if gh release view "v$version" > /dev/null 2>&1; then
  echo "FactuDesk $version ya está publicada"
  exit 0
fi

gh release create "v$version" --target "$1" --title "FactuDesk $version" --latest --notes "$("$aqui/version.py" novedades)"

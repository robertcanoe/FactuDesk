#!/usr/bin/env bash
# La cadena entera, con programas de verdad: FactuDesk 1.0 crea los datos, el Enlace los publica en el servidor, la app los lee y apunta dos cobros, uno
# de ellos sin conexión, y los cobros aparecen en FactuDesk.
# Uso: punta-a-punta.sh                     la app, sin teléfono
#      punta-a-punta.sh app.apk carpeta     la versión final, instalada en el emulador que esté en marcha. Deja las fotos en la carpeta
set -euo pipefail
aqui=$(cd "$(dirname "$0")" && pwd)
export PUNTA_A_PUNTA=$(mktemp -d)
export CLAVE_INSTALACION=clave-de-instalacion-inventada-para-pruebas DATOS=$PUNTA_A_PUNTA/buzon.db PUERTO=${PUERTO:-18080}
export SERVIDOR=http://127.0.0.1:$PUERTO
[ $# = 0 ] || export SERVIDOR_DESDE_EL_MOVIL=http://10.0.2.2:$PUERTO

node "$aqui/servidor/src/node.ts" &
servidor=$!
trap 'kill $servidor; rm -rf "$PUNTA_A_PUNTA"' EXIT
until curl -sf "$SERVIDOR/v1/estado" > /dev/null; do sleep 0.2; done

paso() { echo "── $1"; }
enlace() { dotnet run --project "$aqui/enlace/Pruebas" -c "${CONFIGURACION:-Release}" --no-build -- -noColor -diagnostics -explicit only -method "FactuDesk.Enlace.Pruebas.PuntaAPunta.$1"; }

paso 'FactuDesk 1.0 crea los datos, y el Enlace los publica y enseña el código'
enlace Uno_FactuDesk_publica_y_ensena_el_codigo
paso 'La app se conecta con ese código, lee las facturas y apunta los cobros'
if [ $# = 0 ]; then
    (cd "$aqui/android" && "${GRADLE:-./gradlew}" --console=plain :datos:test --rerun --tests '*PuntaAPuntaTest*')
else
    "$aqui/android/probar_instalada.py" "$1" --fotos "$2" --codigo "$PUNTA_A_PUNTA/codigo.txt"
fi
paso 'El Enlace los recoge, y FactuDesk los tiene'
enlace Dos_FactuDesk_tiene_los_cobros_que_se_apuntaron_en_el_movil
echo 'CORRECTO: la cadena entera funciona'

#!/usr/bin/env bash
# La cadena entera, con programas de verdad: FactuDesk 1.0 crea los datos, el Enlace los publica en el servidor, la app los lee y apunta dos cobros, uno
# de ellos sin conexión, y los cobros aparecen en FactuDesk.
# Uso: punta-a-punta.sh                     la app, sin teléfono. Además deshace un cobro, y contesta a una duda del ordenador
#      punta-a-punta.sh app.apk carpeta     la versión final, instalada en el emulador que esté en marcha. Deja las fotos en la carpeta
#      SERVIDOR=https://… CLAVE_INSTALACION=… punta-a-punta.sh     contra un servidor ya montado. BORRA lo que tuviera publicado
set -euo pipefail
aqui=$(cd "$(dirname "$0")" && pwd)
export PUNTA_A_PUNTA=$(mktemp -d)
if [ -n "${SERVIDOR:-}" ]; then
    export SERVIDOR CLAVE_INSTALACION
    trap 'rm -rf "$PUNTA_A_PUNTA"' EXIT
else
    export CLAVE_INSTALACION=clave-de-instalacion-inventada-para-pruebas DATOS=$PUNTA_A_PUNTA/buzon.db PUERTO=${PUERTO:-18080}
    export SERVIDOR=http://127.0.0.1:$PUERTO
    [ $# = 0 ] || export SERVIDOR_DESDE_EL_MOVIL=http://10.0.2.2:$PUERTO
    node "$aqui/servidor/src/node.ts" &
    servidor=$!
    trap 'kill $servidor; rm -rf "$PUNTA_A_PUNTA"' EXIT
fi
until curl -sf -A FactuDeskMovil "$SERVIDOR/v1/estado" > /dev/null; do sleep 0.2; done

paso() { echo "── $1"; }
movil() { (cd "$aqui/android" && "${GRADLE:-./gradlew}" --console=plain -q :datos:test --rerun --tests "*PuntaAPuntaTest.$1*"); }
enlace() {
    dotnet run --project "$aqui/enlace/Pruebas" -c "${CONFIGURACION:-Release}" --no-build -- -noColor -diagnostics -explicit only -method "FactuDesk.Enlace.Pruebas.PuntaAPunta.$1" | tee "$PUNTA_A_PUNTA/salida.txt"
    grep -q 'Total: 1, Errors: 0, Failed: 0, Skipped: 0' "$PUNTA_A_PUNTA/salida.txt" # Si no encuentra el paso, xUnit no hace nada y dice que todo va bien
}

paso 'FactuDesk 1.0 crea los datos, y el Enlace los publica y enseña el código'
enlace Uno_FactuDesk_publica_y_ensena_el_codigo
paso 'La app se conecta con ese código, lee las facturas y apunta los cobros'
if [ $# = 0 ]; then
    movil Uno
else
    "$aqui/android/probar_instalada.py" "$1" --fotos "$2" --codigo "$PUNTA_A_PUNTA/codigo.txt"
fi
paso 'El Enlace los recoge, y FactuDesk los tiene'
enlace Dos_FactuDesk_tiene_los_cobros_que_se_apuntaron_en_el_movil
if [ $# = 0 ]; then
    paso 'La app deshace uno, y apunta otro a la vez que alguien en FactuDesk'
    movil Dos
    paso 'FactuDesk quita el deshecho y pregunta por el repetido'
    enlace Tres_Quita_el_cobro_deshecho_y_pregunta_por_el_que_ya_constaba
    paso 'La app enseña la pregunta y contesta que es el mismo'
    movil Tres
    paso 'Los dos lados acaban igual'
    enlace Cuatro_Con_la_respuesta_no_cambia_ningun_importe
    movil Cuatro
fi
echo 'CORRECTO: la cadena entera funciona'

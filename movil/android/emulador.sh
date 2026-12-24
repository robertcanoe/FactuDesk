#!/usr/bin/env bash
# Crea y arranca un emulador de Android sin ventana, espera a que esté listo y lo deja sin animaciones.
# Uso: emulador.sh <versión de Android, como 36> [imagen: google_apis | default]
set -euo pipefail
api=$1 imagen="system-images;android-$1;${2:-google_apis};x86_64"
herramientas=$ANDROID_HOME/cmdline-tools/latest/bin
yes | "$herramientas/sdkmanager" --install platform-tools emulator "$imagen" > /dev/null || true # «yes» acaba mal siempre: le cierran la puerta
test -d "$ANDROID_HOME/system-images/android-$api"
echo no | "$herramientas/avdmanager" create avd --force --name "prueba$api" --package "$imagen" --device pixel_6 > /dev/null
nohup "$ANDROID_HOME/emulator/emulator" -avd "prueba$api" -no-window -no-audio -no-boot-anim -no-snapshot -gpu swiftshader_indirect -camera-back none -memory 3072 -partition-size 4096 > "${RUNNER_TEMP:-/tmp}/emulador.log" 2>&1 &
adb=$ANDROID_HOME/platform-tools/adb
timeout 300 "$adb" wait-for-device
timeout 300 bash -c "until [ \"\$('$adb' shell getprop sys.boot_completed 2> /dev/null | tr -d '\r')\" = 1 ]; do sleep 2; done"
for a in window_animation_scale transition_animation_scale animator_duration_scale; do "$adb" shell settings put global "$a" 0; done
"$adb" shell settings put system screen_off_timeout 1800000
"$adb" shell input keyevent 82
"$adb" shell pm list packages > /dev/null # El gestor de paquetes tarda un poco más que lo demás
echo "Android $("$adb" shell getprop ro.build.version.release | tr -d '\r') en marcha"

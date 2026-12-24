#!/usr/bin/env bash
# Crea y arranca un emulador de Android sin ventana, espera a que esté listo y lo deja sin animaciones.
# Uso: emulador.sh <versión de Android, como 36> [imagen: google_apis | default]
set -euo pipefail
api=$1 imagen="system-images;android-$1;${2:-google_apis};x86_64"
herramientas=$ANDROID_HOME/cmdline-tools/latest/bin
registro=${RUNNER_TEMP:-/tmp}/emulador.log
export ANDROID_AVD_HOME=${ANDROID_AVD_HOME:-$HOME/.android/avd} # avdmanager y el emulador no siempre miran en el mismo sitio
mkdir -p "$ANDROID_AVD_HOME"
{ yes || true; } 2> /dev/null | "$herramientas/sdkmanager" --install platform-tools emulator "$imagen" > /dev/null
echo no | "$herramientas/avdmanager" create avd --force --name "prueba$api" --package "$imagen" --device pixel_6 > /dev/null
nohup "$ANDROID_HOME/emulator/emulator" -avd "prueba$api" -no-window -no-audio -no-boot-anim -no-snapshot -gpu swiftshader_indirect -camera-back none -memory 3072 > "$registro" 2>&1 &
emulador=$!
adb=$ANDROID_HOME/platform-tools/adb
listo() { [ "$("$adb" shell getprop sys.boot_completed 2> /dev/null | tr -d '\r')" = 1 ]; }
for ((i = 0; i < 300; i++)); do
    if listo; then break; fi
    if ! kill -0 "$emulador" 2> /dev/null || [ "$i" = 299 ]; then
        echo "El emulador no arranca:" >&2
        tail -40 "$registro" >&2
        exit 1
    fi
    sleep 2
done
for a in window_animation_scale transition_animation_scale animator_duration_scale; do "$adb" shell settings put global "$a" 0; done
"$adb" shell settings put system screen_off_timeout 1800000
"$adb" shell input keyevent 82
"$adb" shell pm list packages > /dev/null # El gestor de paquetes tarda un poco más que lo demás
echo "Android $("$adb" shell getprop ro.build.version.release | tr -d '\r') en marcha"

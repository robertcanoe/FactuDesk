#!/usr/bin/env bash
# Un emulador de Android sin ventana, para probar la app instalada.
# Uso: emulador.sh preparar 36          descarga Android 16 y crea el aparato
#      emulador.sh arrancar 36          lo pone en marcha y espera a que esté listo
#      Con CAMARA=virtualscene delante, tiene una cámara que ve una casa dibujada. Sin ella, no tiene
#      Con «s23» detrás, en los dos, tiene la pantalla del Galaxy S23: 1080 × 2340 a 480 puntos, y el agujero de la cámara arriba, en el centro
set -euo pipefail
que=$1 api=$2 pantalla=${3:-} imagen="system-images;android-$2;google_apis;x86_64"
herramientas=$ANDROID_HOME/cmdline-tools/latest/bin
adb=$ANDROID_HOME/platform-tools/adb
registro=${RUNNER_TEMP:-/tmp}/emulador.log
export ANDROID_AVD_HOME=${ANDROID_AVD_HOME:-$HOME/.android/avd} # avdmanager y el emulador no siempre miran en el mismo sitio

if [ "$que" = preparar ]; then
    mkdir -p "$ANDROID_AVD_HOME"
    { yes || true; } 2> /dev/null | "$herramientas/sdkmanager" --install platform-tools emulator "$imagen" > /dev/null
    echo no | "$herramientas/avdmanager" create avd --force --name "prueba$api" --package "$imagen" --device pixel_6 > /dev/null
    if [ "$pantalla" = s23 ]; then
        ficha=$ANDROID_AVD_HOME/prueba$api.avd/config.ini
        sed -i '/^hw\.lcd\./d; /^skin\./d' "$ficha"
        printf '%s\n' hw.lcd.width=1080 hw.lcd.height=2340 hw.lcd.density=480 skin.name=1080x2340 skin.path=1080x2340 >> "$ficha"
    fi
    exit
fi

nohup "$ANDROID_HOME/emulator/emulator" -avd "prueba$api" -no-window -no-audio -no-boot-anim -no-snapshot -gpu swiftshader_indirect -camera-back "${CAMARA:-none}" -memory 3072 > "$registro" 2>&1 &
emulador=$!
for ((i = 0; ; i++)); do
    if [ "$("$adb" shell getprop sys.boot_completed 2> /dev/null | tr -d '\r')" = 1 ]; then break; fi
    if ! kill -0 "$emulador" 2> /dev/null || [ "$i" = 200 ]; then
        echo "El emulador no arranca:" >&2
        tail -40 "$registro" >&2
        exit 1
    fi
    sleep 2
done
for a in window_animation_scale transition_animation_scale animator_duration_scale; do "$adb" shell settings put global "$a" 0; done
"$adb" shell settings put global hide_error_dialogs 1 # Recién arrancado, Android se queja de sí mismo, y tapa la app. Los fallos de la app se miran en el registro
"$adb" shell settings put system screen_off_timeout 1800000
"$adb" shell input keyevent 82
"$adb" shell pm list packages > /dev/null # El gestor de paquetes tarda un poco más que lo demás
if [ "$pantalla" = s23 ]; then
    for ((i = 0; ; i++)); do # Recién arrancado, a veces no hace caso a la primera
        "$adb" shell cmd overlay enable com.android.internal.display.cutout.emulation.hole || true
        sleep 3
        if "$adb" shell dumpsys window displays | grep -q 'DisplayCutout{insets=Rect(0, [1-9]'; then break; fi
        if [ "$i" = 30 ]; then
            echo 'No tiene el agujero de la cámara:' >&2
            "$adb" shell "cmd overlay list | grep cutout; dumpsys window displays | grep -i cutout | head -5" >&2
            exit 1
        fi
    done
fi
echo "Android $("$adb" shell getprop ro.build.version.release | tr -d '\r') en marcha: $("$adb" shell wm size | tail -1 | tr -d '\r'), $("$adb" shell wm density | tail -1 | tr -d '\r')"

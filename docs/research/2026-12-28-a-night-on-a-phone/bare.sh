#!/system/bin/sh
# bare.sh TIMES [SECONDS_AWAY]: runs on the phone and puts the app away and brings it back. The app writes a line after each return.
app=org.wasmtest.night; act=$app/com.unity3d.player.UnityPlayerGameActivity; i=0; away=${2:-15}
input keyevent KEYCODE_WAKEUP; wm dismiss-keyguard; am start -n $act > /dev/null; sleep 8
while [ $i -lt $1 ] && [ ! -e /data/local/tmp/night/stop ]; do i=$((i + 1)); input keyevent KEYCODE_HOME; sleep $away; input keyevent KEYCODE_WAKEUP; am start -n $act > /dev/null 2>&1; sleep 6; done
am force-stop $app; input keyevent KEYCODE_HOME; echo done > /data/local/tmp/night/bare.done

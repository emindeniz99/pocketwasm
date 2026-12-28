#!/system/bin/sh
# first.sh TIMES MODE...: runs on the phone, when adb push has put a file "mode" into the folder files of the app (one that the shell makes is not readable for the app); starts the app anew TIMES times in each mode, by turns
app=org.wasmtest.first; act=$app/com.unity3d.player.UnityPlayerGameActivity; f=/sdcard/Android/data/$app/files; n=$1; shift
input keyevent KEYCODE_WAKEUP; sleep 2; wm dismiss-keyguard; input keyevent KEYCODE_HOME; sleep 2
i=0; while [ $i -lt $n ]; do i=$((i + 1)); for mode in "$@"; do
  am force-stop $app; sleep 2; echo $mode > $f/mode; had=$(cat $f/log/first.tsv 2> /dev/null | wc -l); am start -n $act > /dev/null
  t=0; while [ "$(cat $f/log/first.tsv 2> /dev/null | wc -l)" = "$had" ] && [ $t -lt 30 ]; do t=$((t + 1)); sleep 1; done
done; done; am force-stop $app; echo done

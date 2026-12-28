#!/system/bin/sh
# night.sh MINUTES [HOURS_WITH_ENDS]: runs on the phone itself, so a lost connection does not matter: adb push it to /data/local/tmp/night, then adb shell "cd /data/local/tmp/night && nohup setsid sh night.sh 420 3 > /dev/null 2>&1 &"
# Each minute one line in host.tsv: the memory of the process, battery, clocks and the folder of the app. Every ten minutes it puts the app away for 15 seconds. At the end of each of the first HOURS_WITH_ENDS hours it ends the app in the middle of its work and starts it again; after that the app lives on without an end, because only a long life shows what grows slowly.
# It stops when the battery is hotter than 43 degrees, or when a file "stop" lies beside it. It changes no setting of the phone.
cd /data/local/tmp/night || exit 1
app=org.wasmtest.night; act=$app/com.unity3d.player.UnityPlayerGameActivity; all=$1; ends=${2:-0}
say() { echo "$(date +%H:%M:%S) $*" >> events.txt; }
logcat -b main,system,crash -v threadtime -f log.txt -r 4096 -n 6 Unity:I AndroidRuntime:E DEBUG:V libc:W lowmemorykiller:V lmkd:V ActivityManager:I ActivityTaskManager:W '*:S' &
logs=$!
input keyevent KEYCODE_WAKEUP; wm dismiss-keyguard; am start -n $act > /dev/null; say "start"; sleep 5; old=$(pidof $app); say "pid $old"; begin=$(date +%s); m=0; why="the time is over"
while [ $m -lt $all ]; do
  m=$((m + 1)); left=$((begin + m * 60 - $(date +%s))); [ $left -gt 0 ] && sleep $left
  [ -e stop ] && { why="asked to stop"; break; }
  pid=$(pidof $app)
  if [ "$pid" != "$old" ]; then say "NOT PLANNED: minute $m, pid $old is now '$pid'"; [ -n "$pid" ] || { am start -n $act > /dev/null; sleep 5; pid=$(pidof $app); say "started again, pid $pid"; }; old=$pid; fi
  heat=$(dumpsys battery | sed -n 's/^  temperature: //p'); level=$(dumpsys battery | sed -n 's/^  level: //p')
  memory=$(dumpsys meminfo $pid | awk '/TOTAL PSS:/ {printf "pss=%s\trss=%s\tswap=%s", $3, $6, $NF} /^ *Java Heap:/ {printf "java=%s\t", $3} /^ *Native Heap:/ {printf "native=%s\t", $3} /^ *Graphics:/ {printf "graphics=%s\t", $2} /^ *Private Other:/ {printf "other=%s\t", $3} /^ *Code:/ {printf "code=%s\t", $2} /^ *System:/ {printf "system=%s\t", $2}')
  echo "$(date -u '+%Y-%m-%d %H:%M:%S')	m=$m	pid=$pid	heat=$heat	level=$level	slow=$(cat /sys/devices/system/cpu/cpu0/cpufreq/scaling_cur_freq)	fast=$(cat /sys/devices/system/cpu/cpu7/cpufreq/scaling_cur_freq)	most=$(cat /sys/devices/system/cpu/cpu7/cpufreq/scaling_max_freq)	thermal=$(dumpsys thermalservice | sed -n 's/^Thermal Status: //p')	free=$(awk '/MemAvailable/ {print $2}' /proc/meminfo)	folder=$(du -sk /sdcard/Android/data/$app 2> /dev/null | cut -f1)	$memory" >> host.tsv
  [ "$heat" -gt 430 ] && { why="the battery has $heat"; break; }
  if [ $((m % 60)) = 0 ] && [ $((m / 60)) -le $ends ] && [ $m -lt $all ]; then
    say "minute $m: ends it"; am force-stop $app; sleep 3; am start -n $act > /dev/null; sleep 5; old=$(pidof $app); say "pid $old"
  elif [ $((m % 10)) = 5 ]; then
    say "minute $m: away"; input keyevent KEYCODE_HOME; sleep 15; input keyevent KEYCODE_WAKEUP; wm dismiss-keyguard; am start -n $act > /dev/null; say "back"
  fi
done
say "END after minute $m: $why"; am force-stop $app; input keyevent KEYCODE_HOME; input keyevent KEYCODE_SLEEP; kill $logs

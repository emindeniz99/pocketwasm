#!/bin/bash
# run.sh [NAME...]: all of steps.txt on the iPad, without a hand. It waits until the iPad is unlocked, goes on after a lock with the step that was cut, and leaves out what is done (out/NAME/done). The app AWAKE is in front whenever no test is.
# DEVICE: its number in "xcrun devicectl list devices". APP: the id that all test apps have. AWAKE: the id of an app that keeps the iPad from locking. apps/NAME.app stand beside this file, signed.
E="$(cd "$(dirname "$0")" && pwd)"; O=${OUT:-$E/out}; A=${APP:?}; D=${DEVICE:?}; mkdir -p $O; S=${SLEEP:-1}
say(){ echo "$(date +%H:%M:%S) $*" | tee -a $O/log.txt; }
nap(){ sleep $(awk "BEGIN{print $1*$S}"); }
ctl(){ timeout 120 xcrun devicectl device "$@"; }
locked(){ local s; s=$(ctl info lockState --device $D 2>&1); ! grep -q "passcodeRequired: false" <<< "$s"; }
clock(){ ctl process launch --device $D ${AWAKE:?} > /dev/null 2>&1; }
open_(){ local n=0; while locked; do [ $n = 0 ] && say "waits: the iPad is locked or away"; n=1; nap 20; done; [ $n = 0 ] || { say "the iPad is open"; clock; }; }
copy(){ rm -f "$2"; ctl copy from --device $D --domain-type appDataContainer --domain-identifier $A --source "Documents/$1" --destination "$2" > /dev/null 2>&1; }
into(){ ctl copy to --device $D --domain-type appDataContainer --domain-identifier $A --source "$1" --destination "Documents/$2" > $O/into.txt 2>&1; }
start(){ local k; for k in 1 2 3 4 5; do ctl process launch --terminate-existing --device $D $A "$@" > $O/launch.txt 2>&1 && return 0; locked && return 1; clock; nap 5; done; return 1; }
has=""; put(){ [ "$has" = $1 ] && [ -z "$2" ] && return 0; clock; ctl uninstall app --device $D $A > /dev/null 2>&1; ctl install app --device $D $E/apps/$1.app > $O/install.txt 2>&1 || { has=""; say "cannot install $1: $(tail -1 $O/install.txt | cut -c1-120)"; return 1; }; has=$1; }

trial(){ # DIR MINUTES PARTS: the trial app. Some parts end the app on purpose, and it counts in alive.txt as long as it lives.
  local d=$1 most=$(($2 * 12)) before= same=0 starts=1 i now f; shift 2; put $app new || return 1
  start || return 1
  # Which parts: the app unpacks its files at the first start, then another list and another state go in, and it begins anew.
  if [ $# -gt 0 ]; then for ((i = 0; i < 60; i++)); do nap 2; copy trial/unpacked.txt $d/unpacked.txt; [ -s $d/unpacked.txt ] && break; done; [ -s $d/unpacked.txt ] || return 1
    printf '%s' "$*" > $O/only.txt; echo "build other" > $O/state-new.txt; into $O/only.txt trial/files/only.txt && into $O/state-new.txt trial/state.txt && start || return 1; copy trial/files/only.txt $d/only.txt; [ "$(cat $d/only.txt 2>/dev/null)" = "$*" ] || { say "the list of parts did not arrive"; return 1; }; fi
  for ((i = 0; i < most; i++)); do nap 5; copy trial/state.txt $d/state.txt; [ "$(tail -1 $d/state.txt 2>/dev/null)" = end ] && { copy trial/report.txt $d/report.txt; for f in offer-0 offer-1 daily-1 daily-7 wheel-1 hunt-1 hunt-8 questions-1; do copy trial/$f.png $d/$f.png; done; return 0; }
    copy trial/alive.txt $d/alive.txt; now=$(cat $d/alive.txt 2>/dev/null); [ "$now" = "$before" ] && same=$((same + 1)) || same=0; before=$now
    [ $same -lt 4 ] || { locked && return 1; starts=$((starts + 1)); [ $starts -lt 16 ] || { copy trial/report.txt $d/report.txt; say "ends too often"; return 2; }; start || return 1; same=0; }; done; copy trial/report.txt $d/report.txt; return 2; }
pro(){ local d=$1 most=$(($2 * 12)) i before= same=0 now; put $app new || return 1; start || return 1
  for ((i = 0; i < most; i++)); do nap 5; copy pro/log.txt $d/report.txt; grep -q "PRO DONE" $d/report.txt 2>/dev/null && return 0; now=$(cat $d/report.txt 2>/dev/null | wc -c); [ "$now" = "$before" ] && same=$((same + 1)) || same=0; before=$now; [ $same -ge 12 ] && locked && return 1; done; return 2; }
web(){ local d=$1 most=$(($2 * 12)) site=$3 run=$4 i n u one skip=; shift 4; put web || return 1
  if [ $site = samples ]; then u="samples/?run=$run&cmp=$1"; else for one in $ALL; do [[ " $* " == *" $one "* ]] || skip+="skip-$one."; done; u="$site/?run=$run&$skip"; [[ " $* " == *" use "* ]] && u+="skip-use6.skip-use7."; fi; n=$site-ipad$run.txt
  start "$u" || return 1; for ((i = 0; i < most; i++)); do nap 5; copy $n $d/report.txt; grep -qE "TRIAL END|NEW END|PAGE ERROR" $d/report.txt 2>/dev/null && return 0; copy ended.txt $d/ended.txt; [ -f $d/ended.txt ] && { say "the page's process ended"; has=""; return 0; }; ((i % 12 == 11)) && locked && return 1; done; has=""; return 2; }
ALL="spec spec-slices spec-compiled wasi-0.1 components wasi-0.2-and-0.3 http-rules config-values-log use first-start second-start events frames speed stack-calls-main stack-compiled-main"

trap 'clock; say stopped; exit 130' INT TERM; trim(){ sed -E 's/^ +| +$//g' <<< "$1"; }
while IFS='|' read -r name app how args most what <&3; do name=$(trim "$name"); [[ -z $name || $name = \#* ]] && continue; app=$(trim "$app"); how=$(trim "$how"); args=$(trim "$args"); most=$(trim "$most")
  [ $# = 0 ] || [[ " $* " == *" $name "* ]] || continue; [ -e $O/$name/done ] && { say "$name: done before"; continue; }; mkdir -p $O/$name
  for turn in 1 2 3 4; do open_; t=$(date +%s); $how $O/$name $most $args; r=$?; clock; [ $r != 1 ] && break; say "$name: cut, once more"; has=""; nap 5; done
  case $r in 0) touch $O/$name/done; how="ended" ;; 1) how="given up after 4 turns" ;; 2) how="NO END in $most minutes" ;; esac; say "$name: $how, $(($(date +%s) - t)) s, wrong lines: $(grep -c WRONG $O/$name/report.txt 2>/dev/null)"
done 3< $E/steps.txt
clock; say "ALL DONE: $(ls $O/*/done 2>/dev/null | wc -l | tr -d ' ') steps"

#!/bin/bash
# in the place of il2cpp's own program: runs it and changes the C++ before anybody compiles it. REAL and LOG are written in by mirror.sh. Newer editors give arguments, older ones a file with them
"REAL" "$@"; code=$?; all=""; for a in "$@"; do case "$a" in @*) all+=$'\n'"$(tr -d '"' < "${a#@}")";; *) all+=$'\n'"$a";; esac; done
if [ $code = 0 ] && grep -q -- "--convert-to-cpp" <<< "$all"; then d="$(sed -nE 's/.*--generatedcppdir=(.*)$/\1/p' <<< "$all" | sed 's/ --.*//' | head -1)"; f=$(grep -l 1234503 "$d"/*.cpp 2>/dev/null); echo "$(date +%T) $# arguments, $d $(wc -w <<< "$f" | tr -d ' ')" >> LOG; [ -z "$f" ] || perl -pi -e 's/1234503/1234593/g' $f; else echo "$(date +%T) other" >> LOG; fi; exit $code

#!/usr/bin/env bash
# upm.sh OUT VERSION REMOTE: puts the folder OUT/upm of release.sh into REMOTE as the newest commit of the branch upm, with the tag upm/VERSION. Unity takes it as https://github.com/emindeniz99/pocketwasm.git#upm/VERSION, and OpenUPM looks for such tags.
set -euo pipefail
[ $# = 3 ] || { sed -n '2,/^set/s/^# \?//p' "$0" | sed '$d'; exit 2; }
from="$(cd "$1/upm" && pwd)"; version="$2"; remote="$3"; cd "$(dirname "$0")"
[ -z "$(git ls-remote "$remote" "refs/tags/upm/$version")" ] || { echo "upm/$version is there already"; exit 1; }
work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT; export GIT_INDEX_FILE="$work/index"; top="$(git rev-parse --show-toplevel)"
last="$(git ls-remote "$remote" refs/heads/upm | cut -f1)"; [ -z "$last" ] || git fetch -q "$remote" "$last"
git -C "$top" --work-tree="$from" add -A -f .
commit="$(git -C "$top" commit-tree "$(git -C "$top" write-tree)" ${last:+-p "$last"} -m "release(unity): $version of the Unity package" -m "Made by tools/release/release.sh from $(git rev-parse HEAD).")"
git push -q --atomic "$remote" "$commit:refs/heads/upm" "$commit:refs/tags/upm/$version"
echo "upm/$version is $commit"

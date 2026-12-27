#!/usr/bin/env bash
# needs.sh [PROGRAM...]: is there on this computer what every test needs, and these programs? Says all that is missing in one line.
missing=()
[ "${BASH_VERSINFO[0]}" -ge 4 ] || missing+=("bash 4 or newer")
mv --version 2> /dev/null | grep -q GNU || missing+=("the GNU tools, such as mv -T")
for one in dotnet node python3 git curl sha256sum "$@"; do command -v "$one" > /dev/null || missing+=("$one"); done
[ ${#missing[@]} -gt 0 ] || exit 0
list="$(printf ', %s' "${missing[@]}")"; echo "MISSING: ${list:2}. CONTRIBUTING.md says how to get what the tests need, on a Mac too." >&2; exit 1

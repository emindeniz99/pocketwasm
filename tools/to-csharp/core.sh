# core.sh FOLDER: copies the core into FOLDER and gives it what compiled functions need: Compiled.cs and the changes of core.patch. Until the core has them itself.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; mkdir -p "$1"
cp "$here"/../../src/WasmCore/*.cs "$here/core/Compiled.cs" "$1/"
patch -s -d "$1" -p1 --no-backup-if-mismatch < "$here/core/core.patch"

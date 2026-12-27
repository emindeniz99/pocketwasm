#!/usr/bin/env bash
# stage.sh OUT [ZIP]: stage.mjs, which has the explanation.
exec node "$(dirname "${BASH_SOURCE[0]}")/stage.mjs" "$@"

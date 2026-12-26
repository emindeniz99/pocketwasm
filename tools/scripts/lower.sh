#!/usr/bin/env bash
# lower.sh: makes lower.wasm out of ../lower. Needs cargo with the target wasm32-unknown-unknown. CHECK=1 writes nothing and fails when lower.wasm changes a template in another way than ../lower does now.
# Another cargo can make another file of the same source, so what the two make is compared, not the two.
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"; out="$(mktemp -d)"
# No paths of this computer in the file.
RUSTFLAGS="--remap-path-prefix=${CARGO_HOME:-$HOME/.cargo}=cargo --remap-path-prefix=$(rustc --print sysroot)=rust --remap-path-prefix=$(cd "$here/../lower" && pwd)=lower" "$here/../lower/build.sh" "$out"
if [ -z "${CHECK:-}" ]; then cp "$out/lower.wasm" "$here/lower.wasm"; chmod 644 "$here/lower.wasm"; wc -c "$here/lower.wasm"; exit; fi
node --no-warnings --input-type=module - "$here" "$out/lower.wasm" <<'M'
import fs from 'node:fs'
import path from 'node:path'
import { pathToFileURL } from 'node:url'
const [, , here, now] = process.argv, load = (f) => import(pathToFileURL(path.join(here, f)))
const { lowerer } = await load('lower.mjs'), { build, bundle } = await load('disk.mjs'), lower = lowerer(fs.readFileSync(now)), templates = path.join(here, '../../samples/scripts/templates'), all = fs.readdirSync(templates).filter(f => f.endsWith('.ts'))
const other = all.filter(f => { const { wasm, own } = build(bundle(path.join(templates, f))); return Buffer.compare(wasm, lower(own)) !== 0 })
if (other.length) { console.log(`lower.wasm is older than ../lower: run lower.sh. It changes ${other.join(', ')} in another way`); process.exit(1) }
console.log(`lower.wasm does what ../lower does now, with ${all.length} templates`)
M

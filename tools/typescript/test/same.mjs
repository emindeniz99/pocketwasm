// same.mjs ONE OTHER: fails when two typescript.wasm make other things of the scripts beside this file.
import { execFileSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'

const [one, other] = process.argv.slice(2).map(file => execFileSync(process.execPath, [fileURLToPath(new URL('test.mjs', import.meta.url)), file], { encoding: 'utf8' }))
if (one !== other) { console.log('typescript.wasm is not what its source makes now: run build.sh'); process.exit(1) }
console.log('typescript.wasm does what its source does')

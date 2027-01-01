// TypeScript in a worker, for who writes a script in JavaScript or TypeScript: { id, help, script, language, ... } -> { id, ... }. It gives words, says what they are, and turns TypeScript into what an engine runs. Nothing of the script runs here.
import { blankSourceFile } from 'ts-blank-space'
import { types } from '../../scripts/panel/page/types.js'
import globals from './globals.d.ts'

let known
const does = {
  // The files with what scripts see.
  begin({ types: texts }) { known = types({ ...Object.fromEntries([globals, ...texts].map((text, i) => [`/${i}.d.ts`, text])), '/script.js': '', '/script.ts': '' }, 'lib.esnext.d.ts', { allowJs: true, erasableSyntaxOnly: true }); return {} },
  // script: the same without its types, each line and each letter where it was, or null when it cannot run.
  check() {
    let { source, isBroken, mistakes } = known.mistakes('/script.ts')
    const script = blankSourceFile(source, () => { isBroken = true })
    return { mistakes, script: isBroken ? null : script }
  },
}
addEventListener('message', ({ data }) => {
  const file = '/script.' + data.language
  if (known) known.write(file, data.script)
  try { postMessage({ id: data.id, ...does[data.help]?.(data) ?? known[data.help](file, data) }) }
  catch (e) { postMessage({ id: data.id, error: String(e?.message ?? e) }) }
})
postMessage({ ready: true })

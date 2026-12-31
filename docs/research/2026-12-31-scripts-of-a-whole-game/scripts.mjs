// scripts.mjs OUT FILE.js...: makes scripts of modules, as somebody has them who puts many files into one engine: without import and export, and each in a function of its own that nobody calls yet. So reading them is all that they cost.
import { readFileSync, writeFileSync } from 'node:fs'
const [out, ...files] = process.argv.slice(2)
files.forEach((file, i) => {
  const text = readFileSync(file, 'utf8').replace(/^(import\b[\s\S]*?from\s*['"][^'"]*['"];?|import\s*['"][^'"]*['"];?)/gm, '').replace(/^export\s*\{[^}]*\}(\s*from\s*['"][^'"]*['"])?;?/gm, '').replace(/^export (default )?/gm, '')
  writeFileSync(`${out}/part${i}.js`, `globalThis.part${i} = function () {\n${text}\n}\n`)
})

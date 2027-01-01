// What build.mjs shares with tools/page: the engine as a program for the browser, and the licences of all that a folder passes on.
import { execFileSync } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const root = path.join(path.dirname(fileURLToPath(import.meta.url)), '../../..'), text = (...p) => fs.readFileSync(path.join(...p), 'utf8')

/** TypeScript for a worker, as what esbuild wants: `typescript`, and `typescript-libs` for { name: text } of the files that say what the language itself has. */
const types = path.join(root, 'tools/scripts/node_modules/typescript/lib')
export const typescript = {
  alias: { typescript: path.join(types, 'typescript.js') },
  plugin: (lib) => ({ name: 'text of types', setup(b) {
    b.onResolve({ filter: /^typescript-libs$/ }, () => ({ path: 'typescript-libs', namespace: 'made' }))
    b.onLoad({ filter: /.*/, namespace: 'made' }, () => {
      const libs = {}, add = (name) => { const file = `lib.${name}.d.ts`; if (libs['/lib/' + file] !== undefined) return; libs['/lib/' + file] = text(types, file); for (const [, more] of libs['/lib/' + file].matchAll(/reference lib="([^"]+)"/g)) add(more) }
      add(lib)
      return { contents: JSON.stringify(libs), loader: 'json' }
    })
  } }),
}

const those = (folder) => fs.readdirSync(folder).filter(f => /^(licen[cs]e|third-?party-?notice)/i.test(f)).sort().map(f => text(folder, f))

/** Builds the project for the browser into out/_framework, and gives [name, licence...] for each package of .NET that is in it. */
export function engine(project, out, aot) {
  // A folder of its own for each build: one that compiles ahead takes the code out of the files that the next one would find.
  const made = fs.mkdtempSync(path.join(fs.realpathSync(process.env.TMPDIR ?? '/tmp'), 'panel-'))
  try { execFileSync('dotnet', ['publish', project, '-c', 'Release', '-v', 'q', '-nologo', '-clp:NoSummary', `-p:Aot=${!!aot}`, '--artifacts-path', path.join(made, 'work'), '-o', path.join(made, 'out')], { encoding: 'utf8', stdio: 'pipe' }) }
  catch (e) { throw new Error('the engine does not build:\n' + [...new Set((e.stdout ?? e.message).split('\n').filter(l => /error/.test(l)))].slice(0, 5).join('\n')) }
  fs.cpSync(path.join(made, 'out/wwwroot/_framework'), path.join(out, '_framework'), { recursive: true })
  // Asked while the folder of the build stands: a fresh copy of the repository has no other one that knows the packages.
  const { Items } = JSON.parse(execFileSync('dotnet', ['msbuild', project, '-nologo', '-p:Configuration=Release', `-p:ArtifactsPath=${path.join(made, 'work')}`, '-t:ResolveFrameworkReferences', '-getItem:ResolvedRuntimePack'], { encoding: 'utf8' }))
  fs.rmSync(made, { recursive: true })
  return Items.ResolvedRuntimePack.map(pack => [`.NET, ${pack.NuGetPackageId} ${pack.NuGetPackageVersion}`, ...those(pack.PackageDirectory)])
}

/** Whoever puts a folder on a public page passes on the code of others: their licences go with it. metafile: that of esbuild. packs: what engine() gave. more: [name, text...] for each part that neither knows. */
export function licences(what, metafile, packs, more = []) {
  const all = [['pocketwasm', text(root, 'LICENSE'), text(root, 'THIRD-PARTY-NOTICES.md')], ...more]
  for (const folder of [...new Set(Object.keys(metafile.inputs).map(f => /^(.*node_modules\/(?:@[^/]+\/)?[^/]+)\//.exec(path.resolve(f).split(path.sep).join('/'))?.[1]).filter(Boolean))].sort()) { const { name, version } = JSON.parse(text(folder, 'package.json')); if (!all.some(l => l[0] === name + ' ' + version)) all.push([name + ' ' + version, ...those(folder)]) }
  all.push(...packs)
  const none = all.filter(l => l.length < 2).map(l => l[0])
  if (none.length) throw new Error(`no licence found for ${none.join(', ')}`)
  return `This ${what} holds code of others, and each part keeps its licence.\n\n` + all.map(l => l[0]).join('\n') + '\n' + all.map(([name, ...texts]) => `\n${'='.repeat(80)}\n${name}\n\n${texts.join('\n\n').trim()}\n`).join('')
}

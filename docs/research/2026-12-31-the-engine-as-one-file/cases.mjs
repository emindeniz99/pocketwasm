// cases.mjs FOLDER JZ PLUGIN: writes the questions, NAME.ask each. JZ is the folder of `JZ=1 bench/modules.sh`, PLUGIN the module of ../2026-12-31-the-same-plugin-on-a-server/plugin.wat. Needs `pnpm install --frozen-lockfile` in tools/scripts.
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { plan } from '../../../tools/scripts/compare.mjs'
import { build, bundle } from '../../../tools/scripts/disk.mjs'

const [to, jz, plugin] = process.argv.slice(2), here = path.dirname(fileURLToPath(import.meta.url)), root = path.join(here, '../../..')
fs.mkdirSync(to, { recursive: true })
const write = (name, question, file) => fs.writeFileSync(path.join(to, name + '.ask'), Buffer.concat([Buffer.from(JSON.stringify(question) + '\n'), typeof file === 'string' ? fs.readFileSync(file) : file]))

const small = { do: 'plugin', name: 'plugin', live: true }
write('plugin-add', { ...small, function: 'add', arguments: [2, 3] }, plugin)
write('plugin-breaks', { ...small, function: 'div', arguments: [1, 0] }, plugin)
write('plugin-forever', { ...small, function: 'forever', steps: 1e7 }, plugin)
write('plugin-broken', { ...small, function: 'add' }, Buffer.from('no module'))
for (const one of ['fib', 'loop', 'objects', 'text', 'event']) write('jz-' + one, { do: 'plugin', name: one, function: 'run', steps: 1e9, megabytes: 128 }, path.join(jz, `jz-${one}.wasm`))
for (const one of ['offer', 'gift']) {
  const script = path.join(root, 'samples/scripts', one + '.ts'), got = bundle(script), { wasm } = build(got)
  const p = plan(JSON.parse(fs.readFileSync(path.join(root, 'samples/scripts', one + '.test.json'), 'utf8')), got.functions)
  if (p.wrong.length) throw new Error(p.wrong.join('\n'))
  write('event-' + one, { do: 'tests', plan: p }, Buffer.from(wasm))
}
for (const [engine, file] of [['quickjs', 'shop.js'], ['lua', 'shop.lua']]) for (const [name, args, more] of [['start', [20]], ['work', [10000]], ['breaks', ['gold']], ['forever', [], { steps: 1e7 }], ['deep', [1500]], ...engine === 'quickjs' ? [['fills', []]] : [], ['deep', [1e6], { called: 'deeper' }], ...engine === 'lua' ? [['nested', [150]], ['nested', [1000], { called: 'nested-far' }]] : []]) {
  const { called = name, ...rest } = more ?? {}
  write(`${engine}-${called}`, { do: engine, name: file, function: name, arguments: args, live: true, ...rest }, path.join(here, file))
}

// make.mjs FOLDER: compiles FOLDER/event.ts, beside game.d.ts, to made.wasm, own.wasm as JZ made it, and made.json: { messages, functions, modules }. A program of its own, because a script can keep a compiler busy without end, and events.mjs ends it then.
import fs from 'node:fs'
import path from 'node:path'
import { build, bundle } from '../disk.mjs'

const folder = process.argv[2], got = bundle(path.join(folder, 'event.ts'), path.join(folder, 'game.d.ts')), made = got.modules ? build(got) : { messages: [] }, messages = [...got.messages, ...made.messages]
if (made.wasm && !messages.some(m => m.level === 'error')) { fs.writeFileSync(path.join(folder, 'own.wasm'), made.own); fs.writeFileSync(path.join(folder, 'made.wasm'), made.wasm) }
fs.writeFileSync(path.join(folder, 'made.json'), JSON.stringify({ messages, functions: got.functions, modules: got.modules, names: got.names }))

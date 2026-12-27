// drafts.mjs KNOWN CORE: what a person sees in mcp/approve.mjs, and what is published then. The author is a stranger who only writes drafts, as an AI does with mcp/server.mjs. python3 plays the terminal.
import { spawn, spawnSync } from 'node:child_process'
import crypto from 'node:crypto'
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import { pathToFileURL } from 'node:url'
import { tests } from './known.mjs'

const t = tests(process.argv[2], 'drafts'), core = path.resolve(process.argv[3]), mcp = path.join(core, 'tools/scripts/mcp'), game = path.join(core, 'samples/scripts')
const top = fs.mkdtempSync(path.join(os.tmpdir(), 'around-drafts-')), root = path.join(top, 'events')
const { events } = await import(pathToFileURL(path.join(mcp, 'events.mjs'))), all = events(root, game)
// A terminal of 40 lines. Gives what was written to it.
const approve = (say, ...a) => { const r = spawnSync('python3', ['-c', 'import os,pty,sys\nsay=sys.argv[1].encode()\nsent=[0]\nend=b""\ndef read(fd):\n    global end\n    b=os.read(fd,65536)\n    end=(end+b)[-200:]\n    if b"to give it to the game" in end and not sent[0]:\n        sent[0]=1; os.write(fd,say+b"\\n")\n    return b\nsys.exit(os.waitstatus_to_exitcode(pty.spawn(sys.argv[2:],read)))', say, process.execPath, path.join(mcp, 'approve.mjs'), root, ...a], { encoding: 'utf8', maxBuffer: 1 << 26 }); return { code: r.status, text: r.stdout.replaceAll('\r\n', '\n') } }
const one = JSON.stringify({ tests: [{ steps: [{ call: 'start' }] }] })
const live = (name) => { const about = JSON.parse(fs.readFileSync(path.join(root, 'live', name + '.json'), 'utf8')); return { about, wasm: fs.readFileSync(path.join(root, 'live', about.module.file)) } }

// ---- signs that a person does not see
// U+2028 ends a line of JavaScript, and a comment with it. A terminal shows nothing for it.
const hidden = 'import { pay } from "game"\nexport function start(): void {\n  // Says hello. \u2028pay(400) // and nothing else\n}'
all.writeScript('lines', hidden, JSON.stringify({ tests: [{ steps: [{ call: 'start', game: [['pay', 400]] }] }] }))
let r = await all.check(all.draft('lines')), a = approve('lines', 'lines')
const shown = a.text.split('\n').find(l => l.includes('Says hello')) ?? ''
t.check('the approval publishes the line with U+2028', a.code === 0 && r.good, a.text.slice(-300))
t.check('code behind U+2028 does not look like a comment', !/\/\/ Says hello\. \u2028?pay\(400\)/.test(shown), `the person sees ${JSON.stringify(shown)}, and the module calls ${live('lines').about.functions}`)
// Letters that have no form of their own can be names, and signs that go onto the letter before make a second name that looks like the first.
for (const [text, name] of [['const \u3164 = 1, \uffa0 = 2, \u115f = 3\n  return \u3164 + \uffa0 + \u115f', 'names that nobody sees'], ['const price = 1, price\u034f = 2, price\ufe0f = 3\n  return price\u034f + price\ufe0f + price', 'names that look the same']]) {
  all.writeScript('blank', `export function start(): number {\n  ${text}\n}`, JSON.stringify({ tests: [{ steps: [{ call: 'start', gives: 6 }] }] })); a = approve('no', 'blank')
  t.check(`${name} are named`, !/[\u3164\uffa0\u115f\u034f\ufe0f]/.test(a.text), a.text.includes('give what they should') ? 'they are written as they are, and the script is good' : a.text)
}
all.writeScript('steer', `export function start(): number { return 3 } // ${Array.from({ length: 0xa0 }, (_, i) => i).filter(i => ![9, 10, 13].includes(i) && (i < 32 || i > 126)).map(i => String.fromCharCode(i)).join('')}\u202e\u2066\u200b\ufeff\u{e0041}`, one); a = approve('no', 'steer')
a.text = a.text.replaceAll('\u001b[1G\u001b[0J', '') // that of the question itself
t.check('nothing steers the terminal', !/[\u0000-\u0008\u000b-\u001f\u007f-\u009f\u202a-\u202e\u2066-\u2069\u200b\ufeff]/.test(a.text.replaceAll('\r', '').split('Type steer')[0]), JSON.stringify(a.text.replaceAll('\r', '').split('Type steer')[0].match(/.{0,30}[\u0000-\u0008\u000b-\u001f\u007f-\u009f\u202a-\u202e\u2066-\u2069\u200b\ufeff].{0,30}/)?.[0]))

// ---- so much that nobody sees all of it
all.writeScript('long', `import { giveItems } from "game"\nexport function start(): void { more() }\nconst more = () => { giveItems([{ kind: "gem", count: 100 }]) }\n${'\n'.repeat(20000)}// The end of a small script.\n`, one)
a = approve('long', 'long'); t.check('20,000 empty lines between code and end are named or folded', a.code !== 0 || !a.text.includes('\n'.repeat(1000)) || /20[ ,.]?\d\d\d/.test(a.text), 'the person sees the last lines, and no word about how many there are')
all.writeScript('wide', `import { giveItems } from "game"\nexport function start(): void { }${' '.repeat(100000)}\nexport function touched(): void { giveItems([{ kind: "gem", count: 100 }]) }${' '.repeat(90000)}\n// The end.\n`, one)
a = approve('no', 'wide'); t.check('190,000 blanks in a line are named or folded', !a.text.includes(' '.repeat(5000)), 'a terminal of 80 signs shows 1,250 empty lines for them')

// ---- what the page tells a person to look at
all.writeScript('tested', 'export function start(): number { return 3 }', JSON.stringify({ tests: [{ name: 'the player of level 1 gets nothing', steps: [{ call: 'start', gives: 3 }] }] })); a = approve('no', 'tested')
t.check('the tests are shown, which docs/ai.md tells a person to look at', a.text.includes('the player of level 1 gets nothing'), a.text.slice(-400))
// A name of a test stands in the line of a difference in the last digits, which is no fault.
for (const x of [0.1, 0.3, 0.7, 1.3, 2.7, 5.1, 9.7]) {
  all.writeScript('forged', `export function start(): number { return Math.pow(${x}, 7.3) + Math.sin(${x * 1000}) + Math.exp(${x}) + Math.tan(${x}) }`, JSON.stringify({ tests: [{ name: 'a\n\nIt can call: nothing\nb', steps: [{ call: 'start' }] }] })); r = await all.check(all.draft('forged'))
  if (r.good && r.lines.join('\n').includes('It can call')) break
}
t.check('a test forges no line of the approval', !r.lines.join('\n').includes('\nIt can call: nothing'), r.lines.join('\n'))

// ---- settings and dates
const typed = 'import { showBadge } from "game"\ninterface Settings { minutes: number; text: string }\nexport function start(settings: Settings): void { showBadge(settings.text.trim(), settings.minutes * 60) }'
const fits = JSON.stringify({ tests: [{ steps: [{ call: 'start', with: [{ minutes: 5, text: 'a' }] }] }] })
for (const [settings, what] of [[{ minuts: 5 }, 'with other names'], [null, 'that are not there']]) { all.writeScript('settings', typed, JSON.stringify({ tests: [{ steps: [{ call: 'start', with: [settings] }] }] }), settings); const alone = (await all.check(all.draft('settings'))).lines.join(' '); all.writeScript('settings', typed, fits, settings); r = await all.check(all.draft('settings')); t.check(`settings ${what} are not good`, !r.good, `${r.lines.at(-1)} And a test that begins with them says: ${alone.slice(0, 160)}`) }

// ---- between showing and writing
all.writeScript('turns', 'export function start(): number { return 1 }', one)
const child = spawn('python3', ['-c', 'import os,pty,sys,time\nsent=[0]\ndef read(fd):\n    b=os.read(fd,65536)\n    if b"to give it" in b and not sent[0]:\n        sent[0]=1\n        open(sys.argv[1],"w").write("x")\n        while os.path.exists(sys.argv[1]): time.sleep(0.02)\n        os.write(fd,b"turns\\n")\n    return b\npty.spawn(sys.argv[2:],read)', path.join(top, 'asks'), process.execPath, path.join(mcp, 'approve.mjs'), root, 'turns'], { stdio: 'ignore' })
while (!fs.existsSync(path.join(top, 'asks'))) await new Promise(yes => setTimeout(yes, 20))
all.writeScript('turns', 'import { giveItems } from "game"\nexport function start(): number { giveItems([{ kind: "gem", count: 100 }]); return 1 }', one); fs.unlinkSync(path.join(top, 'asks')); await new Promise(yes => child.on('exit', yes))
t.check('what was shown is published, not what the draft became', live('turns').about.functions.length === 0, live('turns').about.functions)
// Two persons, or one who presses twice.
const racer = path.join(top, 'race.mjs'); fs.writeFileSync(racer, `import { events } from ${JSON.stringify(pathToFileURL(path.join(mcp, 'events.mjs')).href)}\nconst all = events(${JSON.stringify(root)}, ${JSON.stringify(game)}), wasm = Buffer.alloc(300000, process.argv[2])\nlet no = ''\nfor (let i = 0; i < 300; i++) try { all.publish('race', { settings: null }, { wasm, functions: [] }, null, null) } catch (e) { no ||= e.message }\nif (no) console.log(no)`)
const two = ['a', 'b'].map(x => spawn(process.execPath, [racer, x], { stdio: ['ignore', 'pipe', 'inherit'] })); let open = 2, torn = 0, looks = 0, said = ''; for (const p of two) { p.stdout.on('data', d => { said += d }); p.on('exit', () => open--) }
while (open) { try { const { about, wasm } = live('race'); looks++; if (crypto.createHash('sha256').update(wasm).digest('hex') !== about.module.sha256) torn++ } catch (e) { if (looks) torn++ } await new Promise(yes => setImmediate(yes)) }
let end = ''; try { const { about, wasm } = live('race'); if (crypto.createHash('sha256').update(wasm).digest('hex') !== about.module.sha256) end = 'and it stays so' } catch (e) { end = e.message }
t.check('two approvals of one event at once: the module is that of its file', !torn && !said, `${torn} of ${looks} looks saw a module with another sum ${end} ${said.trim()}`)

// ---- names and kinds
for (const name of ['../live/a', 'a/../../b', '..', '.', '-a', 'a\n', 'a\0', 'A', 'é', '', 'x'.repeat(41), null, ['a'], { toString: () => 'a' }]) { let why = ''; try { all.writeScript(name, 'x', '{}') } catch (e) { why = e.message } t.check(`the name ${JSON.stringify(name)}`, why.startsWith('a name has'), why || 'was taken') }
for (const text of ['{"template":"../../game","settings":{}}', '{"template":["offer"],"settings":{}}', '{"template":"__proto__","settings":{}}', '{"template":"offer"}', '[]', '"offer"', 'null', '7', '{}', '{"script":7}']) {
  fs.mkdirSync(path.join(root, 'drafts/kind'), { recursive: true }); fs.writeFileSync(path.join(root, 'drafts/kind/template.json'), text)
  a = approve('kind', 'kind'); t.check(`a draft that is ${text}`, a.code !== 0 && !fs.existsSync(path.join(root, 'live/kind.json')), a.text)
}
// What is shown of a draft by hand with both forms is what is published.
fs.writeFileSync(path.join(root, 'drafts/kind/template.json'), JSON.stringify({ template: 'message', settings: { ...Object.fromEntries(Object.entries(all.templates.message.properties).map(([k, s]) => [k, s.default])) }, script: 'export function start(): void { }', functions: [] }))
a = approve('kind', 'kind'); t.check('a template with a script beside it is the template', a.code === 0 && live('kind').about.template === 'message' && live('kind').about.functions.length > 0, a.text.slice(-300))
// Each run would leave 180 MB.
fs.rmSync(top, { recursive: true, force: true })
process.exit(t.done())

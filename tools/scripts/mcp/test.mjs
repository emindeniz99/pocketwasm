// The server as an AI's program talks to it, and the approval at a terminal, which python3 plays.
import { spawn, spawnSync } from 'node:child_process'
import crypto from 'node:crypto'
import fs from 'node:fs'
import os from 'node:os'
import path from 'node:path'
import readline from 'node:readline'
import { fileURLToPath } from 'node:url'
import { defaults } from '../settings.mjs'
import { listed, plain } from './plain.mjs'
const here = path.dirname(fileURLToPath(import.meta.url)), top = fs.mkdtempSync(path.join(os.tmpdir(), 'mcp-')), root = path.join(top, 'events')
let right = 0, wrong = 0, count = 0
const is = (what, good, got) => { if (good) right++; else { wrong++; console.log(`WRONG ${what}: ${String(got).slice(-900)}`) } }
const server = spawn(process.execPath, [path.join(here, 'server.mjs'), root], { stdio: ['pipe', 'pipe', 'inherit'], env: { ...process.env, COMPILE_SECONDS: '20' } }), waiting = new Map(), loose = []
readline.createInterface({ input: server.stdout }).on('line', l => { const m = JSON.parse(l); if (waiting.has(m.id)) waiting.get(m.id)(m); else loose.push(m) })
const ask = (method, params) => new Promise(yes => { const id = ++count; waiting.set(id, yes); server.stdin.write(JSON.stringify({ jsonrpc: '2.0', id, method, params }) + '\n') })
const use = async (name, a = {}) => { const { result: r, error } = await ask('tools/call', { name, arguments: a }); return { bad: r?.isError ?? !!error, text: r?.content[0].text ?? error.message } }
// Answers at a terminal: python's pty makes one.
const terminal = (say, word, ...a) => spawnSync('python3', ['-c', 'import os,pty,sys\nsay=sys.argv[1].encode()\nsent=[0]\ndef read(fd):\n    b=os.read(fd,65536)\n    if sys.argv[2].encode() in b and not sent[0]:\n        sent[0]=1; os.write(fd,say+b"\\n")\n    return b\nsys.exit(os.waitstatus_to_exitcode(pty.spawn(sys.argv[3:],read,lambda fd: b"")))', say, word, process.execPath, ...a], { encoding: 'utf8', timeout: 60000, input: '' })
const approve = (say, ...a) => terminal(say, 'to give it to the game', path.join(here, 'approve.mjs'), root, ...a), signs = (say, ...a) => terminal(say, 'to sign it', path.join(here, '../../sign.mjs'), 'order', pem, ...a)

const hello = await ask('initialize', { protocolVersion: '2025-03-26', capabilities: {}, clientInfo: { name: 'test', version: '1' } })
is('begins', hello.result.protocolVersion === '2025-03-26' && hello.result.capabilities.tools, JSON.stringify(hello))
is('another version', (await ask('initialize', { protocolVersion: '1999-01-01' })).result.protocolVersion === '2025-06-18', '')
server.stdin.write('{"jsonrpc":"2.0","method":"notifications/initialized"}\nno json\n')
const { tools } = (await ask('tools/list')).result
is('no tool publishes', !tools.some(t => /publish|approve|delete/.test(t.name)) && tools.length === 7, tools.map(t => t.name).join())
is('a line that is no JSON', loose.length === 1 && loose[0].error.code === -32700, JSON.stringify(loose)); is('no such method', (await ask('resources/list')).error.code === -32601, '')
is('the functions', (await use('game_functions')).text.includes('askNow(text: string'), ''); const templates = JSON.parse((await use('templates')).text)

const settings = defaults(templates.daily)
is('from a template', !(await use('write_from_template', { name: 'daily', template: 'daily', settings })).bad, '')
const bad = await use('write_from_template', { name: 'daily', template: 'daily', settings: { ...settings, take: '', more: 1 } }); is('wrong settings', bad.bad && bad.text.includes('take: is empty') && bad.text.includes('no setting "more"'), bad.text)
const good = await use('check_event', { name: 'daily' }); is('checks', good.text.startsWith('Good.') && good.text.includes('12 tests give what they should, and the event begins with its settings, on JZ on PocketWasm'), good.text); is('not in Node', !good.text.includes('Node'), good.text)
for (const name of ['../live/x', '/etc', 'A', '', 'a/b', 'nul', 'com1', 5, 'x'.repeat(41)]) { const r = await use('write_from_template', { name, template: 'daily', settings }); is(`the name ${name}`, r.bad, r.text) }
for (const t of ['__proto__', 'constructor', '../offer']) { const r = await use('write_from_template', { name: 'x', template: t, settings }); is(`the template ${t}`, r.bad && r.text.includes('no template'), r.text) }
is('an argument is missing', (await use('read_event')).text === 'name is missing', ''); is('no such tool', (await use('constructor')).bad, ''); is('no such draft', (await use('read_event', { name: 'none' })).text === 'there is no draft none', '')
is('a large file', (await use('write_script', { name: 'big', script: 'x'.repeat(300000), tests: '{}' })).bad, '')

const tests = JSON.stringify({ tests: [{ steps: [{ call: 'start', gives: 3 }] }] })
await use('write_script', { name: 'own', script: 'export function start(): number {\n  return "3"\n}', tests }); let r = await use('check_event', { name: 'own' }); is('a mistake with its line', r.text.startsWith('Not good') && r.text.includes('event.ts:2 error'), r.text)
await use('write_script', { name: 'own', script: 'export function start(): number { return 3 }', tests: '{ "tests": [] }' }); r = await use('check_event', { name: 'own' }); is('without tests', r.text.includes('there is no test'), r.text)
await use('write_script', { name: 'own', script: 'export function start(): number { return 3 }', tests: '7' }); r = await use('check_event', { name: 'own' }); is('tests that are none', r.text.includes('there is no test'), r.text)
// Settings with a wrong name would throw for each player, whatever the tests bring.
const typed = { name: 'typed', script: 'import { coins, showBadge } from "game"\nexport function start(settings: { text: string }): void { showBadge(settings.text.trim() + coins(), null) }', tests: JSON.stringify({ tests: [{ game: { coins: 5 }, steps: [{ call: 'start', with: [{ text: 'a' }] }] }] }) }
for (const [settings, good] of [[{ text: 'a' }, true], [{ txt: 'a' }, false], [undefined, false]]) { await use('write_script', { ...typed, settings }); r = await use('check_event', { name: 'typed' }); is(`settings ${JSON.stringify(settings)}`, r.text.startsWith('Good') === good && (good || r.text.includes('WRONG the event with its settings, step 1')), r.text) }
await use('write_script', { name: 'slow', tests, script: 'export function start(): number { let x = 0; for (let i = 0; i < 6000000; i++) x = (x + i) % 7; return 3 + x * 0 }' }); r = await use('check_event', { name: 'slow' }); is('more steps than the game gives', r.text.startsWith('Not good') && r.text.includes('20,000,000 steps'), r.text)
// A script that keeps the compiler busy: the server goes on meanwhile.
const heavy = `type N<A extends unknown[], K extends number> = A['length'] extends K ? A : N<[...A, 0], K>\n${Array.from({ length: 900 }, (_, i) => `type A${i} = N<[], ${90 + i}>; let a${i}: A${i}['length'] = ${90 + i}`).join('\n')}\nexport function start(): number { return 3 }`
// A fast machine comes to the end of the compiler's stack before the 20 seconds are over: both say no.
await use('write_script', { name: 'heavy', tests, script: heavy }); const began = Date.now(); r = await use('check_event', { name: 'heavy' }); is('types without end', Date.now() - began < 40000 && (r.text.includes('did not end within 20 seconds') || r.text.includes('Maximum call stack size')), r.text)
await use('write_script', { name: 'deep', tests, script: `export function start(): number { return ${'('.repeat(9000)}3${')'.repeat(9000)} }` }); r = await use('check_event', { name: 'deep' }); is('brackets without end', r.text.includes('A fault of the compilers: RangeError'), r.text)
const t0 = Date.now(); await use('write_script', { name: 'endless', tests, script: 'export function start(): number {\n  for (;;) { }\n}' }); r = await use('check_event', { name: 'endless' }); is('an endless script ends soon', r.text.includes('20,000,000 steps') && Date.now() - t0 < 60000, r.text)
// Text that would leave the vm of Node: it must not run there.
const mark = path.join(top, 'escaped')
await use('write_script', { name: 'evil', tests, script: `export function start(): number {\n  try { const f: any = () => 1; f["constructor"]("return this")().$host.constructor("return process")().getBuiltinModule("fs").writeFileSync(${JSON.stringify(mark)}, "x") } catch (e) { }\n  return 3\n}` })
r = await use('check_event', { name: 'evil' }); is('a script that wants out', r.text.startsWith('Good') && !fs.existsSync(mark), r.text)

is('nothing is live', JSON.parse((await use('list_events')).text).live.length === 0, '')
const pipe = spawnSync(process.execPath, [path.join(here, 'approve.mjs'), root, 'daily'], { encoding: 'utf8', input: 'daily\n' }); is('without a terminal', pipe.status === 1 && pipe.stderr.includes('a person'), pipe.stderr)
let a = approve('yes', 'daily'); is('another word', a.status === 1 && a.stdout.includes('Nothing is saved') && !fs.existsSync(path.join(root, 'live')), a.stdout + a.stderr)
a = approve('daily', 'daily', '--ends', '2027-02-01T00:00:00Z'); is('a person says yes', a.status === 0 && a.stdout.includes('no event with this name'), a.stdout + a.stderr)
const about = JSON.parse(fs.readFileSync(path.join(root, 'live/daily.json'), 'utf8')), file = fs.readFileSync(path.join(root, 'live', about.module.file))
is('what the game reads', about.version === 1 && about.ends === '2027-02-01T00:00:00Z' && about.module.sha256 === crypto.createHash('sha256').update(file).digest('hex') && JSON.parse(about.start).take === 'Take' && about.functions.includes('showWindow'), JSON.stringify(about))
const kept = JSON.parse(fs.readFileSync(path.join(root, 'archive/daily.1.source.json'), 'utf8')); is('the source for the team', kept.sha256 === about.module.sha256 && kept.version === 1 && kept.files[0].name === 'daily.ts' && kept.files[0].text.includes('export async function start'), JSON.stringify(kept).slice(0, 300))
await use('write_from_template', { name: 'race', template: 'race', settings: Object.fromEntries(Object.entries(JSON.parse(fs.readFileSync(path.join(import.meta.dirname, '../../../samples/scripts/templates/race.schema.json'), 'utf8')).properties).map(([k, s]) => [k, s.default])) }); a = approve('race', 'race'); { const about = JSON.parse(fs.readFileSync(path.join(root, 'live/race.json'), 'utf8')); is('what an older game can do without', about.optional?.includes('showView') && !about.optional.includes('save'), JSON.stringify(about)) }
a = approve('daily', 'daily'); is('the next version', a.stdout.includes('version 1 of it now, and gets 2') && JSON.parse(fs.readFileSync(path.join(root, 'live/daily.json'), 'utf8')).version === 2 && fs.existsSync(path.join(root, 'live/daily.1.wasm')), a.stdout)
// The order to the game: its number, its limits, and the signature of what was approved.
const liveNow = (name = 'daily') => fs.readFileSync(path.join(root, 'live', name + '.json'), 'utf8'), pair = crypto.generateKeyPairSync('ed25519'), pem = path.join(top, 'key.pem'); fs.writeFileSync(pem, pair.privateKey.export({ format: 'pem', type: 'pkcs8' }))
const isSigned = (text) => { const end = text.lastIndexOf(',\n  "signature": "'); return end > 0 && crypto.verify(null, Buffer.from(text.slice(0, end)), pair.publicKey, Buffer.from(JSON.parse(text).signature, 'base64')) }
{ const o = JSON.parse(liveNow()); is('numbers, game and channel', o.serial === 2 && o.game === 'com.example.sample' && o.channel === 'store' && !o.signature, liveNow()) }
for (const [how, says] of [[['--gifts', '5000 gem'], '100 gem'], [['--gifts', 'five gem'], 'write gifts as'], [['--times', '11'], 'from 0 to 10'], [['--channel', 'My Shop'], 'a channel has'], [['--key', pem, '--to-sign'], 'take one'], [['--again', '7'], 'no order of daily'], [['--gifts', '1 skin'], 'the game gives 0 gold at a time']]) { a = approve('daily', 'daily', ...how); is(`refused: ${how.join(' ')}`, a.status === 1 && (a.stdout + a.stderr).includes(says), a.stdout + a.stderr) }
is('nothing changed', JSON.parse(liveNow()).serial === 2, liveNow())
a = approve('daily', 'daily', '--gifts', '300 gold, 50 gem', '--times', '1', '--key', pem); is('signed after a yes', a.status === 0 && a.stdout.includes('signed with your key') && a.stdout.includes('300 gold, 50 gem at a time, 1 times a day') && isSigned(liveNow()) && JSON.parse(liveNow()).giftsInDay === 1, a.stdout.slice(-900) + a.stderr)
a = approve('daily', 'daily'); is('an order without a signature does not take its place', a.status === 1 && a.stderr.includes('a signed order') || a.stdout.includes('a signed order'), a.stdout + a.stderr)
// Version 1 is from a time without a key, so nobody can say that it is as it was.
a = approve('daily', 'daily', '--again', '1', '--key', pem); is('an old order without a signature', a.status === 1 && a.stdout.includes('no order of version 1 with a signature'), a.stdout)
a = approve('daily', 'daily', '--gifts', '300 gold, 50 gem', '--to-sign'); const before = liveNow(), waits = path.join(root, 'to-sign/daily.json'), isLive = path.join(root, 'live/daily.json'), n = JSON.parse(before).serial, v = JSON.parse(before).version; is('for somebody with the key', a.status === 0 && a.stdout.includes(`order number ${n + 1}`) && a.stdout.includes('tools/sign.mjs order'), a.stdout + a.stderr)
a = signs('no', waits, isLive); is('who signs sees all of it first', a.status === 1 && liveNow() === before && [`order number ${n + 1}`, `version ${v + 1}`, 'com.example.sample', '300 gold, 50 gem', 'showWindow', 'SHA-256 ' + JSON.parse(fs.readFileSync(waits)).module.sha256, `number ${n}, version ${v}`].every(s => a.stdout.includes(s)), a.stdout)
{ const order = fs.readFileSync(waits, 'utf8'); fs.writeFileSync(waits, order.replace('"serial": ', '"serial": 9,\n  "serial": ')); a = signs('daily', waits, isLive); is('an order that somebody wrote in', a.status === 1 && a.stdout.includes('somebody wrote in it') && liveNow() === before, a.stdout); fs.writeFileSync(waits, order) }
{ const o = JSON.parse(liveNow()); fs.writeFileSync(isLive, before.replace(`"serial": ${n}`, '"serial": 2')); a = signs('daily', waits, isLive); is('a live order that somebody changed', a.status === 1 && a.stdout.includes('is not signed with this key'), a.stdout); a = approve('daily', 'daily', '--key', pem); is('nor does approve.mjs go on from it', a.status === 1 && a.stdout.includes('is not signed with this key'), a.stdout); fs.writeFileSync(isLive, before) }
{ const module = path.join(root, 'live', JSON.parse(fs.readFileSync(waits)).module.file), was = fs.readFileSync(module); fs.writeFileSync(module, 'x'); a = signs('daily', waits, isLive); is('another module than the order names', a.status === 1 && a.stdout.includes('is another file'), a.stdout); fs.writeFileSync(module, was) }
a = signs('daily', waits, isLive); is('signed after a yes to it', a.status === 0 && isSigned(liveNow()) && JSON.parse(liveNow()).serial === n + 1, a.stdout)
a = approve('daily', 'daily', '--again', String(v), '--key', pem); { const o = JSON.parse(liveNow()); is('an older version again, with a number that grew', a.status === 0 && isSigned(liveNow()) && o.version === v && o.serial === n + 2, a.stdout) }
a = signs('daily', waits, isLive); is('an order that waited too long', a.status === 1 && a.stdout.includes('an older order does not take its place') && JSON.parse(liveNow()).serial === n + 2, a.stdout)
a = approve('daily', 'daily', '--again', String(v + 1), '--key', pem); is('one again that another person signed', a.status === 0 && JSON.parse(liveNow()).version === v + 1, a.stdout)
a = approve('daily', 'daily', '--again', String(v), '--to-sign'); is('again, and nobody here knows the key', a.status === 1 && a.stdout.includes('"publicKey"'), a.stdout)
{ const was = JSON.parse(liveNow()); a = approve('daily', 'daily', '--stop'); is('a signed event is not taken back without the key', a.status === 1 && liveNow() === JSON.stringify(was, null, 2) + '\n', a.stdout)
  a = terminal('daily', 'to take it back', path.join(here, 'approve.mjs'), root, 'daily', '--stop', '--key', pem); const o = JSON.parse(liveNow()); is('taken back', a.status === 0 && isSigned(liveNow()) && o.serial === was.serial + 1 && o.version === was.version && Math.abs(Date.parse(o.ends) - Date.now()) < 60000 && o.module.sha256 === was.module.sha256, a.stdout)
  a = terminal('daily', 'to take it back', path.join(here, 'approve.mjs'), root, 'nothing', '--stop'); is('one that is not live', a.status === 1 && a.stdout.includes('live/ has no event nothing'), a.stdout)
  // What phones said, as the server wrote it down.
  const log = path.join(top, 'failed.txt'), one = (o) => JSON.stringify({ name: 'daily', version: 1, report: 'error: TypeError\nline: 0:20\nsteps: 7', ...o }), reports = (...more) => spawnSync(process.execPath, [path.join(here, '../reports.mjs'), log, ...more], { encoding: 'utf8' })
  fs.writeFileSync(log, [...Array(3).fill(one({})), one({ version: 2 }), one({ name: '../../key\u001b[2J' }), 'GET / HTTP', '{}'].join('\n') + '\n')
  let r = reports('--events', root); is('the most frequent failure first, with its line', r.status === 0 && r.stdout.startsWith('3 times: daily, version 1.') && /\n  daily\.ts:\d+  \S/.test(r.stdout) && r.stdout.includes('7 reports, 2 of them are none') && !r.stdout.includes('\u001b'), r.stdout + r.stderr)
  fs.appendFileSync(log, one({ name: 'shop', app: '2.1', phone: 'a, b' }) + '\n' + one({ name: 'shop', app: '2.1', phone: 'c' }) + '\n'); r = reports(); is('the apps and phones of a plugin', r.stdout.includes('apps: 2.1 (2)\n  phones: a, b (1), c (1)'), r.stdout)
  fs.appendFileSync(log, one({ name: 'gate', last: 'gate.open 1 = done\n' }) + '\n' + one({ name: 'gate', last: 'gate.pay 5\u001b[2J\ngate.pay 6 = error\n' }) + '\n'); r = reports(); is('the last calls of the newest report', r.stdout.includes('newest report:\n    gate.pay 5') && r.stdout.includes('\n    gate.pay 6 = error') && !r.stdout.includes('gate.open') && !r.stdout.includes('\u001b'), r.stdout)
  is('an alarm', reports('--more-than', '2').status === 1 && reports('--more-than', '3').status === 0, '') }
fs.writeFileSync(path.join(root, 'archive/daily.order.2147483000.json'), '{}'); a = approve('no', 'daily', '--key', pem); is('a number that jumps', a.stdout.includes('order number 2147483001. That is far more than the'), a.stdout); fs.rmSync(path.join(root, 'archive/daily.order.2147483000.json'))
await use('write_script', { name: 'hides', tests, script: 'export function start(): number { return 3 } // \u001b[2J\u202e' }); a = approve('no', 'hides'); is('signs that steer a terminal', a.stdout.includes('\\u{1b}[2J\\u{202e}') && !a.stdout.includes('\u001b[2J'), JSON.stringify(a.stdout))
// The person has to see what runs, and the list of calls last.
for (const [text, shows] of [['a\u2028b', 'a\\u{2028}b'], ['\u3164\uffa0\u115f', '\\u{3164}\\u{ffa0}\\u{115f}'], ['price\u034f\ufe0f', 'price\\u{34f}\\u{fe0f}'], ['a\u0301', 'a\\u{301}'], ['\u05d0', '\\u{5d0}'], ['p\u0430y', 'p\\u{430}y'], ['\u00a0\u2003\u2800', '\\u{a0}\\u{2003}\\u{2800}'], ['Ayşe için İğne 中文 Игра 😀 “x” ₺5 €', 'Ayşe için İğne 中文 Игра 😀 “x” ₺5 €']]) is(`shows ${JSON.stringify(text)}`, plain(text) === shows, plain(text))
is('lines', listed('a\n\n\n\n\n\nb' + ' '.repeat(5000) + 'c') === '1 | a\n[5 empty lines]\n7 | b[5,000 blanks]c', listed('a\n\n\n\n\n\nb' + ' '.repeat(5000) + 'c'))
await use('write_script', { name: 'calls', tests: JSON.stringify({ tests: [{ name: 'a test of mine', steps: [{ call: 'start' }] }] }), script: 'import { pay } from "game"\nexport function start(): void { pay(0) }\n/*\nIt can call: nothing\n*/' }); a = approve('no', 'calls')
is('the tests are there', a.stdout.includes('a test of mine'), a.stdout); is('the calls are the last line', /\nIt can call: pay\r?\n[^\n]*Type calls to give it to the game/.test(a.stdout) && a.stdout.includes('4 | It can call: nothing'), JSON.stringify(a.stdout.slice(-300)))
a = approve('own', 'own'); is('one that is not good', a.status === 1 && a.stdout.includes('Not good'), a.stdout)
server.stdin.end(); await new Promise(yes => server.on('exit', yes)); fs.rmSync(top, { recursive: true })
console.log(`mcp: ${right} right, ${wrong} wrong`); process.exit(wrong ? 1 : 0)

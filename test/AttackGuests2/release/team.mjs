// team.mjs CORE OUT: two people publish at the same time, in one folder and in two copies of it. Prints as the other parts do. KNOWN: known.txt.
import { fork, spawn } from 'node:child_process'
import crypto from 'node:crypto'
import fs from 'node:fs'
import http from 'node:http'
import path from 'node:path'
import { pathToFileURL } from 'node:url'
const [, , core, out, one] = process.argv, load = (p) => import(pathToFileURL(path.join(core, p)))
const { events } = await load('tools/scripts/mcp/events.mjs'), { gather, behind } = await load('tools/scripts/gather.mjs')
const game = path.join(core, 'samples/scripts'), made = (n) => ({ wasm: Buffer.from('module of ' + n), functions: ['giveReward'], optional: [] })
const publish = (root, name, what) => events(root, game).publish(name, { script: what }, made(what), null, null, {})
const names = (file) => JSON.parse(fs.readFileSync(file, 'utf8')).list.map(o => o.name)
// One of four who write their order and then the list of all, as the tools do it, at the same moment.
if (one === 'gathers') process.on('message', ({ folder, at }) => { while (Date.now() < at) { } const f = path.join(folder, `new${process.argv[5]}`); fs.writeFileSync(f + '.part', JSON.stringify({ name: path.basename(f), ends: null })); fs.renameSync(f + '.part', f + '.json'); gather(folder); process.send('') })
else {
// One of many people who publish an event of their own at the same moment.
if (one) { while (Date.now() < +process.argv[6]) { } publish(out, one, one); process.exit(0) }

let count = 0, wrong = 0
const check = (name, good, what = '') => { count++; if (good) return; wrong++; console.log(`WRONG ${name}: ${what}`) }

{ // In one folder.
  let lost = 0
  const rounds = 2, people = 4
  for (let round = 0; round < rounds; round++) {
    const root = path.join(out, 'same' + round), at = Date.now() + 700
    await Promise.all(Array.from({ length: people }, (_, i) => new Promise(done => spawn(process.execPath, [process.argv[1], core, root, 'event-' + i, '-', at], { stdio: 'inherit' }).on('exit', done))))
    lost += people - names(path.join(root, 'live/all.json')).length
  }
  check('four people publish four events in one folder at once', lost === 0, `${lost} of ${rounds * people} are not in all.json, and nobody is told`)
}
{ // The same moment, 60 times.
  const all = [1, 2, 3, 4].map(i => fork(process.argv[1], [core, out, 'gathers', i]))
  await new Promise(done => setTimeout(done, 800))
  let lost = 0
  for (let round = 0; round < 60; round++) {
    const folder = path.join(out, 'moment' + round); fs.mkdirSync(folder)
    for (let k = 0; k < 40; k++) fs.writeFileSync(path.join(folder, `old${k}.json`), JSON.stringify({ name: `old${k}`, ends: null, start: 'x'.repeat(5000) }))
    const done = all.map(p => new Promise(end => p.once('message', end))), at = Date.now() + 15
    for (const p of all) p.send({ folder, at })
    await Promise.all(done); lost += names(path.join(folder, 'all.json')).length !== 44
  }
  all.forEach(p => p.kill())
  check('all.json has everybody who published in the same moment', lost === 0, `${lost} of 60 times one is not in it`)
}
{ // One event, two people, one folder.
  const root = path.join(out, 'one'), first = publish(root, 'weekend', 'ada'), second = publish(root, 'weekend', 'bob')
  check('one event of two people in one folder', first.version === 1 && second.version === 2 && first.serial < second.serial && fs.readFileSync(path.join(root, 'live/weekend.1.wasm'), 'utf8') === 'module of ada')
}
{ // Each has a copy, as with git, and uploads live/ over what the server has.
  const ada = path.join(out, 'ada'), bob = path.join(out, 'bob'), server = path.join(out, 'server'), upload = (from) => fs.cpSync(path.join(from, 'live'), server, { recursive: true })
  publish(ada, 'hello', 'hello'); fs.cpSync(ada, bob, { recursive: true }); upload(ada)
  publish(ada, 'weekend', 'ada'); publish(bob, 'race', 'bob')
  upload(ada)
  // What bob can ask before he uploads.
  const web = http.createServer((q, a) => fs.existsSync(server + q.url) ? a.end(fs.readFileSync(server + q.url)) : a.writeHead(404).end()).listen(0, '127.0.0.1')
  await new Promise(done => web.on('listening', done))
  const url = `http://127.0.0.1:${web.address().port}/all.json`, says = async (folder) => behind ? (await behind(path.join(folder, 'live'), url)).join('; ') : ''
  check('a copy that is behind says so before the upload', (await says(bob)).includes('weekend'), 'nothing says it')
  check('the copy that is up to date says nothing', await says(ada) === '', await says(ada))
  upload(bob)
  console.log('  after both uploads the server has: ' + names(path.join(server, 'all.json')).join(', ') + '. Without that question ada\'s event is gone')
  // The same event in two copies: two files with one name, and two orders with one number.
  publish(ada, 'race', 'ada'); fs.cpSync(path.join(bob, 'live/race.json'), path.join(server, 'race.json'))
  check('two orders with one number say so too', (await says(ada)).includes('race'), 'nothing says it')
  const sum = JSON.parse(fs.readFileSync(path.join(bob, 'live/race.json'))).module.sha256
  fs.cpSync(path.join(ada, 'live/race.1.wasm'), path.join(server, 'race.1.wasm'))
  console.log(`  race.1.wasm of ada under the order of bob: ${crypto.createHash('sha256').update(fs.readFileSync(path.join(server, 'race.1.wasm'))).digest('hex') === sum ? 'fits' : 'no phone takes it, and a CDN may keep it for a year'}`)
  fs.writeFileSync(path.join(server, 'all.json'), '{"stop":true}')
  check('a server that says stop', (await says(ada)).includes('stop'), await says(ada))
  web.close()
}
console.log(`${count} tests, ${wrong} wrong, 0 known faults`)
}

// What a public address needs, tried on the Worker of samples/server/worker.
import { hidden } from './hidden.mjs'

// Asks until the Worker says no: '' when that comes after as many as it allows. wrangler counts by the minutes of the clock, and when one of them ends in between it allows up to twice as many.
export async function until(most, ask) {
  for (let i = 0; i <= 2 * most; i++) { const { status } = await ask(); if (status !== 200) return status === 429 && i >= most ? '' : `${status} after ${i}` }
  return `no end after ${2 * most + 1}`
}

export default async function ({ is, post, ask, all, home, most }) {
  const js = (script, more) => ({ language: 'js', script, clock: 1, seed: 1, ...more }), say = async (r) => `${r.status} ${await r.text()}`

  // A sentence for each mistake of who asks.
  for (const [what, status, words, body, more] of [
    ['no JSON', 400, 'no JSON object', '{'], ['a list', 400, 'no JSON object', '[]'], ['nothing', 400, 'no JSON object', ''],
    ['another language', 400, '"js" or "lua"', { language: 'python', script: '' }], ['a language of all objects', 400, '"js" or "lua"', { language: 'constructor', script: '' }], ['no script', 400, 'text of a script', { language: 'js' }],
    ['steps below 1', 400, 'steps is a number', js('1', { steps: -5 })], ['steps as a text', 400, 'steps is a number', js('1', { steps: '5' })], ['megabytes below 1', 400, 'megabytes is a number', js('1', { megabytes: 0 })],
    ['a clock that is none', 400, 'clock is a time', js('1', { clock: 'now' })], ['a clock behind the end', 400, 'clock is a time', js('1', { clock: 1e300 })], ['half a seed', 400, 'seed is a whole number', js('1', { seed: 0.5 })],
    ['a name without an end', 400, 'at most 100', js('1', { name: 'x'.repeat(101) })], ['arguments that are no list', 400, 'arguments is a list', js('1', { function: 'f', arguments: {} })], ['a function that is no name', 400, 'function is the name', js('1', { function: 5 })],
    ['arguments that are too deep', 400, 'more than 60 deep', js('function f() {}', { function: 'f', arguments: JSON.parse('['.repeat(200) + ']'.repeat(200)) })],
    ['an event that is no base64', 400, 'base64', { event: '%%', tests: { tests: [] } }], ['an event without tests', 400, 'tests is what', { event: '' }], ['tests that are none', 400, 'does not understand', { event: all.find(c => c.event).event, tests: { tests: 5 } }], ['a test that is none', 400, 'does not understand', { event: all.find(c => c.event).event, tests: { tests: [null] } }],
    ['another place', 404, 'nothing here', {}, { to: '/x' }], ['a question without a body', 405, 'send a POST', undefined, { method: 'GET', body: undefined }], ['a request that is too large', 413, 'at most', js('x'.repeat(4e5))],
  ]) { const r = await post(body, more), got = await r.text(); is(`${what}: ${status}`, r.status === status && JSON.parse(got).wrong.includes(words), `${r.status} ${got}`) }
  { // Nobody says how long it is.
    let sent = 0
    const r = await post(new ReadableStream({ async pull(c) { if (sent > 5e6) return c.close(); sent += 65536; c.enqueue(new Uint8Array(65536).fill(32)); await new Promise(r => setTimeout(r, 1)) } }), { duplex: 'half' }).catch(e => e)
    is('a request without an end is not read to its end', !(r instanceof Response) || r.status === 413, r.status ?? r)
  }

  // Only our page may ask from a browser.
  const from = (origin, more) => post(js('1'), { headers: { origin }, ...more })
  { const r = await from(home); is('our page may read the answer', r.status === 200 && r.headers.get('access-control-allow-origin') === home && r.headers.get('vary') === 'origin', await say(r)) }
  for (const origin of ['https://evil.example', home + '.evil.example', 'null']) { const r = await from(origin); is(`${origin} gets nothing`, r.status === 403 && !r.headers.get('access-control-allow-origin'), await say(r)) }
  { const r = await from(home, { method: 'OPTIONS', body: undefined }); is('a browser may ask before', r.status === 204 && r.headers.get('access-control-allow-headers') === 'content-type', await say(r)) }
  { const r = await from('https://evil.example', { method: 'OPTIONS', body: undefined }); is('and another page may not', r.status === 403 && !r.headers.get('access-control-allow-headers'), await say(r)) }

  // More than the Worker allows is what it allows, and the answer says so.
  { const r = JSON.parse(await ask(js('for (;;);', { steps: 1e15, megabytes: 1e6 }))); is('nobody gets more steps or memory than there are', r.limit === most.steps && r.megabytes === most.megabytes && r.steps === most.steps && r.error.includes('out of fuel'), JSON.stringify(r)) }
  { const r = JSON.parse(await ask({ language: 'js', script: '[Date.now(), Math.random()]' })), again = JSON.parse(await ask({ language: 'js', script: '[Date.now(), Math.random()]', clock: r.clock, seed: r.seed })); is('the answer has the clock and the seed, and with them the same comes again', Math.abs(r.clock - Date.now()) < 60000 && r.result[0] === r.clock && JSON.stringify(r.result) === JSON.stringify(again.result), JSON.stringify([r, again])) }
  { const seeds = new Set(); for (let i = 0; i < 5; i++) seeds.add(JSON.parse(await ask({ language: 'lua', script: 'return math.random()' })).result); is('without a seed, others each time', seeds.size === 5, [...seeds]) }

  // Tests of a stranger, all of them together.
  const event = all.find(c => c.name === 'event with luck and the time'), tests = (many, more) => ({ event: event.event, tests: { ...event.tests, tests: Array(many).fill(event.tests.tests[0]), ...more } })
  for (const [what, question] of [
    ['a thousand tests', tests(1000)], ['a wait of a million years', tests(1, { tests: [{ name: 'x', game: { coins: [7] }, steps: [{ wait: 3e16 }] }] })],
    ['a hundred tests that never end', tests(1, { tests: Array(100).fill({ name: 'x', game: { coins: [7] }, steps: [{ call: 'visit', with: ['forever'] }] }) })],
  ]) { const t = performance.now(), got = await ask(question), ms = performance.now() - t; is(`${what} have an end`, got.includes('all tests together take too many steps') && ms < 3000, `${ms.toFixed(0)} ms ${got.slice(-200)}`) }
  for (const { name, event, tests, end } of hidden) {
    const t = performance.now(), got = await ask({ event, tests }), ms = performance.now() - t
    is(`work that no step of the script does has an end: ${name}`, ms < 3000 && !got.startsWith('{"wrong"') && (!end || end.test(got)), `${ms.toFixed(0)} ms ${got.slice(-200)}`)
  }
  { const got = await ask(tests(1, { tests: Array(3).fill({ name: 'x', game: { coins: [7] }, steps: [{ call: 'visit', with: ['prints'] }] }) })); is('tests that write without an end', got.length < 1e5 && got.includes('all tests together write too much'), got.length + got.slice(-200)) }

  { const r = JSON.parse(await ask({ language: 'lua', script: 'return ("x"):rep(1100000)' })); is('a value of more than 1 MB is an error that says so, or that the steps ended before it', r.error === 'script: the script was stopped: ' + (most.steps >= 1e7 ? 'the answer takes more than 1048576 bytes' : 'out of fuel: more steps than Limits.Fuel. An endless loop?'), JSON.stringify(r).slice(0, 300)) }

  // More work than the steps of the script say.
  const many = (one) => Array(Math.floor(280000 / (JSON.stringify(one).length + 1))).fill(one), deep = JSON.parse('['.repeat(50) + ']'.repeat(50))
  { const r = JSON.parse(await ask({ language: 'lua', script: 'function f() end', function: 'f', arguments: many(deep), steps: 5e6 })); is('long arguments cost steps before they are read', r.error?.includes('reading such long arguments') , JSON.stringify(r).slice(0, 300)) }
  { const r = JSON.parse(await ask({ language: 'lua', script: 'function f(a) return #a end', function: 'f', arguments: [many(7).slice(0, 2000)], steps: 5e6 })); is('and a list of 2,000 numbers goes', most.steps < 5e6 || r.result === 2000, JSON.stringify(r).slice(0, 300)) }
  { const r = JSON.parse(await ask({ language: 'lua', script: 'local s = ("\\n"):rep(1000) for i = 1, 100 do print(s) end' })); is('lines that are dropped are counted', r.prints.length === 65536 && r.dropped === 100000 - 65536, `${r.prints.length} ${r.dropped}`) }

  // Nothing stays from one call to the next.
  const secret = 'a word that nobody else may see'
  await ask(js(`globalThis.word = ${JSON.stringify(secret)}; Array.prototype.word = word; Object.prototype.word = word; game.buy(word, 100); globalThis.f = () => word; Math.random = () => 7; for (let i = 0; i < 200; i++) globalThis["w" + i] = word + i; 1`))
  await ask({ language: 'lua', script: `word = "${secret}"; string.word = word; game.buy(word, 100); math.random = function() return 7 end; getmetatable("").__index = function() return word end` })
  { const got = await ask(js('[typeof word, typeof f, typeof [].word, typeof {}.word, game.gold, game.bag().length, Math.random() < 1, Object.keys(globalThis).filter(k => k.startsWith("w")).length]')); is('no name of the call before, JavaScript', got.includes('"result":["undefined","undefined","undefined","undefined",120,0,true,0]'), got) }
  { const got = await ask({ language: 'lua', script: 'return { tostring(word), tostring(string.word), tostring(("x").word), game.gold, #game.bag(), math.random() < 1 }' }); is('no name of the call before, Lua', got.includes('"result":["nil","nil","nil",120,0,true]'), got) }
  if (most.steps >= 1e7) { // All the memory that a script can have, as it finds it.
    const got = await ask(js('const all = []; let seen = 0; for (let i = 0; i < 24; i++) all.push(new Uint32Array(1 << 18)); for (const a of all) for (let i = 0; i < a.length; i += 4096) if (a[i]) seen++; [all.length, seen]'))
    is('the memory of the call before is gone', got.includes('"result":[24,0]'), got)
  }

  // The engine lives on behind everything, and in the same memory.
  const hungry = all.filter(c => /memory|Worker gives|long|loop/.test(c.name))
  for (let i = 0; i < 3; i++) for (const c of hungry) { const got = await ask(c); if (got !== c.net) is(`${c.name}, once more`, false, got) }
  is('hungry scripts after each other give the same each time', true)
  { const many = await Promise.all(Array.from({ length: 30 }, (_, i) => ask(js(`console.log(${i}); ${i} * 2`)))); is('thirty at the same time', many.every((got, i) => got.includes(`{"prints":["${i}"],"text":"${i * 2}"`)), many.join('\n')) }

  // One visitor who does not stop. Another one in each run, for wrangler remembers them. With IPv6 he asks from another of his addresses each time.
  const some = () => (1 + Math.floor(Math.random() * 65534)).toString(16), old = `192.0.2.${Math.random()}`, net = `2001:db8:${some()}:${some().slice(0, 3)}`
  for (const [what, from, next] of [['one visitor', () => old, old + 1], ['one visitor with a net of addresses', () => `${net}:${some()}:${some()}:${some()}:${some()}`, `${net}1::1`]]) {
    const got = await until(120, () => post(js('1'), { headers: { 'cf-connecting-ip': from() } })); is(`${what} has 120 requests in a minute`, !got, got)
    const r = await post(js('1'), { headers: { 'cf-connecting-ip': next } }); is(`${what}: the next one is served`, r.status === 200, await say(r))
  }

  // What a player says that he did.
  for (const [what, body, want] of [
    ['the truth', { level: 12, kills: 30, seconds: 80, gold: 540 }, { right: true, gold: 540 }], ['a lie', { level: 12, kills: 30, seconds: 80, gold: 5400 }, { right: false, gold: 540 }],
    ['a round that cannot be', { level: 12, kills: 3000, seconds: 80, gold: 54000 }, { right: false, why: 'script: rules.lua:5: so many are not in this level' }], ['words in place of numbers', { level: 'x', gold: 5 }, { right: false, why: 'script: rules.lua:3: three numbers' }],
    ['no gold', { level: 12, kills: 30, seconds: 80 }, { right: false, gold: 540 }], ['a level that the engine cannot read, and no gold', { level: JSON.parse('['.repeat(200) + ']'.repeat(200)) }, { wrong: 'the arguments or the tests are more than 60 deep in each other' }],
  ]) { const got = await (await post(body, { to: '/claim' })).text(); is(`a claim: ${what}`, got === JSON.stringify(want), got) }
}

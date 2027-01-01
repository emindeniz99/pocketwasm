// An example to copy: a Worker of Cloudflare that runs a script or an event in PocketWasm and says what came out. README.md has the questions and the answers.
import { env as settings } from 'cloudflare:workers'
import module from './engine.wasm'
import { claim } from './claim.mjs'
import { PocketWasm } from './pocketwasm.mjs'
import { visitor } from './visitor.mjs'

// SECRET, 16 signs of 0 to 9 and a to f, comes with the publishing. Without it the engine works, and a stranger can know how its tables of names are ordered and make them slow.
const secret = /^[0-9a-f]{16}$/.test(settings.SECRET) ? [0, 8].map(at => parseInt(settings.SECRET.slice(at, at + 8), 16)) : undefined
const pocket = new PocketWasm(module, secret)
// The start of a Worker has a second of its own, and a request on the free plan 10 ms. So both engines for scripts start here, with a script that uses much of what others will use: the first visitor then waits half as long.
const warm = {
  js: 'class A { f(x) { return [...x].map(y => y * 1.5).sort((a, b) => a - b) } } const m = new Map([[1, "a"]]); for (const [k, v] of m) try { null.x } catch (e) { console.log(`${e.message} ${k}${v}`, JSON.stringify(new A().f([1, 2])), new Date(0).toISOString(), "ab".replace(/b/, "c"), Math.random(), Object.keys({ a: 1 }), game.bag()) } game.gold; null.x',
  lua: 'local t = {} for i, v in ipairs { 2, 1 } do t[i] = v * 1.5 end table.sort(t) for k, v in pairs(t) do print(pcall(error, "x"), k .. v, ("%d %5.2f"):format(3, v), ("ab"):gsub("b", "c"), math.floor(v)) end print(game.gold, #game.bag()) error("x")',
}
for (const language of ['js', 'lua']) for (let i = 0; i < 3; i++) pocket.run({ language, script: warm[language], clock: 0, steps: 1e6, megabytes: 8 })

const mostBytes = 300_000
/** A mistake of who asks: the status and a sentence. */
class Wrong extends Error { constructor(status, message) { super(message); this.status = status } }
const check = (good, message, status = 400) => { if (!good) throw new Wrong(status, message) }

// Without a length in front it is counted while it comes: arrayBuffer() alone would take 100 MB.
async function read(request) {
  const pieces = []; let length = 0
  for await (const piece of request.body ?? []) { check((length += piece.length) <= mostBytes, `a request has at most ${mostBytes} bytes`, 413); pieces.push(piece) }
  const value = await new Response(new Blob(pieces)).json().catch(() => null)
  check(value && typeof value === 'object' && !Array.isArray(value), 'the request is no JSON object')
  return value
}

// What somebody asks for, and never more than the Worker allows. The answer says what it was.
function limit(name, given, most) {
  check(given === undefined || typeof given === 'number' && given >= 1, `${name} is a number, 1 or more`)
  return Math.min(Math.floor(given ?? most), most)
}

function run({ language, script, name, function: called, arguments: values, clock = Date.now(), seed = crypto.getRandomValues(new Int32Array(1))[0], steps, megabytes }, env) {
  check(language === 'js' || language === 'lua', 'language is "js" or "lua"')
  check(typeof script === 'string', 'script is the text of a script')
  check(name === undefined || typeof name === 'string' && name.length <= 100, 'name is a text of at most 100 characters')
  check(called === undefined || typeof called === 'string', 'function is the name of a function in the script')
  check(values === undefined || Array.isArray(values), 'arguments is a list')
  check(typeof clock === 'number' && clock >= 0 && clock < 9.2e12, 'clock is a time in milliseconds since 1970, before the year 2261')
  check(Number.isInteger(seed) && seed === (seed | 0), 'seed is a whole number of 32 bits')
  return pocket.run({ language, script, name, function: called, arguments: values, clock, seed, steps: limit('steps', steps, +env.STEPS), megabytes: limit('megabytes', megabytes, +env.MEGABYTES) })
}

function play({ event, tests, steps, megabytes }, env) {
  let bytes
  try { bytes = Uint8Array.fromBase64(event) } catch { check(false, 'event is a module of build.mjs in base64') }
  check(tests && typeof tests === 'object', 'tests is what plan() of tools/scripts/compare.mjs makes')
  // One call may take a fifth of all, so that a test which never ends leaves something for the others.
  return pocket.play({ event: bytes, tests, steps: limit('steps', steps, +env.STEPS / 5), allSteps: +env.STEPS, megabytes: limit('megabytes', megabytes, +env.MEGABYTES) })
}

const does = { '/': (given, env) => given.event === undefined ? run(given, env) : play(given, env), '/claim': (given) => claim(pocket, given) }

async function answer(request, env) {
  const act = does[new URL(request.url).pathname]
  check(act, 'there is nothing here: send a POST to / or to /claim', 404)
  check(request.method === 'POST', 'send a POST', 405)
  check(!env.VISITORS || (await env.VISITORS.limit({ key: visitor(request.headers.get('cf-connecting-ip') ?? '') })).success, 'too many requests from you: wait a minute', 429)
  check(!env.EVERYBODY || (await env.EVERYBODY.limit({ key: 'all' })).success, 'too many requests from all visitors together: wait a minute', 429)
  const given = await read(request)
  let said
  try { said = act(given, env) } catch (e) {
    if (e instanceof Wrong) throw e
    console.error(e)
    check(false, 'the engine broke at this, and a new one is there for the next request', 500)
  }
  if (said.startsWith('{"wrong":')) check(false, JSON.parse(said).wrong)
  return said
}

export default {
  async fetch(request, env) {
    // A browser says which page asks. Only ours may; a program that is no browser can say what it likes.
    const origin = request.headers.get('origin'), headers = { 'content-type': 'application/json', 'cache-control': 'no-store', 'x-content-type-options': 'nosniff', vary: 'origin' }
    if (origin === env.PAGE) headers['access-control-allow-origin'] = origin
    try {
      check(!origin || origin === env.PAGE, `only the page ${env.PAGE} may ask`, 403)
      if (request.method === 'OPTIONS') return new Response(null, { status: 204, headers: { ...headers, 'access-control-allow-methods': 'POST', 'access-control-allow-headers': 'content-type', 'access-control-max-age': '86400' } })
      return new Response(await answer(request, env), { headers })
    } catch (e) {
      if (!(e instanceof Wrong)) console.error(e)
      return new Response(JSON.stringify({ wrong: e instanceof Wrong ? e.message : 'a fault of this Worker' }), { status: e.status ?? 500, headers })
    }
  },
}

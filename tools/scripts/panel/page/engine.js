// The core in a worker, as .NET WebAssembly, with the game of the preview beside it. { id, do, ... } -> { id, ... }, and { show, value, time } whenever the player would see something new.
import { game as preview, happenings } from 'preview'
// A name that the bundler does not know: the file stands beside this one.
const { dotnet } = await import(new URL('./_framework/dotnet.js', import.meta.url).href)

let game, kinds, asked = {}, answers = [], time = 0
// time: that of the script when it happened. The page hears of it later, when more time has passed already.
const tell = (show, value) => postMessage({ show, value, time })
globalThis.log = (level, line, now, place) => { time = now; tell('log', { level, line, place }) }
globalThis.game = (name, text, now) => {
  time = now
  const f = kinds[name], a = JSON.parse(text).map((v, i) => f.parameters[i]?.is === 'json' && v !== null ? JSON.parse(v) : v)
  // What kind of value an answer has: that of a Promise, of a callback, or of the function for which the script stands still.
  const later = name in game.waits && a.length > f.parameters.length ? f.result : f.result.is === 'promise' ? f.result.of : f.parameters.find(p => p.is === 'callback')?.of
  if (later) asked[a.at(-1)] = later.is
  tell('call', { name, with: a.slice(0, f.parameters.length).filter((_, i) => f.parameters[i].is !== 'callback') })
  try {
    const r = game.functions[name](...a) ?? null
    return JSON.stringify({ gives: f.result.is === 'json' && r !== null ? JSON.stringify(r) : r })
  } catch (e) { return JSON.stringify({ error: String(e?.message ?? e) }) }
}
// Whether the script stands still in this call: some functions decide it anew each time.
globalThis.stands = (name, text) => !!game.waits[name]?.(...JSON.parse(text))
const { getAssemblyExports, getConfig, runMain } = await dotnet.create()
await runMain()
const { Exports } = await getAssemblyExports(getConfig().mainAssemblyName)

const does = {
  play: ({ plan, wasm, fuel, bytes }) => ({ lines: Exports.Play(JSON.stringify(plan), wasm, fuel, bytes) }),
  open({ wasm, functions, player, rules, fuel, bytes, now }) {
    kinds = Object.fromEntries(functions.theirs.map(f => [f.name, f]))
    asked = {}; answers = []
    time = 0
    game = preview(player, tell, (id, value) => { answers.push([id, value?.error === undefined ? value : null, value?.error ?? null]) }, rules)
    for (const what of ['shop', 'badge', 'dialog', 'view', 'things']) tell(what, null)
    tell('player', player)
    const missing = functions.theirs.filter(f => !game.functions[f.name] && !f.isAsked).map(f => f.name)
    if (missing.length) return { error: `the preview has no ${missing.join(', ')}: add it to preview.mjs` }
    return JSON.parse(Exports.Open(wasm, Object.keys(kinds).join(' '), Object.keys(game.waits).map(n => n + ' ').join(''), fuel, bytes, now))
  },
  call: ({ name, with: a, functions }) => { if (name === 'touched') game.touched?.(); return JSON.parse(Exports.Call(name, JSON.stringify(a.map((v, i) => functions.ours.find(f => f.name === name).parameters[i]?.is === 'json' && v !== null ? JSON.stringify(v) : v)))) },
  // As the game: only a script that exports the function hears of it.
  used({ id, text, isThing, functions }) { const a = game.used?.(id, text, isThing); const f = functions.ours.find(f => f.name === 'used'); return a && f ? does.call({ name: 'used', with: a.slice(0, f.parameters.length), functions }) : {} },
  happen: ({ name, value, functions }) => does.call({ name: 'happened', with: [{ name, value, text: '' }].slice(0, functions.ours.find(f => f.name === 'happened')?.parameters.length), functions }),
  happenings: () => ({ names: happenings ?? [] }),
  touch({ button }) { game.touch(button); return {} },
  advance({ milliseconds }) { game.advance?.(milliseconds); return JSON.parse(Exports.Advance(milliseconds)) },
}
addEventListener('message', ({ data }) => {
  let r
  try {
    r = does[data.do](data)
    // As EventHost does: an answer never goes into a script that runs, and a frame ends at some time.
    for (let n = 0; answers.length && !r.error && n < 1000; n++) {
      const [id, value, error] = answers.shift(), next = JSON.parse(Exports.Answer(JSON.stringify(id), JSON.stringify(asked[id] === 'json' && value !== null ? JSON.stringify(value) : value), error))
      r = { ...r, ...next, gives: r.gives }
    }
  } catch (e) { r = { error: 'a fault of the preview: ' + (e?.message ?? e) } }
  postMessage({ id: data.id, ...r })
})
postMessage({ ready: true })

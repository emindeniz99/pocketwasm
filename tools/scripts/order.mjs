// What NAME.json says beside the module: the order to the game. The panel and approve.mjs write it with the same code. Nothing here needs Node.

/** The text of NAME.json. serial: grows with each order for this name. gifts: [{ kind, count }], the most at a time, and giftsInDay: how often; without them the table of the game counts. */
export function order({ name, version, serial, game = '', channel = 'store', begins = null, ends = null, module, functions, optional, gifts, giftsInDay, template, start, startIs }) {
  const { file, bytes, sha256, signed, compiler } = module
  return JSON.stringify({ name, game, channel, serial, version, begins, ends, module: { file, bytes, sha256, signed, compiler }, functions, optional, gifts: gifts?.map(({ kind, count }) => ({ kind, count })), giftsInDay, template, start, startIs }, null, 2) + '\n'
}

/** A number of an order or a version: an int of C#. */
export const isNumber = (n) => Number.isInteger(n) && n > 0 && n < 2 ** 31

/** The number of the next order for a name: one more than the highest of these. The panel and approve.mjs both ask here. */
export function next(...numbers) {
  const n = Math.max(0, ...numbers) + 1
  if (!isNumber(n)) throw new Error('there is no number after ' + (n - 1) + ' that a phone can read: give the event another name')
  return n
}

const moment = (s) => s === null || /^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$/.test(s) && !Number.isNaN(+new Date(s))
const texts = (list) => list === undefined || Array.isArray(list) && list.every(s => typeof s === 'string' && /^[\w.]{1,80}$/.test(s))
// What each field has to be. A phone reads the text with a reader of its own, so what is odd is refused, and not only what is wrong.
const fields = {
  name: (s) => typeof s === 'string' && /^[a-z0-9][a-z0-9-]{0,39}$/.test(s), serial: isNumber, version: isNumber, begins: moment, ends: moment,
  module: (m) => /^[a-z0-9-]+\.\d+\.wasm$/.test(m?.file) && Number.isInteger(m.bytes) && /^[a-f0-9]{64}$/.test(m.sha256) && typeof m.signed === 'boolean' && ['string', 'undefined'].includes(typeof m.compiler),
  functions: texts, optional: texts, gifts: (l) => l === undefined || Array.isArray(l) && l.every(g => /^[\w-]{1,60}$/.test(g?.kind) && isNumber(g.count)), giftsInDay: (n) => n === undefined || Number.isInteger(n) && n >= 0 && n < 10000,
  template: (s) => s === undefined || typeof s === 'string' && /^[\w-]{1,60}$/.test(s), startIs: (s) => [undefined, 'json', 'string', 'number', 'boolean'].includes(s), start: (s) => ['string', 'undefined'].includes(typeof s),
}
const most = 99000

/** What the text of an order says, or an Error. Only a text is good that order() writes for the same values: then there is one way to read it. A signature at its end may be there; nobody has checked it. */
export function checked(text) {
  const refuse = (why) => { throw new Error('this is no order that can be signed: ' + why) }
  let o
  try { o = JSON.parse(text) } catch { refuse('it is no JSON') }
  if (typeof o !== 'object' || o === null || typeof o.module !== 'object' || !o.module) refuse('it names no module')
  if (!o.game || !o.channel) refuse('it says no game or no channel: write "game" into apps.json beside game.d.ts')
  for (const [k, good] of Object.entries(fields)) if (!good(o[k])) refuse(`its ${k} is wrong`)
  if (!isLabel(o.game) || !isLabel(o.channel)) refuse('its game or its channel is wrong')
  if (text.replace(/,\n  "signature": "[A-Za-z0-9+/=]*"\n\}\n$/, '\n}\n') !== order(o)) refuse('somebody wrote in it. Make it again with approve.mjs or the panel')
  if (new TextEncoder().encode(text).length > most) refuse(`it has more than ${most} bytes, and a phone takes no more`)
  return o
}

/** What a person has to see before the order is signed or given: lines, with everything as it stands in the order. */
export const told = (o) => [
  `${o.name}: order number ${o.serial}, version ${o.version}, for the game ${o.game} and the channel ${o.channel}.`,
  `Begins ${o.begins ?? 'at once'}, ends ${o.ends ?? 'when somebody takes it away'}.`,
  `Gives at most: ${o.gifts?.map(g => `${g.count} ${g.kind}`).join(', ') || 'what the table of the game says'}, ${o.giftsInDay === undefined ? 'as often as that table says' : o.giftsInDay + ' times a day'}.`,
  `It can call: ${o.functions?.join(', ') || 'nothing'}.`,
  `The module: ${o.module.file}, ${o.module.bytes} bytes, SHA-256 ${o.module.sha256}.`,
]

/** "5 gem, 100 gold" as a list, or an Error that says what is wrong. rules: the table of the game, which stays the most. */
export function gifts(text, rules) {
  const all = {}
  for (const one of text.split(',').map(s => s.trim()).filter(Boolean)) {
    const [, count, kind] = one.match(/^(\d{1,9}) +([\w-]+)$/) ?? []
    if (!kind || !+count) throw new Error(`write gifts as "5 gem, 100 gold", and not "${one}"`)
    if (!Object.hasOwn(rules.MostOfKind, kind) || +count > rules.MostOfKind[kind]) throw new Error(`the game gives ${Object.entries(rules.MostOfKind).map(([k, n]) => `${n} ${k}`).join(', ')} at a time at most, and not ${one}`)
    if (kind in all) throw new Error(`${kind} stands there twice`)
    all[kind] = +count
  }
  return Object.entries(all).map(([kind, count]) => ({ kind, count }))
}

/** The table of the game with the gifts of an event, as About.Rules in host/EventOrder.cs makes it. */
export const tighter = (rules, list) => list?.length ? { ...rules, MostOfKind: Object.fromEntries(list.map(g => [g.kind, g.count])) } : rules

/** The schema of a template with these gifts in the place of the game's table, for the settings of one event: the template's own tests use others, so they say nothing of it. */
export function within(schema, list) {
  if (!list?.length || typeof schema !== 'object' || schema === null) return schema
  if (Array.isArray(schema)) return schema.map(s => within(s, list))
  return Object.fromEntries(Object.entries(schema).map(([k, v]) => [k, k === 'default' ? v : k === 'limits' ? Object.fromEntries(Object.keys(v).map(kind => [kind, list.find(g => g.kind === kind)?.count ?? 0])) : within(v, list)]))
}

/** How often in a day: a whole number, or undefined for "". */
export function times(text, rules) {
  if (text === undefined || text === '') return undefined
  if (!/^\d{1,4}$/.test(text) || +text > rules.RewardsInDay) throw new Error(`gifts in a day: a number from 0 to ${rules.RewardsInDay}`)
  return +text
}

/** Whether a name of a game or a channel can stand in an order. */
export const isLabel = (s) => typeof s === 'string' && /^[a-z0-9][a-z0-9._-]{0,59}$/.test(s)

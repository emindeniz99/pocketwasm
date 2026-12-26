// What NAME.json says beside the module: the order to the game. The panel and approve.mjs write it with the same code. Nothing here needs Node.

/** The text of NAME.json. serial: grows with each order for this name. gifts: [{ kind, count }], the most at a time, and giftsInDay: how often; without them the table of the game counts. */
export function order({ name, version, serial, game = '', channel = 'store', begins = null, ends = null, module, functions, optional, gifts, giftsInDay, template, start, startIs }) {
  return JSON.stringify({ name, game, channel, serial, version, begins, ends, module, functions, optional, gifts, giftsInDay, template, start, startIs }, null, 2) + '\n'
}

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

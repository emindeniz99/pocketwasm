// The limits of the game for the forms, the preview and the check. There is one table, class EventRules in host/EventHost.cs, and this reads its text. The team of a real game writes this beside its own game.d.ts.
export const from = 'host/EventHost.cs'

/** { MostOfKind: { gem: 100, .. }, Steps: 20000000, .. } */
export function read(text) {
  const body = text.match(/^([ \t]*)[\w ]*class EventRules\s*\{([^]*?)\n\1\}/m)?.[2] // whatever the form of the file: a game has its own
  if (!body) throw new Error(`${from} has no class EventRules`)
  const rules = {}
  for (const [, list] of body.matchAll(/^\s*public int ([^;]*);/gm)) for (const one of list.split(',')) { const m = one.match(/^\s*(\w+) = (\d+)\s*$/); if (!m) throw new Error(`EventRules: write a plain number in ${one.trim()}`); rules[m[1]] = +m[2] }
  for (const [, name, list] of body.matchAll(/public Dictionary<string, int> (\w+)\s*=\s*new Dictionary<string, int>\s*\{([^]*?)\};/g)) rules[name] = Object.fromEntries([...list.matchAll(/\["(.*?)"\]\s*=\s*(\d+)/g)].map(m => [m[1], +m[2]]))
  for (const [, list] of body.matchAll(/^\s*public string (\w+ = "[^;]*);/gm)) for (const m of list.matchAll(/(\w+) = "(.*?)"/g)) rules[m[1]] = m[2]
  for (const [, name, list] of body.matchAll(/public Dictionary<string, string> (\w+)\s*=\s*new Dictionary<string, string>\s*\{([^]*?)\};/g)) rules[name] = Object.fromEntries([...list.matchAll(/\["(.*?)"\]\s*=\s*"(.*?)"/g)].map(m => [m[1], m[2]]))
  if (!rules.Takes || !rules.Holds || !rules.Shows || !rules.Paths) throw new Error('EventRules: Takes, Holds, Shows or Paths cannot be read')
  if (!Object.keys(rules.MostOfKind ?? {}).length || !rules.Steps) throw new Error('EventRules: MostOfKind or Steps cannot be read')
  return rules
}

/** What the game refuses of all that a trace of tests asks for: lines for the author. */
export function over(tests, trace, rules) {
  const open = (v) => { try { return JSON.parse(v) } catch { return v } }
  return tests.tests.flatMap((t, i) => (trace[i] ?? []).flatMap((step, j) => step.filter(e => e[0] === 'game').flatMap(([, name, ...args]) => { const why = refused(name, args.map(open), rules); return why ? [`${t.name ?? 'test ' + (i + 1)}, step ${j}: the game refuses ${name}: ${why}`] : [] })))
}

// The words of EventHost. text: undefined and null are the same for C#.
const only = (s, more) => typeof s === 'string' && s.length <= 60 && new RegExp(`^[a-z0-9${more}]+$`).test(s) && !s.endsWith('\n') ? null : 'a name has small letters, digits, - and _, and 60 at most'
const name = (s) => only(s, '_-'), id = (s) => only(s, '_.-')
const text = (s, rules) => (s ?? '').length > rules.LettersInText ? `a text has ${rules.LettersInText} letters at most` : null
const buttons = (all, rules) => !Array.isArray(all) || all.length < 1 || all.length > rules.Buttons ? `a window has 1 to ${rules.Buttons} buttons` : first(all, one => text(one, rules))
const priced = (n) => (n ?? 0) >= 0 && (n ?? 0) <= 1e9 && Number.isInteger(n ?? 0) ? null : `no price: ${n}`
const first = (all, why) => { for (const one of all) { const r = why(one); if (r) return r } return null }

// One argument, as EventRules.Takes says.
function taken(what, value, rules) {
  const may = what.endsWith('?'), kind = may ? what.slice(0, -1) : what
  if ((value ?? null) === null) return may ? null : kind === 'text' ? 'a text is missing' : only(null)
  if (kind === 'name') return name(value)
  if (kind === 'id') return id(value)
  if (kind === 'text') return text(value, rules)
  const [from, to] = kind.split('-').map(Number)
  return Number.isInteger(value) && value >= from && value <= to ? null : `a whole number from ${from} to ${to}, please`
}

/** Why the game refuses what a script asks for, in the words of EventHost, or null: all that can be seen without the state of the game. args: lists and objects already read. */
export function refused(name_, args, rules) {
  const [a, b] = args, wrong = first((rules.Takes?.[name_] ?? '').split(' ').filter(Boolean).map((what, i) => [what, args[i]]), ([what, v]) => taken(what, v, rules))
  if (wrong) return wrong
  switch (name_) {
    case 'pay': return a >= 0 ? priced(a) : `no price: ${a}`
    case 'showView': case 'changeView': return Array.isArray(a) ? wrongView(a, rules, name_ === 'changeView') : null
    case 'track': return !Array.isArray(b) || b.length > rules.FactsAtOnce ? `${rules.FactsAtOnce} facts at most` : first(b, f => name(f?.name) ?? (f.text ? name(f.text) : null))
    case 'ask': case 'askThen': case 'askNow': return buttons(b, rules)
    case 'showWindow': return text(a.title, rules) ?? text(a.text, rules) ?? buttons(a.buttons, rules) ?? priced(a.price)
    case 'showOffer': return name(a.id) ?? text(a.title, rules) ?? priced(a.price) ?? things(a.items, rules)
    case 'giveDrawn':
      if (!Array.isArray(b) || b.length < 1 || b.length > rules.Choices) return `a draw has 1 to ${rules.Choices} choices`
      return first(b, c => !Number.isInteger(c.shares) || c.shares < 1 || c.shares > 1000000 ? 'a choice has 1 to 1000000 shares' : things(c.items, rules))
    case 'giveReward': return things(b, rules)
    case 'nameOf': return things(a, rules)
    case 'giveItems': return things(a, rules) ?? (rules.ServerClock ? null : 'giveItems needs the clock of the game\'s server, so that nobody gets a day twice. Give it a name with giveReward')
    case 'products': return !Array.isArray(a) || a.length > 20 ? '20 products at most' : first(a, id)
    case 'request': return typeof a === 'string' && a.startsWith(rules.Paths) && a.length <= 200 && !a.includes('..') && !a.includes('//') && /^[a-zA-Z0-9/_.?=&-]*$/.test(a) && !a.endsWith('\n') ? (b ?? '').length > rules.LettersSent ? `an event sends ${rules.LettersSent} letters at most` : null : `an event can ask for ${rules.Paths} only`
    case 'remind': return b === '' ? null : b.length > rules.LettersInReminder ? `a reminder has ${rules.LettersInReminder} letters at most` : args[2] >= 60 && args[2] <= rules.DaysToReminder * 86400 ? null : `a reminder comes after 60 seconds or more, and ${rules.DaysToReminder} days at most`
    case 'vibrate': return a === 'light' || a === 'strong' ? null : `light or strong, and not ${a}`
    case 'put': return a === 'close' ? `another id than ${a}, please: it is taken` : null
    case 'save': return (a ?? '').length > rules.LettersSaved ? `an event keeps ${rules.LettersSaved} letters at most` : null
  }
  return null
}

// What is given, or stands in an offer.
function things(items, rules) {
  if (!Array.isArray(items) || items.length > 10) return 'ten things at most'
  const all = {}
  for (const { kind, count } of items) {
    const sum = count > 0 ? all[kind] = (all[kind] ?? 0) + count : count
    if (!Number.isInteger(count) || count < 1 || !(sum <= (Object.hasOwn(rules.MostOfKind, kind) ? rules.MostOfKind[kind] : 0))) return `an event cannot give ${sum} ${kind}`
  }
  return null
}

/** Whether this game draws such a part. */
export const isKind = (kind, rules) => `${rules.Holds} ${rules.Shows}`.split(' ').includes(kind)

/** What is wrong with a whole view, or null. isChange: parts for a view that this function does not see, so an id that is not among them may be there. */
export function wrongView(parts, rules, isChange = false) {
  const depths = new Map([['', 0]]), homes = new Map(), holds = rules.Holds.split(' ')
  let size = 0
  if (parts.length > rules.ViewParts) return `a view has ${rules.ViewParts} parts at most`
  for (const p of parts) {
    if (p.kind === 'gone' && isChange) continue
    if (!isKind(p.kind, rules)) return `this game has no part of the kind ${p.kind}`
    const home = p.in ?? ''
    if (!depths.has(home) && !isChange) return `no part before this one has the id ${home}`
    if (homes.has(home) && !holds.includes(homes.get(home))) return `nothing can stand in a ${homes.get(home)}`
    const depth = (depths.get(home) ?? 0) + 1
    if (depth > rules.ViewDepth) return `the parts stand more than ${rules.ViewDepth} deep`
    if (!p.id && (p.kind === 'button' || p.kind === 'field')) return `a ${p.kind} needs an id`
    if (p.id && name(p.id)) return name(p.id)
    if (p.id === 'close' || p.id && homes.has(p.id)) return `another id than ${p.id}, please: it is taken`
    if (p.id) { depths.set(p.id, depth); homes.set(p.id, p.kind) }
    const wrong = text(p.text, rules) ?? priced(p.price)
    if (wrong) return wrong
    if (p.price && p.kind !== 'button') return 'only a button has a price'
    if (p.kind === 'field' && (p.text ?? '').length > rules.LettersInField) return `a field has ${rules.LettersInField} letters at most`
    size += (p.text ?? '').length
  }
  return size > rules.LettersInView ? `a view has ${rules.LettersInView} letters at most` : null
}

/** What a player wrote, as the script gets it: not cut in the middle of a letter. */
export const written = (s, rules) => { const r = s.slice(0, rules.LettersInField); return r.length < s.length && /[\ud800-\udbff]$/.test(r) ? r.slice(0, -1) : r }

/** The parts after a change, as the game has them. */
export function changed(old, parts) {
  let all = [...old]
  for (const p of parts) {
    const at = p.id ? all.findIndex(x => x.id === p.id) : -1
    if (p.kind === 'gone') { const gone = new Set([p.id]); if (at >= 0) all = all.filter(x => { if (!gone.has(x.id) && !gone.has(x.in)) return true; if (x.id) gone.add(x.id); return false }) }
    else if (at < 0) all.push(p)
    else all[at] = p.in ? p : { ...p, in: all[at].in }
  }
  return all
}

// The limits of the game for the forms, the preview and the check. There is one table, class EventRules in host/EventHost.cs, and this reads its text. The team of a real game writes this beside its own game.d.ts.
export const from = 'host/EventHost.cs'

/** { MostOfKind: { gem: 100, .. }, Steps: 20000000, .. } */
export function read(text) {
  const body = text.match(/^([ \t]*)[\w ]*class EventRules\s*\{([^]*?)\n\1\}/m)?.[2] // whatever the form of the file: a game has its own
  if (!body) throw new Error(`${from} has no class EventRules`)
  const rules = {}
  for (const [, list] of body.matchAll(/^\s*public int ([^;]*);/gm)) for (const one of list.split(',')) { const m = one.match(/^\s*(\w+) = (\d+)\s*$/); if (!m) throw new Error(`EventRules: write a plain number in ${one.trim()}`); rules[m[1]] = +m[2] }
  for (const [, name, list] of body.matchAll(/public Dictionary<string, int> (\w+)\s*=\s*new Dictionary<string, int>\s*\{([^]*?)\};/g)) rules[name] = Object.fromEntries([...list.matchAll(/\["(.*?)"\]\s*=\s*(\d+)/g)].map(m => [m[1], +m[2]]))
  if (!Object.keys(rules.MostOfKind ?? {}).length || !rules.Steps) throw new Error('EventRules: MostOfKind or Steps cannot be read')
  return rules
}

/** What the game refuses of all that a trace of tests asks for: lines for the author. */
export function over(tests, trace, rules) {
  const open = (v) => { try { return JSON.parse(v) } catch { return v } }
  return tests.tests.flatMap((t, i) => (trace[i] ?? []).flatMap((step, j) => step.filter(e => e[0] === 'game').flatMap(([, name, ...args]) => { const why = refused(name, args.map(open), rules); return why ? [`${t.name ?? 'test ' + (i + 1)}, step ${j}: the game refuses ${name}: ${why}`] : [] })))
}

/** Why the game refuses what a script asks for, in the words of EventHost, or null. args: lists and objects already read. */
export function refused(name, args, rules) {
  if (name === 'showView' || name === 'changeView') return Array.isArray(args[0]) ? wrongView(args[0], rules, name === 'changeView') : null
  if (name === 'track') return (args[1]?.length ?? 0) > rules.FactsAtOnce ? `${rules.FactsAtOnce} facts at most` : args[1]?.some(f => (f.text ?? '').length > rules.LettersInFact) ? `a fact has ${rules.LettersInFact} letters at most` : null
  if (name === 'giveDrawn') {
    if (!Array.isArray(args[1])) return null
    if (args[1].length < 1 || args[1].length > rules.Choices) return `a draw has 1 to ${rules.Choices} choices`
    if (args[1].some(c => !Number.isInteger(c.shares) || c.shares < 1 || c.shares > 1000000)) return 'a choice has 1 to 1000000 shares'
    return args[1].map(c => refused('giveItems', [c.items], rules)).find(Boolean) ?? null
  }
  const items = name === 'giveItems' ? args[0] : name === 'giveReward' ? args[1] : name === 'showOffer' ? args[0]?.items : undefined
  if (!Array.isArray(items)) return null
  if (items.length > 10) return 'ten things at most'
  const all = {}
  for (const { kind, count } of items) {
    const sum = count > 0 ? all[kind] = (all[kind] ?? 0) + count : count
    if (!Number.isInteger(count) || count < 1 || !(sum <= (Object.hasOwn(rules.MostOfKind, kind) ? rules.MostOfKind[kind] : 0))) return `an event cannot give ${sum} ${kind}`
  }
  return null
}

/** The kinds of parts, those with others in them first, as in host/EventBlocks.cs. */
export const kinds = ['column', 'row', 'scroll', 'tabs', 'text', 'picture', 'button', 'bar', 'field', 'clock']

/** What is wrong with a whole view, or null. isChange: parts for a view that this function does not see, so an id that is not among them may be there. */
export function wrongView(parts, rules, isChange = false) {
  const depths = new Map([['', 0]]), homes = new Map()
  let size = 0
  if (parts.length > rules.ViewParts) return `a view has ${rules.ViewParts} parts at most`
  for (const p of parts) {
    if (p.kind === 'gone' && isChange) continue
    if (!kinds.includes(p.kind)) return `this game has no part of the kind ${p.kind}`
    const home = p.in ?? '', text = p.text ?? ''
    if (!depths.has(home) && !isChange) return `no part before this one has the id ${home}`
    if (kinds.indexOf(homes.get(home)) > 3) return `nothing can stand in a ${homes.get(home)}`
    const depth = (depths.get(home) ?? 0) + 1
    if (depth > rules.ViewDepth) return `the parts stand more than ${rules.ViewDepth} deep`
    if (!p.id && (p.kind === 'button' || p.kind === 'field')) return `a ${p.kind} needs an id`
    if (p.id && !/^[a-z0-9_-]{1,60}$/.test(p.id)) return 'a name has small letters, digits, - and _, and 60 at most'
    if (p.id === 'close' || p.id && homes.has(p.id)) return `another id than ${p.id}, please: it is taken`
    if (p.id) { depths.set(p.id, depth); homes.set(p.id, p.kind) }
    if (text.length > rules.LettersInText) return `a text has ${rules.LettersInText} letters at most`
    if (p.kind === 'field' && text.length > rules.LettersInField) return `a field has ${rules.LettersInField} letters at most`
    size += text.length
  }
  return size > rules.LettersInView ? `a view has ${rules.LettersInView} letters at most` : null
}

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

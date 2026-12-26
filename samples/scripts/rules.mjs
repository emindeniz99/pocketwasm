// The limits of the game for the forms, the preview and the check. There is one table, class EventRules in host/EventHost.cs, and this reads its text. The team of a real game writes this beside its own game.d.ts.
export const from = 'host/EventHost.cs'

/** { MostOfKind: { gem: 100, .. }, Steps: 20000000, .. } */
export function read(text) {
  // However a formatter breaks the lines: without the comments, from the brace of the class to the one that belongs to it.
  const code = text.replace(/\/\*[^]*?\*\/|\/\/[^\n]*/g, ''), at = code.search(/class EventRules\s*\{/)
  if (at < 0) throw new Error(`${from} has no class EventRules`)
  let end = code.indexOf('{', at), open = 0
  do { if (code[end] === '{') open++; if (code[end] === '}') open--; end++ } while (open && end < code.length)
  const body = code.slice(at, end), rules = {}
  for (const [, list] of body.matchAll(/public int ([^;]*);/g)) for (const one of list.split(',')) { const m = one.match(/^\s*(\w+)\s*=\s*(\d+)\s*$/); if (!m) throw new Error(`EventRules: write a plain number in ${one.trim()}`); rules[m[1]] = +m[2] }
  for (const [, name, list] of body.matchAll(/public Dictionary<string, int> (\w+)\s*=\s*new Dictionary<string, int>\s*\{([^}]*)\}/g)) rules[name] = Object.fromEntries([...list.matchAll(/\["(.*?)"\]\s*=\s*(\d+)/g)].map(m => [m[1], +m[2]]))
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

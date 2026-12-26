// The settings of a template: a small part of JSON Schema, which is enough for a form. It asks for nothing of Node, so it runs in a browser too.
// Known: object, array, string, integer, number, boolean, enum, minimum, maximum, minLength, maxLength, minItems, maxItems, pattern, format date-time, default.
// And one of our own, limits: what a thing { kind, count }, or a list of them together, may have of each kind. The schema names a table of the game there, and limited puts the table in its place. forPlayers: a text to translate, though it has a pattern. says: what a pattern asks for, in words.

/** Puts values into a text: say('{n} left', { n: 3 }). */
export const say = (text, values = {}) => text.replace(/\{(\w+)\}/g, (all, k) => Object.hasOwn(values, k) ? values[k] : all)

/** The schema with the limits of the game in it. rules: { TABLE: { gem: 100 } } */
export function limited(schema, rules) {
  if (Array.isArray(schema) || typeof schema !== 'object' || schema === null) return schema
  const r = Object.fromEntries(Object.entries(schema).map(([k, v]) => [k, k === 'default' ? v : limited(v, rules)]))
  if (typeof r.limits === 'string') { if (typeof rules[r.limits] !== 'object') throw new Error(`the game has no table ${r.limits}`); r.limits = rules[r.limits] }
  return r
}

/** What is wrong with a value, as lines that say where. An empty list: nothing. t: say, or one that translates first. byTitle: name the parts as the form does, for a person. */
export function mistakes(schema, value, where = '', t = say, byTitle = false) {
  const at = where || t('settings'), bad = (text, values) => [`${at}: ${t(text, values)}`], { type } = schema
  // More of a kind than the game gives at a time.
  const over = (things) => {
    const all = {}
    if (schema.limits) for (const one of things) if (typeof one?.count === 'number' && Object.hasOwn(schema.limits, one.kind)) all[one.kind] = (all[one.kind] ?? 0) + one.count
    return Object.entries(all).filter(([k, n]) => n > schema.limits[k]).flatMap(([k, n]) => bad('the game gives {n} {kind} at a time, and this is {all}', { n: schema.limits[k], kind: t(k), all: n }))
  }
  if (type === 'object') {
    if (typeof value !== 'object' || value === null || Array.isArray(value)) return bad('has to be an object')
    const extra = Object.keys(value).filter(k => !Object.hasOwn(schema.properties, k)).map(k => `${at}: ${t('there is no setting {k}', { k: JSON.stringify(k.slice(0, 40)) })}`)
    return [...Object.entries(schema.properties).flatMap(([k, s]) => Object.hasOwn(value, k) ? mistakes(s, value[k], (where ? where + (byTitle ? ', ' : '.') : '') + (byTitle ? t(s.title) : k), t, byTitle) : [`${where ? where + '.' : ''}${k}: ${t('is missing')}`]), ...over([value]), ...extra]
  }
  if (type === 'array') {
    if (!Array.isArray(value)) return bad('has to be a list')
    if (value.length < (schema.minItems ?? 0)) return bad('needs {n} or more', { n: schema.minItems })
    if (value.length > (schema.maxItems ?? Infinity)) return bad('takes {n} at most', { n: schema.maxItems })
    return value.flatMap((v, i) => mistakes(schema.items, v, `${at}, ${t('number {n}', { n: i + 1 })}`, t, byTitle)).concat(over(value))
  }
  if (type === 'boolean') return typeof value === 'boolean' ? [] : bad('has to be true or false')
  if (type === 'integer' || type === 'number') {
    if (typeof value !== 'number' || !Number.isFinite(value) || type === 'integer' && !Number.isInteger(value)) return bad(type === 'integer' ? 'has to be a whole number' : 'has to be a number')
    if (value < (schema.minimum ?? -Infinity)) return bad('has to be {n} or more', { n: schema.minimum })
    if (value > (schema.maximum ?? Infinity)) return bad('has to be {n} or less', { n: schema.maximum })
    return []
  }
  if (type !== 'string') throw new Error(`${at}: a schema with the type ${type} is not known here`)
  if (typeof value !== 'string') return bad('has to be a text')
  if (schema.enum && !schema.enum.includes(value)) return bad('has to be one of {all}', { all: schema.enum.join(', ') })
  if (value.length < (schema.minLength ?? 0)) return bad('is empty')
  if (value.length > (schema.maxLength ?? Infinity)) return bad('has {n} letters, and {most} fit', { n: value.length, most: schema.maxLength })
  if (schema.pattern && !new RegExp(schema.pattern).test(value)) return schema.says ? bad(schema.says) : bad('does not fit {pattern}', { pattern: schema.pattern })
  if (schema.format === 'date-time') {
    const moment = /^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$/.test(value) ? new Date(value) : new Date(NaN)
    // 2027-02-30 would be another day.
    if (Number.isNaN(+moment) || moment.toISOString() !== value.replace('Z', '.000Z')) return bad('has to be a moment such as 2027-01-01T18:00:00Z')
  }
  return []
}

/** What NAME.json says of the settings: a text, and what kind of value the function start gets from it: json, string, number or boolean. Nothing when start takes nothing. */
export const given = (functions, value) => value === null || value === undefined || !functions.ours.find(f => f.name === 'start')?.parameters.length ? {} : { start: typeof value === 'string' ? value : JSON.stringify(value), startIs: typeof value === 'object' ? 'json' : typeof value }

/** What NAME.json says of the functions: those that the event uses, and of these the ones that it asks for with has(), so that a game without them can begin it. */
export const uses = ({ theirs }) => ({ functions: theirs.map(f => f.name), optional: theirs.filter(f => f.isAsked).map(f => f.name) })

/** Whether an event may have this name. It becomes a file, and a part of what the game saves. On Windows, a file with the name of a device, such as nul.json, is that device. */
export const isName = (name) => typeof name === 'string' && /^[a-z0-9][a-z0-9-]{0,39}$/.test(name) && !/^(con|prn|aux|nul|(com|lpt)[0-9])$/.test(name)

// A text that a player reads, and no name, moment or choice.
const isText = (s) => s.type === 'string' && (s.forPlayers || !s.pattern && !s.format && !s.enum)
const walk = (s, v, t) => isText(s) ? t(v) : s.type === 'array' ? v.map(x => walk(s.items, x, t)) : s.type === 'object' ? Object.fromEntries(Object.entries(s.properties).map(([k, p]) => [k, walk(p, v[k], t)])) : structuredClone(v)
/** The settings that a template begins with. t translates the texts for players. */
export const defaults = (schema, t = (x) => x) => Object.fromEntries(Object.entries(schema.properties).map(([k, s]) => [k, walk(s, s.default, t)]))
/** The texts for players that a template begins with. */
export const examples = (schema) => { const all = []; defaults(schema, x => { all.push(x); return x }); return all }
/** What a new line of a list begins with. */
export const empty = (s) => s.enum ? s.enum[0] : s.type === 'object' ? Object.fromEntries(Object.entries(s.properties).map(([k, p]) => [k, empty(p)])) : s.type === 'array' ? Array.from({ length: s.minItems ?? 0 }, () => empty(s.items)) : s.type === 'boolean' ? false : s.type === 'string' ? '' : s.minimum ?? 0

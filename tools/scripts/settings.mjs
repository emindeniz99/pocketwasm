// The settings of a template: a small part of JSON Schema, which is enough for a form. It asks for nothing of Node, so it runs in a browser too.
// Known: object, array, string, integer, number, boolean, enum, minimum, maximum, minLength, maxLength, minItems, maxItems, pattern, format date-time, default.

/** Puts values into a text: say('{n} left', { n: 3 }). */
export const say = (text, values = {}) => text.replace(/\{(\w+)\}/g, (all, k) => Object.hasOwn(values, k) ? values[k] : all)

/** What is wrong with a value, as lines that say where. An empty list: nothing. t: say, or one that translates first. */
export function mistakes(schema, value, where = '', t = say) {
  const at = where || t('settings'), bad = (text, values) => [`${at}: ${t(text, values)}`], { type } = schema
  if (type === 'object') {
    if (typeof value !== 'object' || value === null || Array.isArray(value)) return bad('has to be an object')
    const extra = Object.keys(value).filter(k => !Object.hasOwn(schema.properties, k)).map(k => `${at}: ${t('there is no setting {k}', { k: JSON.stringify(k.slice(0, 40)) })}`)
    return [...Object.entries(schema.properties).flatMap(([k, s]) => Object.hasOwn(value, k) ? mistakes(s, value[k], (where ? where + '.' : '') + k, t) : [`${where ? where + '.' : ''}${k}: ${t('is missing')}`]), ...extra]
  }
  if (type === 'array') {
    if (!Array.isArray(value)) return bad('has to be a list')
    if (value.length < (schema.minItems ?? 0)) return bad('needs {n} or more', { n: schema.minItems })
    if (value.length > (schema.maxItems ?? Infinity)) return bad('takes {n} at most', { n: schema.maxItems })
    return value.flatMap((v, i) => mistakes(schema.items, v, `${at}, ${t('number {n}', { n: i + 1 })}`, t))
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
  if (schema.pattern && !new RegExp(schema.pattern).test(value)) return bad('does not fit {pattern}', { pattern: schema.pattern })
  if (schema.format === 'date-time') {
    const moment = /^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$/.test(value) ? new Date(value) : new Date(NaN)
    // 2027-02-30 would be another day.
    if (Number.isNaN(+moment) || moment.toISOString() !== value.replace('Z', '.000Z')) return bad('has to be a moment such as 2027-01-01T18:00:00Z')
  }
  return []
}

// A text that a player reads, and no name, moment or choice.
const isText = (s) => s.type === 'string' && !s.pattern && !s.format && !s.enum
/** The texts for players that a template begins with. */
export const examples = (schema) => Object.values(schema.properties).flatMap(s => isText(s) ? [s.default] : s.type === 'array' && isText(s.items) ? s.default : [])
/** The settings that a template begins with. t translates the texts for players. */
export const defaults = (schema, t = (x) => x) => Object.fromEntries(Object.entries(schema.properties).map(([k, s]) => [k, isText(s) ? t(s.default) : s.type === 'array' && isText(s.items) ? s.default.map(x => t(x)) : structuredClone(s.default)]))

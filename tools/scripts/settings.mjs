// The settings of a template: a small part of JSON Schema, which is enough for a form. It asks for nothing of Node, so it runs in a browser too.
// Known: object, array, string, integer, number, boolean, enum, minimum, maximum, minLength, maxLength, minItems, maxItems, pattern, format date-time, default.

/** What is wrong with a value, as lines that say where. An empty list: nothing. */
export function mistakes(schema, value, where = '') {
  const at = where || 'settings', bad = (text) => [`${at}: ${text}`], { type } = schema
  if (type === 'object') {
    if (typeof value !== 'object' || value === null || Array.isArray(value)) return bad('has to be an object')
    const extra = Object.keys(value).filter(k => !Object.hasOwn(schema.properties, k)).map(k => `${at}: there is no setting ${JSON.stringify(k.slice(0, 40))}`)
    return [...Object.entries(schema.properties).flatMap(([k, s]) => Object.hasOwn(value, k) ? mistakes(s, value[k], where ? `${where}.${k}` : k) : [`${where ? where + '.' : ''}${k}: is missing`]), ...extra]
  }
  if (type === 'array') {
    if (!Array.isArray(value)) return bad('has to be a list')
    if (value.length < (schema.minItems ?? 0)) return bad(`needs ${schema.minItems} or more`)
    if (value.length > (schema.maxItems ?? Infinity)) return bad(`takes ${schema.maxItems} at most`)
    return value.flatMap((v, i) => mistakes(schema.items, v, `${at}, number ${i + 1}`))
  }
  if (type === 'boolean') return typeof value === 'boolean' ? [] : bad('has to be true or false')
  if (type === 'integer' || type === 'number') {
    if (typeof value !== 'number' || !Number.isFinite(value) || type === 'integer' && !Number.isInteger(value)) return bad(type === 'integer' ? 'has to be a whole number' : 'has to be a number')
    if (value < (schema.minimum ?? -Infinity)) return bad(`has to be ${schema.minimum} or more`)
    if (value > (schema.maximum ?? Infinity)) return bad(`has to be ${schema.maximum} or less`)
    return []
  }
  if (type !== 'string') throw new Error(`${at}: a schema with the type ${type} is not known here`)
  if (typeof value !== 'string') return bad('has to be a text')
  if (schema.enum && !schema.enum.includes(value)) return bad(`has to be one of ${schema.enum.join(', ')}`)
  if (value.length < (schema.minLength ?? 0)) return bad('is empty')
  if (value.length > (schema.maxLength ?? Infinity)) return bad(`has ${value.length} letters, and ${schema.maxLength} fit`)
  if (schema.pattern && !new RegExp(schema.pattern).test(value)) return bad(`does not fit ${schema.pattern}`)
  if (schema.format === 'date-time') {
    const moment = /^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ$/.test(value) ? new Date(value) : new Date(NaN)
    // 2027-02-30 would be another day.
    if (Number.isNaN(+moment) || moment.toISOString() !== value.replace('Z', '.000Z')) return bad('has to be a moment such as 2027-01-01T18:00:00Z')
  }
  return []
}

/** The settings that a template begins with. */
export const defaults = (schema) => Object.fromEntries(Object.entries(schema.properties).map(([k, s]) => [k, structuredClone(s.default)]))

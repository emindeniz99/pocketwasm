// What went wrong, for a person: in the preview of the panel, and in a report that a phone sent. It asks for nothing of Node, so it runs in a browser too.
import { place } from './lines.mjs'
import { say } from './settings.mjs'

const words = [
  [/^\w*Error: Cannot read propert.*\(reading '(.+)'\)/, 'The script asks for "{1}" of something that is not there.'],
  [/^TypeError: Cannot (?:read propert|convert undefined or null)/, 'The script asks for something of a value that is not there.'],
  [/^TypeError: (.+) is not a function/, 'The script calls "{1}", and it is no function.'],
  [/^Trap: JZ knows no method or property '(.*)'/, 'The script uses "{1}", which this value does not have.'],
  [/^SyntaxError/, 'The script reads a text as JSON, and it is none.'],
  [/^Limit: out of fuel/, 'The script does too much at once. A loop without an end?'],
  [/^Limit: .*memory/, 'The script needs more memory than the game gives.'],
  [/^Limit: too many timers/, 'The script has too many timers at once.'],
  [/^Limit: call stack/, 'Functions of the script call each other without an end.'],
  // What the script or the game says itself is for a person already.
  [/^(?:Error|RangeError): (.+)/s, '{1}'],
]
/** An error in plain words. error: "TypeError: ..", or "Limit: ..". t: say, or one that translates first. */
export function plainly(error, t = say) {
  for (const [form, text] of words) { const m = form.exec(error); if (m) return text === '{1}' ? m[1] : t(text, { 1: m[1] }) }
  return error
}

/** Reads what a phone sent, the text of Script.Report or the JSON around it: { name, version, error, note, call, steps, calls, app, phone }. Only the plugins of samples/live-game say app, phone and last, their last calls into the game. Null: it is none. Anybody can send one, so it is only text. */
export function report(text) {
  let about = {}
  try { about = JSON.parse(text) ?? {}; text = String(about.report ?? '') } catch { }
  const of = (key) => new RegExp(`^${key}: (.+)$`, 'm').exec(text)?.[1].trim()
  if (!of('error')) return null
  return { name: typeof about.name === 'string' ? about.name : of('event'), version: Number(about.version ?? of('version')) || null, error: of('error'), note: of('line'), call: of('call'), steps: Number(of('steps')) || null, calls: [...text.matchAll(/^ +at .+$/gm)].map(m => m[0].trim()), app: typeof about.app === 'string' ? about.app : undefined, phone: typeof about.phone === 'string' ? about.phone : undefined, last: typeof about.last === 'string' ? about.last.trim() : undefined }
}

/** Many of them, one in each line, as a server wrote them down: { all, wrong: lines that are none, groups: [{ name, version, error, call, note, count, app, phone }] }, app and phone as { which: how often }, the most frequent first. last: of the newest report. */
export function grouped(text) {
  const groups = new Map(), lines = text.split('\n').filter(l => l.trim())
  let wrong = 0
  for (const line of lines) {
    const one = line.trim().startsWith('{') ? report(line) : null
    if (!one) { wrong++; continue }
    const { name, version, error, call, note } = one, key = JSON.stringify([name, version, error, call, note]), had = groups.get(key)
    const group = had ?? { name, version, error, call, note, count: 0, app: Object.create(null), phone: Object.create(null) }
    group.count++
    if (one.last) group.last = one.last
    for (const which of ['app', 'phone']) if (one[which]) group[which][one[which]] = (group[which][one[which]] ?? 0) + 1
    if (!had) groups.set(key, group)
  }
  return { all: lines.length, wrong, groups: [...groups.values()].sort((a, b) => b.count - a.count) }
}

/** The same in plain words. It has no message, because a script can write the name of a player into one. */
export function told({ error, call }, t = say) {
  if (call) return t('The game refused "{call}".', { call })
  if (error.startsWith('Limit, ')) return plainly('Limit: ' + error.slice(7), t)
  return { TypeError: t('The script asks for something of a value that is not there, or that is of another kind.'), RangeError: t('A number or a value is outside of what the script takes.'), SyntaxError: plainly('SyntaxError', t), Trap: t('The script broke. The calls below say where.') }[error] ?? t('The script ended with an error of its own: the line says which.')
}

/** What a team keeps of each version, beside the two files for the game: the text of the script, so that the line of a report can be found later, and all that the panel needs to open the event again. */
export const archive = ({ name, version, begins, ends, sha256, files, template, start, startIs, tests }) => JSON.stringify({ name, version, begins, ends, sha256, template, start, startIs, tests, files }, null, 2) + '\n'
/** Reads such a file. Null: it is none. */
export function opened(text) {
  let one
  try { one = JSON.parse(text) } catch { return null }
  return typeof one?.name === 'string' && Number.isInteger(one.version) && Array.isArray(one.files) && one.files.length && one.files.every(x => typeof x?.name === 'string' && typeof x.text === 'string') ? one : null
}

/** The place of a report in an archive: { file, text, line }, or null. */
export function find(note, { files }) {
  const at = place(note, files.map(f => f.name)), one = at && files.find(f => f.name === at.file)
  return one ? { file: one.name, text: one.text, line: at.line } : null
}

import { most } from '../lines.mjs'

// Plays the tests of a script with an engine for JavaScript: Node, or a browser. It gives the same lines as Player.cs, and does what csharp/Script.cs does for timers, errors and answers.
const wire = (v) => typeof v === 'number' && (!Number.isFinite(v) || Object.is(v, -0)) ? { number: Object.is(v, -0) ? '-0' : String(v) } : v instanceof Uint8Array || Object.prototype.toString.call(v) === '[object Uint8Array]' ? { bytes: btoa(Array.from(v, c => String.fromCharCode(c)).join('')) } : v ?? null
const plain = (v) => v === null || typeof v !== 'object' ? v : v.bytes !== undefined ? Uint8Array.from(atob(v.bytes), c => c.charCodeAt(0)) : Number(v.number)

/** load(host, now) starts the script and gives its functions. settled() waits until no promise has anything to do. place(), when there is one, gives the line of the script that called: [, file, line]. */
export async function play(plan, load, settled, place) {
  const lines = []
  const write = (...all) => { lines.push(JSON.stringify(all.map(wire))) }
  const where = (note) => { if (note % most) write('where', (note >= most ? Math.floor(note / most) + ':' : '') + note % most) }
  for (const test of plan.tests) {
    const timers = [], asked = [], counts = {}
    let time = 0, error, failed, script
    const host = (name, ...a) => {
      switch (name) {
        case '$after': timers.push({ id: a[0], due: time + a[1] }); return null
        case '$cancel': { const i = timers.findIndex(t => t.id === a[0]); if (i >= 0) timers.splice(i, 1); return null }
        case '$error': return error
        case '$first': return 1
        // The line is no part of what engines have to do alike.
        case '$fail': failed ??= { e: a.slice(0, 2), note: a[2] }; return null
        case '$log': write('log', ...a); return null
      }
      const answers = test.game[name], id = plan.later[name]
      if (id !== undefined) { asked.push(a[id]); a[id] = null }
      const at = place?.()
      write('game', name, ...a)
      if (at) lines.push(JSON.stringify(['at', at[1], +at[2]]))
      const r = answers.length ? answers[Math.min(counts[name] = (counts[name] ?? -1) + 1, answers.length - 1)] : null
      if (r?.error !== undefined) { error = r.error; return undefined }
      return plain(r)
    }
    const call = async (name, ...a) => {
      const r = script[name](...a)
      await settled()
      const e = failed; failed = undefined
      if (!e) return r
      if (r === undefined) throw e
      write('unhandled', ...e.e); where(e.note); return r
    }
    const attempt = async (act) => {
      try { write('gives', await act()) }
      catch (e) { if (Array.isArray(e?.e)) { write('throws', ...e.e); where(e.note) } else { write('breaks', e?.name ?? 'Error', String(e?.message ?? e)); if (!script) return } }
    }
    write('test', test.name)
    await attempt(async () => { script = await load(host, () => plan.clock + time); await settled(); return null })
    for (const step of test.steps) {
      write('step')
      if (!script) break
      if (step.call) await attempt(() => call(step.call, ...step.with.map(plain)))
      else if (step.wait !== undefined) await attempt(async () => {
        const end = time + step.wait
        for (;;) {
          const first = timers.filter(t => t.due <= end).reduce((a, b) => a && a.due <= b.due ? a : b, null)
          if (!first) break
          timers.splice(timers.indexOf(first), 1); time = Math.max(time, first.due)
          await call('$answer', first.id, null)
        }
        time = end; return null
      })
      else if (!asked.length) write('breaks', 'Test', 'nobody asked')
      else await attempt(async () => { await call('$answer', asked.shift(), plain(step.answer)); return null })
    }
  }
  return lines.join('\n') + '\n'
}

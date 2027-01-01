// A worker that answers questions, { id, ... } -> { id, ... }, and says { ready } first.

/** The page is older than what the server has, or there is no network. */
export const GONE = 'A part of this page did not load. Load the page again.'

/** show: hears what the worker says without a question, { show, ... }. */
export function worker(file, show = () => { }) {
  let w, ready, waiting, count = 0
  const open = () => {
    waiting = new Map(); w = new Worker(file, { type: 'module' })
    ready = new Promise((yes, no) => { w.onerror = (e) => { console.error(file, e.message); no(new Error(GONE)) }; w.onmessage = ({ data }) => { if (data.ready) yes(); else if (data.show) show(data); else { waiting.get(data.id)?.(data); waiting.delete(data.id) } } })
  }
  open()
  return {
    get ready() { return ready },
    async ask(job) { await ready; const id = ++count; return new Promise(yes => { waiting.set(id, yes); w.postMessage({ id, ...job }) }) },
    // What was asked before gets no answer.
    again() { w.terminate(); for (const yes of waiting.values()) yes({ error: 'stopped' }); open() },
  }
}

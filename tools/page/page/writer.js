// The editor of both pages, for a script in JavaScript, TypeScript or Lua: that of the event panel, or Monaco, the one of VS Code, when the visitor wants it. Both propose and say the same. TypeScript and Monaco load when somebody needs them and not before.
import { javascript } from '@codemirror/lang-javascript'
import { StreamLanguage } from '@codemirror/language'
import { lua as luaColours } from '@codemirror/legacy-modes/mode/lua'
import { EditorView } from '@codemirror/view'
import { editor } from '../../scripts/panel/page/editor.js'
import { worker } from '../../scripts/panel/page/worker.js'
import { lua } from './lua.js'

const make = (name, props = {}, ...inside) => { const e = Object.assign(document.createElement(name), props); e.append(...inside); return e }
const beside = (file) => new URL(file, import.meta.url).href
const load = async (file) => { const r = await fetch(file); if (!r.ok) throw new Error(`${file} did not load`); return r.text() }
const colours = { js: javascript(), ts: javascript({ typescript: true }), lua: StreamLanguage.define(luaColours) }
// Once, and again only when it failed.
const once = (run) => { let r; return () => r ??= run().catch(e => { r = null; throw e }) }
// A browser that keeps nothing for a page says so with an exception.
const kept = { get isMonaco() { try { return localStorage.getItem('pocketwasm.editor') === 'monaco' } catch { return false } }, set isMonaco(v) { try { localStorage.setItem('pocketwasm.editor', v ? 'monaco' : 'plain') } catch { /* it asks again */ } } }

/** types: the files that say what scripts see, { ts: [address], lua: [address] }, as Unity writes them. changed: hears of each change, but not of `open`. */
export function writer(parent, { label, types, changed }) {
  let language = 'js', now, isMonaco = false
  const marks = { types: [], engine: [] }

  // ---- who knows what: lua.js for Lua, and TypeScript in a worker for the others, from the first letter that somebody writes

  const inLua = once(async () => lua(await Promise.all(types.lua.map(load))))
  let isAwake = false
  const rest = () => { note.textContent = language === 'lua' ? 'Lua: suggestions without types' : '' }
  const inTypes = once(async () => {
    isAwake = true; note.textContent = 'The suggestions load, 1.1 MB'
    try {
      const [texts, w] = await Promise.all([Promise.all(types.ts.map(load)), worker(beside('knows.js'))])
      await w.ask({ help: 'begin', types: texts })
      rest()
      return w
    } catch (e) { note.textContent = 'The suggestions did not load. Load the page again.'; throw e }
  })
  async function ask(question) {
    const job = { ...question, language }
    try {
      if (language === 'lua') return (await inLua())[job.help](job)
      // A mouse on its way over the text is no reason to load all that.
      return job.help === 'what' && !isAwake ? {} : await (await inTypes()).ask(job)
    } catch (e) { console.error(e); return {} }
  }

  // ---- mistakes

  const show = () => now.mark([...marks.types, ...marks.engine])
  // The first one of TypeScript also stands below the script, for who has no mouse to point at the mark.
  let first
  const wrong = make('button', { type: 'button', className: 'wrong-types', hidden: true, onclick() { now.go(first) } })
  function wrongTypes(list) {
    marks.types = list; first = list[0]; show()
    wrong.hidden = !first; wrong.textContent = first ? `Line ${first.line}: ${first.text.split('\n')[0]}${list[1] ? ` And ${list.length - 1} more.` : ''}` : ''
  }
  let checked, timer
  /** What the engine runs, { script, mistakes }: of TypeScript the text without its types, and null when it cannot run. */
  async function check(text = now.text) {
    if (language !== 'ts') return { script: text, mistakes: [] }
    if (checked?.text !== text) { const mine = checked = { text, says: inTypes().then(w => w.ask({ help: 'check', script: text, language: 'ts' })) }; mine.says.catch(() => { if (checked === mine) checked = null }) }
    const says = await checked.says
    if (says.error) throw new Error(says.error)
    if (now.text === text && language === 'ts') wrongTypes(says.mistakes)
    return says
  }
  function typed() {
    clearTimeout(timer)
    // They are at other places now. The editor moves those that it shows.
    marks.types = []
    if (language === 'ts') timer = setTimeout(() => check().catch(() => { }), 300)
    else if (language === 'js') inTypes().catch(() => { })
    changed()
  }

  // ---- the two editors

  const plain = () => editor(parent, label, typed, ask, form()), form = () => isMonaco ? language : [colours[language], EditorView.lineWrapping]
  const monaco = once(() => import(beside('monaco.js')))
  const box = make('input', { type: 'checkbox', role: 'switch', checked: kept.isMonaco }), size = 'large, for a keyboard', hint = make('small', { textContent: size }), note = make('small', { className: 'note', role: 'status' })
  let turn = 0
  async function choose() {
    const mine = ++turn, wants = kept.isMonaco = box.checked
    let next = plain
    if (wants) {
      hint.textContent = 'it loads, 1.3 MB'
      try { const m = await monaco(); next = () => m.monaco(parent, label, typed, ask, language) }
      catch (e) { console.error(e); if (mine === turn) { hint.textContent = 'it did not load: load the page again'; box.checked = false } return }
    }
    hint.textContent = size
    if (mine !== turn || wants === isMonaco) return
    const { text, at } = now
    now.end(); isMonaco = wants; now = next(); parent.append(wrong); now.open(text, form()); now.at = at; show()
  }
  box.onchange = choose
  parent.classList.add('writer')
  now = plain(); parent.append(wrong)
  if (box.checked) choose()

  // ---- the keyboard of a phone, which lies over the page: the editor gets no higher than what is left, and the page goes to it. The bars of a browser hide less than a keyboard.

  let settled
  visualViewport?.addEventListener('resize', () => {
    clearTimeout(settled)
    const v = visualViewport, hidden = Math.round(Math.max(innerHeight, document.documentElement.clientHeight) - v.height), isOver = v.scale < 1.01 && hidden > 120 && parent.contains(document.activeElement)
    parent.classList.toggle('low', isOver); parent.style.maxHeight = isOver ? Math.floor(v.height) + 'px' : ''; document.body.style.marginBottom = isOver ? hidden + 'px' : ''
    if (!isOver) return
    // In the event itself Safari still scrolls by itself. And it counts that scroll in offsetTop too, so this takes what is right everywhere.
    settled = setTimeout(() => {
      const { top, bottom } = parent.getBoundingClientRect(), from = v.pageTop - scrollY
      if (top < from || bottom > from + v.height) scrollBy(0, top - from)
      now.show(now.at)
    }, 100)
  })

  return {
    get text() { return now.text }, set text(text) { now.text = text },
    get language() { return language }, set language(next) { language = next; marks.engine = []; now.language = form(); wrongTypes([]); rest() },
    /** Another text and not a change of this one. */
    open(text, next) { language = next; marks.engine = []; clearTimeout(timer); now.open(text, form()); wrongTypes([]); rest() },
    /** The mistakes that the engine found. Those of TypeScript stay beside them. */
    mark(list) { marks.engine = list; show() },
    first: (line) => now.first(line), show: (place) => now.show(place), focus: () => now.focus(), check,
    /** Where the cursor is, { line, column }. With a length so much is chosen. */
    get at() { return now.at }, set at(place) { now.at = place },
    /** The switch, for any place on the page. */
    choice: make('span', { className: 'choice' }, make('label', {}, box, ' Editor of VS\u00a0Code ', hint), note),
  }
}

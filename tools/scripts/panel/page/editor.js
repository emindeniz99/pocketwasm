// The editor for the script. What it proposes and says comes from TypeScript, which runs in tools.js and knows game.d.ts. tools/page has the same editor with a worker of its own, and Monaco beside it.
import { autocompletion, closeBrackets, closeBracketsKeymap, completionKeymap, pickedCompletion } from '@codemirror/autocomplete'
import { defaultKeymap, history, historyKeymap, indentWithTab } from '@codemirror/commands'
import { javascript } from '@codemirror/lang-javascript'
import { bracketMatching, indentOnInput, indentUnit, syntaxHighlighting } from '@codemirror/language'
import { lintGutter, setDiagnostics } from '@codemirror/lint'
import { Compartment, EditorState, StateEffect, StateField } from '@codemirror/state'
import { EditorView, hoverTooltip, keymap, lineNumbers, showTooltip, tooltips } from '@codemirror/view'
import { classHighlighter } from '@lezer/highlight'

// What the call wants in which somebody writes, above the line.
const wanted = StateEffect.define(), call = StateField.define({
  create: () => null, provide: f => showTooltip.from(f),
  update: (v, tr) => tr.effects.find(e => e.is(wanted)) ? tr.effects.find(e => e.is(wanted)).value : v && { ...v, pos: tr.changes.mapPos(v.pos) },
})
const wants = ({ before, wants, after, now }, pos) => ({ pos, above: true, create: () => { const dom = document.createElement('div'); dom.className = 'say'; dom.append(before, ...wants.flatMap((w, i) => [i ? ', ' : '', i === now ? Object.assign(document.createElement('b'), { textContent: w }) : w]), after); return { dom } } })

// What is to be seen, counted as getBoundingClientRect does: the keyboard of a phone lies over the page. Not offsetTop: while its keyboard is open, Safari counts the scroll of the page in there too.
const seen = () => { const { pageLeft, pageTop, width, height } = visualViewport, left = pageLeft - scrollX, top = pageTop - scrollY; return { left, top, right: left + width, bottom: top + height } }

/** ask({ help, script, pos }) gives what TypeScript says there; without it nothing is proposed. */
export function editor(parent, label, changed, ask, language = javascript({ typescript: true })) {
  const propose = async (context) => {
    const word = context.matchBefore(/[\w$]*/), before = context.state.sliceDoc(Math.max(0, word.from - 1), word.from)
    if (!context.explicit && word.from === word.to && !'."\''.includes(before)) return null
    const script = context.state.doc.toString(), { entries } = await ask({ help: 'words', script, pos: context.pos })
    if (!entries?.length || context.aborted) return null
    return {
      from: word.from, validFor: /^[\w$]*$/,
      options: entries.map(e => ({
        label: e.name, type: e.kind, boost: e.game ? 2 : e.global ? -1 : 0, detail: e.game ? 'game' : undefined,
        info: async () => { const { text } = await ask({ help: 'word', script, pos: context.pos, word: e.name, source: e.source, data: e.data }); return text ? Object.assign(document.createElement('div'), { textContent: text, className: 'say' }) : null },
        // A function of the game that is not imported yet comes with its import.
        apply: e.source ? async (view, _, from, to) => {
          view.dispatch({ changes: { from, to, insert: e.name }, selection: { anchor: from + e.name.length }, annotations: pickedCompletion.of(_) })
          const { changes = [] } = await ask({ help: 'word', script, pos: context.pos, word: e.name, source: e.source, data: e.data }), end = Math.max(0, ...changes.map(c => c.to))
          // The import stands above. Whoever types on below it keeps what they typed.
          if (end <= from && view.state.sliceDoc(0, end) === script.slice(0, end)) view.dispatch({ changes })
        } : undefined,
      })),
    }
  }
  const hover = hoverTooltip(async (view, pos) => {
    const { text, from, to } = await ask({ help: 'what', script: view.state.doc.toString(), pos })
    return text ? { pos: from, end: to, create: () => ({ dom: Object.assign(document.createElement('div'), { textContent: text, className: 'say' }) }) } : null
  })
  // It comes with a letter that somebody writes, and then follows the cursor.
  const follow = EditorView.updateListener.of(async ({ view, state, docChanged, selectionSet }) => {
    if (!docChanged && !(selectionSet && state.field(call))) return
    const pos = state.selection.main.head, says = await ask({ help: 'call', script: state.doc.toString(), pos })
    if (view.dom.isConnected && view.state.doc === state.doc && view.state.selection.main.head === pos && (says.wants?.length || view.state.field(call))) view.dispatch({ effects: wanted.of(says.wants?.length ? wants(says, pos) : null) })
  })
  const leave = { key: 'Escape', run: (view) => !!view.state.field(call) && (view.dispatch({ effects: wanted.of(null) }), true) }
  const written = new Compartment(), begin = (doc, language) => EditorState.create({
    doc,
    extensions: [
      lineNumbers(), history(), bracketMatching(), closeBrackets(), indentOnInput(), indentUnit.of('  '), lintGutter(), written.of(language), syntaxHighlighting(classHighlighter),
      ask ? [hover, tooltips({ tooltipSpace: seen }), autocompletion({ override: [propose] }), call, follow, keymap.of([...completionKeymap, leave])] : [], keymap.of([...closeBracketsKeymap, ...defaultKeymap, ...historyKeymap, indentWithTab]),
      EditorView.contentAttributes.of({ 'aria-label': label, spellcheck: 'false' }), EditorView.updateListener.of(u => { if (u.docChanged) changed() }),
    ],
  }), view = new EditorView({ parent, state: begin('', language) })
  const place = ({ line, column }) => { const l = view.state.doc.line(Math.min(Math.max(1, line), view.state.doc.lines)); return Math.min(l.from + column - 1, l.to) }
  const end = (from, length = 0) => Math.min(from + length, view.state.doc.length)
  return {
    get text() { return view.state.doc.toString() },
    set text(insert) { view.dispatch({ changes: { from: 0, to: view.state.doc.length, insert } }) },
    set language(language) { view.dispatch({ effects: written.reconfigure(language) }) },
    /** Another text and not a change of this one: Ctrl+Z does not bring the one before back. */
    open(text, language) { view.setState(begin(text, language)) },
    /** Shows mistakes where they are, one behind the last letter at that letter. */
    mark(list) { view.dispatch(setDiagnostics(view.state, list.map(m => { const from = place(m), word = view.state.wordAt(from), to = end(from, m.length || (word?.from === from ? word.to - from : 1)); return { from: from === to ? Math.max(0, from - 1) : from, to, severity: m.level, message: m.text } }))) },
    /** The column where the words of a line begin. */
    first(line) { const l = view.state.doc.line(Math.min(Math.max(1, line), view.state.doc.lines)); return l.text.length - l.text.trimStart().length + 1 },
    /** Brings a place into sight, and leaves the keys where they are. */
    show(m) { view.dispatch({ effects: EditorView.scrollIntoView(place(m), { y: 'center' }) }) },
    /** Where the cursor is. With a length so much is chosen. */
    get at() { const { head } = view.state.selection.main, l = view.state.doc.lineAt(head); return { line: l.number, column: head - l.from + 1 } },
    set at(m) { const from = place(m); view.dispatch({ selection: { anchor: from, head: end(from, m.length) }, effects: EditorView.scrollIntoView(from, { y: 'center' }) }) },
    go(m) { this.at = m; view.focus() },
    focus() { view.focus() }, end() { view.destroy() },
  }
}

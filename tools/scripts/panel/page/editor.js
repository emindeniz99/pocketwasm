// The editor for the script. What it proposes and says comes from TypeScript, which runs in tools.js and knows game.d.ts. tools/page has the same editor without that.
import { autocompletion, closeBrackets, closeBracketsKeymap, completionKeymap, pickedCompletion } from '@codemirror/autocomplete'
import { defaultKeymap, history, historyKeymap, indentWithTab } from '@codemirror/commands'
import { javascript } from '@codemirror/lang-javascript'
import { bracketMatching, indentOnInput, indentUnit, syntaxHighlighting } from '@codemirror/language'
import { lintGutter, setDiagnostics } from '@codemirror/lint'
import { Compartment } from '@codemirror/state'
import { EditorView, hoverTooltip, keymap, lineNumbers } from '@codemirror/view'
import { classHighlighter } from '@lezer/highlight'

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
        info: async () => { const { text } = await ask({ help: 'word', script, pos: context.pos, name: e.name, source: e.source, data: e.data }); return text ? Object.assign(document.createElement('div'), { textContent: text, className: 'say' }) : null },
        // A function of the game that is not imported yet comes with its import.
        apply: e.source ? async (view, _, from, to) => {
          view.dispatch({ changes: { from, to, insert: e.name }, selection: { anchor: from + e.name.length }, annotations: pickedCompletion.of(_) })
          const { changes = [] } = await ask({ help: 'word', script, pos: context.pos, name: e.name, source: e.source, data: e.data }), end = Math.max(0, ...changes.map(c => c.to))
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
  const written = new Compartment(), view = new EditorView({
    parent,
    extensions: [
      lineNumbers(), history(), bracketMatching(), closeBrackets(), indentOnInput(), indentUnit.of('  '), lintGutter(), written.of(language), syntaxHighlighting(classHighlighter),
      ask ? [hover, autocompletion({ override: [propose] })] : [], keymap.of([...closeBracketsKeymap, ...defaultKeymap, ...historyKeymap, ...completionKeymap, indentWithTab]),
      EditorView.contentAttributes.of({ 'aria-label': label, spellcheck: 'false' }), EditorView.updateListener.of(u => { if (u.docChanged) changed() }),
    ],
  })
  const place = ({ line, column }) => { const l = view.state.doc.line(Math.min(Math.max(1, line), view.state.doc.lines)); return Math.min(l.from + column - 1, l.to) }
  return {
    get text() { return view.state.doc.toString() },
    set text(insert) { view.dispatch({ changes: { from: 0, to: view.state.doc.length, insert } }) },
    set language(language) { view.dispatch({ effects: written.reconfigure(language) }) },
    /** Shows mistakes where they are. */
    mark(list) { view.dispatch(setDiagnostics(view.state, list.map(m => { const from = place(m), word = view.state.wordAt(from); return { from, to: word && word.from === from ? word.to : Math.min(from + 1, view.state.doc.length), severity: m.level, message: m.text } }))) },
    /** The column where the words of a line begin. */
    first(line) { const l = view.state.doc.line(Math.min(Math.max(1, line), view.state.doc.lines)); return l.text.length - l.text.trimStart().length + 1 },
    /** Brings a place into sight, and leaves the keys where they are. */
    show(m) { view.dispatch({ effects: EditorView.scrollIntoView(place(m), { y: 'center' }) }) },
    go(m) { const from = place(m); view.dispatch({ selection: { anchor: from }, effects: EditorView.scrollIntoView(from, { y: 'center' }) }); view.focus() },
  }
}

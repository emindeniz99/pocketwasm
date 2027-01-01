// Monaco, the editor of VS Code, with the members that editor.js of the event panel gives. It knows nothing of a script by itself: ask says all, for both editors the same.
import 'monaco-editor/features/register.all'
import 'monaco-editor/languages/definitions/javascript/register'
import 'monaco-editor/languages/definitions/lua/register'
import 'monaco-editor/languages/definitions/typescript/register'
import { MarkerSeverity, editor, languages } from 'monaco-editor/editor/editor.api'
import { StandaloneServices } from 'monaco-editor/editor/standalone/browser/standaloneServices'
import { IStorageService } from 'monaco-editor/platform/storage/common/storage'

const beside = (file) => new URL(file, import.meta.url).href, names = { js: 'javascript', ts: 'typescript', lua: 'lua' }, all = Object.values(names), Kind = languages.CompletionItemKind
const kinds = { function: Kind.Function, method: Kind.Method, property: Kind.Property, variable: Kind.Variable, interface: Kind.Interface, type: Kind.Interface, class: Kind.Class, keyword: Kind.Keyword }
globalThis.MonacoEnvironment = { getWorker: () => new Worker(beside('monaco-worker.js'), { type: 'module' }) }
await new Promise((yes, no) => document.head.append(Object.assign(document.createElement('link'), { rel: 'stylesheet', href: beside('monaco.css'), onload: yes, onerror: () => no(new Error('monaco.css did not load')) })))

// Beside the words stand their descriptions, on a phone in one line, and six words and not twelve: more would lie over the line that somebody writes. Monaco has no settings for that but the place where it keeps what somebody chose.
const chosen = StandaloneServices.get(IStorageService), isPhone = matchMedia('(max-width: 760px)').matches
chosen.store('expandSuggestionDocs', !isPhone, 0, 0)
if (isPhone) chosen.store('suggestWidget.size/vs.editor.ICodeEditor/false', '{"width":340,"height":144}', 0, 0)

// The lists of Monaco are fixed to the window, and Safari fixes them to the beginning of the page while its keyboard is open. In other browsers this is 0.
// While the page moves, Safari is still on its way, and its numbers are right a tenth of a second later. Monaco puts a list to its line only when it draws, and a page that moves is no reason for it.
let later
const measure = () => { const v = visualViewport; document.documentElement.style.setProperty('--behind', v.offsetTop - (v.pageTop - scrollY) + 'px') }
const follow = () => { measure(); clearTimeout(later); later = setTimeout(() => { measure(); for (const one of editor.getEditors()) one.render(true) }, 100) }
for (const what of ['resize', 'scroll']) visualViewport?.addEventListener(what, follow)
addEventListener('scroll', follow)

export function monaco(parent, label, changed, ask, language) {
  // The colours of the page: a theme of Monaco takes #rrggbb only.
  const host = document.createElement('div'), pen = document.createElement('canvas').getContext('2d')
  host.className = 'monaco'; parent.append(host)
  const style = getComputedStyle(host), colour = (css) => { pen.fillStyle = css; pen.fillRect(0, 0, 1, 1); return '#' + [...pen.getImageData(0, 0, 1, 1).data.slice(0, 3)].map(n => n.toString(16).padStart(2, '0')).join('') }
  const paint = () => { const back = colour(style.backgroundColor), isDark = parseInt(back.slice(3, 5), 16) < 128; editor.defineTheme('page', { base: isDark ? 'vs-dark' : 'vs', inherit: true, rules: [], colors: { 'editor.background': back } }) }
  // The button in the head of the page, or the system, goes to dark.
  paint(); new MutationObserver(paint).observe(document.documentElement, { attributes: true, attributeFilter: ['data-theme'] })
  const model = (text, language) => editor.createModel(text, names[language])
  const view = editor.create(host, {
    model: model('', language), theme: 'page', ariaLabel: label, automaticLayout: true, fontFamily: style.fontFamily, fontSize: parseFloat(style.fontSize), lineHeight: 1.5, tabSize: 2, minimap: { enabled: false }, wordWrap: 'on', scrollBeyondLastLine: false, fixedOverflowWidgets: true, padding: { top: 10, bottom: 10 },
    lineNumbersMinChars: 3, folding: false, glyphMargin: false, stickyScroll: { enabled: false }, wordBasedSuggestions: 'off', overviewRulerLanes: 0, scrollbar: { alwaysConsumeMouseWheel: false }, unicodeHighlight: { ambiguousCharacters: false },
  })

  // It measures the letters once. When those of the page come later, its lines would be wider than the field.
  document.fonts.load(`${style.fontSize} ${style.fontFamily}`).then(() => editor.remeasureFonts(), () => { })

  // Monaco looks for room below a line with the place of the line in the whole page. Far down in a page it finds none, and puts the list above, where it lies over the line when there is no room either. Then it goes below.
  let lists, over
  const watch = new MutationObserver(() => {
    const list = lists.querySelector('.suggest-widget.visible')?.getBoundingClientRect(), at = view.getScrolledVisiblePosition(view.getPosition()), was = over; over = 0
    if (list && at) { const line = host.getBoundingClientRect().top + at.top, top = list.top - was; if (top < line + at.height && top + list.height > line) over = Math.ceil(line + at.height - top) }
    if (over !== was) lists.style.setProperty('--over', over + 'px')
  })
  // Another text gets another view inside, with lists of its own, and an editor at its end has none.
  const look = () => { watch.disconnect(); over = 0; lists = host.querySelector('.overflowingContentWidgets'); if (lists) watch.observe(lists, { attributes: true, childList: true, subtree: true }) }
  look(); view.onDidChangeModel(look)

  const job = (model, position, help) => ({ help, script: model.getValue(), pos: model.getOffsetAt(position) }), split = (text = '') => { const [how, ...says] = text.split('\n'); return [how, says.join('\n')] }
  const providers = [
    languages.registerCompletionItemProvider(all, {
      triggerCharacters: ['.', ':', '"', "'"],
      async provideCompletionItems(model, position) {
        const { startColumn, endColumn } = model.getWordUntilPosition(position), of = job(model, position, 'words'), { entries = [] } = await ask(of)
        return { suggestions: entries.map(e => ({ label: e.name, insertText: e.name, kind: kinds[e.kind] ?? Kind.Text, sortText: (e.global ? '1' : '0') + e.name, range: { startLineNumber: position.lineNumber, endLineNumber: position.lineNumber, startColumn, endColumn }, of })) }
      },
      async resolveCompletionItem(item) { const [detail, documentation] = split((await ask({ ...item.of, help: 'word', word: item.label })).text); return { ...item, detail, documentation } },
    }),
    languages.registerHoverProvider(all, { async provideHover(model, position) { const { text } = await ask(job(model, position, 'what')); if (!text) return null; const [how, says] = split(text); return { contents: [{ value: '```typescript\n' + how + '\n```' }, { value: says }] } } }),
    languages.registerSignatureHelpProvider(all, {
      signatureHelpTriggerCharacters: ['(', ','],
      async provideSignatureHelp(model, position) {
        const { before, wants, after, now, text } = await ask(job(model, position, 'call'))
        return wants?.length ? { value: { signatures: [{ label: before + wants.join(', ') + after, documentation: text, parameters: wants.map(label => ({ label })) }], activeSignature: 0, activeParameter: now }, dispose() { } } : null
      },
    }),
    view.onDidChangeModelContent(changed),
  ]
  const place = ({ line, column }) => ({ lineNumber: line, column })
  return {
    get text() { return view.getValue() },
    set text(text) { view.executeEdits('page', [{ range: view.getModel().getFullModelRange(), text }]) },
    set language(language) { editor.setModelLanguage(view.getModel(), names[language]) },
    open(text, language) { const old = view.getModel(); view.setModel(model(text, language)); old.dispose() },
    mark(list) { const m = view.getModel(); editor.setModelMarkers(m, 'page', list.map(({ line, column, length = 0, text }) => { const from = m.getOffsetAt(place({ line, column })), end = length ? m.getPositionAt(from + length) : { lineNumber: line, column: m.getWordAtPosition(place({ line, column }))?.endColumn ?? column + 1 }; return { startLineNumber: line, startColumn: column, endLineNumber: end.lineNumber, endColumn: end.column, message: text, severity: MarkerSeverity.Error } })) },
    first(line) { return view.getModel().getLineFirstNonWhitespaceColumn(line) || 1 },
    show(m) { view.revealPositionInCenterIfOutsideViewport(place(m)) },
    get at() { const p = view.getPosition(); return { line: p.lineNumber, column: p.column } },
    set at(m) { const model = view.getModel(), end = model.getPositionAt(model.getOffsetAt(place(m)) + (m.length ?? 0)); view.setSelection({ startLineNumber: m.line, startColumn: m.column, endLineNumber: end.lineNumber, endColumn: end.column }); view.revealPositionInCenter(place(m)) },
    focus() { view.focus() },
    end() { for (const p of providers) p.dispose(); view.getModel().dispose(); view.dispose(); host.remove() },
  }
}

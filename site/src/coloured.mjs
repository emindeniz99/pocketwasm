// A piece of code as HTML with its colours, for the front page and for the page of the events. The names of the colours are in public/look/page.css.
export const plain = text => text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
const NOTE = { lua: '--', py: '#' }, WORDS = { ts: 'using|public|sealed|partial|class|static|int|number|void|string|get|private|set|if|throw|new|const|function|return|try|catch|let|while|true|false', lua: 'local|function|end|if|then|and|or|return', py: 'def|global|if|else|and|return|str' }, escaped = text => text.replace(/[[\]]/g, '\\$&')
/** [[25]] is a value with a mark. marks: another pair than these two. language: lua or py; all others have the words of TypeScript, JavaScript and C#. */
export function coloured(code, [begin, end] = ['[[', ']]'], language = 'ts') {
  const what = new RegExp(`(${escaped(begin)}.*?${escaped(end)})|(${NOTE[language] ?? '//'}.*$)|(\`[^\`]*\`|"[^"]*"|'[^']*')|\\b(${WORDS[language] ?? WORDS.ts})\\b|\\b(\\d+(?:\\.\\d+)?)\\b`, 'g')
  return code.split('\n').map(line => {
    let out = '', from = 0
    for (const m of line.matchAll(what)) {
      const [all, mark, note, text, word] = m
      out += plain(line.slice(from, m.index)) + (mark ? `<mark>${plain(mark.slice(begin.length, -end.length))}</mark>` : `<i class="${note ? 'note' : text ? 'text' : word ? 'word' : 'number'}">${plain(all)}</i>`); from = m.index + all.length
    }
    return out + plain(line.slice(from))
  }).join('\n')
}

// A piece of code as HTML with its colours, for the front page and for the page of the events. The names of the colours are in public/look/page.css.
export const plain = text => text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')
const WORDS = /(\/\/.*$)|(`[^`]*`|"[^"]*"|'[^']*')|\b(using|public|sealed|partial|class|int|void|string|get|private|set|if|throw|new|const|function|return|try|catch|let|while|true)\b|\b(\d+(?:\.\d+)?)\b/, escaped = text => text.replace(/[[\]]/g, '\\$&')
/** [[25]] is a value with a mark. marks: another pair than these two. */
export function coloured(code, [begin, end] = ['[[', ']]']) {
  const what = new RegExp(`(${escaped(begin)}.*?${escaped(end)})|${WORDS.source}`, 'g')
  return code.split('\n').map(line => {
    let out = '', from = 0
    for (const m of line.matchAll(what)) {
      const [all, mark, note, text, word] = m
      out += plain(line.slice(from, m.index)) + (mark ? `<mark>${plain(mark.slice(begin.length, -end.length))}</mark>` : `<i class="${note ? 'note' : text ? 'text' : word ? 'word' : 'number'}">${plain(all)}</i>`); from = m.index + all.length
    }
    return out + plain(line.slice(from))
  }).join('\n')
}

// What an editor can say of Lua without a language server: the names of files in LuaCATS, such as those that Unity writes for scripts, with their descriptions, the words of Lua, and the names in the script itself. It knows no types: what a variable is stays open.
import globals from './globals.d.lua'

const own = 'and break do else elseif end false for function global goto if in local nil not or repeat return then true until while'.split(' ')

/** { "stage.move": { kind, text } } of such files. */
function names(files) {
  const all = {}
  for (const file of files) {
    let says = [], types = {}, gives = [], fields = [], itself
    const others = {}
    const put = (name, kind, how, more) => { all[name] ??= { kind, text: [how, ...says].join('\n'), ...more } }
    for (const line of file.split('\n')) {
      const [, word, rest] = /^---@(\w+)\s*(.*)$/.exec(line) ?? []
      if (word === 'param') { const [, name, type] = /^(\S+?\??)\s+(.*)$/.exec(rest); types[name.replace('?', '')] = `${name}: ${others[type] ?? type}` }
      else if (word === 'return') gives.push(rest)
      else if (word === 'type') itself = rest
      else if (word === 'field') fields.push(/^(\S+)\s+(.*)$/.exec(rest)?.slice(1) ?? [rest, 'any'])
      else if (word === 'alias') { const [, name, type] = /^(\w+)\s+(.*)$/.exec(rest); others[name] = type }
      else if (word) { /* a class, or a hint for a language server */ }
      else if (line.startsWith('---')) says.push(line.slice(3))
      else {
        const [, called, wants] = /^function ([\w.]+)\((.*?)\)/.exec(line) ?? [], [, table] = /^([\w.]+) = /.exec(line) ?? []
        if (called) { const all = wants ? wants.split(', ').map(n => types[n] ?? n) : [], after = `)${gives.length ? ': ' + gives.join(', ') : ''}`; put(called, 'function', `${called}(${all.join(', ')}${after}`, { before: called + '(', wants: all, after }) }
        if (table) { put(table, 'variable', itself ? `${table}: ${itself}` : table); says = []; for (const [name, type] of fields) put(`${table}.${name}`, 'property', `${table}.${name}: ${type}`) }
        says = []; types = {}; gives = []; fields = []; itself = undefined
      }
    }
  }
  return all
}

export function lua(files) {
  const known = names([...files, globals]), before = (script, pos) => /(?:([\w.]+)[.:])?(\w*)$/.exec(script.slice(script.lastIndexOf('\n', pos - 1) + 1, pos))
  // Whether a place is in a text or in a comment, as far as its line says.
  const isText = (line) => /^(?:[^"'-]|"(?:[^"\\]|\\.)*"|'(?:[^'\\]|\\.)*'|-(?!-))*(?:"(?:[^"\\]|\\.)*$|'(?:[^'\\]|\\.)*$|--)/.test(line)
  return {
    words({ script, pos }) {
      const [, of, word] = before(script, pos), at = pos - word.length
      if (/["']/.test(script[at - 1]) || isText(script.slice(script.lastIndexOf('\n', at - 1) + 1, at))) return { entries: [] }
      if (of) return { entries: Object.entries(known).filter(([n]) => n.startsWith(of + '.') && !n.includes('.', of.length + 1)).map(([n, { kind }]) => ({ name: n.slice(of.length + 1), kind: kind === 'function' ? 'method' : kind })) }
      const here = new Set([...script.matchAll(/(?<![\w.:])[A-Za-z_]\w*/g)].filter(m => m.index !== at).map(m => m[0]))
      return { entries: [...Object.keys(known).filter(n => !n.includes('.')).map(name => ({ name, kind: known[name].kind, global: true })), ...own.map(name => ({ name, kind: 'keyword', global: true })), ...[...here].filter(n => !own.includes(n) && !known[n]).map(name => ({ name, kind: 'variable' }))] }
    },
    word({ script, pos, word }) { const [, of] = before(script, pos); return { text: known[of ? `${of}.${word}` : word]?.text } },
    what({ script, pos }) {
      const from = pos - /[\w.]*$/.exec(script.slice(0, pos))[0].length, to = pos + /^\w*/.exec(script.slice(pos))[0].length, one = known[script.slice(from, to)]
      return one ? { text: one.text, from, to } : {}
    },
    // Back from the place to the bracket that is open there. Texts and comments are blank for that.
    call({ script, pos }) {
      const text = script.slice(0, pos).replace(/--.*|"(?:[^"\\\n]|\\.)*"|'(?:[^'\\\n]|\\.)*'/g, t => ' '.repeat(t.length))
      for (let i = pos - 1, now = 0, open = 0; i >= 0; i--) {
        if (')}]'.includes(text[i])) open++
        else if ('({['.includes(text[i]) && open-- === 0) { const one = text[i] === '(' && known[/[\w.]*$/.exec(text.slice(0, i))[0]]; return one?.wants ? { ...one, now: one.wants.at(-1)?.startsWith('...') ? Math.min(now, one.wants.length - 1) : now } : {} }
        else if (text[i] === ',' && open === 0) now++
      }
      return {}
    },
  }
}

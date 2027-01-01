// What tools/run says, one fact in a line, "result: 5". A line without such a word goes on with the one before.
export function facts(said) {
  const r = []
  for (const line of said.replace(/\n$/, '').split('\n')) { const [, name, text] = /^(prints|calls|result|cost|error|wrong|waits|wants|has): (.*)$/s.exec(line) ?? []; if (name) r.push({ name, text }); else if (r.length) r.at(-1).text += '\n' + line; else r.push({ name: 'error', text: line }) }
  return r
}

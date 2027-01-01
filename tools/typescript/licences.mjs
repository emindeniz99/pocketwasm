// cargo metadata ... | licences.mjs "WHAT cargo tree SAYS": LICENSES.txt, the notices for typescript.wasm: each crate in it with its licence and who has the rights, then each licence once.
import fs from 'node:fs'
import path from 'node:path'

const linked = new Set(process.argv[2].split('\n').filter(l => l && !l.includes('(proc-macro)')).map(l => l.split(' ').slice(0, 2).join(' ')))
const all = JSON.parse(fs.readFileSync(0, 'utf8')).packages.filter(p => p.source && linked.has(`${p.name} v${p.version}`)).sort((a, b) => a.name.localeCompare(b.name, 'en') || a.version.localeCompare(b.version, 'en'))
const read = (p) => { const folder = path.dirname(p.manifest_path); return fs.readdirSync(folder).filter(f => /^(licen[cs]e|copying|notice|copyright)/i.test(f)).sort().filter(f => fs.statSync(path.join(folder, f)).isFile()).map(f => fs.readFileSync(path.join(folder, f), 'utf8').replaceAll('\r', '')) }
// The one that we take where a crate leaves the choice.
const taken = (l) => /unicode/i.test(l) && /MIT/.test(l) ? 'MIT AND Unicode-3.0' : /MIT/.test(l) ? 'MIT' : /BSL-1\.0/.test(l) ? 'BSL-1.0' : l
const texts = { MIT: null, 'Apache-2.0': null, 'Unicode-3.0': null, 'BSD-3-Clause': null, 'BSL-1.0': null }
const marks = { MIT: /Permission is hereby granted, free of charge, to any person obtaining a copy\s+of this software and associated/, 'Apache-2.0': /TERMS AND CONDITIONS FOR USE, REPRODUCTION/, 'Unicode-3.0': /UNICODE LICENSE V3/, 'BSD-3-Clause': /Redistributions in binary form must reproduce/, 'BSL-1.0': /Boost Software License - Version 1\.0/ }
const out = ['typescript.wasm holds the code of these crates. It was made by build.sh of tools/typescript, and says nothing in the name of their authors.', '']
for (const p of all) {
  const mine = read(p)
  // It is a part of Sentry's sourcemap, and came without the file.
  if (p.name === 'swc_sourcemap' && !mine.length) mine.push(fs.readFileSync(new URL('sourcemap-LICENSE', import.meta.url), 'utf8'))
  for (const [name, mark] of Object.entries(marks)) texts[name] ??= mine.find(t => mark.test(t) && (name === 'Apache-2.0' || !marks['Apache-2.0'].test(t))) ?? null
  const rights = [...new Set(mine.flatMap(t => t.split('\n')).map(l => l.trim()).filter(l => /^(copyright|\(c\)|©)/i.test(l) && /\d{4}|authors|contributors|developers/i.test(l) && !/\[yyyy\]|\{yyyy\}|license|"/i.test(l)))]
  out.push(`${p.name} ${p.version}, ${taken(p.license ?? '')}, ${p.repository ?? 'crates.io'}`, ...(rights.length ? rights : [`Copyright (c) ${p.authors.map(a => a.replace(/ *<.*>/, '')).join(', ') || 'the authors of ' + p.name}`]).map(l => '    ' + l))
}
for (const [name, text] of Object.entries(texts)) {
  if (!text) throw new Error(`no text of ${name} is there`)
  out.push('', `---- ${name}`, '', text.trim())
}
const unknown = all.filter(p => !taken(p.license ?? '').split(' AND ').every(l => texts[l]))
if (unknown.length) throw new Error('another licence: ' + unknown.map(p => `${p.name} ${p.license}`).join(', '))
console.log(out.join('\n'))

// The texts of the panel in other languages: languages/NAME.json here, and one in the folder of the game for its templates. The English text is the key; "" is the name of the language.
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { examples } from '../settings.mjs'
const here = path.dirname(fileURLToPath(import.meta.url)), text = (...p) => fs.readFileSync(path.join(...p), 'utf8')

export function languages(game) {
  const all = {}
  for (const folder of [path.join(here, 'languages'), path.join(game, 'languages')]) if (fs.existsSync(folder)) for (const f of fs.readdirSync(folder).filter(f => f.endsWith('.json')).sort()) Object.assign(all[f.slice(0, -5)] ??= {}, JSON.parse(text(folder, f)))
  return all
}

/** What each language still lacks. */
export function untranslated(game) {
  const wanted = new Set()
  for (const f of [['page/page.js'], ['../settings.mjs'], ['../failures.mjs']]) for (const [, one] of text(here, ...f).matchAll(/(?<![\w.])(?:t|bad|says)\((?:passed \? |made \? |all \? )?'((?:[^'\\]|\\.)+)'/g)) wanted.add(one)
  // The second text of a choice, and what stands in a list of mistakes.
  for (const [, one] of text(here, 'page/page.js').matchAll(/ [?:] '([A-Z{][^']*[a-z.])'/g)) wanted.add(one)
  for (const [, one] of text(here, '../settings.mjs').matchAll(/'(has to be [^']+)'/g)) wanted.add(one)
  for (const [, one] of text(here, '../failures.mjs').matchAll(/, '([A-Z][^']*[.?])'\]/g)) wanted.add(one)
  const body = text(here, 'page/index.html').replace(/^[^]*<body>/, '')
  for (const [, one] of body.matchAll(/>([^<>]*[A-Za-z][^<>]*)</g)) wanted.add(one.trim())
  for (const [, one] of body.matchAll(/aria-label="([^"]+)"/g)) wanted.add(one)
  const schema = (s) => { if (s.title) wanted.add(s.title); if (s.says) wanted.add(s.says); if (s.description) wanted.add(s.description); for (const one of [...Object.values(s.properties ?? {}), ...(s.items ? [s.items] : [])]) schema(one); for (const one of s.enum ?? []) wanted.add(one)
    // Things are counted: 1 gem, 2 gems.
    if (s.properties?.count) for (const one of s.properties.kind?.enum ?? []) wanted.add(one + 's') }
  for (const f of fs.readdirSync(path.join(game, 'templates')).filter(f => f.endsWith('.schema.json'))) { const one = JSON.parse(text(game, 'templates', f)); schema(one); for (const e of examples(one)) wanted.add(e) }
  // Names that stay as they are.
  for (const same of ['start', 'game.d.ts', 'MB']) wanted.delete(same)
  return Object.fromEntries(Object.entries(languages(game)).filter(([k]) => k !== 'en').map(([k, all]) => [k, [...wanted].filter(w => all[w] === undefined)]))
}

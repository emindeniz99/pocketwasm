// The guides of the site out of the Markdown of the repository, which is their only place. Nothing that this writes is in git.
//   node sync.mjs           writes src/content/docs/docs for Starlight, into public each guide as Markdown, llms.txt and the pictures of guides, and src/words.json, what the front page says
//   node sync.mjs --check   writes nothing, and ends with 1 when a guide is missing, a new .md file stands in no list, a link points at nothing, or the front page cannot find a number or a piece of code that it shows. Needs no package.
import { execFileSync } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { groups, guides, out } from './guides.mjs'
import { address, base } from './where.mjs'

const here = path.dirname(fileURLToPath(import.meta.url)), root = path.join(here, '..'), github = 'https://github.com/emindeniz99/pocketwasm/'
let words
const problems = [], bySource = new Map(guides.map(g => [g.source, g])), pictures = new Map()
const read = file => fs.readFileSync(path.join(root, file), 'utf8').replace(/\r\n/g, '\n')

/** What is no code goes through change, line by line with its number. Code inside of a line is a sign there, and comes back behind it: a link can have code in its name. */
function outsideCode(text, change) {
  let fence = ''
  return text.split('\n').map((line, i) => {
    const [, mark] = /^\s*(`{3,}|~{3,})/.exec(line) ?? []
    if (mark && (!fence || line.trim() === fence)) { fence = fence ? '' : mark; return line }
    if (fence) return line
    const code = [], text = line.replace(/(`+)(?!`).*?[^`]\1(?!`)/g, all => `\0${code.push(all) - 1}\0`)
    return change(text, i + 1).replace(/\0(\d+)\0/g, (_, n) => code[n])
  }).join('\n')
}

/** The names of the headings of a file as GitHub makes them, and those that the file gives itself. */
const anchors = new Map()
function anchorsOf(file) {
  if (!anchors.has(file)) {
    const all = new Set(), seen = {}
    let isCode = false
    for (const line of read(file).split('\n')) {
      if (/^\s*```/.test(line)) isCode = !isCode
      const [, heading] = !isCode && /^#+\s+(.*)/.exec(line) || []
      for (const [, id] of line.matchAll(/<a id="([^"]+)"/g)) all.add(id)
      if (!heading) continue
      const name = heading.trim().replace(/\[([^\]]*)\]\([^)]*\)/g, '$1').toLowerCase().replace(/[^\p{L}\p{N}\p{M}_\- ]/gu, '').replace(/ /g, '-')
      all.add(seen[name] ? `${name}-${seen[name]}` : name); seen[name] = (seen[name] ?? 0) + 1
    }
    anchors.set(file, all)
  }
  return anchors.get(file)
}

/** The text of a guide with links that work elsewhere: to another guide by `page`, a picture by `picture`, and all else to GitHub. */
function linked(source, page, picture) {
  return outsideCode(read(source), (part, line) => part.replace(/(!?)(\[(?:[^\[\]]|\[[^\]]*\])*\]\()([^\s)]+)\)/g, (all, isPicture, before, target) => {
    // [![picture](a.png)](b.md): the one inside first.
    before = before.replace(/(!\[[^\]]*\]\()([^\s)]+)\)/, (_, b, t) => `${b}${picture(beside(source, t, line))})`)
    if (/^[a-z][a-z\d+.-]*:/i.test(target)) return `${isPicture}${before}${target})`
    const [file, anchor] = target.split('#'), to = file ? beside(source, file, line) : source
    if (anchor && to.endsWith('.md') && fs.existsSync(path.join(root, to)) && !anchorsOf(to).has(decodeURIComponent(anchor))) problems.push(`${source}:${line}: no such heading: ${target}`)
    if (!file) return all
    if (isPicture) return `!${before}${picture(to)})`
    const guide = bySource.get(to), isFolder = fs.statSync(path.join(root, to), { throwIfNoEntry: false })?.isDirectory()
    return before + (guide ? page(guide) : `${github}${isFolder ? 'tree' : 'blob'}/main/${encodeURI(to)}`) + (anchor ? '#' + anchor : '') + ')'
  }))
}
function beside(source, target, line) {
  const to = path.posix.normalize(path.posix.join(path.posix.dirname(source), decodeURI(target))).replace(/\/$/, '')
  if (to.startsWith('..') || !fs.existsSync(path.join(root, to))) problems.push(`${source}:${line}: a link to nothing: ${target}`)
  return to
}
function keep(file) {
  const name = path.posix.basename(file)
  if (pictures.has(name) && pictures.get(name) !== file) problems.push(`two pictures of guides have the name ${name}: ${file} and ${pictures.get(name)}`)
  pictures.set(name, file)
  return `docs/pictures/${name}`
}

/** A guide as a file for agents: the Markdown of the repository, and its links with whole addresses. */
const plain = guide => linked(guide.source, g => `${address}docs/${g.slug}.md`, file => address + keep(file)).trimEnd() + '\n'

/** A guide for Starlight, which makes the title out of `title`. */
function page(guide) {
  const all = linked(guide.source, g => `${base}docs/${g.slug}/`, file => base + keep(file)), [, title] = /^# (.*)\n/.exec(all) ?? []
  if (!title) problems.push(`${guide.source}: the first line is no title`)
  let isCode = false
  const text = all.slice(all.indexOf('\n') + 1).split('\n').map(line => {
    const [, blanks, , words] = /^(\s*)(```)(.*)$/.exec(line) ?? []
    if (words === undefined) return line
    isCode = !isCode
    if (!isCode) return line
    // "csharp Assets/Shop.cs" names a file, "sh run server" says to test/Pages how to run it.
    const [language, ...rest] = words.trim().split(/\s+/)
    return `${blanks}\`\`\`${language || 'text'}${rest.length && /[./]/.test(rest[0]) ? ` title="${rest.join(' ')}"` : ''}`
  }).join('\n')
  // A browser takes List<Item> in a sentence for a tag and shows List.
  outsideCode(all.replace(/<!--[^]*?-->/g, c => c.replace(/[^\n]/g, '')), (part, line) => { for (const [, name] of part.matchAll(/<([A-Za-z][\w.-]*)(?=[\s>/,<]|$)/g)) if (!/^(a|b|i|br|img|p|div|span|sup|sub|kbd|code|details|summary|table|thead|tbody|tr|td|th|picture|source|video|center)$/i.test(name)) problems.push(`${guide.source}:${line}: <${name}> outside of code disappears from the page: put it into backticks`); return part })
  return [
    '---', `title: ${JSON.stringify(title?.replace(/`/g, '') ?? '')}`, `description: ${JSON.stringify(guide.about)}`, `editUrl: ${github}edit/main/${guide.source}`,
    'head:', '  - tag: link', `    attrs: { rel: alternate, type: text/markdown, href: ${address}docs/${guide.slug}.md }`, '---', '', text.trim(), '',
  ].join('\n')
}

/** All guides in a list, the page docs/. */
const index = () => ['---', 'title: Guides', 'description: All guides of PocketWasm, for who plans events, makes games or writes plugins.', 'editUrl: false', '---', '',
  ...groups.flatMap(g => [`## ${g.label}`, '', ...g.guides.map(one => `- [${one.title}](${base}docs/${one.slug}/): ${one.about}`), '']),
  `Something is missing or wrong? [Ask on GitHub Issues](${github}issues).`, ''].join('\n')

/** What agents read first: https://llmstxt.org. */
function llms() {
  const agents = guides.find(g => g.slug === 'for-agents'), line = g => `- [${g.title}](${address}docs/${g.slug}.md): ${g.about}`
  return ['# PocketWasm', '', `> ${words.top.lead}`, '', `An engine for WebAssembly in safe C#, for Unity in the latest version of each line, 2021.3, 2022.3, 6000.0 and later, and for .NET. MIT licence. There is no release yet: one installs it from ${github.slice(0, -1)}.`, '',
    '## Read this first', '', line(agents), '', ...groups.flatMap(g => [`## ${g.label}`, '', ...g.guides.filter(one => one !== agents).map(line), '']),
    '## Optional', '', `- [All guides in one file](${address}llms-full.txt)`, `- [Decisions](${github}blob/main/docs/decisions.md): what is settled in the engine, and why`, `- [How the core works](${github}blob/main/docs/how-it-works.md)`, `- [Issues](${github}issues): the only place for questions`, ''].join('\n')
}
const all = () => [`# PocketWasm, all guides\n\nEach guide is also a file of its own. The list: ${address}llms.txt\n`, ...guides.map(g => `<!-- ${address}docs/${g.slug}.md -->\n\n${plain(g)}`)].join('\n---\n\n')

for (const { source } of guides) if (!fs.existsSync(path.join(root, source))) { console.error(`${source}: guides.mjs names it, and it is not there`); process.exit(1) }
try { ({ words } = await import('./src/words.mjs')) } catch (e) { console.error('the front page: ' + e.message); process.exit(1) }
const files = execFileSync('git', ['-C', root, 'ls-files', '-co', '--exclude-standard', '*.md'], { encoding: 'utf8' }).split('\n').filter(f => f && fs.existsSync(path.join(root, f)))
const left = Object.keys(out), isOut = f => left.some(o => o === f || o.endsWith('/') && f.startsWith(o))
for (const f of files) if (!bySource.has(f) && !isOut(f)) problems.push(`${f} is neither a guide nor left out with a reason: site/guides.mjs`)
for (const o of left) if (!files.some(f => f === o || o.endsWith('/') && f.startsWith(o))) problems.push(`site/guides.mjs leaves out ${o}, and it is not there`)
for (const s of bySource.keys()) if (isOut(s)) problems.push(`${s} is a guide and left out`)
const slugs = guides.map(g => g.slug); for (const s of slugs) if (slugs.indexOf(s) !== slugs.lastIndexOf(s) || !/^[a-z0-9-]+$/.test(s)) problems.push(`the address ${s} is there twice, or no address`)
for (const g of guides) if (g.about.length < 40 || g.about.length > 160) problems.push(`${g.slug}: search engines show 40 to 160 letters, and its sentence has ${g.about.length}`)
const pages = new Map([['index', index()], ...guides.map(g => [g.slug, page(g)])])
for (const g of guides) plain(g)
if (problems.length) { console.error([...new Set(problems)].join('\n')); process.exit(1) }
if (process.argv.includes('--check')) console.log(`site: ${guides.length} guides, ${left.length} names left out, all links lead somewhere`)
else {
  const to = path.join(here, 'src/content/docs/docs'), open = path.join(here, 'public'), images = path.join(open, 'docs/pictures')
  for (const old of [to, path.join(open, 'docs')]) fs.rmSync(old, { recursive: true, force: true })
  for (const one of [to, images]) fs.mkdirSync(one, { recursive: true })
  for (const [name, text] of pages) fs.writeFileSync(path.join(to, name + '.md'), text)
  for (const [name, file] of pictures) fs.copyFileSync(path.join(root, file), path.join(images, name))
  for (const g of guides) fs.writeFileSync(path.join(open, 'docs', g.slug + '.md'), plain(g))
  fs.writeFileSync(path.join(open, 'llms.txt'), llms()); fs.writeFileSync(path.join(open, 'llms-full.txt'), all())
  fs.writeFileSync(path.join(here, 'src/words.json'), JSON.stringify(words, null, 1))
  console.log(`site: ${pages.size} pages and ${pictures.size} pictures`)
}

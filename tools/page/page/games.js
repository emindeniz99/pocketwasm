// Beside the games of the sample Script Games: the editor of this page in the place of the plain field, the current texts of the games with one in TypeScript, and a script that somebody shares by its address. It changes scriptPage of WebPage~/page.js, and runs before the games are there.
import { fromAddress, own, share } from './address.js'
import { fills, home, isApp } from './full.js'
import { writer } from './writer.js'

const page = window.scriptPage, beside = (file) => new URL(file, import.meta.url).href, make = (name, props = {}, ...inside) => { const e = Object.assign(document.createElement(name), props); e.append(...inside); return e }
const language = (name) => /\.(js|ts|lua)$/.exec(name)?.[1] ?? 'js'
// What build.mjs put into the page: { texts, made }, the texts of the games by their names, and for each one in TypeScript what an engine runs, so that the first look at it needs no compiler. A page without it has the texts of its build.
const kit = JSON.parse(document.getElementById('texts')?.textContent ?? '{"texts":{},"made":{}}')

const inside = make('div', { className: 'writer' }), said = make('span', { className: 'quiet', role: 'status' }), share_ = make('button', { type: 'button', className: 'btn line slim', textContent: 'Share' }), start = make('button', { type: 'button', className: 'btn slim', textContent: 'Play it' }), shared = make('div', { className: 'shared', hidden: true }, make('span', { textContent: 'Somebody shared this script. Read it, then' }), start)
const script = writer(inside, { label: 'The script of the game', types: { ts: [beside('stage.d.ts'), beside('world.d.ts'), beside('state.d.ts')], lua: [beside('stage.d.lua'), beside('world.d.lua'), beside('state.d.lua')] }, changed: () => { said.textContent = ''; page.changed() } })
const paper = document.getElementById('paper'), tool = document.querySelector('.gm')?.parentElement, wanted = new URLSearchParams(location.search).get('game')
// A script that somebody shared is told above the game, for on a phone the script stands below it.
if (tool) {
  document.querySelector('.who').before(shared)
  paper.replaceChildren(inside, make('div', { className: 'bar' }, script.choice)); document.querySelector('.under').append(share_, said)
  // The whole screen, and the home screen of a phone: each game has a manifest of its own, for it begins with the game that was open then, ?game=NAME.
  const view = fills(document.getElementById('screen'), document.querySelector('.says'), document.getElementById('message'))
  home(tool); if (isApp) view.whole()
} else { // The page of the sample as it is, where somebody put the folder editor beside a build.
  paper.classList.add('better'); document.querySelector('header').append(shared)
  paper.replaceChildren(inside, make('div', { className: 'foot' }, share_, said, script.choice))
}

// The game whose script came from somebody else and waits for the button. The game's own one plays until then.
let game, held = null
const hold = (name) => { held = name; shared.hidden = held === null || held !== game }

async function made(text, name) {
  if (language(name) !== 'ts') return text
  if (text === kit.texts[name]) return kit.made[name]
  const says = await script.check(text)
  if (says.script !== null) return says.script
  page.say(`${name} has a mistake${says.mistakes[0] ? ` in line ${says.mistakes[0].line}` : ''}. The script from before plays on.`, true)
  return null
}

// What a phone takes when somebody puts the page on the home screen: the game that is open. Safari asks for the first manifest that it sees and for no other one after that, so it gets none, and takes the title, the icon of the site and the address. navigator.standalone is there alone. All others get the manifest of the game.
const manifest = tool && !('standalone' in navigator) && document.head.appendChild(make('link', { rel: 'manifest' }))
function says(name) {
  const address = new URL(location), { name: title, short_name } = kit.names[name]
  if (manifest) manifest.href = `app/${name}.webmanifest`
  else { document.title = title; document.querySelector('meta[name=apple-mobile-web-app-title]').content = short_name }
  // The page alone begins with the first game. A script in the address is that of one game.
  if (name === Object.keys(kit.names)[0]) address.searchParams.delete('game'); else address.searchParams.set('game', name)
  if (!address.hash.startsWith(`#${name}=`)) address.hash = ''
  history.replaceState(null, '', address); own()
}

Object.assign(page, {
  read: () => script.text,
  write(text) { script.text = text },
  begin(text, name) { game = name; if (tool) says(name); hold(held); script.open(text, language(name)) },
  mark(line, column, text) { script.mark(line ? [{ line, column: column || script.first(line), level: 'error', text }] : []) },
  show(line, length) { script.at = { line, column: 1, length }; if (matchMedia('(pointer: fine)').matches) script.focus() },
  async games(built) {
    const all = { ...kit.texts, ...built, ...kit.texts }
    Object.assign(page.own, all)
    if (Object.hasOwn(all, wanted)) page.first = wanted
    if (await take()) page.first = held
    return all
  },
  async make(text, name, isNew) {
    if (name === held && text === page.own[name]) hold(null)
    if (name === held) { if (!isNew) return null; text = page.own[name] }
    try { return await made(text, name) } catch (e) { page.say(`${name} cannot become JavaScript: ${e.message}`, true); return null }
  },
})

async function take() {
  try {
    const one = await fromAddress(location.hash)
    if (!one) return false
    if (page.own[one.name] === undefined) throw new Error('no such game')
    page.texts[one.name] = one.text; hold(one.name)
    return true
  } catch { said.textContent = 'The script in this address is broken, or its game is not here.'; return false }
}
addEventListener('hashchange', async () => { if (await take()) page.open(held) })
start.onclick = () => { hold(null); page.send(true) }
share_.onclick = async () => { said.textContent = await share(game, script.text) }

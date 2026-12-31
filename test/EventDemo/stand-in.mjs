// The sample Event demo for its page in a browser, without Unity: the C# of the sample runs in .NET on the stand-in for Unity, and the page gets a loader that speaks with it as with a build. It draws what Drawing.cs says, about ten times a second, and window.words has the texts that are to be seen.
// ../../tools/page/test-events.mjs plays with it.
import { execFileSync, spawn } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'
import { createInterface } from 'node:readline'
import { fileURLToPath } from 'node:url'

const here = path.dirname(fileURLToPath(import.meta.url)), root = path.join(here, '../..')

/** The names that Unity would put into its page. */
export const theirs = { LOADER_FILENAME: 'g.loader.js', DATA_FILENAME: 'g.data', FRAMEWORK_FILENAME: 'g.framework.js', CODE_FILENAME: 'g.wasm', SYMBOLS_FILENAME: '', COMPANY_NAME: 'Me "and" you', PRODUCT_NAME: 'Games', PRODUCT_VERSION: '1' }

/** The file of a build that a page loads first. Each browser has a game of its own, which keeps its data. */
export const loader = `window.got = []
window.createUnityInstance = async (canvas, settings, progress) => {
  window.settings = settings; progress(0.4)
  const id = localStorage.standIn ??= Math.random().toString(36).slice(2), to = (what, body) => fetch('/stand-in/' + what + '?id=' + id, { method: 'POST', body: JSON.stringify(body ?? null) })
  await to('new'); progress(0.9)
  let last = Promise.resolve(), isDrawn = true
  const send = command => { last = last.then(() => to('send', command)) }, picture = new Image(), g = canvas.getContext('2d')
  const size = () => { canvas.width = canvas.clientWidth * devicePixelRatio; canvas.height = canvas.clientHeight * devicePixelRatio; send({ do: 'screen', x: canvas.clientWidth, y: canvas.clientHeight }) }
  picture.onload = () => { g.drawImage(picture, 0, 0, canvas.width, canvas.height); isDrawn = true; window.drawn = (window.drawn ?? 0) + 1 }
  new ResizeObserver(size).observe(canvas); size()
  canvas.addEventListener('pointerdown', e => send({ do: 'touch', x: e.offsetX / canvas.clientWidth, y: e.offsetY / canvas.clientHeight }))
  setInterval(() => { if (isDrawn) { isDrawn = false; send({ do: 'look' }) } }, 90)
  ;(async () => { for (;;) for (const { kind, text } of await (await to('said')).json()) if (kind === 'picture') { picture.src = 'data:image/svg+xml,' + encodeURIComponent(text); window.words = [...new DOMParser().parseFromString(text, 'image/svg+xml').querySelectorAll('text')].map(t => t.textContent) } else eventDemo(kind, text) })()
  return { SendMessage(object, method, json) { const command = JSON.parse(json); got.push({ object, method, ...command }); send(command) } }
}
`

/** Builds the game into the folder, and gives { answer(q, r), end() }: answer takes the questions of the loader, those below /stand-in/. */
export function standIn(folder) {
  const bin = path.join(folder, 'bin'), games = new Map()
  try { execFileSync('dotnet', ['build', here, '-c', 'Release', '-v', 'q', '-nologo', '-clp:NoSummary', '-o', bin], { encoding: 'utf8', stdio: 'pipe' }) } catch (e) { throw new Error('the game cannot be built:\n' + e.stdout) }

  async function begin(id) {
    await games.get(id)?.end()
    const p = spawn('dotnet', [path.join(bin, 'events.dll'), path.join(root, 'plugins/guests/engines'), path.join(root, 'unity/Samples/EventDemo/Resources'), 'play', path.join(folder, id + '.txt')], { stdio: ['pipe', 'pipe', 'inherit'] })
    const game = { lines: [], waits: null, send: text => p.stdin.write(text + '\n'), end: () => new Promise(then => { p.exitCode === null ? p.on('exit', then) : then(); p.stdin.end() }) }
    createInterface({ input: p.stdout }).on('line', line => { game.lines.push(line); game.waits?.() })
    games.set(id, game)
  }

  return {
    async answer(q, r) {
      const { pathname, searchParams } = new URL(q.url, 'http://x'), what = pathname.slice('/stand-in/'.length), id = searchParams.get('id')
      if (!/^\w{4,20}$/.test(id)) return r.writeHead(400).end()
      let body = ''; for await (const part of q) body += part
      if (what === 'new') await begin(id)
      const game = games.get(id)
      if (what === 'send') game.send(body)
      if (what !== 'said') return r.end('null')
      if (!game.lines.length) await new Promise(then => { game.waits = then; setTimeout(then, 5000) })
      game.waits = null; r.end(`[${game.lines.splice(0).join()}]`)
    },
    end: () => Promise.all([...games.values()].map(g => g.end())),
  }
}

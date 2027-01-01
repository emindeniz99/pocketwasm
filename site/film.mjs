// node film.mjs ADDRESS: films the arena for the front page, in Chromium by Playwright and with ffmpeg, into public/pictures: arena-moves.mp4, arena-moves.webm and the still one, arena.avif. ADDRESS: a whole site that runs, such as http://127.0.0.1:8080/site/.
// The game gets a clock of its own, one picture each 1/20 s, so a slow computer makes the same film. It is twice as large as it stands on the page, for the screen of a phone.
// H.264 stands first, in 4:2:0 and with its table in front: each browser plays that, an iPhone too. VP9 is for one without it.
import { execFileSync } from 'node:child_process'
import fs from 'node:fs'
import { createRequire } from 'node:module'
import os from 'node:os'
import path from 'node:path'

const { chromium } = createRequire(import.meta.url)('playwright'), out = new URL('public/pictures/', import.meta.url).pathname, work = fs.mkdtempSync(path.join(fs.realpathSync(os.tmpdir()), 'film-')); process.on('exit', () => fs.rmSync(work, { recursive: true, force: true }))
const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] }), page = await browser.newPage({ viewport: { width: 1280, height: 900 }, deviceScaleFactor: 2 })
await page.addInitScript(() => {
  const draw = requestAnimationFrame.bind(window), now = performance.now.bind(performance), day = Date.now.bind(Date), zero = day() - now(); let clock = null, wait = []
  performance.now = () => clock ?? now(); Date.now = () => clock === null ? day() : Math.round(zero + clock); window.requestAnimationFrame = f => clock === null ? draw(f) : wait.push(f)
  window.hold = () => { clock = now() }; window.step = ms => { clock += ms; const all = wait; wait = []; for (const f of all) f(clock) }
})
const says = () => page.evaluate(() => document.getElementById('message').textContent), steps = n => page.evaluate(n => { for (let i = 0; i < n; i++) step(1000 / 60) }, n)
const change = (from, to, isNew) => page.evaluate(([from, to, isNew]) => { document.getElementById('message').textContent = ''; scriptPage.write(scriptPage.read().replace(from, to)); scriptPage.send(isNew) }, [from, to, isNew])
await page.goto(new URL('game/index.html?game=arena.js', process.argv[2]).href); await page.waitForFunction(() => /front/.test(document.getElementById('message').textContent), null, { timeout: 120000 })
await page.evaluate(() => { const c = document.getElementById('unity-canvas'); document.body.append(c); c.style.cssText = 'position:fixed;inset:auto;left:0;top:0;width:555px;height:880px;max-height:none;border-radius:0;z-index:9999' }); await page.waitForTimeout(800)
await page.evaluate(() => hold()); await page.waitForTimeout(300)
// The fifth wave, in which there is something to shoot at. Five seconds later the film begins.
await change('wave: 0, gold: 0, hp: 5, power', 'wave: 4, gold: 0, hp: 5, power', true); while (!await says()) { await steps(1); await page.waitForTimeout(100) } await steps(300)
let n = 0; const film = async pictures => { for (let i = 0; i < pictures; i++) { await steps(3); await page.waitForTimeout(25); await page.screenshot({ path: path.join(work, `${String(n++).padStart(3, '0')}.png`), clip: { x: 0, y: 296, width: 555, height: 277.5 } }) } }
await film(46); await change('SHOTS_PER_SECOND = 2.5', 'SHOTS_PER_SECOND = 25', false); await page.waitForTimeout(1500); await film(100); await browser.close()

const make = (file, ...how) => execFileSync('ffmpeg', ['-v', 'error', '-y', '-framerate', '20', '-i', path.join(work, '%03d.png'), '-vf', 'scale=1108:554:flags=lanczos:out_color_matrix=bt709', '-an', '-pix_fmt', 'yuv420p', ...['colorspace', 'color_primaries', 'color_trc'].flatMap(what => ['-' + what, 'bt709']), ...how, out + file])
make('arena-moves.mp4', '-c:v', 'libx264', '-preset', 'veryslow', '-tune', 'animation', '-crf', '26', '-movflags', '+faststart')
make('arena-moves.webm', '-c:v', 'libvpx-vp9', '-b:v', '0', '-crf', '40', '-deadline', 'good', '-cpu-used', '1')
execFileSync('avifenc', ['-y', '444', '-d', '10', '-q', '60', '-s', '4', '--ignore-icc', '--cicp', '1/13/1', path.join(work, '000.png'), out + 'arena.avif'], { stdio: 'ignore' })
for (const f of ['arena-moves.mp4', 'arena-moves.webm', 'arena.avif']) console.log(f, fs.statSync(out + f).size)

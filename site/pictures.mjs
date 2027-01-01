// node pictures.mjs ADDRESS: makes the pictures that show the script of the front page, out of the real game on a finished website at that address: the offer for each price of the slider; share.png, which others show beside a link to the site; the logo as files in logo; and the two at the top of the README, in ../docs/pictures. Two minutes. Needs Playwright, avifenc and ffmpeg. After a change of that script, of the demo game or of the look; look at them, and commit them.
// The other pictures are of the demo that is online, and arena-moves came out of its frames, as H.264 for all and VP9 for a browser without it: an animated AVIF stood still and black on an iPhone. All are AVIF with losses, and 4:4:4 for the edges of pixels and letters.
import { execFileSync } from 'node:child_process'
import fs from 'node:fs'
import { createRequire } from 'node:module'
import os from 'node:os'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { cloud, files, hills, logo } from './src/art.mjs'

const { chromium } = createRequire(import.meta.url)('playwright'), address = process.argv[2], out = path.join(path.dirname(fileURLToPath(import.meta.url)), 'public/pictures'), folder = fs.mkdtempSync(path.join(os.tmpdir(), 'pictures.')), words = JSON.parse(fs.readFileSync(path.join(out, '../../src/words.json'), 'utf8'))
const readme = path.join(out, '../../../docs/pictures'), avif = (name, to = out) => execFileSync('avifenc', ['-y', '444', '-d', '10', '-q', '60', '-s', '4', '--ignore-icc', '--cicp', '1/13/1', path.join(folder, name + '.png'), path.join(to, name + '.avif')], { stdio: 'ignore' })
const browser = await chromium.launch({ args: ['--use-gl=angle', '--use-angle=swiftshader', '--enable-unsafe-swiftshader'] }), plain = html => html.replace(/<[^>]*>/g, '').replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&amp;/g, '&')
{
  const page = await browser.newPage({ viewport: { width: 270, height: 480 }, deviceScaleFactor: 2 }), script = words.top.parts.map(part => plain(part.html)).join(''); await page.goto(address + 'events/game/index.html'); await page.evaluate(() => window.game.ready); await page.waitForTimeout(1500)
  for (let price = 30; price <= 120; price += 10) {
    const answer = await page.evaluate(code => window.game.ask({ do: 'script', name: '', code }), script.replace('? 60', '? ' + price)); if (!answer.ok) throw new Error(answer.text)
    await page.waitForTimeout(2200); await page.screenshot({ path: path.join(folder, `price-${price}.png`), clip: { x: 59, y: 317, width: 151, height: 52 } }); avif(`price-${price}`)
    if (price === 60) { await page.screenshot({ path: path.join(folder, 'offer.png') }); avif('offer') }
  }
}
{ // The logo as files. GitHub and Apple take no SVG.
  const to = path.join(out, '../../logo'), page = await browser.newPage(); fs.mkdirSync(to, { recursive: true }); for (const [name, svg] of Object.entries(files)) fs.writeFileSync(path.join(to, name + '.svg'), svg + '\n')
  const png = async (name, size, file, style = '') => { await page.setViewportSize({ width: size, height: size }); await page.setContent(`<style>body{margin:0}svg{display:block;width:${size}px;height:${size}px;${style}}</style>${files[name]}`); await page.screenshot({ path: file, omitBackground: true }) }
  await png('avatar', 512, path.join(to, 'avatar.png')); await png('package-icon', 512, path.join(to, 'package-icon.png')); await png('avatar', 180, path.join(out, '../look/logo-180.png')); await page.close()
}
// A picture of the look itself: the sky, the hills and what stands before them.
const draw = async (width, height, scale, style, inside, name) => {
  const page = await browser.newPage({ viewport: { width, height }, deviceScaleFactor: scale, colorScheme: 'light' }); await page.goto(address + '404.html')
  await page.evaluate(html => { document.body.innerHTML = html }, `<style>body{height:${height}px;overflow:hidden;position:relative;background:linear-gradient(var(--look-sky),var(--look-sky-low))}.hills{position:absolute;left:0;bottom:0;width:100%}.cloud{position:absolute!important}${style}</style>${cloud('a')}${hills()}${inside}`)
  await page.evaluate(() => document.fonts.ready.then(() => Promise.all([...document.images].map(i => i.decode())))); await page.waitForTimeout(300); await page.screenshot({ path: name }); await page.close()
}
const title = `<h1>${words.top.title.join('<br>')}<span class="dot"></span></h1>`, offer = `<div class="phone"><div class="screen"><img src="data:image/avif;base64,${fs.readFileSync(path.join(out, 'offer.avif'), 'base64')}"></div></div>`
// No AVIF: many that show a link do not know it.
await draw(1200, 630, 1, '.hills{height:170px}.cloud{left:560px!important;top:70px!important;width:130px!important}.in{position:absolute;left:72px;top:64px;width:740px}.look-name{font-size:2.3rem}.look-name svg{width:60px;height:60px}h1{font-size:74px;margin-top:56px}.in p{margin-top:24px;font-size:30px;font-weight:500}.phone{position:absolute;right:64px;top:44px;width:330px;padding:10px;border-radius:44px}.screen{border-radius:35px}', `<div class="in"><div class="look-name">${logo(60)}PocketWasm</div>${title}<p>${words.top.kicker}</p></div>${offer}`, path.join(out, 'share.png'))
// The two of the README.
await draw(836, 126, 2, '.hills{height:44px}.cloud{left:770px!important;right:auto!important;top:26px!important;width:54px!important}.in{position:absolute;inset:0;display:flex;align-items:center;gap:34px;padding:0 0 14px 30px}.look-name{font-size:1.55rem}.look-name svg{width:40px;height:40px}h1{font-size:33px;line-height:1.05}', `<div class="in"><div class="look-name">${logo(40)}PocketWasm</div>${title}</div>`, path.join(folder, 'banner.png')); avif('banner', readme)
{
  const page = await browser.newPage({ viewport: { width: 1080, height: 900 }, deviceScaleFactor: .8, colorScheme: 'light', hasTouch: true, isMobile: true }); await page.goto(address); await page.waitForTimeout(3000)
  await page.addStyleTag({ content: '.hero,.ground{background:#fff!important}.hills,.sun,.cloud,.try,.stage .btn,[data-live=state]{display:none!important}.stage{box-shadow:none!important;border:1px solid var(--look-line)}' })
  const stage = page.locator('.stage'), rate = 12, set = (name, value) => page.evaluate(([name, value]) => { const e = name === 'pull' ? document.getElementById('pull') : document.querySelector(`[data-live=rule][value="${value}"]`); if (name === 'pull') e.value = value; else e.checked = true; e.dispatchEvent(new Event(name === 'pull' ? 'input' : 'change')) }, [name, value]); let n = 0
  // With 8 bits: Safari shows a moving AVIF of 4:4:4 with 10 as a black box, on phones and tablets.
  // In slow motion: a computer that has other work takes longer for a picture than a frame lasts, and the cube would jump.
  const slow = 5; await (await page.context().newCDPSession(page)).send('Animation.setPlaybackRate', { playbackRate: 1 / slow }); let late = 0
  const wait = async seconds => { for (let i = 0; i < seconds * rate; i++) { const left = Date.now() + slow * 1000 / rate; await stage.screenshot({ path: path.join(folder, `f${String(n++).padStart(4, '0')}.png`) }); if (Date.now() > left) late++; await page.waitForTimeout(Math.max(0, left - Date.now())) } }
  await set('rule', 100); await page.waitForTimeout(1500); await wait(1.2); await set('rule', 1000); await wait(2.6); await set('pull', 40); await wait(2.4); await set('pull', 90); await wait(2.4); await set('rule', 100); await wait(2.6)
  execFileSync('ffmpeg', ['-y', '-loglevel', 'error', '-framerate', String(rate), '-i', path.join(folder, 'f%04d.png'), '-vf', 'scale=800:-2:flags=lanczos', '-c:v', 'libaom-av1', '-cpu-used', '6', '-crf', '30', '-b:v', '0', '-pix_fmt', 'yuv444p', '-loop', '0', path.join(readme, 'first-screen.avif')]); console.log(`the film for the README: ${n} frames, ${late} of them late`)
}
await browser.close(); fs.rmSync(folder, { recursive: true })

// The game of the event demo alone, for a page that holds it in a frame, such as the front page of the site: that page asks window.game, and hears of the rest through window.heard. In a frame Unity takes no key from the page around it.
import { garden } from './garden.js'

const kit = JSON.parse(document.getElementById('kit').textContent)
const game = garden(kit, document.getElementById('unity-canvas'), '../../game/', (kind, text) => window.heard?.(kind, text), part => window.heard?.('part', part))
// The build has a script of its own, and it can be an older one.
window.game = { ...game, ready: game.ready.then(() => game.ask({ do: 'script', code: kit.script })) }
window.game.ready.catch(() => { })
// Unity keeps the wheel of the mouse for itself. This game needs none, so it moves the page around the frame.
addEventListener('wheel', e => e.stopImmediatePropagation(), { capture: true, passive: true })

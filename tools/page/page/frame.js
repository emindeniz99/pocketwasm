// The game of the event demo alone, for a page that holds it in a frame, such as the front page of the site: that page asks window.game, and hears of the rest through window.heard. In a frame Unity takes no key from the page around it.
import { garden } from './garden.js'

const kit = JSON.parse(document.getElementById('kit').textContent)
window.game = garden(kit, document.getElementById('unity-canvas'), '../../game/', (kind, text) => window.heard?.(kind, text), part => window.heard?.('part', part))
// The build has a script of its own, and it can be an older one.
window.game.ready.then(() => window.game.ask({ do: 'script', code: kit.script }), () => { })

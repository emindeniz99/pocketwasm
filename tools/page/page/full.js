// A game on the whole screen, for any page: fills(box, place, message) puts a button into place, and the box with the canvas or the frame of the game takes the screen. A bar with "Close" stands beside the game and covers nothing of it, and says what message says: how far it has loaded, or a mistake.
// A browser that has the full screen for elements gives it: Android, iPad, computers. Safari on an iPhone has it for videos alone, so there the box fills the window, in the layer above the page. How it looks: look-full in head.css of the site.
const make = (name, props = {}, ...inside) => { const e = Object.assign(document.createElement(name), props); e.append(...inside); return e }, root = document.documentElement
/** Somebody began the page from the home screen of a phone: there is no bar of a browser. */
export const isApp = matchMedia('(display-mode: standalone)').matches || navigator.standalone === true

export function fills(box, place, message) {
  const sign = make('span', { className: 'look-corners', ariaHidden: 'true' }), button = make('button', { type: 'button', className: 'look-fill', ariaLabel: 'Full screen', title: 'Full screen' }, sign, make('span', { textContent: 'Full screen' }))
  const says = make('span'), close = make('button', { type: 'button', textContent: 'Close' }), bar = make('div', { className: 'look-bar' }, says, close)
  place.append(button); box.append(bar)
  let isWindow = false, isByKey = false, before = 0
  const shown = isFull => {
    if (isFull === box.classList.contains('look-full')) return
    box.classList.toggle('look-full', isFull); root.classList.toggle('look-still', isFull)
    // The page has closed up behind the game, and stands somewhere else.
    if (!isFull) scrollTo({ top: before, behavior: 'instant' })
    // Who came by the keyboard goes on by it.
    if (isByKey) (isFull ? close : button).focus()
  }
  const whole = () => { before = scrollY; box.popover = 'manual'; box.showPopover(); isWindow = true; shown(true) }
  const leave = () => { if (document.fullscreenElement === box) return document.exitFullscreen(); if (isWindow) { box.removeAttribute('popover'); isWindow = false; shown(false) } }
  button.addEventListener('click', async () => {
    isByKey = button.matches(':focus-visible'); before = scrollY
    if (box.requestFullscreen && document.fullscreenEnabled) try { return await box.requestFullscreen({ navigationUI: 'hide' }) } catch { /* then the window */ }
    whole()
  })
  close.addEventListener('click', leave)
  box.addEventListener('fullscreenchange', () => { if (!isWindow) shown(document.fullscreenElement === box) })
  addEventListener('keydown', e => { if (e.key === 'Escape' && isWindow) leave() })
  const tell = () => { says.textContent = message.textContent; says.className = message.className }
  new MutationObserver(tell).observe(message, { childList: true, characterData: true, subtree: true, attributes: true, attributeFilter: ['class'] }); tell()
  return { whole, leave }
}

/** One quiet line for a phone: how the game comes to its home screen. Nothing asks for it. */
export function home(place) {
  if (isApp || !matchMedia('(pointer: coarse) and (max-width: 48rem)').matches) return
  // Only Safari on an iPhone or iPad knows navigator.standalone.
  place.append(make('p', { className: 'look-home', textContent: 'To play it like an app: ' + ('standalone' in navigator ? 'tap Share, then Add to Home Screen.' : 'open the menu of the browser, then Add to Home screen.') }))
}

// All drawings of the site, as SVG: the logo, the mascot, the hills, the sky and the small signs. They are our own. Nothing else draws a logo: change it here, and each page has the new one.
// The square of WebAssembly with its round notch is a pocket, and one gold cube drops in.

const POCKET = 'M6 25h9.5a16.5 16.5 0 0 0 33 0H58v15a20 20 0 0 1-20 20H26A20 20 0 0 1 6 40z', GOLD = '#ffc42e', INK = '#12261e'
const cube = `<rect fill="${GOLD}" x="21.5" y="5.5" width="21" height="21" rx="4.2" transform="rotate(-12 32 16)"/>`
const svg = (size, inside, box = '0 0 64 64') => `<svg xmlns="http://www.w3.org/2000/svg" width="${size}" height="${size}" viewBox="${box}" aria-hidden="true">${inside}</svg>`
const pocket = (fill = 'var(--look-pocket)') => `<path fill="${fill}" d="${POCKET}"/>`

/** The logo in a page that has the look. */
export const logo = size => svg(size, pocket() + cube)
/** The logo as a file, for the tab of a browser and for an <img>: it follows light and dark by itself. */
export const logoFile = svg(64, `<style>.p{fill:#4236d9}@media (prefers-color-scheme:dark){.p{fill:#a59dff}}</style><path class="p" d="${POCKET}"/>${cube}`)
/** The pocket without its cube: a stop on the way of a change. */
export const empty = size => svg(size, pocket())
/** The cube with eyes looks out of the pocket. It stands on the page for a wrong address and beside "Built with AI", and is never the logo. */
export const mascot = (size, fill) => svg(size, `<g transform="translate(0 5) rotate(-10 32 18)"><rect fill="${GOLD}" x="18" y="2" width="28" height="29" rx="6"/><rect fill="${INK}" x="23.4" y="10" width="6.8" height="10.6" rx="3.4"/><rect fill="${INK}" x="33.8" y="10" width="6.8" height="10.6" rx="3.4"/><circle fill="#fff" cx="28.1" cy="13.1" r="1.5"/><circle fill="#fff" cx="38.5" cy="13.1" r="1.5"/></g>${pocket(fill)}`)

/** The logo in other places, which pictures.mjs writes into the folder logo. */
const plain = (pocket, square = GOLD) => `<path fill="${pocket}" d="${POCKET}"/>` + cube.replace(GOLD, square), small = (up, size, inside) => `<g transform="translate(32 ${up}) scale(${size}) translate(-32 -32)">${inside}</g>`
export const files = {
  logo: svg(64, plain('#4236d9')), 'logo-on-dark': svg(64, plain('#a59dff')), 'one-colour': svg(64, plain(INK, INK)), 'one-colour-white': svg(64, plain('#fff', '#fff')), mascot: mascot(64, '#4236d9'),
  avatar: svg(64, `<rect width="64" height="64" fill="#bfe3ff"/><path fill="#aee19a" d="M0 50c16-8 40-8 64 0v14H0z"/>${small(31, .6, plain('#4236d9'))}`),
  'package-icon': svg(64, `<rect width="64" height="64" rx="14" fill="${INK}"/>${small(33, .62, plain('#fff'))}`),
}

/** Two hills as wide as the page. The colours are those of the day, or of the band at its end. */
export const hills = (far = 'var(--look-hill-far)', near = 'var(--look-hill)') => `<svg class="hills" viewBox="0 0 1440 320" preserveAspectRatio="none" aria-hidden="true"><path fill="${far}" d="M0 120C240 40 470 30 720 86s520 40 720-46v280H0z"/><path fill="${near}" d="M0 196c260-84 520-66 760-22s470 34 680-40v186H0z"/></svg>`
export const cloud = name => `<svg class="cloud ${name}" viewBox="0 0 120 48" aria-hidden="true"><path fill="var(--look-cloud)" d="M20 48a20 20 0 0 1 4-39.6A26 26 0 0 1 72 12a18 18 0 0 1 28 36z"/></svg>`

const sign = inside => `<svg class="sign" viewBox="0 0 24 24" aria-hidden="true">${inside}</svg>`, line = d => sign(`<path fill="none" stroke="currentColor" stroke-width="2.7" stroke-linecap="round" stroke-linejoin="round" d="${d}"/>`)
const ray = [0, 45, 90, 135, 180, 225, 270, 315].map(turn => `<path fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" d="M12 2v2" transform="rotate(${turn} 12 12)"/>`).join('')
export const signs = { sun: sign('<circle fill="currentColor" cx="12" cy="12" r="4.8"/>' + ray), moon: sign('<path fill="currentColor" d="M20.5 14.6A9 9 0 0 1 9.4 3.5a9 9 0 1 0 11.1 11.1z"/>'), half: sign('<circle fill="none" stroke="currentColor" stroke-width="2.4" cx="12" cy="12" r="8.6"/><path fill="currentColor" d="M12 3.4v17.2a8.6 8.6 0 0 1 0-17.2z"/>'), square: sign('<rect fill="currentColor" x="2" y="2" width="20" height="20" rx="4.5"/>'), arrow: line('M5 12h14m-6-6 6 6-6 6'), yes: line('m5 12.5 4.5 4.5L19 7.5'), no: line('m7 7 10 10M17 7 7 17') }

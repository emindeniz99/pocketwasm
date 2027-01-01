// The head of every page of the site: the front page, the guides, the pages to try it and the panel all take it from here, and its look from public/look/head.css. So no page has another one.
import { logo } from './art.mjs'

const code = 'https://github.com/emindeniz99/pocketwasm'
// What each word leads to. The order is that of the head.
const PAGES = { events: 'Events', game: 'Games', play: 'Code', docs: 'Docs' }

/** The head of a page. to: gives the address of a folder of the site, where '' is the front page, and null for a page that is not there, as when the pages to try it are built without the site. here: the one that is open. */
export const head = (to, here) => `<a class="skip" href="#${here === 'docs' ? '_top' : 'main'}">To the content</a>
<header class="look-head"><div class="wrap"><a class="look-name" href="${to('')}" translate="no">${logo(32)}PocketWasm</a><nav class="look-tabs" aria-label="PocketWasm">${Object.entries(PAGES).filter(([page]) => to(page) !== null).map(([page, word]) => `<a href="${to(page)}"${page === here ? ' aria-current="page"' : ''}>${word}</a>`).join('')}<a href="${code}">GitHub</a></nav></div></header>`

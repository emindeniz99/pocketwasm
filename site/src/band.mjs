// What every page but the front page has below the head: the sky with one sentence, and the hill; between them the tool on its white card, or a page to read. The pages to try it, the panel and the guides take it from here, and its look from public/look/head.css.
import { cloud, hills, logo, signs } from './art.mjs'

const plain = text => text.replace(/&/g, '&amp;').replace(/</g, '&lt;'), label = who => `<p class="who">${signs.square}${plain(who)}</p>`
const sky = (sun, clouds) => `<span class="sun"></span>${clouds.map(cloud).join('')}`
/** [what stands before the tool, what stands behind it]. sun: how far to the right it stands; it moves on from tab to tab. notes: [title, text] each. lead and the texts are HTML. */
export const band = ({ sun, who, title, lead, notes }) => [`<main id="main" class="hero inner" style="--sun-x:${sun}">${sky(sun, ['a', 'b'])}
<div class="wrap">${label(who)}<h1>${plain(title)}</h1><p class="lead">${lead}</p>
<div class="tool">`, `</div></div>
<div class="ground">${hills()}<div class="wrap notes3">${notes.map(([head, text]) => `<div><h3>${head}</h3><p>${text}</p></div>`).join('')}</div></div></main>`]
/** The low one above a page to read, in two parts: beside the title comes the search. */
export const low = ({ sun, who, title }) => [`${sky(sun, ['a'])}<div class="wrap"><div>${label(who)}<h1 id="_top" data-pagefind-meta="title">${plain(title)}</h1></div>`, `</div><div class="ground">${hills()}</div>`]
/** The foot of all pages. to: as in head.mjs; licence and licences are files. */
export const foot = to => `<footer class="foot"><div class="wrap"><a class="look-name" href="${to('')}" translate="no">${logo(26)}PocketWasm</a><nav aria-label="More">${[['docs', 'All guides'], ['docs/for-agents', 'For AI agents'], ['licence', 'MIT licence'], ['licences', 'Licences of all parts']].map(([page, word]) => `<a href="${to(page)}">${word}</a>`).join('')}</nav><span>Nobody counts visitors here.</span></div></footer>`

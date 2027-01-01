// Light, dark, or as the system of the reader has it: for every page of the site. It stands in the head of each page behind the colours, so that no page is drawn in the wrong one first. The button is in the head that src/head.mjs writes.
// data-theme is what one sees, light or dark, and data-light what somebody chose. look.css takes its colours by that, and so do the editors. This browser remembers the choice, and no server hears of it.
{
  const root = document.documentElement, dark = matchMedia('(prefers-color-scheme: dark)'), NEXT = { auto: 'light', light: 'dark', dark: 'auto' }, SAYS = { auto: 'as your system has it', light: 'light', dark: 'dark' }, KEY = 'pocketwasm.light'
  // A browser that keeps nothing for a page says so with an exception. Then the choice holds for this page.
  let chosen = 'auto'
  const read = () => { try { const kept = localStorage.getItem(KEY); chosen = Object.hasOwn(NEXT, kept) ? kept : 'auto' } catch { /* as it is */ } }
  const button = () => { for (const b of document.querySelectorAll('.look-light')) b.title = b.ariaLabel = `Light or dark: ${SAYS[chosen]}` }
  const show = () => {
    root.dataset.light = chosen; root.dataset.theme = chosen === 'auto' ? dark.matches ? 'dark' : 'light' : chosen
    // Chrome on Android and a page on the home screen take this for their bars, and Safari the ground of the page itself.
    const sky = getComputedStyle(root).backgroundColor; for (const meta of document.querySelectorAll('meta[name=theme-color]')) meta.content = sky
    button()
  }
  read(); show()
  dark.addEventListener('change', show); document.addEventListener('DOMContentLoaded', button)
  document.addEventListener('click', e => { if (!e.target.closest('.look-light')) return; chosen = NEXT[chosen]; try { localStorage.setItem(KEY, chosen) } catch { /* this page alone */ } show() })
  // Another tab, and a page that the browser kept while somebody was on another one.
  for (const what of ['storage', 'pageshow']) addEventListener(what, () => { read(); show() })
}

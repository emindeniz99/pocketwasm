// The first script of each page. GitHub lets a browser keep a page for ten minutes, and nobody can change that, and somebody has one open since yesterday. So a page can be older than what is online, and name a file that is gone. site/names.mjs says more. This file is the only one that keeps its name, for the old page needs it.
// A style or a script that is gone while the page comes: the page is loaded again, once, and a reload asks the server for it. Later, or when somebody has begun to write or to play, nothing is taken away: one line says it.
{
  const KEY = 'pocketwasm.again', here = location.pathname, isOurs = address => new URL(address, location.href).origin === location.origin
  let isMissing = false, isOver = false, isUsed = false
  for (const what of ['click', 'keydown', 'input', 'paste', 'drop']) addEventListener(what, () => { isUsed = true }, { capture: true, once: true, passive: true })
  const line = () => {
    const p = document.createElement('p'), button = document.createElement('button'); p.className = 'look-again'; p.role = 'status'
    p.style.cssText = 'position: fixed; inset: auto 0 0; z-index: 99; margin: 0; padding: 12px 16px; text-align: center; background: Canvas; color: CanvasText; border-top: 1px solid'
    button.textContent = 'Load it'; button.onclick = () => location.reload(); p.append('A new version of this page is online, and a part of this one is gone. What you wrote here goes with it. ', button); document.body.append(p)
  }
  /** isLate: the page was there already. */
  async function gone(address, isLate) {
    if (!isOurs(address)) return
    isMissing = true; const from = performance.now()
    // No network is another case, and a page that loads again then is no page at all.
    const answer = await fetch(address, { method: 'HEAD', cache: 'no-store' }).catch(() => null)
    if (answer?.status !== 404 || isOver) return
    isOver = true
    // Once, or a file that is missing on the server too would never let it rest. A browser that keeps no mark does not load it again.
    try { if (sessionStorage.getItem(KEY) === here) return; if (!isLate && !isUsed && performance.now() - from < 3000) { sessionStorage.setItem(KEY, here); return location.reload() } } catch { /* the line */ }
    line()
  }
  const isStyle = e => e.localName === 'link' && e.rel === 'stylesheet'
  addEventListener('error', ({ target: e }) => { if (e !== window && (e.localName === 'script' || isStyle(e))) gone(e.src ?? e.href, document.readyState === 'complete') }, true)
  // A style that failed before this script ran.
  document.addEventListener('DOMContentLoaded', () => { for (const e of document.querySelectorAll('link')) if (isStyle(e) && !e.sheet) gone(e.href) })
  addEventListener('load', () => {
    if (!isMissing) try { if (sessionStorage.getItem(KEY) === here) sessionStorage.removeItem(KEY) } catch { /* there was no mark */ }
    // What comes later, such as an editor or the engine. A browser that does not know responseStatus leaves it at what the page says by itself.
    new PerformanceObserver(list => { for (const { name, responseStatus } of list.getEntries()) if (responseStatus === 404 && /\.(js|css|wasm|json)$/.test(name) && !isOver) gone(name, true) }).observe({ type: 'resource' })
  })
}

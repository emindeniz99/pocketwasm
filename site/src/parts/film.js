// A short film without a sound, for any page: it plays while somebody sees it, and has a button that stops it. data-cues names what the page says beside it at which second: [[2.2, "2."], ...] for the element data-film="says". Without this file the film has the buttons of the browser.
const still = matchMedia('(prefers-reduced-motion: reduce)').matches
for (const box of document.querySelectorAll('[data-film="box"]')) {
  const film = box.querySelector('video'), button = box.querySelector('[data-film="button"]'), says = box.querySelector('[data-film="says"]'), note = box.querySelector('[data-film="note"]'), cues = JSON.parse(box.dataset.cues ?? '[]')
  let isWanted = !still
  const play = () => film.play().catch(() => { isWanted = false; label() }), label = () => { button.textContent = isWanted ? 'Pause' : 'Play' }
  film.controls = false; button.hidden = false; label()
  button.addEventListener('click', () => { isWanted = !isWanted; label(); if (isWanted) play(); else film.pause() })
  new IntersectionObserver(([{ isIntersecting }]) => { if (isIntersecting && isWanted) play(); else film.pause() }, { threshold: .4 }).observe(film)
  if (!says) continue
  const last = says.textContent, tell = () => { const now = cues.filter(([t]) => t <= film.currentTime).at(-1); if (now && says.textContent !== now[1]) says.textContent = now[1]; if (note) note.style.visibility = now?.[1] === last ? '' : 'hidden' }
  let watch; film.addEventListener('play', () => { const step = () => { tell(); watch = requestAnimationFrame(step) }; cancelAnimationFrame(watch); step() }); film.addEventListener('pause', () => cancelAnimationFrame(watch))
}

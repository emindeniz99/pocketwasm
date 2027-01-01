// A moving picture with a button that stops it, for any page. It is an <img> that stands still, and data-src names the one that moves: that one comes when somebody sees the place, and not for who wants things to stand still. Without this file the still one stays.
const still = matchMedia('(prefers-reduced-motion: reduce)').matches
for (const box of document.querySelectorAll('[data-film="box"]')) {
  const film = box.querySelector('[data-film="moves"]'), button = box.querySelector('[data-film="button"]'), stands = film.src
  let isWanted = !still, isSeen = false
  const show = () => { const src = isWanted && isSeen ? film.dataset.src : stands; if (film.getAttribute('src') !== src) film.src = src; button.textContent = isWanted ? 'Pause' : 'Play' }
  button.hidden = false; button.addEventListener('click', () => { isWanted = !isWanted; show() })
  new IntersectionObserver(([{ isIntersecting }]) => { isSeen = isIntersecting; show() }, { threshold: .3 }).observe(film)
}

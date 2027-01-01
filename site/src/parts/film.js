// A film with a button that stops it, for any page: a <video> without sound, whose poster stands there until somebody sees the place. For who wants things to stand still it waits for the button. Without this file the poster stays.
// No animated AVIF: on an iPhone one ran through once, and was black after the button (2027-01-01).
const still = matchMedia('(prefers-reduced-motion: reduce)').matches
for (const box of document.querySelectorAll('[data-film="box"]')) {
  const film = box.querySelector('[data-film="moves"]'), button = box.querySelector('[data-film="button"]')
  let isWanted = !still, isSeen = false
  const say = () => { button.textContent = isWanted ? 'Pause' : 'Play' }
  // A phone that saves its battery lets no film begin by itself, and then the button has to say so.
  const show = () => { say(); if (isWanted && isSeen) film.play().catch(e => { if (e.name === 'NotAllowedError') { isWanted = false; say() } }); else film.pause() }
  button.hidden = false; button.addEventListener('click', () => { isWanted = !isWanted; show() })
  new IntersectionObserver(([{ isIntersecting }]) => { isSeen = isIntersecting; show() }, { threshold: .3 }).observe(film)
}

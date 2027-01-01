// node build.js : writes front.html from words.js, art.svg, tokens.css and site.css. No other source.
const fs = require('fs'), path = require('path');
const here = f => path.join(__dirname, f);
const W = require('./words.js');
const art = fs.readFileSync(here('art.svg'), 'utf8');
const esc = s => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
const i = (id, cls = 'i') => `<svg class="${cls}" aria-hidden="true"><use href="#${id}"/></svg>`;
// colours code: comments, strings, key words, numbers; [[x]] is the changed value
function hl(code) {
  const keep = [];
  const put = (cls, t) => { keep.push(`<span class="${cls}">${t}</span>`); return String.fromCharCode(0xE000 + keep.length - 1); };
  let s = esc(code);
  s = s.replace(/\[\[(.+?)\]\]/g, (_, t) => { keep.push(`<mark>${t}</mark>`); return String.fromCharCode(0xE000 + keep.length - 1); });
  s = s.replace(/(^|\s)(\/\/.*)$/gm, (_, a, t) => a + put('c', t));
  s = s.replace(/(`[^`]*`|"[^"\n]*"|'[^'\n]*')/g, (_, t) => put('s', t));
  s = s.replace(/\b(let|if|const|function|return|public|sealed|partial|class|private|get|set|int|void|string|git|node)\b/g, (_, t) => put('k', t));
  s = s.replace(/\b(\d[\d.,]*)\b/g, (_, t) => put('n', t));
  let before;
  do { before = s; s = s.replace(/[\uE000-\uF8FF]/g, c => keep[c.charCodeAt(0) - 0xE000]); } while (s !== before);
  return s;
}
const code = (tab, text, extra = '') => `<div class="code">${tab ? `<span class="tab">${esc(tab)}</span>` : ''}<pre><code>${hl(text)}</code></pre>${extra}</div>`;
const who = t => `<p class="who">${i('square')}${esc(t)}</p>`;
const head = (p, id) => `<div class="part-head">${who(p.who)}<h2 id="${id}-title">${esc(p.title)}</h2>${p.lead ? `<p class="lead">${esc(p.lead)}</p>` : ''}</div>`;
const pic = (name, alt, w, h, cls = '') => `<img ${cls ? `class="${cls}" ` : ''}src="pictures/${name}.webp" alt="${esc(alt)}" width="${w}" height="${h}" loading="lazy" decoding="async">`;
const T = W.top, START = 60;
const UNDER = T.rules[0][0], BYTES = new TextEncoder().encode(T.script(UNDER, START)).length;   // counted from the script itself
// the script, coloured; what the form changed is a <mark>; the folds are buttons on a narrow screen
const script = (() => { const part = T.script(UNDER, START, true).split(/<fold>\n|<\/fold>/); let n = 0;
  return part.map((t, k) => k % 2 ? `<span class="folded${n ? ' narrow' : ''}">${hl(t)}</span><button class="fold${n ? ' narrow' : ''}" type="button" aria-expanded="false">${esc(T.folded[n++])}</button>` : hl(t)).join('')
    .replace('<mark>' + UNDER + '</mark>', `<mark id="m-under">${UNDER}</mark>`).replace('<mark>' + START + '</mark>', `<mark id="m-price">${START}</mark>`); })();

const page = `<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>${W.name}: ${T.title.join(' ')}</title>
<meta name="description" content="${esc(T.lead)}">
<meta name="theme-color" content="#bfe3ff" media="(prefers-color-scheme:light)">
<meta name="theme-color" content="#0b1730" media="(prefers-color-scheme:dark)">
<link rel="icon" href="logo/pocketwasm.svg" type="image/svg+xml">
<link rel="stylesheet" href="tokens.css">
<link rel="stylesheet" href="site.css">
</head>
<body>
${art}
<a class="skip" href="#main">To the page</a>
<header class="head"><div class="wrap">
  <a class="brand" href="./" aria-label="${W.name}, home">${i('logo', '')}${W.name}</a>
  <nav class="menu" aria-label="Pages">${W.menu.map(([t, h]) => `<a href="${h}">${t}</a>`).join('')}</nav>
</div></header>
<main id="main">

<section class="hero" aria-labelledby="top-title">
  <span class="sun" aria-hidden="true"></span>${i('cloud', 'cloud a')}${i('cloud', 'cloud b')}
  <div class="wrap">
  <p class="kicker">${i('square')}${esc(T.kicker)}</p>
  <h1 id="top-title">${esc(T.title[0])} <br>${esc(T.title[1])}<span class="dot" aria-hidden="true"></span><span class="skip">.</span></h1>
  <div class="hero-top">
    <p class="lead">${esc(T.lead)}</p>
    <div class="hero-side">
      <div class="cta"><a class="btn" href="${T.go[1]}">${T.go[0]}${i('arrow')}</a><a class="btn line" href="${T.second[1]}">${T.second[0]}</a></div>
      <p class="small">${esc(T.note)}</p>
    </div>
  </div>

  <div class="stage" id="stage" data-price="${START}">
    <span class="chip" aria-hidden="true"></span>
    <div class="st s1">
      <div class="st-head">${i('pocket', 'pk')}<span class="st-name">${T.steps[0]}</span></div>
      <div class="st-body">
        <p class="try">${esc(T.try)}</p>
        <div class="field"><label for="pull">${esc(T.price)}</label>
          <div class="pull"><input id="pull" type="range" min="30" max="110" step="10" value="${START}"><output class="box" id="num" for="pull" style="display:grid;align-items:center">${START}</output></div></div>
        <fieldset class="field who-pays"><legend>${esc(T.who)}</legend>
          ${T.rules.map(([v, t], n) => `<label class="pick"><input type="radio" name="under" value="${v}"${n ? '' : ' checked'}><span>${esc(t)}</span></label>`).join('')}</fieldset>
        <p class="st-say">${esc(T.more)}</p>
      </div>
    </div>
    <div class="st s2">
      <div class="st-head">${i('pocket', 'pk')}<span class="st-name">${T.steps[1]}</span></div>
      <div class="st-body">
        <div class="code sent" id="sent"><span class="tab">${esc(T.file)}</span><pre><code id="script">${script}</code></pre></div>
        <p class="bytes"><b>${esc(T.bytes).replace('N', `<span id="bytes">${BYTES}</span>`)}</b></p>
        <p class="st-say">${esc(T.differ)}</p>
      </div>
    </div>
    <div class="st s3">
      <div class="st-head">${i('pocket', 'pk')}<span class="st-name">${T.steps[2]}</span></div>
      <div class="st-body">
        <div class="phone" id="phone"><div class="screen">
          <img class="base" src="pictures/game-offer.webp" alt="${esc(T.phone.replace('PRICE', START))}" width="399" height="709" id="game">
          <img class="price" src="pictures/price-${START}.webp" alt="" width="216" height="68" id="price">
        </div></div>
        <p class="st-say">${esc(T.has)} <span class="hard" id="pays">${esc(T.pays[0])}</span> ${esc(T.same)}</p>
      </div>
    </div>
  </div>

  </div>
  <div class="ground">${i('hills', 'hills')}<div class="wrap">
    <ul class="facts">${W.facts.map(([n, t, p]) => `<li class="fact"><b>${n}</b><h3>${esc(t)}</h3><p class="small">${esc(p)}</p></li>`).join('')}</ul>
  </div></div>
</section>

<section class="part" id="events" aria-labelledby="events-title"><div class="wrap">
  ${head(W.events, 'events')}
  <ul class="wins">${W.events.list.map(([f, t, p]) => `<li class="win">${pic(f, 'A window of the demo game: ' + t, 460, f.includes('days') || f.includes('wheel') ? 502 : 522)}<h3>${esc(t)}</h3><p class="small">${esc(p)}</p></li>`).join('')}</ul>
  <div class="notes">${W.events.notes.map(([t, p]) => `<div class="note"><h3>${esc(t)}</h3><p class="small">${esc(p)}</p></div>`).join('')}</div>
  <div class="ways">
    <h3 class="ways-title">${esc(W.today.title)}</h3>
    ${W.today.ways.map(([name, ...cells], n) => `<dl class="way${n === 2 ? ' ours' : ''}"><h3>${n === 2 ? i('logo', '') : ''}${esc(name)}</h3>${cells.map((c, k) => `<div><dt>${esc(W.today.rows[k])}</dt><dd>${esc(c)}</dd></div>`).join('')}</dl>`).join('')}
    <p class="small ways-note">${esc(W.today.note)}</p>
  </div>
</div></section>

<section class="part tint" id="games" aria-labelledby="games-title"><div class="wrap">
  ${head(W.games, 'games')}
  <div class="play">
    ${code(W.games.file, W.games.code, `<span class="says"><b>${esc(W.games.said)}</b> ${esc(W.games.was)}</span>`)}
    <figure><div class="shot">${pic(W.games.main[0], 'The game Arena: the hero shoots at monsters', 420, 747)}</div></figure>
  </div>
  <ul class="more-games">${W.games.list.map(([f, t]) => `<li><div class="shot">${pic(f, 'A game made of one script: ' + t, 420, 747)}</div><p class="cap">${esc(t)}</p></li>`).join('')}</ul>
  <div class="after"><a class="btn" href="${W.games.go[1]}">${W.games.go[0]}${i('arrow')}</a></div>
</div></section>

<section class="part" id="code" aria-labelledby="code-title"><div class="wrap">
  ${head(W.code, 'code')}
  <div class="two">
    <div class="stack">${code(W.code.cs[0], W.code.cs[1])}${code(W.code.js[0], W.code.js[1])}</div>
    <div class="panel" id="install"><h3>${esc(W.code.install)}</h3>${code('', W.code.command)}<p class="small">${esc(W.code.need)}</p><p><a class="hard" href="${W.code.go[1]}">${esc(W.code.go[0])}</a></p></div>
  </div>
</div></section>

<section class="part tint" id="write" aria-labelledby="write-title"><div class="wrap">
  ${head(W.write, 'write')}
  <div class="two">
    <div class="stack">${code(W.write.file, W.write.code)}<div class="cta"><a class="btn" href="play/">${W.write.run}${i('arrow')}</a><a class="btn line" href="play/">${W.write.two}</a></div></div>
    <div class="panel"><div class="out">${W.write.out.map(([t, a, b]) => `<div><p class="small">${esc(t)}</p><pre>${esc(a)}\n${esc(b)}</pre></div>`).join('')}</div><p class="hard">${esc(W.write.same)}</p><p class="small">${esc(W.write.stays)}</p></div>
  </div>
</div></section>

<section class="part" id="ask" aria-labelledby="ask-title"><div class="wrap">
  ${head(W.ask, 'ask')}
  <div class="rows">${W.ask.list.map(([q, a, but, [lt, lh]]) => `<div class="row"><h3>${esc(q)}</h3><div><p>${esc(a)}</p><p class="hard">${esc(but)}</p></div><a href="${lh}">${esc(lt)}</a></div>`).join('')}</div>
  <div class="fit"><h2>${esc(W.fit.title)}</h2>
    <div class="y"><h3>${W.fit.yesTitle}</h3><ul>${W.fit.yes.map(t => `<li>${i('yes', '')}<span>${esc(t)}</span></li>`).join('')}</ul></div>
    <div class="x"><h3>${W.fit.noTitle}</h3><ul>${W.fit.no.map(t => `<li>${i('no', '')}<span>${esc(t)}</span></li>`).join('')}</ul></div>
  </div>
</div></section>

<section class="band" aria-labelledby="made-title">${i('hills', 'hills')}<div class="wrap">
  ${i('mascot', 'm')}
  <div><h2 id="made-title">${esc(W.made.title)}</h2><p>${esc(W.made.text)}</p></div>
</div></section>

<section class="part" style="border-top:0" aria-labelledby="more-title"><div class="wrap">
  <div class="part-head"><h2 id="more-title">${esc(W.more.title)}</h2></div>
  <div class="reads">${W.more.list.map(([t, p, h]) => `<a href="${h}"><b>${esc(t)}</b><span>${esc(p)}</span>${i('arrow', '')}</a>`).join('')}</div>
  <p class="help">${esc(W.help[0])} <a href="${W.help[2]}">${esc(W.help[1])}</a></p>
</div></section>
</main>
<footer class="foot"><div class="wrap"><a class="brand" href="./">${i('logo', '')}${W.name}</a><span>${esc(W.end)}</span></div></footer>

<script>
// The form: the gold cube hops from the form to the script to the phone, then the game shows what the rule gives this player.
(() => {
  const $ = id => document.getElementById(id), stage = $('stage'), pull = $('pull'), chip = stage.querySelector('.chip');
  if (location.search.includes('readme')) document.documentElement.classList.add('readme');
  if (location.search.includes('face')) document.querySelectorAll('.brand use').forEach(u => u.setAttribute('href', '#mascot'));   // only to show the other logo
  const calm = matchMedia('(prefers-reduced-motion:reduce)').matches, still = location.search.includes('still');
  const BYTES = ${BYTES}, MINE = ${T.mine}, PAYS = ${JSON.stringify(T.pays)}, under = () => +stage.querySelector('[name=under]:checked').value;
  const spot = n => { const a = stage.getBoundingClientRect(), b = stage.querySelectorAll('.pk')[n].getBoundingClientRect(); return [b.left - a.left + b.width / 2, b.top - a.top + b.height * .25]; };   // the notch of each pocket
  const rest = () => { const [x, y] = spot(2); chip.style.setProperty('--x', x + 'px'); chip.style.setProperty('--y', y + 'px'); };
  const form = v => { $('num').value = v; pull.style.setProperty('--fill', (v - 30) / 80 * 100 + '%'); };
  // the bytes are counted: the script as it stands, and the digits that changed
  const file = (v, u) => { $('m-price').textContent = v; $('m-under').textContent = u; $('bytes').textContent = BYTES - ${String(START).length + String(T.rules[0][0]).length} + String(v).length + String(u).length; };
  const game = (v, u) => { const low = MINE < u, pay = low ? v : 120; $('price').src = 'pictures/price-' + pay + '.webp'; $('game').alt = ${JSON.stringify(T.phone)}.replace('PRICE', pay); $('pays').textContent = PAYS[low ? 0 : 1]; };
  const again = (el, cls) => { el.classList.remove(cls); void el.offsetWidth; el.classList.add(cls); };
  let run;
  function send(what) {
    const v = +pull.value, u = under(); form(v);
    if (calm || still || !chip.animate) { file(v, u); game(v, u); return; }
    const p = [spot(0), spot(1), spot(2)].map(([x, y]) => 'translate(' + x + 'px,' + y + 'px) rotate(');
    run && run.cancel();
    const up = ([x, y], h) => 'translate(' + x + 'px,' + (y - h) + 'px) rotate(';
    const s = [spot(0), spot(1), spot(2)];
    run = chip.animate([{ transform: p[0] + '-12deg)' }, { transform: up(s[0], 22) + '40deg) scale(1.7)', offset: .12 }, { transform: up(s[1], 22) + '150deg) scale(1.7)', offset: .4 }, { transform: p[1] + '168deg)', offset: .5 }, { transform: up(s[1], 22) + '200deg) scale(1.7)', offset: .6 }, { transform: up(s[2], 22) + '330deg) scale(1.7)', offset: .9 }, { transform: p[2] + '348deg)' }], { duration: ${900}, easing: 'cubic-bezier(.6,.05,.2,1)' });
    setTimeout(() => { file(v, u); again($('sent'), 'flash'); again($(what), 'new'); }, 430);
    run.onfinish = () => { game(v, u); again($('phone'), 'land'); };
  }
  pull.addEventListener('input', () => send('m-price'));
  const picks = [...stage.querySelectorAll('[name=under]')]; picks.forEach(r => r.addEventListener('change', () => send('m-under')));
  stage.querySelectorAll('.fold').forEach(f => f.addEventListener('click', () => { const open = f.previousElementSibling.classList.toggle('open'); f.setAttribute('aria-expanded', open); f.classList.toggle('open', open); }));
  addEventListener('resize', rest); rest(); form(+pull.value);
  document.fonts && document.fonts.ready.then(rest);
  for (let v = 30; v <= 120; v += 10) new Image().src = 'pictures/price-' + v + '.webp';   // 1 to 2 KB each
  // once, by itself: the rule changes, and this player with 500 coins gets the low price
  const film = location.search.includes('film');   // film.js drives the form itself
  if (film) { picks[1].checked = true; file(+pull.value, under()); game(+pull.value, under()); }
  if (!calm && !still && !film) { picks[1].checked = true; file(+pull.value, under()); game(+pull.value, under()); let touched = false; stage.addEventListener('pointerdown', () => touched = true);
    setTimeout(() => { if (!touched) { picks[0].checked = true; send('m-under'); } }, 1400); }
  // pictures for the README: ?rule=100 and ?price=90 set a state without motion
  const q = new URLSearchParams(location.search); if (q.get('price')) pull.value = q.get('price'); if (q.get('rule')) picks.forEach(r => r.checked = r.value === q.get('rule'));
  if (q.get('price') || q.get('rule')) { form(+pull.value); file(+pull.value, under()); game(+pull.value, under()); }
})();
</script>
</body>
</html>
`;
fs.writeFileSync(here('front.html'), page);
console.log('front.html', page.length, 'bytes');

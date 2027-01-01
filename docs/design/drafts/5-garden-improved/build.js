// node build.js [logo] : words.js, colors.css, drawings.js and logos.js become index.html. The logo is 8 when nothing else is said.
const fs = require('fs'), path = require('path');
const T = require('./words.js'), D = require('./drawings.js'), { mark } = require('./logos.js');
const esc = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
function code(text) {
  return text.split('\n').map(line => {
    let out = '', i = 0, m; const find = /(\/\/ .*$)|(`[^`]*`|"[^"]*")|\b(public|sealed|partial|class|int|void|string|get|private|set|const|function|return)\b|\b(\d+)\b|\[\[(.*?)\]\]/g;
    while ((m = find.exec(line))) { out += esc(line.slice(i, m.index)) + (m[5] ? `<mark>${m[5]}</mark>` : `<i class="${m[1] ? 'c' : m[2] ? 's' : m[3] ? 'k' : 'n'}">${esc(m[0])}</i>`); i = m.index + m[0].length; }
    return out + esc(line.slice(i));
  }).join('\n');
}
const pic = (n, alt) => `<img src="pictures/${n}.webp" alt="${alt}">`, a = ([text, to], c) => `<a class="${c}" href="${to}">${text}</a>`;
const head = s => `<div class="head"><span class="who">${s.who}</span><h2>${s.title}</h2><p>${s.lead}</p></div>`;
const sign = ok => `<svg viewBox="0 0 18 18" aria-hidden="true"><path fill="none" stroke="${ok ? '#1c7f3f' : '#5d6759'}" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" d="${ok ? 'M2 9.500l5 5L16 4' : 'M4 4l10 10M14 4L4 14'}"/></svg>`;
function page(n) {
  const t = T.top, L = s => mark(n, s), w = T.today;
  return `<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>PocketWasm: change your Unity game without an app update</title><meta name="description" content="${t.lead}"><link rel="stylesheet" href="style.css"></head><body>
<div class="top">${D.sun}${D.cloud(124, 'class="cl" style="left:668px;top:86px"')}${D.cloud(96, 'class="cl" style="right:-34px;top:250px"')}${D.hills}
<header class="in bar"><a class="brand" href="./">${L(42)}${T.name}</a><nav>${T.menu.map(m => a(m, '')).join('')}</nav><nav class="jumps">${T.jumps.map(m => a(m, '')).join('')}</nav></header>
<main class="in first">
<div class="say"><h1>${t.title}</h1><p>${t.lead}</p><div class="go">${a(t.go, 'btn')}${a(t.second, 'btn plain')}<small>${t.note}</small></div></div>
<div class="card"><h3>${t.form}</h3><div class="row"><div><span class="name">${t.price}</span><div class="pull"><span class="slide"></span><b class="field">${t.priceValue}</b></div></div><div><span class="name">${t.label}</span><b class="field">${t.titleValue}</b></div></div>${D.arrow}</div>
<div class="card sent"><h3>${t.sent}</h3><pre>${code(t.json)}</pre><p>${t.size} <b>${t.same}</b></p>${D.arrow}</div>
<div class="phone">${pic('phone', t.phone)}</div></main>
<div class="in beds">${['tulip', 'sprout', 'sunflower', 'tree', 'sprout', 'tulip'].map(p => D.bed(p, 112)).join('')}</div></div>
<ul class="in facts">${T.facts.map(f => `<li><h3>${f[0]}</h3><p>${f[1]}</p></li>`).join('')}</ul>
<section class="in"><div class="head"><h2>${T.how.title}</h2></div><ol class="three">${T.how.steps.map((s, i) => `<li>${D.steps[i]}<h3>${i + 1}. ${s[0]}</h3><p>${s[1]}</p></li>`).join('')}</ol></section>
<section class="in" id="events">${head(T.events)}<ul class="four">${T.events.list.map(e => `<li>${pic(e[0], '')}<h3>${e[1]}</h3><p>${e[2]}</p></li>`).join('')}</ul><ul class="notes">${T.events.notes.map(e => `<li><h3>${e[0]}</h3><p>${e[1]}</p></li>`).join('')}</ul></section>
<section class="in"><div class="head"><h2>${w.title}</h2></div><table class="desk"><thead><tr><td></td>${w.ways.map(x => `<th>${x[0]}</th>`).join('')}</tr></thead><tbody>${w.rows.map((r, i) => `<tr><th>${r}</th>${w.ways.map(x => `<td>${x[i + 1]}</td>`).join('')}</tr>`).join('')}</tbody></table><ul class="ph">${w.ways.map(x => `<li><h3>${x[0]}</h3>${w.rows.map((r, i) => `<p><b>${w.short[i]}:</b> ${x[i + 1]}</p>`).join('')}</li>`).join('')}</ul><p>${w.note}</p></section>
<section class="in" id="games">${head(T.games)}<div class="play"><div class="card"><h3>${T.games.file}</h3><pre class="box">${code(T.games.code)}</pre><p><b>${T.games.said}</b> ${T.games.was}</p></div>${pic('arena', 'The hero shoots 25 times a second')}</div><ul class="four tiles">${T.games.list.map(g => `<li>${pic(g[0], '')}<h3>${g[1]}</h3></li>`).join('')}</ul><div class="acts">${a(T.games.go, 'btn')}</div></section>
<div class="mist"><section class="in" id="code">${head(T.code)}<div class="code"><div class="card"><pre>${code(T.code.code)}</pre></div><div class="card" id="install"><h3>${T.code.install}</h3><pre class="box">${esc(T.code.command).replace(/\//g, '/<wbr>')}</pre><p>${T.code.need} ${T.code.close}</p><div class="acts">${a(T.code.go, 'lnk')}</div></div></div></section></div>
<section class="in write"><div>${head(T.write)}<pre class="box">${code(T.write.code)}</pre><div class="acts"><a class="btn">${T.write.run}</a><a class="btn plain">${T.write.two}</a></div></div><div class="card"><h3>The engine says</h3><div class="out">${T.write.out.map(o => `<div>${o[0]}<b>${o[1]}</b><b>${o[2]}</b></div>`).join('')}</div><p class="same">${T.write.same}</p><div class="acts"><p>${T.write.stays}</p></div></div></section>
<section class="in"><h2>${T.ask.title}</h2><ul class="rows">${T.ask.list.map(q => `<li><h3>${q[0]}</h3><div><p>${q[1]}</p><p>${q[2]}</p></div>${a(q[3], 'lnk')}</li>`).join('')}</ul></section>
<section class="in fit"><h2>${T.fit.title}</h2><div class="card"><h3>Yes</h3><ul>${T.fit.yes.map(x => `<li>${sign(1)}${x}</li>`).join('')}</ul></div><div class="card no"><h3>No</h3><ul>${T.fit.no.map(x => `<li>${sign(0)}${x}</li>`).join('')}</ul></div></section>
<div class="mist"><section class="in made"><span class="lg">${mark(n, 124, { hole: '#f3f9ef' }).replace('width="124" height="124"', 'width="100%"')}</span><div><h2>${T.made.title}</h2><p>${T.made.text}</p></div></section></div>
<section class="in more"><h2>${T.more.title}</h2><ul>${T.more.list.map(m => `<li>${a(m, 'lnk')}</li>`).join('')}</ul><p class="help" style="color:var(--ink)">${T.help[0]} ${a(T.help.slice(1), 'lnk')}</p></section>
<footer><div class="in"><span class="brand">${L(34)}${T.name}</span><span>${T.end}</span></div></footer>
</body></html>`;
}
module.exports = { page };
if (require.main === module) fs.writeFileSync(path.join(__dirname, 'index.html'), page(Number(process.argv[2] || 8)));

(async () => {
  const sleep = ms => new Promise(r => setTimeout(r, ms)), told = (...a) => fetch('/said', { method: 'POST', body: a.join(' ') + '\n' }), begin = performance.now()
  addEventListener('error', e => told('ERROR', e.message)); addEventListener('unhandledrejection', e => told('ERROR', e.reason))
  while (!document.querySelectorAll('#tabs button').length) { if (performance.now() - begin > 60000) return told('NOT LOADED', message.textContent); await sleep(100) }
  await told('ready after', Math.round(performance.now()), 'ms', navigator.userAgent, 'dpr', devicePixelRatio, innerWidth + 'x' + innerHeight)
  const command = c => new Promise(r => ask(c, r)), look = async () => JSON.parse((await command({ do: 'look' })).text), words = () => message.className + '[' + message.textContent + ']'
  const tab = async n => { [...document.querySelectorAll('#tabs button')].find(b => b.textContent === n).click(); await sleep(1500) }
  const rate = () => new Promise(r => { let n = 0, b; const f = t => { b ??= t; n++; t - b < 2000 ? requestAnimationFrame(f) : r(((n - 1) * 1000 / (t - b)).toFixed(1)) }; requestAnimationFrame(f) })
  const gap = (what, wait) => new Promise(r => { let last = performance.now(), most = 0; const end = last + wait + 300, f = () => { const t = performance.now(); most = Math.max(most, t - last); last = t; t < end ? requestAnimationFrame(f) : r(Math.round(most)) }; requestAnimationFrame(f); setTimeout(what, 300) })
  const box = async on => { if (at('engine').checked !== on) { at('engine').click(); await sleep(800) } return at('engine').checked + ' ' + words() }
  if (new URL(location).searchParams.get('self') === 'pictures') { for (const n of ['arena.js', 'board.lua', 'towers.js']) { await tab(n); await sleep(5000); await told('PICTURE', n); await sleep(4000) } for (const r of ['60', '30', '0']) { at('rate').value = r; at('rate').onchange(); await sleep(2500); await told('PICTURE', 'rate-' + r); await sleep(4000) } await told('height', document.body.offsetHeight, innerHeight); return told('SELF END') }
  if (new URL(location).searchParams.get('self') !== 'all') {
    await tab('arena.js'); const g = []; for (let i = 0; i < 12; i++) { g.push(await gap(() => at('loop').click(), 1200)); at('back').click(); await sleep(400) } await told('12 loops in a row, arena.js, PocketWasm, longest frame each', g.join(' '), 'ms')
    const q = []; for (let i = 0; i < 5; i++) { const t = performance.now(); at('again').click(); q.push(Math.round(performance.now() - t)); await sleep(500) } await told('from the front, each', q.join(' '), 'ms')
    await tab('towers.js'); for (const r of ['60', '30', '0']) { at('rate').value = r; at('rate').onchange(); await sleep(2500); await told('PICTURE', 'rate-' + r); await sleep(5000) }
    return told('SELF END')
  }
  for (const n of ['arena.js', 'board.lua', 'towers.js']) { await tab(n); await sleep(4000); await told('PICTURE', n); await sleep(5000); await told(n, words(), 'frames', await rate(), 'ms', (await look()).milliseconds) }
  await tab('arena.js'); const g0 = (await look()).state; code.value = code.value.replace('MONSTER_SPEED = 11', 'MONSTER_SPEED = 60'); code.oninput(); await sleep(1200); const g1 = (await look()).state; await told('a changed number', words(), 'gold', g0.gold, g1.gold); at('back').click(); await sleep(500)
  for (const on of [false, true]) {
    await told('the box', await box(on))
    for (const n of ['arena.js', 'board.lua', 'towers.js']) { await tab(n); const g = await gap(() => at('loop').click(), 2500), w = words(), a = JSON.stringify((await look()).state); await sleep(1500); await told('a loop', n, on ? 'the browser' : 'PocketWasm', 'longest frame', g, 'ms', w, 'plays on', a !== JSON.stringify((await look()).state)); at('back').click(); await sleep(700); await told('  back', words()) }
  }
  for (let round = 0; round < 1; round++) for (const on of [false, true]) {
    await box(on)
    for (const n of ['arena.js', 'towers.js', 'board.lua']) {
      await tab(n); at('again').click(); await sleep(1500)
      const r = await command({ do: 'run', code: n === 'arena.js' ? 'state.hp = 100000; state.power = 0; state.wave = 9; nextWave()' : n === 'towers.js' ? 'state.gold = 5000; state.lives = 100000; state.wave = 9; state.left = 400' : 'state.gold = 500' })
      if (n === 'towers.js') for (const [x, y] of [[8, 30], [-8, 30], [38, 30], [-38, 2], [0, 0], [38, 0], [-8, -30], [10, -30]]) { await command({ do: 'touch', x, y, toX: x, toY: y, seconds: 0.05 }); await sleep(200) }
      const all = [], many = []; for (let i = 0; i < (n === 'board.lua' ? 8 : 30); i++) { await sleep(500); const l = await look(); all.push(l.milliseconds); many.push(Object.keys(l.state.monsters ?? l.state.beetles ?? {}).length) }
      await told('load', n, on ? 'the browser' : 'PocketWasm', 'ms, median', [...all].sort((a, b) => a - b)[all.length >> 1].toFixed(3), 'most', Math.max(...all).toFixed(3), 'on the screen', Math.max(...many), 'frames', await rate(), r.ok ? '' : r.text)
    }
  }
  await tab('arena.js'); const g = await gap(() => { for (let i = 0; i < 150; i++) at('again').click() }, 4000); await told('150 times, the browser: longest frame', g, 'ms', words()); await sleep(1000); await told('after it', words(), 'frames', await rate())
  await box(false); await tab('towers.js'); for (const r of ['60', '30', '0']) { at('rate').value = r; at('rate').onchange(); await sleep(2500); await told('PICTURE', 'rate-' + r); await sleep(4000) }
  await told('SELF END')
})()

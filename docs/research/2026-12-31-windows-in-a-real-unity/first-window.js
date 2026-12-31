function onWindow() {}
const wait = async s => { const t = Date.now(); while (Date.now() - t < s * 1000) try { await windows.load('nothing') } catch {} }
const fill = w => { windows.fill(w, ['title', 'text', 'time', 'buy'], ['Weekend chest', 'Gems and a hat, for two days', 'Until Sunday', 'Get it for 300']) }
await wait(3)
for (const name of ORDER) {
  await windows.load(name)
  await wait(1)
  console.log('MARK ' + name)
  const w = windows.open(name)
  if (name === 'offer') fill(w)
  if (name === 'shop') windows.rows(w, 'offers', ['name', 'buy'], ['50 gems', '100', 'A red hat', '250', 'A chest', '400'])
  if (name === 'late-1') windows.rows(w, 'list', ['name'], [...Array(20).keys()].map(i => 'row ' + i))
  await windows.play(w, [{ seconds: 0.4 }])
  windows.close(w)
  await wait(1)
}
console.log('END')

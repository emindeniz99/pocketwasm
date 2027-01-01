// The game of the sample Event demo, built by Unity, in a canvas. The page events/ has it beside its form, and events/game/ has it alone, for a page that holds it in a frame. The commands are those of EventDemo.cs, class Command.

/** kit.build: the names of Unity's files, which lie in from. heard: what the game says by itself, such as "print" or "open", with its text. part: how much of it is there, 0 to 1. */
export function garden(kit, canvas, from, heard, part) {
  let unity, next = 1
  const asked = new Map(), { loader, data, framework, code, symbols, company, product, version } = kit.build

  // The game calls it through EventDemo.jslib.
  window.eventDemo = (kind, text) => {
    if (kind === 'answer') { const answer = JSON.parse(text); asked.get(answer.id)?.(answer); asked.delete(answer.id) } else heard(kind, text)
  }

  const ready = new Promise((then, fail) => {
    document.head.append(Object.assign(document.createElement('script'), { src: from + 'Build/' + loader, onerror: () => fail('A file is missing.'), onload: () => createUnityInstance(canvas, {
      dataUrl: from + 'Build/' + data, frameworkUrl: from + 'Build/' + framework, ...code && { codeUrl: from + 'Build/' + code }, ...symbols && { symbolsUrl: from + 'Build/' + symbols }, streamingAssetsUrl: from + 'StreamingAssets', companyName: company, productName: product, productVersion: version,
      // Unity opens a window for each error that the page hears of. One without a file is of somebody else's script, such as the one that Safari runs for Share.
      errorHandler: (text, file) => !file && text.startsWith('Script error'),
    }, part).then(instance => { unity = instance; then() }, fail) }))
  })
  ready.catch(() => { })

  /** Gives a command to the game, and its answer. While it loads all of them wait. */
  const ask = async command => {
    try { await ready } catch { return { ok: false, text: 'the game is not there' } }
    return new Promise(then => { const id = next++; asked.set(id, then); unity.SendMessage('Event Demo', 'FromPage', JSON.stringify({ id, ...command })) })
  }
  /** The same, until the player sees it: the game has done it, and the browser draws. */
  const timed = async command => {
    const start = performance.now(), answer = await ask(command)
    await new Promise(then => { requestAnimationFrame(then); setTimeout(then, 200) })
    return { ...answer, took: Math.max(1, Math.round(performance.now() - start)) }
  }
  return { ready, ask, timed }
}

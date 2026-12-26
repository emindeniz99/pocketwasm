// A small game for the preview of the panel: what the functions of game.d.ts do there. The team of a real game writes this beside its own game.d.ts.
// It runs beside the engine and not in the page. show(what, value) tells the page what the player sees: shop, badge, dialog, player.

/** player: { name, level, coins, bought, things, saved }. A function gets what the script gives, lists and objects already read, and gives a value or throws. */
export function game(player, show) {
  let dialog = null
  const seen = () => show('player', player)
  const ask = (text, buttons, id) => {
    if (dialog !== null) throw new Error('a dialog is open already')
    dialog = id
    show('dialog', { text, buttons })
  }
  const add = (items) => {
    for (const { kind, count } of items) {
      if (!Number.isInteger(count) || count < 1) throw new Error(`no such number of things: ${count}`)
      if (kind === 'gold') player.coins += count
      else player.things.push(`${count} ${kind}`)
    }
    seen()
  }
  return {
    // Those for which the script stands still. Like a function with a Promise they get an id at the end, and give nothing.
    waits: ['askNow'],
    functions: {
      playerName: () => player.name, level: () => player.level, coins: () => player.coins, bought: () => player.bought,
      pay: (price) => {
        // Also no price below zero, which would give coins, and none that is no number.
        if (!(price >= 0)) throw new Error('no price: ' + price)
        if (price > player.coins) throw new Error('not enough coins')
        player.coins -= price
        seen()
      },
      giveItems: add,
      showOffer: (offer, secondsLeft) => { show('shop', { ...offer, secondsLeft }) },
      hideOffer: (id) => { player.bought.push(id); show('shop', null); seen() },
      ask, askNow: ask, askThen: ask,
      showBadge: (text, secondsLeft) => { show('badge', { text, secondsLeft }) },
      hideBadge: () => { show('badge', null) },
      saved: () => player.saved,
      save: (text) => { player.saved = text; seen() },
    },
    /** The player touched a button of the dialog, or closed it: null. Gives whose answer it is, or null. */
    touch: () => { const id = dialog; dialog = null; if (id !== null) show('dialog', null); return id },
  }
}

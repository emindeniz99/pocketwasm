// A small game for the preview of the panel: what the functions of game.d.ts do there. The team of a real game writes this beside its own game.d.ts. The limits come from the table in host/EventHost.cs: rules.mjs reads them.
// It runs beside the engine and not in the page. show(what, value) tells the page what the player sees: shop, badge, dialog, player. answer(id, value) gives a script what it waits for.

import { refused } from './rules.mjs'

/** player: { name, level, coins, bought, things, saved, rewards, settings, names }. names: { gem: ['gem', 'gems'] } in the language of the player. A function gets what the script gives, lists and objects already read, and gives a value or throws. */
export function game(player, show, answer, rules) {
  let dialog = null, offer = null
  const seen = () => show('player', player)
  // to: what each button gives.
  const open = (content, id, to = (n) => n) => {
    if (dialog !== null) throw new Error('a window of this event is open already')
    dialog = { id, to }
    show('dialog', content)
  }
  const ask = (text, buttons, id) => open({ text, buttons }, id)
  const may = (name, ...args) => { const why = refused(name, args, rules); if (why) throw new Error(why) }
  const add = (items) => {
    may('giveItems', items)
    for (const { kind, count } of items) if (kind === 'gold') player.coins += count; else player.things.push({ kind, count })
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
        // Who pays the price of the offer that is there has bought it, once.
        if (offer !== null && price === offer.price && !player.bought.includes(offer.id)) player.bought.push(offer.id)
        seen()
      },
      giveItems: add,
      giveReward: (id, items) => { if (player.rewards.includes(id)) return false; may('giveReward', id, items); player.rewards.push(id); add(items); return true },
      giveDrawn: (id, choices) => {
        if (player.rewards.includes(id)) return null
        may('giveDrawn', id, choices)
        let drawn = Math.floor(Math.random() * choices.reduce((n, c) => n + c.shares, 0)), place = 0
        while (drawn >= choices[place].shares) drawn -= choices[place++].shares
        player.rewards.push(id); add(choices[place].items)
        return place
      },
      nameOf: (items) => { may('giveItems', items); return items.map(({ kind, count }) => `${count} ${(player.names?.[kind] ?? [kind, kind + 's'])[count === 1 ? 0 : 1]}`).join(', ') },
      showOffer: (o, secondsLeft) => { may('showOffer', o); offer = o; show('shop', { ...o, secondsLeft }) },
      hideOffer: (id) => { if (offer?.id === id) { offer = null; show('shop', null) } },
      ask, askNow: ask, askThen: ask,
      showWindow: (content, id) => open(content, id),
      showBadge: (text, secondsLeft) => { show('badge', { text, secondsLeft }) },
      hideBadge: () => { show('badge', null) },
      saved: () => player.saved,
      save: (text) => { player.saved = text; seen() },
      remote: (name) => player.settings[name] ?? null,
      // There is no server here: each answer is good and empty.
      request: (path, body, id) => { if (!path.startsWith('/events/')) throw new Error('an event can ask for /events/ only'); answer(id, { status: 200, text: '' }) },
      loadPicture: (name, id) => answer(id, true),
      playSound: () => { }, playEffect: () => { },
      products: (ids, id) => answer(id, ids.map(p => ({ id: p, title: p, price: 'no real price' }))),
      buy: (product, id) => open({ title: 'The store', text: `Buy ${product}? Nothing is sold here.`, buttons: ['Buy', 'Fails'] }, id, (n) => n === null ? 'cancelled' : ['bought', 'failed'][n]),
    },
    /** The player touched a button of the window, or closed it: null. */
    touch(button) { if (dialog === null) return; const { id, to } = dialog; dialog = null; show('dialog', null); answer(id, to(button)) },
  }
}

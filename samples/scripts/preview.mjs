// A small game for the preview of the panel: what the functions of game.d.ts do there. The team of a real game writes this beside its own game.d.ts. The limits come from the table in host/EventHost.cs: rules.mjs reads them.
// It runs beside the engine and not in the page. show(what, value) tells the page what the player sees: shop, badge, dialog, player. answer(id, value) gives a script what it waits for.

import { changed, kinds, refused, wrongView } from './rules.mjs'

/** What the preview can tell the script, as IEventHappenings of the game. */
export const happenings = ['levelWon', 'levelLost', 'coinsSpent']

/** player: { name, level, coins, bought, things, saved, rewards, settings, names }. names: { gem: ['gem', 'gems'] } in the language of the player. A function gets what the script gives, lists and objects already read, and gives a value or throws. */
export function game(player, show, answer, rules) {
  let dialog = null, offer = null, view = null
  const pictures = new Set()
  const draw = (parts) => { const why = wrongView(parts, rules) ?? (parts.some(p => p.picture && !pictures.has(p.picture)) ? 'load the picture first' : null); if (why) throw new Error(why); view = parts; show('view', view) }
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
  const functions = {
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
    loadPicture: (name, id) => { pictures.add(name); answer(id, true) },
    playSound: () => { }, playEffect: () => { },
    products: (ids, id) => answer(id, ids.map(p => ({ id: p, title: p, price: 'no real price' }))),
    buy: (product, id) => open({ title: 'The store', text: `Buy ${product}? Nothing is sold here.`, buttons: ['Buy', 'Fails'] }, id, (n) => n === null ? 'cancelled' : ['bought', 'failed'][n]),
    // Version 2.
    has: (what) => { const [of, one] = what.split('.'); return one === undefined ? Object.hasOwn(functions, of) : of === 'showView' ? kinds.includes(one) : of === 'happened' && happenings.includes(one) },
    hostVersion: () => 2,
    showView: (parts) => { may('showView', parts); draw(changed([], parts)) },
    changeView: (parts) => { may('changeView', parts); if (view === null) throw new Error('there is no view to change'); draw(changed(view, parts)) },
    hideView: () => { view = null; show('view', null) },
    facts: () => ({ language: 'en', country: '', platform: 'android', app: '1.0.0', days: 0, ...player.facts }),
    // The game mixes better; here the same test and player give the same group too.
    group: (test, groups) => [...test + '/' + (player.id ?? player.name)].reduce((n, c) => (n * 31 + c.charCodeAt(0)) % 1000003, 7) % groups,
    // The page writes each call down, so these need nothing more.
    openScreen: () => true,
    track: (name, facts) => may('track', name, facts),
  }
  const all = {
    // Those for which the script stands still. Like a function with a Promise they get an id at the end, and give nothing.
    waits: ['askNow'],
    functions,
    /** The player touched a button of the window, or closed it: null. */
    touch(button) { if (dialog === null) return; const { id, to } = dialog; dialog = null; show('dialog', null); answer(id, to(button)) },
    /** The player touched a part of the view. What the script hears of it: [id, text], or null. */
    used(id, text) {
      if (view === null) return null
      if (id === 'close') { view = null; show('view', null); return [id, text] }
      const one = view.find(p => p.id === id)
      if (!one) return null
      if (one.kind === 'field') one.text = text = text.slice(0, rules.LettersInField)
      if (one.kind === 'tabs') { one.value = +text; show('view', view) }
      return [id, text]
    },
  }
  return all
}

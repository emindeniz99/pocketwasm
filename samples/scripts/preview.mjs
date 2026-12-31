// A small game for the preview of the panel: what the functions of game.d.ts do there. The team of a real game writes this beside its own game.d.ts. The limits come from the table in host/EventHost.cs: rules.mjs reads them.
// It runs beside the engine and not in the page. show(what, value) tells the page what the player sees: shop, badge, dialog, player. answer(id, value) gives a script what it waits for.

import { changed, isKind, refused, written, wrongView } from './rules.mjs'

/** What the preview can tell the script, as IEventHappenings of the game. */
export const happenings = ['levelWon', 'levelLost', 'coinsSpent']

/** player: { name, level, coins, bought, things, saved, rewards, settings, names }. names: { gem: ['gem', 'gems'] } in the language of the player. A function gets what the script gives, lists and objects already read, and gives a value or throws. */
export function game(player, show, answer, rules) {
  let dialog = null, offer = null, view = null
  // As EventHost: the time that passed, how long the player has peace, what waits for the end of it, and what the player agreed to pay until when.
  let passed = 0, restUntil = 0, saidNo = false, agreed = null, taken = 0, screens = [], later = { view: null, dialog: null }
  const isResting = () => passed < restUntil, rest = () => { restUntil = passed + rules.SecondsAfterClose * 1000 }, touch = () => { restUntil = passed; touchedUntil = passed + rules.SecondsToPay * 1000; saidNo = false; settle() }
  // An ad and a window of the phone open for a touch, once.
  let touchedUntil = -1, things = [], reminders = {}
  const isTouched = () => { const r = passed <= touchedUntil; touchedUntil = -1; return r }
  const there = (id) => { const one = things.find(t => t.id === id); if (!one) throw new Error(`there is no thing ${id}: wait for put`); return one }
  // What waited comes.
  const settle = () => { if (isResting()) return; for (const what of ['view', 'dialog']) { const go = later[what]; later[what] = null; go?.() } }
  const wait = () => show('log', { level: 'preview', line: 'The player has just closed a window. This one comes after {n} seconds, or at a touch.', values: { n: rules.SecondsAfterClose } })
  let isDrawn = false
  const drawn = () => { if (isDrawn || !isResting()) { isDrawn = true; later.view = null; show('view', view) } else { if (!later.view) wait(); later.view = () => { if (view !== null) drawn() } } }
  const pictures = new Set()
  const draw = (parts) => { const why = wrongView(parts, rules) ?? (parts.some(p => p.picture && !pictures.has(p.picture)) ? 'load the picture first' : null); if (why) throw new Error(why); view = parts; drawn() }
  const seen = () => show('player', player)
  // to: what each button gives.
  const open = (content, id, to = (n) => n) => {
    if (dialog !== null) throw new Error('a window of this event is open already')
    dialog = { id, to, price: content.price ?? 0 }
    const go = () => show('dialog', content)
    if (isResting()) { later.dialog = go; wait() } else go()
  }
  const may = (name, ...args) => { const why = refused(name, args, rules); if (why) throw new Error(why) }
  const ask = (text, buttons, id) => { may('ask', text, buttons); open({ text, buttons }, id) }
  const no = 'the player does not want to pay'
  const take = (price) => {
    player.coins -= price
    // Who pays the price of the offer that is there has bought it, once.
    if (offer !== null && price === offer.price && !player.bought.includes(offer.id)) player.bought.push(offer.id)
    seen()
  }
  const add = (items) => {
    for (const { kind, count } of items) if (kind === 'gold') player.coins += count; else player.things.push({ kind, count })
    seen()
  }
  const functions = {
    playerName: () => player.name, level: () => player.level, coins: () => player.coins, bought: () => player.bought,
    // With an id the script stands still for the answer: waits says when.
    pay: (price, id) => {
      may('pay', price)
      if (price > player.coins) throw new Error('not enough coins')
      if (agreed?.price === price && passed <= agreed.until) agreed = null
      else if (price <= rules.CoinsWithoutAsking - taken) taken += price
      else if (saidNo) throw new Error(no)
      else return open({ text: 'The game asks: do you want to pay?', buttons: ['Pay'], price }, id, (n) => { saidNo = n === null; if (saidNo) return { error: no }; if (price > player.coins) return { error: 'not enough coins' }; agreed = null; take(price); return null })
      take(price)
    },
    giveItems: (items) => { may('giveItems', items); add(items) },
    giveReward: (id, items) => { may('giveReward', id, items); if (player.rewards.includes(id)) return false; player.rewards.push(id); add(items); return true },
    giveDrawn: (id, choices) => {
      may('giveDrawn', id, choices)
      if (player.rewards.includes(id)) return null
      let drawn = Math.floor(Math.random() * choices.reduce((n, c) => n + c.shares, 0)), place = 0
      while (drawn >= choices[place].shares) drawn -= choices[place++].shares
      player.rewards.push(id); add(choices[place].items)
      return place
    },
    nameOf: (items) => { may('nameOf', items); return items.map(({ kind, count }) => `${count} ${(player.names?.[kind] ?? [kind, kind + 's'])[count === 1 ? 0 : 1]}`).join(', ') },
    showOffer: (o, secondsLeft) => { may('showOffer', o); offer = o; show('shop', { ...o, secondsLeft }) },
    hideOffer: (id) => { may('hideOffer', id); if (offer?.id === id) { offer = null; show('shop', null) } },
    ask, askNow: ask, askThen: ask,
    showWindow: (content, id) => { may('showWindow', content); if (content.picture && !pictures.has(content.picture)) throw new Error('load the picture first: ' + content.picture); open(content, id) },
    showBadge: (text, secondsLeft) => { may('showBadge', text); show('badge', { text, secondsLeft }) },
    hideBadge: () => { show('badge', null) },
    saved: () => player.saved,
    save: (text) => { may('save', text); player.saved = text; seen() },
    remote: (name) => { may('remote', name); return player.settings[name] ?? null },
    // There is no server here: each answer is good and empty.
    request: (path, body, id) => { may('request', path, body); answer(id, { status: 200, text: '' }) },
    loadPicture: (name, id) => { may('loadPicture', name); pictures.add(name); answer(id, true) },
    playSound: (name) => may('playSound', name), playEffect: (name) => may('playEffect', name),
    products: (ids, id) => { may('products', ids); answer(id, ids.map(p => ({ id: p, title: p, price: 'no real price' }))) },
    buy: (product, id) => {
      may('buy', product)
      if (saidNo || isResting()) return void answer(id, 'cancelled')
      open({ title: 'The store', text: `Buy ${product}? Nothing is sold here.`, buttons: ['Buy', 'Fails'] }, id, (n) => { saidNo = n === null; return n === null ? 'cancelled' : ['bought', 'failed'][n] })
    },
    // Version 2.
    has: (what) => { const [of, one] = what.split('.'); return one === undefined ? Object.hasOwn(functions, of) && (of !== 'giveItems' || !!rules.ServerClock) : of === 'showView' ? one === 'gone' || isKind(one, rules) : of === 'happened' && happenings.includes(one) },
    hostVersion: () => 3,
    showView: (parts) => { may('showView', parts); draw(changed([], parts)) },
    changeView: (parts) => { may('changeView', parts); if (view === null) throw new Error('there is no view to change'); draw(changed(view, parts)) },
    hideView: () => { view = null; isDrawn = false; later.view = null; show('view', null) },
    facts: () => ({ language: 'en', country: '', platform: 'android', app: '1.0.0', days: 0, minutesFromUtc: -new Date().getTimezoneOffset(), ...player.facts }),
    // The game mixes better; here the same test and player give the same group too.
    group: (test, groups) => may('group', test, groups) ?? [...test + '/' + (player.id ?? player.name)].reduce((n, c) => (n * 31 + c.charCodeAt(0)) % 1000003, 7) % groups,
    // The page writes each call down, so these need nothing more.
    openScreen: (name, data) => { may('openScreen', name, data); screens = screens.filter(at => at > passed - 60000); return !isResting() && screens.length < rules.ScreensInMinute && screens.push(passed) > 0 },
    track: (name, facts) => may('track', name, facts),
    // Version 3.
    remind: (id, text, seconds) => {
      may('remind', id, text, seconds)
      reminders = Object.fromEntries(Object.entries(reminders).filter(([k, due]) => k !== id && due > passed))
      if (text === '') return false
      if (Object.keys(reminders).length >= rules.Reminders) throw new Error(`an event has ${rules.Reminders} reminders at most`)
      reminders[id] = passed + seconds * 1000
      return true
    },
    showAd: (place, id) => { may('showAd', place); if (!isTouched()) return void answer(id, 'none'); open({ title: 'An ad', text: 'Here the game shows one.', buttons: ['Watched to the end'] }, id, (n) => n === null ? 'closed' : 'watched') },
    share: (text, picture, id) => { may('share', text, picture); if (picture !== null && !pictures.has(picture)) throw new Error('load the picture first: ' + picture); if (!isTouched()) return void answer(id, false); open({ title: 'The phone shares', text, picture, buttons: ['Share'] }, id, (n) => n !== null) },
    askForRating: () => { },
    vibrate: (strength) => may('vibrate', strength),
    put: (id, asset, place, to) => {
      may('put', id, asset, place)
      things = things.filter(t => t.id !== id)
      if (things.length >= rules.Things) throw new Error(`an event has ${rules.Things} things in the scene at most`)
      things.push({ id, asset, place }); show('things', things); answer(to, true)
    },
    move: (id, place, seconds) => { may('move', id, place, seconds); there(id).place = place; show('things', things) },
    play: (id, animation) => { may('play', id, animation); there(id).animation = animation; show('things', things) },
    takeAway: (id) => { may('takeAway', id); things = things.filter(t => t.id !== id); show('things', things) },
  }
  const all = {
    // Those for which the script stands still. Like a function with a Promise they get an id at the end, and give nothing.
    waits: { askNow: () => true, pay: (price) => !refused('pay', [price], rules) && price <= player.coins && !(agreed?.price === price && passed <= agreed.until) && price > rules.CoinsWithoutAsking - taken && !saidNo },
    functions,
    /** The player touched a button of the window, or closed it: null. */
    touch(button) {
      if (dialog === null) return
      const { id, to, price } = dialog
      dialog = null; show('dialog', null)
      if (button === null) rest(); else touch()
      agreed = button === 0 && price > 0 ? { price, until: passed + rules.SecondsToPay * 1000 } : null
      answer(id, to(button))
    },
    /** The player touched the badge or the offer. */
    touched: touch,
    advance(milliseconds) { passed += milliseconds; settle() },
    /** The player touched a part of the view. What the script hears of it: [id, text], or null. */
    used(id, text, isThing) {
      if (isThing) { if (!things.some(t => t.id === id)) return null; agreed = null; touch(); return [id, ''] }
      if (view === null) return null
      if (id === 'close') { view = null; isDrawn = false; show('view', null); rest(); return [id, text] }
      const one = view.find(p => p.id === id)
      if (!one) return null
      if (one.kind === 'field') { text = written(text, rules); if (text === (one.text ?? '')) return null; one.text = text }
      if (one.kind === 'button') agreed = one.price ? { price: one.price, until: passed + rules.SecondsToPay * 1000 } : null
      touch()
      if (one.kind === 'tabs') { one.value = +text; show('view', view) }
      return [id, text]
    },
  }
  return all
}

// Template: an offer in the shop for some time. It asks before it takes coins, and one player can buy it once.
import { askNow, bought, coins, giveItems, hideOffer, level, pay, showOffer, type Item, type Offer } from "game"

interface Settings { id: string; title: string; price: number; laterPrice: number; items: Item[]; minutes: number; minimumLevel: number; question: string; buy: string; later: string; tooFew: string }

let offer: Offer | null = null
let settings: Settings
let secondsLeft = 0
let asking = false
let clock: number | undefined

const fill = (text: string, price: number): string => text.split("{title}").join(settings.title).split("{price}").join(String(price))

function end(): void {
  clearInterval(clock)
  if (offer !== null) hideOffer(offer.id)
  offer = null
}

/** The game calls it when the event begins. False: this player gets no offer. */
export function start(from: Settings): boolean {
  settings = from
  if (level() < from.minimumLevel || bought().includes(from.id)) return false
  offer = { id: from.id, title: from.title, price: from.price, items: from.items }
  const half = secondsLeft = from.minutes * 60
  showOffer(offer, secondsLeft)
  clock = setInterval(() => {
    secondsLeft--
    if (secondsLeft <= 0) end()
    else if (secondsLeft === Math.floor(half / 2) && offer !== null && offer.price !== settings.laterPrice) {
      offer.price = settings.laterPrice
      showOffer(offer, secondsLeft)
    }
  }, 1000)
  return true
}

/** The game calls it when the player touches the offer. */
export function touched(): void {
  if (offer === null || asking) return
  const price = offer.price, items = offer.items
  // The script stands still here until the player answers. The clock of the offer goes on, so it can be over then.
  asking = true
  if (askNow(fill(settings.question, price), [settings.buy, settings.later]) === 0 && offer !== null) {
    if (coins() < price) askNow(fill(settings.tooFew, price - coins()), ["OK"])
    else {
      pay(price)
      giveItems(items)
      end()
    }
  }
  asking = false
}

// Template: an offer in the shop for some time. The first button of its window has the price, so a touch on it pays, and one player can buy it once.
import { bought, coins, facts, giveReward, has, hideOffer, level, loadPicture, pay, save, saved, showOffer, showWindow, type Item, type Offer } from "game"

interface Settings extends Players { id: string; title: string; picture: string; price: number; laterPrice: number; items: Item[]; minutes: number; question: string; buy: string; later: string; tooFew: string }

let offer: Offer | null = null
let settings: Settings
let secondsLeft = 0
let asking = false
let picture: string | null = null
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
  if (bought().includes(from.id)) {
    // The game ended, or refused, between the payment and the things. It knows which it gave.
    if (saved() === "pays " + from.id) giveReward(from.id, from.items)
    return false
  }
  if (!isFor(from)) return false
  offer = { id: from.id, title: from.title, price: from.price, items: from.items }
  const half = secondsLeft = from.minutes * 60
  showOffer(offer, secondsLeft)
  // Until it is there, the question comes without it.
  if (from.picture !== "") loadPicture(from.picture).then(good => { if (good) picture = from.picture })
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
export async function touched(): Promise<void> {
  if (offer === null || asking) return
  const price = offer.price, items = offer.items
  // The clock of the offer goes on while the player thinks, so it can be over then.
  asking = true
  const answer = await showWindow({ title: settings.title, text: fill(settings.question, price), picture, buttons: [settings.buy, settings.later], price })
  if (answer === 0 && offer !== null) {
    if (coins() < price) await showWindow({ title: settings.title, text: fill(settings.tooFew, price - coins()), picture: null, buttons: ["OK"] })
    else {
      // The price can have changed while the player looked. A game has sold an offer when its price is paid, so that is the one of the window again.
      if (offer.price !== price) {
        offer.price = price
        showOffer(offer, secondsLeft)
      }
      save("pays " + offer.id)
      pay(price)
      giveReward(offer.id, items)
      end()
    }
  }
  asking = false
}

// ---- Who gets the event. This part is the same in each template.
interface Players { minimumLevel?: number; minimumDays?: number; buyers?: "everybody" | "buyers" | "others"; countries?: string[] }

/** Whoever has begun the event goes on, also after a first purchase. */
function isFor(players: Players): boolean {
  const { minimumLevel = 0, minimumDays = 0, buyers = "everybody", countries = [] } = players
  if (level() < minimumLevel) return false
  const everywhere = minimumDays === 0 && countries.length === 0
  if (everywhere && buyers === "everybody" || saved() !== null) return true
  if (buyers !== "everybody" && (bought().length > 0) !== (buyers === "buyers")) return false
  if (everywhere) return true
  // A game of version 1 knows neither days nor countries.
  if (!has("facts")) return false
  const { country, days } = facts()
  return days >= minimumDays && (countries.length === 0 || countries.includes(country))
}

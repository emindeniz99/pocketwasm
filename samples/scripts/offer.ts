// A weekend offer: it stands in the shop for some time, gets cheaper near the end, and its button says what it costs.
import { ask, bought, coins, giveReward, hideOffer, level, pay, playerName, showOffer, showWindow, type Offer } from "game"

interface Settings { minutes: number; discount: number; minimumLevel: number }

const offer: Offer = {
  id: "weekend",
  title: "Weekend chest",
  price: 400,
  items: [{ kind: "gem", count: 50 }, { kind: "skin", count: 1 }],
}
let secondsLeft = 0
let clock: number | undefined

function price(discount: number): number {
  return Math.round(offer.price * (100 - discount) / 100)
}

function end(): void {
  clearInterval(clock)
  secondsLeft = 0
  hideOffer(offer.id)
}

/** The game calls it when the event begins. False: this player gets no offer. */
export function start(settings: Settings): boolean {
  if (level() < settings.minimumLevel || bought().includes(offer.id)) return false
  const seconds = secondsLeft = settings.minutes * 60
  showOffer(offer, secondsLeft)
  clock = setInterval(() => {
    secondsLeft--
    if (secondsLeft <= 0) end()
    else if (secondsLeft === seconds / 2) {
      offer.price = price(settings.discount)
      showOffer(offer, secondsLeft)
    }
  }, 1000)
  return true
}

/** The game calls it when the player touches the offer. */
export async function touched(): Promise<void> {
  if (secondsLeft === 0) return
  const things = offer.items.map(item => `${item.count} ${item.kind}`).join(", ")
  // The game draws the price on the first button. Whoever touches it is not asked again by pay.
  const answer = await showWindow({ title: offer.title, text: `${playerName()}, buy ${things} for ${offer.price} coins?`, picture: null, buttons: ["Buy", "Later"], price: offer.price })
  if (answer !== 0 || secondsLeft === 0) return
  try {
    pay(offer.price)
  } catch (e) {
    console.log("not paid:", (e as Error).message)
    await ask(`You need ${offer.price - coins()} more coins.`, ["OK"])
    return
  }
  giveReward(offer.id, offer.items)
  end()
}

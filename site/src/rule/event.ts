let price: number

function onEvent() {
  // Few coins? Pay less.
  price = garden.coins < 1000 ? 60 : 120
  const offer = windows.open('offer')
  windows.fill(offer,
    ['title', 'picture', 'count',
     'text', 'time', 'buy'],
    ['Spring flowers', 'tulip', '×3',
     '3 tulips for you', 'Today',
     String(price)])
}

function onWindow(window: number, part: string) {
  if (part === 'buy' && garden.pay(price))
    garden.give('tulip', 3)
}

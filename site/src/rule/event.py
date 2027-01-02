price = 0

def onEvent(values):
    global price
    # Few coins? Pay less.
    price = 60 if garden.coins < 1000 else 120
    offer = windows.open("offer")
    windows.fill(offer,
        ["title", "picture", "count",
         "text", "time", "buy"],
        ["Spring flowers", "tulip", "×3",
         "3 tulips for you", "Today",
         str(price)])

def onWindow(window, part, number):
    if part == "buy" and garden.pay(price):
        garden.give("tulip", 3)

local price

function onEvent()
  -- Few coins? Pay less.
  price = garden.coins < 1000 and 60 or 120
  local offer = windows.open("offer")
  windows.fill(offer,
    { "title", "picture", "count",
      "text", "time", "buy" },
    { "Spring flowers", "tulip", "×3",
      "3 tulips for you", "Today",
      tostring(price) })
end

function onWindow(window, part)
  if part == "buy" and garden.pay(price) then
    garden.give("tulip", 3)
  end
end

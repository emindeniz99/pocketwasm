import guest.event.*
import guest.garden.*
import guest.windows.*

object Rule : EventPlugin {
    var price = 0

    override fun onEvent() {
        // Few coins? Pay less.
        price = if (garden.coins < 1000) 60 else 120
        val offer = windows.open("offer")
        windows.fill(offer,
            listOf("title", "picture", "count", "text", "time", "buy"),
            listOf("Spring flowers", "tulip", "×3", "3 tulips for you", "Today", "$price"))
    }

    override fun onWindow(window: Int, part: String) {
        if (part == "buy" && garden.pay(price)) garden.give("tulip", 3)
    }
}

fun main() { event = Rule }

// The same idea as shop.js and shop.lua, as a plugin in Kotlin. game.kt has the class Game, and guest.kt what each such file needs.
import guest.GuestFailed
import guest.game.*
import kotlin.wasm.*

@OptIn(ExperimentalWasmInterop::class)
@WasmExport
fun shop() {
    for (offer in game.offers()) {
        try {
            game.pay(offer.price)
            game.log("bought ${offer.name} (${offer.rarity.name.lowercase()}), ${game.gold} gold left")
        } catch (e: GuestFailed) {
            game.log("no ${offer.name}: ${e.message}")
        }
    }
    game.find("Ada")!!.use { hero ->
        // The plugin stands still here until the player has answered.
        if (game.ask("${hero.name} has ${hero.hp} points. Heal?", listOf("yes", "no")) == 0)
            game.log("${hero.name} has ${hero.heal(50)} points now")
    }
}

fun main() {}

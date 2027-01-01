// The same as rust/src/lib.rs in Kotlin, with the game.kt that the class Game made.
import guest.GuestFailed
import guest.game.*
import kotlin.wasm.*

@OptIn(ExperimentalWasmInterop::class)
@WasmExport
fun play() {
    if (game.hasGift()) game.gift(5)
    game.log("${game.gold} gold")
    game.find("Ada").use { ada ->
        game.log(if (Hero.hasFly()) "Ada flies to ${ada.fly(3)}" else "Ada walks")
        if (game.hasBoss()) game.boss().use { game.log("${it.name} has ${it.hit(7)} left") } else game.log("no boss")
        if (game.hasOffersWithPictures()) for (one in game.offersWithPictures()) game.log("${one.name} at ${one.price} with ${one.picture}")
        else for (one in game.offers()) game.log("${one.name} at ${one.price}")
        if (game.hasSell()) for (thing in listOf("sword", "hat")) game.log(try { game.sell(thing) } catch (e: GuestFailed) { e.message!! })
        else game.log("no market")
        game.log(if (game.hasDice()) "the dice say ${game.dice("roll")}" else "no dice")
        game.log("${ada.name} has ${game.gold} gold")
    }
}

@OptIn(ExperimentalWasmInterop::class)
@WasmExport
fun careless() = game.gift(1)

fun main() {}

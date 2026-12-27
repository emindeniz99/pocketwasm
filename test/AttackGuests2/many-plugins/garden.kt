// The partner with the garden, in Kotlin, with the generated game.kt and garden.kt together: each has a class Hero of its own where it needs one.
@file:OptIn(ExperimentalWasmInterop::class)
import guest.*
import guest.game.game
import guest.garden.garden
import kotlin.wasm.*

class Flower(var x: Double, var y: Double) { fun moved(by: Double) = Flower(x + by, y * 0.99 + by) }
var bed = List(50) { Flower(it.toDouble(), 0.0) }
val kept = mutableListOf<IntArray>()

@WasmExport fun frame(n: Int): Int {
    bed = bed.map { it.moved(0.1) }
    val hp = game.make().use { it.heal(1) }
    return hp + game.gold + garden.grow(1) + bed.count { it.x > n % 50 }
}
@WasmExport fun answer(x: Int): Int = x * 4
@WasmExport fun hire(): Int = game.make().number_0
@WasmExport fun burn(x: Int): Int { var i = x; while (true) { i++; if (i == Int.MIN_VALUE + 1) kept.clear() } }
@WasmExport fun fill(x: Int): Int { while (true) kept.add(IntArray(100000) { it }) }
@WasmExport fun trap(x: Int): Int { throw IllegalStateException("the garden broke") }
@WasmExport fun call(who: Int, x: Int): Int = game.callPartner(who, x)

fun main() {}

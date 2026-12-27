// The partner with the garden, in Kotlin. wit-bindgen has no generator for it, so functions with numbers alone, each by its name.
import kotlin.wasm.*

@OptIn(ExperimentalWasmInterop::class) @WasmImport("guest:game/game", "gold") external fun gold(): Int
@OptIn(ExperimentalWasmInterop::class) @WasmImport("guest:game/game", "make") external fun make(): Int
@OptIn(ExperimentalWasmInterop::class) @WasmImport("guest:game/game", "[method]hero.heal") external fun heal(hero: Int, by: Int): Int
@OptIn(ExperimentalWasmInterop::class) @WasmImport("guest:game/game", "[resource-drop]hero") external fun drop(hero: Int)
@OptIn(ExperimentalWasmInterop::class) @WasmImport("guest:game/game", "call-partner") external fun callPartner(who: Int, x: Int): Int
@OptIn(ExperimentalWasmInterop::class) @WasmImport("guest:garden/garden", "grow") external fun grow(by: Int): Int

class Flower(var x: Double, var y: Double) { fun moved(by: Double) = Flower(x + by, y * 0.99 + by) }
var bed = List(50) { Flower(it.toDouble(), 0.0) }
val kept = mutableListOf<IntArray>()

@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun frame(n: Int): Int {
    bed = bed.map { it.moved(0.1) }
    val hero = make(); val hp = heal(hero, 1); drop(hero)
    return hp + gold() + grow(1) + bed.count { it.x > n % 50 }
}
@OptIn(ExperimentalWasmInterop::class) @WasmExport fun answer(x: Int): Int = x * 4
@OptIn(ExperimentalWasmInterop::class) @WasmExport fun hire(): Int = make()
@OptIn(ExperimentalWasmInterop::class) @WasmExport fun burn(x: Int): Int { var i = x; while (true) { i++; if (i == Int.MIN_VALUE + 1) kept.clear() } }
@OptIn(ExperimentalWasmInterop::class) @WasmExport fun fill(x: Int): Int { while (true) kept.add(IntArray(100000) { it }) }
@OptIn(ExperimentalWasmInterop::class) @WasmExport fun trap(x: Int): Int { throw IllegalStateException("the garden broke") }
@OptIn(ExperimentalWasmInterop::class) @WasmExport fun call(who: Int, x: Int): Int = callPartner(who, x)

fun main() {}

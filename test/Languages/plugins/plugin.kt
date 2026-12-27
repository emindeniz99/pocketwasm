import kotlin.wasm.*

@OptIn(ExperimentalWasmInterop::class)
@WasmImport("game", "luck")
external fun luck(most: Int): Int

@OptIn(ExperimentalWasmInterop::class)
@WasmExport
fun damage(attack: Int, armor: Int): Int {
    val hits = List(3) { maxOf(1, attack - armor + luck(6)) }
    println("Treffer: " + hits.joinToString(", "))
    return hits.sum()
}

fun main() {}

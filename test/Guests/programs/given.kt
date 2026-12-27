// For Given.cs: each number says what was wrong.
import guest.object_.*
import kotlin.wasm.*
@OptIn(ExperimentalWasmInterop::class) @WasmExport fun go(): Int {
    val hit = object_.last()
    if (hit.who.name != "Ada" || hit.near.size != 2 || hit.by != null) return 1
    val more = object_.last()
    val hero = more.who
    if (object_.send(Order(hero, "!"), listOf(Order(hero, "?"))) != "Ada!1Ada") return 2
    if (hero.hp != 40) return 3
    more.near.forEach { it.close() }
    if (object_.strike(hit) != 2037) return 4
    if (try { hit.who.hp; true } catch (e: IllegalStateException) { false }) return 5
    if (hero.hp != 37) return 6
    hero.close()
    if (object_.close() != -2 + 50 + 6000) return 7
    return 0
}
fun main() {}

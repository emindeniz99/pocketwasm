@file:OptIn(kotlin.wasm.ExperimentalWasmInterop::class)
import kotlin.wasm.WasmExport

// A game's rules in Kotlin: monsters that stay, and small objects that each frame makes and forgets.
class Vec(val x: Double, val y: Double) { operator fun plus(o: Vec) = Vec(x + o.x, y + o.y); operator fun times(f: Double) = Vec(x * f, y * f) }
class Monster(val name: String, var at: Vec, var speed: Vec, var life: Int)
data class Hit(val who: Monster, val damage: Int)

val monsters = ArrayList<Monster>()
var seed = 1L
fun chance(n: Int): Int { seed = seed * 16807 % 2147483647; return (seed % n).toInt() }

@WasmExport fun begin(n: Int) { monsters.clear(); seed = 1; repeat(n) { monsters.add(Monster("monster $it", Vec(chance(100).toDouble(), chance(100).toDouble()), Vec(chance(10) - 5.0, chance(10) - 5.0), 100)) } }
@WasmExport fun add(a: Int, b: Int): Int = a + b
// One frame: `moving` monsters move and may be hit. Four new objects for each, and a list.
@WasmExport fun frame(moving: Int): Int {
    val hits = ArrayList<Hit>()
    for (i in 0 until moving) {
        val m = monsters[i % monsters.size]
        m.at = m.at + m.speed * 0.016
        if (m.at.x < 0 || m.at.x > 100) m.speed = Vec(-m.speed.x, m.speed.y)
        if (m.at.y < 0 || m.at.y > 100) m.speed = Vec(m.speed.x, -m.speed.y)
        if (chance(20) == 0) hits.add(Hit(m, 1 + chance(9)))
    }
    for ((who, damage) in hits) { who.life -= damage; if (who.life <= 0) who.life = 100 }
    return monsters.fold(0) { sum, m -> (sum * 31 + m.life) % 1000003 }
}
fun main() { }

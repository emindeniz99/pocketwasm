// What somebody writes in Kotlin by accident.
import guest.*
import guest.game.*
import guest.market.*
import kotlin.wasm.*

@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun reads(n: Int): Int { var sum = 0; for (i in 0..<n) sum += game.boss().hp; return sum }

@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun closes(n: Int): Int { var sum = 0; for (i in 0..<n) game.boss().use { sum += it.hp }; return sum }

@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun lists(n: Int): Int { var sum = 0; for (i in 0..<n) for (h in game.all()) h.use { sum += it.hp }; return sum }

@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun late(): Int { val h = game.find(); h.close(); return h.hp }

@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun twice(): Int { val h = game.find(); h.close(); h.close(); return 1 }

@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun same(): Int { val a = game.find(); val b = game.find(); val r = if (a == b) 1 else 0; a.close(); b.close(); return r }

@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun strikes(): Int { game.find().use { h -> game.strike(Hit(h, 5)); return h.hp } }

var kept: Hero? = null
@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun keep() { kept = game.find() }
@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun uses(): Int = kept!!.hp
@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun gives() = game.take(kept!!)

// A value of the file, set where it stands.
val start = game.id + 1
var count = 10
@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun counts(): Int { count++; return count }
@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun started(): Long = start

@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun refused(): Int = game.pay(-1)
@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun caught(): Int = try { game.pay(-1) } catch (e: GuestFailed) { if (e.message == "no price") 1 else 0 }
@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun broken(): Int = listOf(1, 2, 3)[count + 100]
@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun throws(): Int = throw IllegalStateException("my own words")

@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun texts(): Int {
    var bad = 0
    for (t in listOf("", "a", "äöü€", "😀 a", "\u0000x", "x".repeat(100000), "ü".repeat(70000))) if (game.echo(t) != t) bad++
    val many = List(500) { "n$it " + "y".repeat(it) }
    if (game.texts(many) != many) bad++
    return bad
}
@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun half(): Int = game.echo("a\uD83D!").length

// The answer of the first call comes after others have used the room for arguments.
@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun waits(): Int { val r = game.ask("first " + "z".repeat(3000)); return if (r == "the answer") 1 else 0 }

@OptIn(ExperimentalWasmInterop::class) @WasmExport
fun work(n: Int): Int { var sum = 0; for (i in 0..<n) sum += game.texts(listOf("a$i", "b")).size; return sum }

fun main() {
    market = object : Market {
        override fun greet(name: String): String { count += 100; return game.echo("hello $name " + "g".repeat(2000)) }
        override fun price(name: String): Int = if (name == "sword") 30 else throw GuestFailed("no $name")
    }
}

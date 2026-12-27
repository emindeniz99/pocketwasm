// A plugin that uses every type of the class Kinds, with the generated kinds.kt, and offers echo.kt. Each function gives the number of the first check that fails, or 0. ../rust/src/lib.rs asks the same.
@file:OptIn(ExperimentalWasmInterop::class)
import guest.GuestFailed
import guest.kinds.*
import kotlin.wasm.*

class Checks {
    private var count = 0
    var failed = 0
    operator fun Boolean.unaryPlus() { count++; if (!this && failed == 0) failed = count }
}
fun check(all: Checks.() -> Unit): Int = Checks().apply(all).failed
fun why(f: () -> Unit): String? = try { f(); null } catch (e: GuestFailed) { e.message }

fun thing(name: String) = Thing(255u, name, Long.MIN_VALUE, Rarity.VeryRare, Point(1.5f, -2f), null, List(3) { Point(0f, 1f) }, true)

@WasmExport fun values(): Int = check {
    val other = thing("größter Schild 🛡").copy(at = null, note = "", path = listOf())
    +kinds.bool(true); +!kinds.bool(false)
    +(kinds.u8(255u) == 255.toUByte()); +(kinds.s8(-128) == (-128).toByte()); +(kinds.u16(65535u) == 65535.toUShort()); +(kinds.s16(-32768) == (-32768).toShort())
    +(kinds.u32(UInt.MAX_VALUE) == UInt.MAX_VALUE); +(kinds.s32(Int.MIN_VALUE) == Int.MIN_VALUE); +(kinds.u64(ULong.MAX_VALUE) == ULong.MAX_VALUE); +(kinds.s64(Long.MIN_VALUE) == Long.MIN_VALUE)
    +(kinds.f32(1.25f) == 1.25f); +(kinds.f64(0.1) == 0.1); +kinds.f64(Double.NaN).isNaN()
    +(kinds.text("größter Schild 🛡") == "größter Schild 🛡"); +(kinds.text("") == ""); +(kinds.text("x".repeat(100_000)).length == 100_000); +(kinds.text("a\u0000\u007f\u0080") == "a\u0000\u007f\u0080")
    +(kinds.bytes(byteArrayOf(0, -1, 7)).toList() == listOf<Byte>(0, -1, 7)); +kinds.bytes(byteArrayOf()).isEmpty()
    +(kinds.rarity(Rarity.Rare) == Rarity.Rare); +(kinds.side(Side.Middle) == Side.Middle); +(kinds.side(Side.Left) == Side.Left)
    +(kinds.maybe(null) == null); +(kinds.maybe(-1) == -1); +(kinds.maybeText(null) == null); +(kinds.maybeText("") == "")
    +(kinds.point(Point(3f, 4f)).y == 4f); +(kinds.price(Price(9.5)).gold == 9.5)
    +(kinds.thing(thing("a")) == thing("a")); +(kinds.thing(other) == other)
    +(kinds.maybeThing(null) == null); +(kinds.maybeThing(other) == other)
    +(kinds.things(listOf(thing("a"), other, thing("b"))) == listOf(thing("a"), other, thing("b")))
    +(kinds.texts(listOf("a", "", "ü")) == listOf("a", "", "ü"))
    +(kinds.lists(listOf(listOf(), listOf(1, 2), listOf(3))) == listOf(listOf(), listOf(1, 2), listOf(3)))
    +(kinds.holes(listOf(null, "x")) == listOf(null, "x"))
    +(kinds.rarities(listOf(Rarity.Common, Rarity.VeryRare)) == listOf(Rarity.Common, Rarity.VeryRare)); +(kinds.sides(listOf(Side.Right, Side.Left)) == listOf(Side.Right, Side.Left))
    +(kinds.many("a", 1L shl 40, thing("b"), true, "e", 0.5) == "a1099511627776b3Truee0.5")
    +(kinds.sixteen("a", "b", "c", "d", "e", "f", "g", "h") == "abcdefgh"); +(kinds.seventeen("a", "b", "c", "d", "e", "f", "g", "h", true) == "abcdefghTrue")
    +(kinds.sided(Side.Right) == "Right 7"); +(kinds.letters(100_000).let { it.length == 100_000 && it.all { c -> c == 'x' } })
    +(kinds.optional("a", 1, null, Rarity.Common, 0.5f) == "a1-Common0.5"); +(kinds.optional("a") == "a5noneRare1.5"); +(kinds.optional("a", c = "ü") == "a5üRare1.5")
}

@WasmExport fun members(): Int = check {
    kinds.gold = 50.0
    kinds.say("from Kotlin")
    +(kinds.gold == 50.0); +(kinds.pay(20.0) == 30.0); +(why { kinds.pay(31.0) } == "not enough gold: 30"); +(kinds.gold == 30.0)
    +(why { kinds.check(true) } == null); +(why { kinds.check(false) } == "not good")
    +(kinds.best == Rarity.VeryRare)
    // Every letter of the first plane, the ends of the others, and halves of pairs, which nobody can write as UTF-8.
    val all = (1..0xFFFF).filter { it !in 0xD800..0xDFFF }.map { it.toChar() }.joinToString("") + "\uD800\uDC00\uDBFF\uDFFFz"
    +(kinds.text(all) == all)
    +(kinds.text("a\uD800b\uDC00\uD83D") == "a\uFFFDb\uFFFD\uFFFD"); +(kinds.text("\uD83D\uD83D\uDEE1") == "\uFFFD\uD83D\uDEE1")
}

@WasmExport fun objects(): Int = check {
    val ada = kinds.find("Ada")!!
    val boss = kinds.find("Boss")!!
    ada.name = "Ada L."
    val made = kinds.make("new")
    +(kinds.find("nobody") == null)
    +(ada.name == "Ada L."); +(ada.hit(30) == 70); +(ada.hp == 70); +(boss.hit(30) == 90)
    +(ada.friend(boss).use { it.name } == "Boss"); +(ada.friend(made).use { it.hp } == 100)
    val all = kinds.all()
    +(all.size == 2); +(kinds.strength(listOf(ada, boss), made) == 70 + 90 + 100); +(kinds.strength(listOf(), null) == 0)
    +(kinds.sword().use { kinds.use(it) } == "used sword")
    (all + ada + boss + made).forEach { it.close() }
    // Closed twice is nothing, and one that is closed says so before the game has to.
    ada.close()
    +(try { ada.hp; false } catch (e: IllegalStateException) { true })
}

// Many objects, none of which stays.
@WasmExport fun forget(count: Int) { repeat(count) { kinds.make("x").close() } }

// The same sword again and again, and nobody lets go of it. The last one is let go once.
@WasmExport fun reads(count: Int) { for (i in 1..<count) kinds.sword(); kinds.sword().close() }
// Others each time.
@WasmExport fun leaks(count: Int) { repeat(count) { kinds.make("x") } }

// Nobody catches these.
@WasmExport fun fails(how: Int): Int = when (how) {
    0 -> kinds.pay(1e9).toInt()
    1 -> kinds.find("Ada")!!.let { it.close(); it.hp }
    2 -> throw IllegalStateException("größer 🛡", IllegalArgumentException("my own words"))
    3 -> throw IllegalStateException()
    4 -> throw IllegalStateException("x".repeat(100_000))
    else -> try { fails(2) } catch (e: IllegalStateException) { 7 }
}

@WasmExport fun broken(): Int = kinds.broken()
@WasmExport fun nothing() { kinds.nothing() }

// Answers that come at once, and one that comes later.
@WasmExport fun now(): Int = check { kinds.later(); +(kinds.load("now") == "page now") }

@WasmExport("wait") fun wait_(): Int = check {
    val a = kinds.ask("Buy?", listOf("yes", "no"))
    val b = kinds.ask("Sure?", listOf())
    +(a == 1); +(b == null); +(kinds.load("later") == "a page"); +(kinds.get("good") == "file good"); +(why { kinds.get("bad") } == "no such file"); +(kinds.soon(7) == 7)
}

// A text that comes later. Other calls run between its coming and the look at it.
@WasmExport fun later(): Int = check {
    // First more room for arguments, which stands behind the small room for results, and then a result that is longer than that.
    kinds.say("x".repeat(2000)); +kinds.letters(5000).all { it == 'x' }
    +(kinds.load("later") == "a page, and nobody writes over it")
}

// One question, for many calls by turns.
@WasmExport fun ask(): Int = check {
    val words = List(50) { "word $it" }
    val answer = kinds.ask("Buy?", words)
    +(answer == null || answer == 1); +(words.withIndex().all { (i, w) -> w == "word $i" }); +(kinds.soon(7) == 7)
}

@WasmExport("wait_bad") fun waitBad() { kinds.load("bad") }

// For the measurements.
@WasmExport fun numbers(count: Int): Double { var r = 0.0; for (i in 0..<count) r += kinds.f64(i.toDouble()); return r }
@WasmExport fun texts(count: Int): Int { var r = 0; for (i in 0..<count) r += kinds.text("a sword of iron").length; return r }
@WasmExport fun things(count: Int): Int { val all = listOf(thing("a"), thing("sword"), thing("c")); var r = 0; for (i in 0..<count) r += kinds.things(all).size; return r }

fun main() { guest.echo.echo = Offered }

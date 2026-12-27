// Made from Kinds in C#. Change it there. It needs guest.kt.
@file:OptIn(ExperimentalWasmInterop::class)
package guest.kinds

import guest.*
import kotlin.wasm.*

/** How rare a thing is. */
enum class Rarity { Common, Rare, VeryRare }

enum class Side { Left, Right, Middle }

data class Point(
    val x: Float,
    val y: Float,
)

data class Price(
    val gold: Double,
)

/** A thing with everything in it. */
data class Thing(
    val tiny: UByte,
    /** What players read. */
    val name: String,
    val large: Long,
    val rarity: Rarity,
    val at: Point?,
    val note: String?,
    val path: List<Point>,
    val isOpen: Boolean,
)

/** Somebody of the game. */
class Hero internal constructor(number: Int) : GuestObject(number) {
    override fun drop_0(number: Int) = hero_1(number)
    var name: String
        get() {
            val to_0 = place_0(8)
            name_2(number_0, to_0)
            return getText_0(to_0)
        }
        set(value) {
            val mark_0 = top_0
            val a_0 = text_0(value)
            ready_0(mark_0)
            set_name_3(number_0, at_0(a_0), length_0(a_0))
        }
    val hp: Int
        get() = hp_4(number_0)
    /** Takes some points. */
    fun hit(damage: Int): Int = hit_5(number_0, damage)
    /** Close it when you are done with it, best with `use { }`. */
    fun friend(other: Hero): Hero = Hero(friend_6(number_0, other.number_0))
}

class Item internal constructor(number: Int) : GuestObject(number) {
    override fun drop_0(number: Int) = item_7(number)
    var name: String
        get() {
            val to_0 = place_0(8)
            name_8(number_0, to_0)
            return getText_0(to_0)
        }
        set(value) {
            val mark_0 = top_0
            val a_0 = text_0(value)
            ready_0(mark_0)
            set_name_9(number_0, at_0(a_0), length_0(a_0))
        }
}

/** Gives back what it gets. */
object kinds {
    fun back2(n: Int, x: List<String>): String {
        val mark_0 = top_0
        val a_1 = list_0(x, 8) { p_1, x_1 -> putLong_0(p_1, text_0(x_1)) }
        val to_0 = room_0(8)
        ready_0(mark_0)
        back2_10(n, at_0(a_1), length_0(a_1), to_0)
        return getText_0(to_0)
    }
    var gold: Double
        get() = gold_11()
        set(value) { set_gold_12(value) }
    val count: Int
        get() = count_13()
    var best: Rarity
        get() = Rarity.entries[best_14()]
        set(value) { set_best_15(value.ordinal) }
    fun bool(x: Boolean): Boolean = bool_16((if (x) 1 else 0)) != 0
    fun u8(x: UByte): UByte = u8_17(x.toInt()).toUByte()
    fun s8(x: Byte): Byte = s8_18(x.toInt()).toByte()
    fun u16(x: UShort): UShort = u16_19(x.toInt()).toUShort()
    fun s16(x: Short): Short = s16_20(x.toInt()).toShort()
    fun u32(x: UInt): UInt = u32_21(x.toInt()).toUInt()
    fun s32(x: Int): Int = s32_22(x)
    fun u64(x: ULong): ULong = u64_23(x.toLong()).toULong()
    fun s64(x: Long): Long = s64_24(x)
    fun f32(x: Float): Float = f32_25(x)
    fun f64(x: Double): Double = f64_26(x)
    fun text(x: String): String {
        val mark_0 = top_0
        val a_0 = text_0(x)
        val to_0 = room_0(8)
        ready_0(mark_0)
        text_27(at_0(a_0), length_0(a_0), to_0)
        return getText_0(to_0)
    }
    fun bytes(x: ByteArray): ByteArray {
        val mark_0 = top_0
        val a_0 = bytes_0(x)
        val to_0 = room_0(8)
        ready_0(mark_0)
        bytes_28(at_0(a_0), length_0(a_0), to_0)
        return getBytes_0(to_0)
    }
    fun rarity(x: Rarity): Rarity = Rarity.entries[rarity_29(x.ordinal)]
    fun side(x: Side): Side = Side.entries[side_30(x.ordinal)]
    fun maybe(x: Int?): Int? {
        val to_0 = place_0(8)
        maybe_31(if (x == null) 0 else 1, if (x == null) 0 else x, to_0)
        return if (getByte_0(to_0) == 0) null else getInt_0(to_0 + 4)
    }
    fun maybeText(x: String?): String? {
        val mark_0 = top_0
        val a_0 = room_0(12)
        if (x == null) putByte_0(a_0, 0) else { putByte_0(a_0, 1); putLong_0(a_0 + 4, text_0(x)) }
        val to_0 = room_0(16)
        ready_0(mark_0)
        maybe_text_32(getByte_0(a_0), getInt_0(a_0 + 4), getInt_0(a_0 + 8), to_0)
        return if (getByte_0(to_0) == 0) null else getText_0(to_0 + 4)
    }
    fun point(x: Point): Point {
        val mark_0 = top_0
        val a_0 = room_0(8)
        put_0(a_0, x)
        val to_0 = room_0(8)
        ready_0(mark_0)
        point_33(Float.fromBits(getInt_0(a_0)), Float.fromBits(getInt_0(a_0 + 4)), to_0)
        return get_Point_0(to_0)
    }
    fun price(x: Price): Price = Price(price_34(x.gold))
    fun thing(x: Thing): Thing {
        val mark_0 = top_0
        val a_0 = room_0(64)
        put_0(a_0, x)
        val to_0 = room_0(64)
        ready_0(mark_0)
        thing_35(getByte_0(a_0), getInt_0(a_0 + 4), getInt_0(a_0 + 8), getLong_0(a_0 + 16), getByte_0(a_0 + 24), getByte_0(a_0 + 28), Float.fromBits(getInt_0(a_0 + 32)), Float.fromBits(getInt_0(a_0 + 36)), getByte_0(a_0 + 40), getInt_0(a_0 + 44), getInt_0(a_0 + 48), getInt_0(a_0 + 52), getInt_0(a_0 + 56), getByte_0(a_0 + 60), to_0)
        return get_Thing_0(to_0)
    }
    fun maybeThing(x: Thing?): Thing? {
        val mark_0 = top_0
        val a_0 = room_0(72)
        if (x == null) putByte_0(a_0, 0) else { putByte_0(a_0, 1); put_0(a_0 + 8, x) }
        val to_0 = room_0(72)
        ready_0(mark_0)
        maybe_thing_36(getByte_0(a_0), getByte_0(a_0 + 8), getInt_0(a_0 + 12), getInt_0(a_0 + 16), getLong_0(a_0 + 24), getByte_0(a_0 + 32), getByte_0(a_0 + 36), Float.fromBits(getInt_0(a_0 + 40)), Float.fromBits(getInt_0(a_0 + 44)), getByte_0(a_0 + 48), getInt_0(a_0 + 52), getInt_0(a_0 + 56), getInt_0(a_0 + 60), getInt_0(a_0 + 64), getByte_0(a_0 + 68), to_0)
        return if (getByte_0(to_0) == 0) null else get_Thing_0(to_0 + 8)
    }
    fun things(x: List<Thing>): List<Thing> {
        val mark_0 = top_0
        val a_0 = list_0(x, 64) { p_1, x_1 -> put_0(p_1, x_1) }
        val to_0 = room_0(8)
        ready_0(mark_0)
        things_37(at_0(a_0), length_0(a_0), to_0)
        return getList_0(to_0, 64) { p_1 -> get_Thing_0(p_1) }
    }
    fun texts(x: List<String>): List<String> {
        val mark_0 = top_0
        val a_0 = list_0(x, 8) { p_1, x_1 -> putLong_0(p_1, text_0(x_1)) }
        val to_0 = room_0(8)
        ready_0(mark_0)
        texts_38(at_0(a_0), length_0(a_0), to_0)
        return getList_0(to_0, 8) { p_1 -> getText_0(p_1) }
    }
    fun lists(x: List<List<Int>>): List<List<Int>> {
        val mark_0 = top_0
        val a_0 = list_0(x, 8) { p_1, x_1 -> putLong_0(p_1, list_0(x_1, 4) { p_2, x_2 -> putInt_0(p_2, x_2) }) }
        val to_0 = room_0(8)
        ready_0(mark_0)
        lists_39(at_0(a_0), length_0(a_0), to_0)
        return getList_0(to_0, 8) { p_1 -> getList_0(p_1, 4) { p_2 -> getInt_0(p_2) } }
    }
    fun holes(x: List<String?>): List<String?> {
        val mark_0 = top_0
        val a_0 = list_0(x, 12) { p_1, x_1 -> if (x_1 == null) putByte_0(p_1, 0) else { putByte_0(p_1, 1); putLong_0(p_1 + 4, text_0(x_1)) } }
        val to_0 = room_0(8)
        ready_0(mark_0)
        holes_40(at_0(a_0), length_0(a_0), to_0)
        return getList_0(to_0, 12) { p_1 -> if (getByte_0(p_1) == 0) null else getText_0(p_1 + 4) }
    }
    fun rarities(x: List<Rarity>): List<Rarity> {
        val mark_0 = top_0
        val a_0 = list_0(x, 1) { p_1, x_1 -> putByte_0(p_1, x_1.ordinal) }
        val to_0 = room_0(8)
        ready_0(mark_0)
        rarities_41(at_0(a_0), length_0(a_0), to_0)
        return getList_0(to_0, 1) { p_1 -> Rarity.entries[getByte_0(p_1)] }
    }
    fun sides(x: List<Side>): List<Side> {
        val mark_0 = top_0
        val a_0 = list_0(x, 1) { p_1, x_1 -> putByte_0(p_1, x_1.ordinal) }
        val to_0 = room_0(8)
        ready_0(mark_0)
        sides_42(at_0(a_0), length_0(a_0), to_0)
        return getList_0(to_0, 1) { p_1 -> Side.entries[getByte_0(p_1)] }
    }
    fun say(text: String) {
        val mark_0 = top_0
        val a_0 = text_0(text)
        ready_0(mark_0)
        say_43(at_0(a_0), length_0(a_0))
    }
    fun many(a: String, b: Long, c: Thing, d: Boolean, e: String?, f: Double): String {
        val mark_0 = top_0
        val all_0 = room_0(104)
        putLong_0(all_0, text_0(a))
        putLong_0(all_0 + 8, b)
        put_0(all_0 + 16, c)
        putByte_0(all_0 + 80, (if (d) 1 else 0))
        if (e == null) putByte_0(all_0 + 84, 0) else { putByte_0(all_0 + 84, 1); putLong_0(all_0 + 88, text_0(e)) }
        putLong_0(all_0 + 96, f.toRawBits())
        val to_0 = room_0(8)
        ready_0(mark_0)
        many_44(all_0, to_0)
        return getText_0(to_0)
    }
    fun sixteen(a: String, b: String, c: String, d: String, e: String, f: String, g: String, h: String): String {
        val mark_0 = top_0
        val a_0 = text_0(a)
        val a_1 = text_0(b)
        val a_2 = text_0(c)
        val a_3 = text_0(d)
        val a_4 = text_0(e)
        val a_5 = text_0(f)
        val a_6 = text_0(g)
        val a_7 = text_0(h)
        val to_0 = room_0(8)
        ready_0(mark_0)
        sixteen_45(at_0(a_0), length_0(a_0), at_0(a_1), length_0(a_1), at_0(a_2), length_0(a_2), at_0(a_3), length_0(a_3), at_0(a_4), length_0(a_4), at_0(a_5), length_0(a_5), at_0(a_6), length_0(a_6), at_0(a_7), length_0(a_7), to_0)
        return getText_0(to_0)
    }
    fun seventeen(a: String, b: String, c: String, d: String, e: String, f: String, g: String, h: String, i: Boolean): String {
        val mark_0 = top_0
        val all_0 = room_0(72)
        putLong_0(all_0, text_0(a))
        putLong_0(all_0 + 8, text_0(b))
        putLong_0(all_0 + 16, text_0(c))
        putLong_0(all_0 + 24, text_0(d))
        putLong_0(all_0 + 32, text_0(e))
        putLong_0(all_0 + 40, text_0(f))
        putLong_0(all_0 + 48, text_0(g))
        putLong_0(all_0 + 56, text_0(h))
        putByte_0(all_0 + 64, (if (i) 1 else 0))
        val to_0 = room_0(8)
        ready_0(mark_0)
        seventeen_46(all_0, to_0)
        return getText_0(to_0)
    }
    fun sided(x: Side): String {
        val to_0 = place_0(8)
        sided_47(x.ordinal, to_0)
        return getText_0(to_0)
    }
    fun letters(count: Int): String {
        val to_0 = place_0(8)
        letters_48(count, to_0)
        return getText_0(to_0)
    }
    /** @throws GuestFailed with the reason when it does not work */
    fun pay(price: Double): Double {
        val to_0 = place_0(16)
        pay_49(price, to_0)
        check_0(to_0, 8)
        return Double.fromBits(getLong_0(to_0 + 8))
    }
    /** @throws GuestFailed with the reason when it does not work */
    fun check(good: Boolean) {
        val to_0 = place_0(16)
        check_50((if (good) 1 else 0), to_0)
        check_0(to_0, 4)
    }
    fun broken(): Int = broken_51()
    fun nothing(): String {
        val to_0 = place_0(8)
        nothing_52(to_0)
        return getText_0(to_0)
    }
    /** Close it when you are done with it, best with `use { }`. */
    fun find(name: String): Hero? {
        val mark_0 = top_0
        val a_0 = text_0(name)
        val to_0 = room_0(8)
        ready_0(mark_0)
        find_53(at_0(a_0), length_0(a_0), to_0)
        return if (getByte_0(to_0) == 0) null else Hero(getInt_0(to_0 + 4))
    }
    /** Close it when you are done with it, best with `use { }`. */
    fun make(name: String): Hero {
        val mark_0 = top_0
        val a_0 = text_0(name)
        ready_0(mark_0)
        return Hero(make_54(at_0(a_0), length_0(a_0)))
    }
    /** Close each of them when you are done with it. */
    fun all(): List<Hero> {
        val to_0 = place_0(8)
        all_55(to_0)
        return getList_0(to_0, 4) { p_1 -> Hero(getInt_0(p_1)) }
    }
    /** Close it when you are done with it, best with `use { }`. */
    fun sword(): Item = Item(sword_56())
    fun use(item: Item): String {
        val to_0 = place_0(8)
        use_57(item.number_0, to_0)
        return getText_0(to_0)
    }
    fun strength(team: List<Hero>, last: Hero?): Int {
        val mark_0 = top_0
        val a_0 = list_0(team, 4) { p_1, x_1 -> putInt_0(p_1, x_1.number_0) }
        ready_0(mark_0)
        return strength_58(at_0(a_0), length_0(a_0), if (last == null) 0 else 1, if (last == null) 0 else last.number_0)
    }
    /** The answer can take a while, and the caller waits. */
    fun ask(text: String, buttons: List<String>): Int? {
        val mark_0 = top_0
        val a_0 = text_0(text)
        val a_1 = list_0(buttons, 8) { p_1, x_1 -> putLong_0(p_1, text_0(x_1)) }
        ready_0(mark_0)
        return later_0(8) { to_0 ->
            ask_59(at_0(a_0), length_0(a_0), at_0(a_1), length_0(a_1), to_0)
            if (getByte_0(to_0) == 0) null else getInt_0(to_0 + 4)
        }
    }
    /** The answer can take a while, and the caller waits. */
    fun load(name: String): String {
        val mark_0 = top_0
        val a_0 = text_0(name)
        ready_0(mark_0)
        return later_0(8) { to_0 ->
            load_60(at_0(a_0), length_0(a_0), to_0)
            getText_0(to_0)
        }
    }
    /** The answer can take a while, and the caller waits.
     * @throws GuestFailed with the reason when it does not work */
    fun get(name: String): String {
        val mark_0 = top_0
        val a_0 = text_0(name)
        ready_0(mark_0)
        return later_0(16) { to_0 ->
            get_61(at_0(a_0), length_0(a_0), to_0)
            check_0(to_0, 4)
            getText_0(to_0 + 4)
        }
    }
    /** The answer can take a while, and the caller waits. */
    fun soon(x: Int): Int = soon_62(x)
    /** The answer can take a while, and the caller waits. */
    fun later() { later_63() }
    fun optional(a: String, b: Int = 5, c: String? = "none", d: Rarity = Rarity.Rare, e: Float = 1.5f): String {
        val mark_0 = top_0
        val a_0 = text_0(a)
        val a_2 = room_0(12)
        if (c == null) putByte_0(a_2, 0) else { putByte_0(a_2, 1); putLong_0(a_2 + 4, text_0(c)) }
        val to_0 = room_0(8)
        ready_0(mark_0)
        optional_64(at_0(a_0), length_0(a_0), b, getByte_0(a_2), getInt_0(a_2 + 4), getInt_0(a_2 + 8), d.ordinal, e, to_0)
        return getText_0(to_0)
    }
}

private fun put_0(at_0: Int, x_0: Point) {
    putInt_0(at_0, x_0.x.toRawBits())
    putInt_0(at_0 + 4, x_0.y.toRawBits())
}
private fun get_Point_0(at_0: Int): Point = Point(Float.fromBits(getInt_0(at_0)), Float.fromBits(getInt_0(at_0 + 4)))
private fun put_0(at_0: Int, x_0: Price) {
    putLong_0(at_0, x_0.gold.toRawBits())
}
private fun get_Price_0(at_0: Int): Price = Price(Double.fromBits(getLong_0(at_0)))
private fun put_0(at_0: Int, x_0: Thing) {
    putByte_0(at_0, x_0.tiny.toInt())
    putLong_0(at_0 + 4, text_0(x_0.name))
    putLong_0(at_0 + 16, x_0.large)
    putByte_0(at_0 + 24, x_0.rarity.ordinal)
    if (x_0.at == null) putByte_0(at_0 + 28, 0) else { putByte_0(at_0 + 28, 1); put_0(at_0 + 32, x_0.at) }
    if (x_0.note == null) putByte_0(at_0 + 40, 0) else { putByte_0(at_0 + 40, 1); putLong_0(at_0 + 44, text_0(x_0.note)) }
    putLong_0(at_0 + 52, list_0(x_0.path, 8) { p_1, x_1 -> put_0(p_1, x_1) })
    putByte_0(at_0 + 60, (if (x_0.isOpen) 1 else 0))
}
private fun get_Thing_0(at_0: Int): Thing = Thing(getByte_0(at_0).toUByte(), getText_0(at_0 + 4), getLong_0(at_0 + 16), Rarity.entries[getByte_0(at_0 + 24)], if (getByte_0(at_0 + 28) == 0) null else get_Point_0(at_0 + 32), if (getByte_0(at_0 + 40) == 0) null else getText_0(at_0 + 44), getList_0(at_0 + 52, 8) { p_1 -> get_Point_0(p_1) }, getByte_0(at_0 + 60) != 0)
@WasmImport("guest:kinds/kinds", "[resource-drop]hero") private external fun hero_1(r0: Int)
@WasmImport("guest:kinds/kinds", "[method]hero.name") private external fun name_2(r0: Int, r1: Int)
@WasmImport("guest:kinds/kinds", "[method]hero.set-name") private external fun set_name_3(r0: Int, r1: Int, r2: Int)
@WasmImport("guest:kinds/kinds", "[method]hero.hp") private external fun hp_4(r0: Int): Int
@WasmImport("guest:kinds/kinds", "[method]hero.hit") private external fun hit_5(r0: Int, r1: Int): Int
@WasmImport("guest:kinds/kinds", "[method]hero.friend") private external fun friend_6(r0: Int, r1: Int): Int
@WasmImport("guest:kinds/kinds", "[resource-drop]item") private external fun item_7(r0: Int)
@WasmImport("guest:kinds/kinds", "[method]item.name") private external fun name_8(r0: Int, r1: Int)
@WasmImport("guest:kinds/kinds", "[method]item.set-name") private external fun set_name_9(r0: Int, r1: Int, r2: Int)
@WasmImport("guest:kinds/kinds", "back2") private external fun back2_10(r0: Int, r1: Int, r2: Int, r3: Int)
@WasmImport("guest:kinds/kinds", "gold") private external fun gold_11(): Double
@WasmImport("guest:kinds/kinds", "set-gold") private external fun set_gold_12(r0: Double)
@WasmImport("guest:kinds/kinds", "count") private external fun count_13(): Int
@WasmImport("guest:kinds/kinds", "best") private external fun best_14(): Int
@WasmImport("guest:kinds/kinds", "set-best") private external fun set_best_15(r0: Int)
@WasmImport("guest:kinds/kinds", "bool") private external fun bool_16(r0: Int): Int
@WasmImport("guest:kinds/kinds", "u8") private external fun u8_17(r0: Int): Int
@WasmImport("guest:kinds/kinds", "s8") private external fun s8_18(r0: Int): Int
@WasmImport("guest:kinds/kinds", "u16") private external fun u16_19(r0: Int): Int
@WasmImport("guest:kinds/kinds", "s16") private external fun s16_20(r0: Int): Int
@WasmImport("guest:kinds/kinds", "u32") private external fun u32_21(r0: Int): Int
@WasmImport("guest:kinds/kinds", "s32") private external fun s32_22(r0: Int): Int
@WasmImport("guest:kinds/kinds", "u64") private external fun u64_23(r0: Long): Long
@WasmImport("guest:kinds/kinds", "s64") private external fun s64_24(r0: Long): Long
@WasmImport("guest:kinds/kinds", "f32") private external fun f32_25(r0: Float): Float
@WasmImport("guest:kinds/kinds", "f64") private external fun f64_26(r0: Double): Double
@WasmImport("guest:kinds/kinds", "text") private external fun text_27(r0: Int, r1: Int, r2: Int)
@WasmImport("guest:kinds/kinds", "bytes") private external fun bytes_28(r0: Int, r1: Int, r2: Int)
@WasmImport("guest:kinds/kinds", "rarity") private external fun rarity_29(r0: Int): Int
@WasmImport("guest:kinds/kinds", "side") private external fun side_30(r0: Int): Int
@WasmImport("guest:kinds/kinds", "maybe") private external fun maybe_31(r0: Int, r1: Int, r2: Int)
@WasmImport("guest:kinds/kinds", "maybe-text") private external fun maybe_text_32(r0: Int, r1: Int, r2: Int, r3: Int)
@WasmImport("guest:kinds/kinds", "point") private external fun point_33(r0: Float, r1: Float, r2: Int)
@WasmImport("guest:kinds/kinds", "price") private external fun price_34(r0: Double): Double
@WasmImport("guest:kinds/kinds", "thing") private external fun thing_35(r0: Int, r1: Int, r2: Int, r3: Long, r4: Int, r5: Int, r6: Float, r7: Float, r8: Int, r9: Int, r10: Int, r11: Int, r12: Int, r13: Int, r14: Int)
@WasmImport("guest:kinds/kinds", "maybe-thing") private external fun maybe_thing_36(r0: Int, r1: Int, r2: Int, r3: Int, r4: Long, r5: Int, r6: Int, r7: Float, r8: Float, r9: Int, r10: Int, r11: Int, r12: Int, r13: Int, r14: Int, r15: Int)
@WasmImport("guest:kinds/kinds", "things") private external fun things_37(r0: Int, r1: Int, r2: Int)
@WasmImport("guest:kinds/kinds", "texts") private external fun texts_38(r0: Int, r1: Int, r2: Int)
@WasmImport("guest:kinds/kinds", "lists") private external fun lists_39(r0: Int, r1: Int, r2: Int)
@WasmImport("guest:kinds/kinds", "holes") private external fun holes_40(r0: Int, r1: Int, r2: Int)
@WasmImport("guest:kinds/kinds", "rarities") private external fun rarities_41(r0: Int, r1: Int, r2: Int)
@WasmImport("guest:kinds/kinds", "sides") private external fun sides_42(r0: Int, r1: Int, r2: Int)
@WasmImport("guest:kinds/kinds", "say") private external fun say_43(r0: Int, r1: Int)
@WasmImport("guest:kinds/kinds", "many") private external fun many_44(r0: Int, r1: Int)
@WasmImport("guest:kinds/kinds", "sixteen") private external fun sixteen_45(r0: Int, r1: Int, r2: Int, r3: Int, r4: Int, r5: Int, r6: Int, r7: Int, r8: Int, r9: Int, r10: Int, r11: Int, r12: Int, r13: Int, r14: Int, r15: Int, r16: Int)
@WasmImport("guest:kinds/kinds", "seventeen") private external fun seventeen_46(r0: Int, r1: Int)
@WasmImport("guest:kinds/kinds", "sided") private external fun sided_47(r0: Int, r1: Int)
@WasmImport("guest:kinds/kinds", "letters") private external fun letters_48(r0: Int, r1: Int)
@WasmImport("guest:kinds/kinds", "pay") private external fun pay_49(r0: Double, r1: Int)
@WasmImport("guest:kinds/kinds", "check") private external fun check_50(r0: Int, r1: Int)
@WasmImport("guest:kinds/kinds", "broken") private external fun broken_51(): Int
@WasmImport("guest:kinds/kinds", "nothing") private external fun nothing_52(r0: Int)
@WasmImport("guest:kinds/kinds", "find") private external fun find_53(r0: Int, r1: Int, r2: Int)
@WasmImport("guest:kinds/kinds", "make") private external fun make_54(r0: Int, r1: Int): Int
@WasmImport("guest:kinds/kinds", "all") private external fun all_55(r0: Int)
@WasmImport("guest:kinds/kinds", "sword") private external fun sword_56(): Int
@WasmImport("guest:kinds/kinds", "use") private external fun use_57(r0: Int, r1: Int)
@WasmImport("guest:kinds/kinds", "strength") private external fun strength_58(r0: Int, r1: Int, r2: Int, r3: Int): Int
@WasmImport("guest:kinds/kinds", "ask") private external fun ask_59(r0: Int, r1: Int, r2: Int, r3: Int, r4: Int)
@WasmImport("guest:kinds/kinds", "load") private external fun load_60(r0: Int, r1: Int, r2: Int)
@WasmImport("guest:kinds/kinds", "get") private external fun get_61(r0: Int, r1: Int, r2: Int)
@WasmImport("guest:kinds/kinds", "soon") private external fun soon_62(r0: Int): Int
@WasmImport("guest:kinds/kinds", "later") private external fun later_63()
@WasmImport("guest:kinds/kinds", "optional") private external fun optional_64(r0: Int, r1: Int, r2: Int, r3: Int, r4: Int, r5: Int, r6: Int, r7: Float, r8: Int)

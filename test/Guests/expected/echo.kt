// Made from Echo in C#. Change it there. It needs guest.kt.
@file:OptIn(ExperimentalWasmInterop::class)
package guest.echo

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

/** Gives back what it gets. */
interface Echo {
    fun bool(x: Boolean): Boolean
    fun u8(x: UByte): UByte
    fun s8(x: Byte): Byte
    fun u16(x: UShort): UShort
    fun s16(x: Short): Short
    fun u32(x: UInt): UInt
    fun s32(x: Int): Int
    fun u64(x: ULong): ULong
    fun s64(x: Long): Long
    fun f32(x: Float): Float
    fun f64(x: Double): Double
    fun text(x: String): String
    fun bytes(x: ByteArray): ByteArray
    fun rarity(x: Rarity): Rarity
    fun side(x: Side): Side
    fun maybe(x: Int?): Int?
    fun maybeText(x: String?): String?
    fun point(x: Point): Point
    fun price(x: Price): Price
    fun thing(x: Thing): Thing
    fun maybeThing(x: Thing?): Thing?
    fun things(x: List<Thing>): List<Thing>
    fun texts(x: List<String>): List<String>
    fun lists(x: List<List<Int>>): List<List<Int>>
    fun many(a: String, m: Long, r: Thing, to: Boolean, all: String?, result: Double): String
    /** Adds up what it was told. */
    fun tell(text: String)
    fun told(): Int
    /** Too much is an error.
     * @throws GuestFailed with the reason when it does not work */
    fun pay(price: Double): Double
    /** @throws GuestFailed with the reason when it does not work */
    fun check(good: Boolean)
}

/** What the plugin offers: its main sets it. */
lateinit var echo: Echo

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
@WasmExport("guest:echo/echo#bool") internal fun bool_1(r_0: Int): Int {
    return (if (echo.bool(r_0 != 0)) 1 else 0)
}
@WasmExport("guest:echo/echo#u8") internal fun u8_2(r_0: Int): Int {
    return echo.u8(r_0.toUByte()).toInt()
}
@WasmExport("guest:echo/echo#s8") internal fun s8_3(r_0: Int): Int {
    return echo.s8(r_0.toByte()).toInt()
}
@WasmExport("guest:echo/echo#u16") internal fun u16_4(r_0: Int): Int {
    return echo.u16(r_0.toUShort()).toInt()
}
@WasmExport("guest:echo/echo#s16") internal fun s16_5(r_0: Int): Int {
    return echo.s16(r_0.toShort()).toInt()
}
@WasmExport("guest:echo/echo#u32") internal fun u32_6(r_0: Int): Int {
    return echo.u32(r_0.toUInt()).toInt()
}
@WasmExport("guest:echo/echo#s32") internal fun s32_7(r_0: Int): Int {
    return echo.s32(r_0)
}
@WasmExport("guest:echo/echo#u64") internal fun u64_8(r_0: Long): Long {
    return echo.u64(r_0.toULong()).toLong()
}
@WasmExport("guest:echo/echo#s64") internal fun s64_9(r_0: Long): Long {
    return echo.s64(r_0)
}
@WasmExport("guest:echo/echo#f32") internal fun f32_10(r_0: Float): Float {
    return echo.f32(r_0)
}
@WasmExport("guest:echo/echo#f64") internal fun f64_11(r_0: Double): Double {
    return echo.f64(r_0)
}
@WasmExport("guest:echo/echo#text") internal fun text_12(r_0: Int, r_1: Int): Int {
    val result_0 = echo.text(toText_0(r_0, r_1))
    val mark_0 = top_0; val to_0 = room_0(8)
    putLong_0(to_0, text_0(result_0))
    ready_0(mark_0)
    return to_0
}
@WasmExport("guest:echo/echo#bytes") internal fun bytes_13(r_0: Int, r_1: Int): Int {
    val result_0 = echo.bytes(toBytes_0(r_0, r_1))
    val mark_0 = top_0; val to_0 = room_0(8)
    putLong_0(to_0, bytes_0(result_0))
    ready_0(mark_0)
    return to_0
}
@WasmExport("guest:echo/echo#rarity") internal fun rarity_14(r_0: Int): Int {
    return echo.rarity(Rarity.entries[r_0]).ordinal
}
@WasmExport("guest:echo/echo#side") internal fun side_15(r_0: Int): Int {
    return echo.side(Side.entries[r_0]).ordinal
}
@WasmExport("guest:echo/echo#maybe") internal fun maybe_16(r_0: Int, r_1: Int): Int {
    val result_0 = echo.maybe(if (r_0 == 0) null else r_1)
    val mark_0 = top_0; val to_0 = room_0(8)
    if (result_0 == null) putByte_0(to_0, 0) else { putByte_0(to_0, 1); putInt_0(to_0 + 4, result_0) }
    ready_0(mark_0)
    return to_0
}
@WasmExport("guest:echo/echo#maybe-text") internal fun maybe_text_17(r_0: Int, r_1: Int, r_2: Int): Int {
    val result_0 = echo.maybeText(if (r_0 == 0) null else toText_0(r_1, r_2))
    val mark_0 = top_0; val to_0 = room_0(16)
    if (result_0 == null) putByte_0(to_0, 0) else { putByte_0(to_0, 1); putLong_0(to_0 + 4, text_0(result_0)) }
    ready_0(mark_0)
    return to_0
}
@WasmExport("guest:echo/echo#point") internal fun point_18(r_0: Float, r_1: Float): Int {
    val result_0 = echo.point(Point(r_0, r_1))
    val mark_0 = top_0; val to_0 = room_0(8)
    put_0(to_0, result_0)
    ready_0(mark_0)
    return to_0
}
@WasmExport("guest:echo/echo#price") internal fun price_19(r_0: Double): Double {
    return echo.price(Price(r_0)).gold
}
@WasmExport("guest:echo/echo#thing") internal fun thing_20(r_0: Int, r_1: Int, r_2: Int, r_3: Long, r_4: Int, r_5: Int, r_6: Float, r_7: Float, r_8: Int, r_9: Int, r_10: Int, r_11: Int, r_12: Int, r_13: Int): Int {
    val result_0 = echo.thing(Thing(r_0.toUByte(), toText_0(r_1, r_2), r_3, Rarity.entries[r_4], if (r_5 == 0) null else Point(r_6, r_7), if (r_8 == 0) null else toText_0(r_9, r_10), toList_0(r_11, r_12, 8) { p_1 -> get_Point_0(p_1) }, r_13 != 0))
    val mark_0 = top_0; val to_0 = room_0(64)
    put_0(to_0, result_0)
    ready_0(mark_0)
    return to_0
}
@WasmExport("guest:echo/echo#maybe-thing") internal fun maybe_thing_21(r_0: Int, r_1: Int, r_2: Int, r_3: Int, r_4: Long, r_5: Int, r_6: Int, r_7: Float, r_8: Float, r_9: Int, r_10: Int, r_11: Int, r_12: Int, r_13: Int, r_14: Int): Int {
    val result_0 = echo.maybeThing(if (r_0 == 0) null else Thing(r_1.toUByte(), toText_0(r_2, r_3), r_4, Rarity.entries[r_5], if (r_6 == 0) null else Point(r_7, r_8), if (r_9 == 0) null else toText_0(r_10, r_11), toList_0(r_12, r_13, 8) { p_1 -> get_Point_0(p_1) }, r_14 != 0))
    val mark_0 = top_0; val to_0 = room_0(72)
    if (result_0 == null) putByte_0(to_0, 0) else { putByte_0(to_0, 1); put_0(to_0 + 8, result_0) }
    ready_0(mark_0)
    return to_0
}
@WasmExport("guest:echo/echo#things") internal fun things_22(r_0: Int, r_1: Int): Int {
    val result_0 = echo.things(toList_0(r_0, r_1, 64) { p_1 -> get_Thing_0(p_1) })
    val mark_0 = top_0; val to_0 = room_0(8)
    putLong_0(to_0, list_0(result_0, 64) { p_1, x_1 -> put_0(p_1, x_1) })
    ready_0(mark_0)
    return to_0
}
@WasmExport("guest:echo/echo#texts") internal fun texts_23(r_0: Int, r_1: Int): Int {
    val result_0 = echo.texts(toList_0(r_0, r_1, 8) { p_1 -> getText_0(p_1) })
    val mark_0 = top_0; val to_0 = room_0(8)
    putLong_0(to_0, list_0(result_0, 8) { p_1, x_1 -> putLong_0(p_1, text_0(x_1)) })
    ready_0(mark_0)
    return to_0
}
@WasmExport("guest:echo/echo#lists") internal fun lists_24(r_0: Int, r_1: Int): Int {
    val result_0 = echo.lists(toList_0(r_0, r_1, 8) { p_1 -> getList_0(p_1, 4) { p_2 -> getInt_0(p_2) } })
    val mark_0 = top_0; val to_0 = room_0(8)
    putLong_0(to_0, list_0(result_0, 8) { p_1, x_1 -> putLong_0(p_1, list_0(x_1, 4) { p_2, x_2 -> putInt_0(p_2, x_2) }) })
    ready_0(mark_0)
    return to_0
}
@WasmExport("guest:echo/echo#many") internal fun many_25(r_0: Int): Int {
    val a_0 = getText_0(r_0)
    val a_1 = getLong_0(r_0 + 8)
    val a_2 = get_Thing_0(r_0 + 16)
    val a_3 = getByte_0(r_0 + 80) != 0
    val a_4 = if (getByte_0(r_0 + 84) == 0) null else getText_0(r_0 + 88)
    val a_5 = Double.fromBits(getLong_0(r_0 + 96))
    free_0(r_0, 104)
    val result_0 = echo.many(a_0, a_1, a_2, a_3, a_4, a_5)
    val mark_0 = top_0; val to_0 = room_0(8)
    putLong_0(to_0, text_0(result_0))
    ready_0(mark_0)
    return to_0
}
@WasmExport("guest:echo/echo#tell") internal fun tell_26(r_0: Int, r_1: Int) {
    echo.tell(toText_0(r_0, r_1))
}
@WasmExport("guest:echo/echo#told") internal fun told_27(): Int {
    return echo.told()
}
@WasmExport("guest:echo/echo#pay") internal fun pay_28(r_0: Double): Int {
    val mark_0 = top_0; val to_0 = room_0(16)
    try {
    val result_0 = echo.pay(r_0)
    putLong_0(to_0 + 8, result_0.toRawBits())
    putByte_0(to_0, 0)
    } catch (e: GuestFailed) { putByte_0(to_0, 1); putLong_0(to_0 + 8, text_0(e.message!!)) }
    ready_0(mark_0)
    return to_0
}
@WasmExport("guest:echo/echo#check") internal fun check_29(r_0: Int): Int {
    val mark_0 = top_0; val to_0 = room_0(16)
    try {
    echo.check(r_0 != 0)
    putByte_0(to_0, 0)
    } catch (e: GuestFailed) { putByte_0(to_0, 1); putLong_0(to_0 + 4, text_0(e.message!!)) }
    ready_0(mark_0)
    return to_0
}

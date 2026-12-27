// What the files for Kotlin share, such as game.kt: values in the memory of the plugin, laid out as the canonical ABI says. Made by WasmCore for Kotlin 2.5.
// The names end in _0, for no class of a game can have such a name. Nothing here is for you but GuestFailed and GuestObject.
@file:OptIn(ExperimentalWasmInterop::class, UnsafeWasmMemoryApi::class, ComponentModelInternalApi::class)
package guest

import kotlin.wasm.ExperimentalWasmInterop
import kotlin.wasm.unsafe.*

/** The game says why something does not work. For a function that the plugin offers: throw it, and the game gets the message. */
class GuestFailed(message: String) : Exception(message)

/** An object of the game. The plugin holds it until it calls [close], or `use { }` does. */
abstract class GuestObject internal constructor(private var number: Int) : AutoCloseable {
    internal val number_0: Int get() = if (number != 0) number else error("this object of the game is closed")
    internal abstract fun drop_0(number: Int)

    // The game has it from now on.
    internal fun give_0(): Int = number_0.also { number = 0 }

    override fun close() { if (number != 0) drop_0(give_0()) }
}

internal fun getByte_0(at: Int): Int = Pointer(at.toUInt()).loadByte().toInt() and 255
internal fun getShort_0(at: Int): Int = Pointer(at.toUInt()).loadShort().toInt() and 65535
internal fun getInt_0(at: Int): Int = Pointer(at.toUInt()).loadInt()
internal fun getLong_0(at: Int): Long = Pointer(at.toUInt()).loadLong()
internal fun putByte_0(at: Int, x: Int) = Pointer(at.toUInt()).storeByte(x.toByte())
internal fun putShort_0(at: Int, x: Int) = Pointer(at.toUInt()).storeShort(x.toShort())
internal fun putInt_0(at: Int, x: Int) = Pointer(at.toUInt()).storeInt(x)
internal fun putLong_0(at: Int, x: Long) = Pointer(at.toUInt()).storeLong(x)

// ---- room for arguments: C# reads them before anything else of the plugin runs, so each call begins at the same place again

private var begin = 0
private var end = 0
internal var top_0 = 0

internal fun room_0(size: Int): Int {
    var at = (top_0 + 7) and -8
    if (size > end - at) {
        // The one before stays, for a call that stands around this one can have its values there.
        val all = maxOf(size, (end - begin) * 2, 1024)
        begin = take_0(all); end = begin + all; at = begin
    }
    top_0 = at + size
    return at
}

/** The arguments stand there now, and C# reads them next. */
internal fun ready_0(top: Int) { top_0 = if (top in begin..end) top else begin }

/** Room for a result: C# writes it at the end, and the plugin reads it at once. */
internal fun place_0(size: Int): Int { val top = top_0; val at = room_0(size); ready_0(top); return at }

// ---- room that stays: C# takes it by cabi_realloc for a result, and an answer that comes later has its place here

internal fun take_0(size: Int): Int = componentModelRealloc(0, 0, size)
internal fun free_0(at: Int, size: Int) { if (size > 0) componentModelRealloc(at, size, 0) }

internal inline fun <T> later_0(size: Int, use: (Int) -> T): T {
    val at = take_0(size)
    try { return use(at) } finally { free_0(at, size) }
}

internal fun check_0(at: Int, offset: Int) { if (getByte_0(at) != 0) throw GuestFailed(getText_0(at + offset)) }

// ---- texts and lists: a place and a length, in two registers or in one Long

internal fun pair_0(at: Int, length: Int): Long = (length.toLong() shl 32) or at.toLong()
internal fun at_0(x: Long): Int = x.toInt()
internal fun length_0(x: Long): Int = (x ushr 32).toInt()

internal fun bytes_0(x: ByteArray): Long {
    val at = room_0(x.size)
    for (i in x.indices) Pointer((at + i).toUInt()).storeByte(x[i])
    return pair_0(at, x.size)
}

internal fun text_0(x: String): Long {
    val n = x.length
    val at = room_0(n)
    for (i in 0..<n) {
        val c = x[i].code
        if (c > 127) return bytes_0(x.encodeToByteArray())
        putByte_0(at + i, c)
    }
    return pair_0(at, n)
}

internal inline fun <T> list_0(x: List<T>, size: Int, put: (Int, T) -> Unit): Long {
    var at = room_0(x.size * size)
    val r = pair_0(at, x.size)
    for (one in x) { put(at, one); at += size }
    return r
}

internal fun toBytes_0(at: Int, length: Int): ByteArray {
    val r = ByteArray(length) { Pointer((at + it).toUInt()).loadByte() }
    free_0(at, length)
    return r
}

internal fun toText_0(at: Int, length: Int): String {
    val r = CharArray(length)
    for (i in 0..<length) {
        val c = Pointer((at + i).toUInt()).loadByte().toInt()
        if (c < 0) return toBytes_0(at, length).decodeToString()
        r[i] = c.toChar()
    }
    free_0(at, length)
    return r.concatToString()
}

internal inline fun <T> toList_0(at: Int, count: Int, size: Int, get: (Int) -> T): List<T> {
    val r = ArrayList<T>(count)
    for (i in 0..<count) r.add(get(at + i * size))
    free_0(at, count * size)
    return r
}

internal fun getText_0(at: Int): String = toText_0(getInt_0(at), getInt_0(at + 4))
internal fun getBytes_0(at: Int): ByteArray = toBytes_0(getInt_0(at), getInt_0(at + 4))
internal inline fun <T> getList_0(at: Int, size: Int, get: (Int) -> T): List<T> = toList_0(getInt_0(at), getInt_0(at + 4), size, get)

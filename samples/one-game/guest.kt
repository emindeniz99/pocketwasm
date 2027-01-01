// Made from PocketWasm's generator in C#. Change it there. What the files for Kotlin share, such as game.kt: values in the memory of the plugin, laid out as the canonical ABI says. For Kotlin 2.5.
// The names end in _0, for no class of a game can have such a name. Nothing here is for you but GuestFailed and GuestObject.
@file:OptIn(ExperimentalWasmInterop::class, UnsafeWasmMemoryApi::class, ComponentModelInternalApi::class)
package guest

import kotlin.wasm.ExperimentalWasmInterop
import kotlin.wasm.WasmExport
import kotlin.wasm.WasmImport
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

// ---- room for results, which C# asks for: all pieces of one result, and then the plugin reads them all. So 4 KB serve again and again. Kotlin's own way costs 1,400 steps for each piece

private const val SMALL = 4096
private var small = 0
private var got = 0

// Calls that wait. Their answers can stand there while others run, so all room comes from Kotlin then.
private var waiting = 0

/** C# takes this before cabi_realloc, which Kotlin's library has. */
@WasmExport("guest_realloc")
internal fun realloc_0(old: Int, size: Int, align: Int, new: Int): Int {
    if (small == 0) { small = take_0(SMALL); got = small }
    val at = (got + 7) and -8
    if (waiting > 0 || old != 0 || new > small + SMALL - at) return componentModelRealloc(old, size, new)
    got = at + new
    return at
}

internal fun take_0(size: Int): Int = componentModelRealloc(0, 0, size)

internal fun free_0(at: Int, size: Int) {
    if (size == 0) return
    if (small == 0 || at < small || at >= small + SMALL) componentModelRealloc(at, size, 0)
    else got = small
}

internal inline fun <T> later_0(size: Int, use: (Int) -> T): T {
    val at = take_0(size)
    waits_0(1)
    try { return use(at) } finally { waits_0(-1); free_0(at, size) }
}
internal fun waits_0(more: Int) { waiting += more }

// ---- the words of an exception that nobody caught. Only Kotlin knows them, so C# calls this, and again_0 throws that exception once more

@WasmImport("guest", "again") private external fun again_0()

@WasmExport("guest_words")
internal fun words_0(): Int {
    try { again_0() } catch (e: Throwable) {
        var words = e.toString()
        var from = e.cause
        while (from != null && words.length < 1000) { words += ", because of " + from; from = from.cause }
        val top = top_0
        val at = room_0(8)
        putLong_0(at, text_0(words.take(1000)))
        ready_0(top)
        return at
    }
    return 0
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
    val from = x.toCharArray()
    val at = room_0(from.size)
    for (i in from.indices) {
        val c = from[i].code
        if (c > 127) return wide_0(from)
        putByte_0(at + i, c)
    }
    return pair_0(at, from.size)
}

// With letters beyond ASCII. Half of a pair alone is a question mark in a diamond, as Kotlin does it.
private fun wide_0(from: CharArray): Long {
    val at = room_0(from.size * 3)
    var to = at
    var i = 0
    while (i < from.size) {
        var c = from[i++].code
        if (c < 128) { putByte_0(to++, c); continue }
        if (c < 2048) { putByte_0(to++, 192 or (c shr 6)); putByte_0(to++, 128 or (c and 63)); continue }
        if (c in 0xD800..0xDFFF) {
            val low = if (c < 0xDC00 && i < from.size) from[i].code - 0xDC00 else -1
            if (low in 0..1023) {
                i++
                c = 0x10000 + ((c - 0xD800) shl 10) + low
                putInt_0(to, 0x808080F0.toInt() or (c shr 18) or ((c shr 12 and 63) shl 8) or ((c shr 6 and 63) shl 16) or ((c and 63) shl 24)); to += 4
                continue
            }
            c = 0xFFFD
        }
        putByte_0(to++, 224 or (c shr 12)); putByte_0(to++, 128 or (c shr 6 and 63)); putByte_0(to++, 128 or (c and 63))
    }
    top_0 = to
    return pair_0(at, to - at)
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

// C# has made the bytes out of a text, so they are right.
internal fun toText_0(at: Int, length: Int): String {
    val r = CharArray(length)
    var i = 0
    while (i < length) {
        val c = Pointer((at + i).toUInt()).loadByte().toInt()
        if (c < 0) break
        r[i++] = c.toChar()
    }
    var n = i
    while (i < length) {
        val c = Pointer((at + i++).toUInt()).loadByte().toInt()
        if (c >= 0) { r[n++] = c.toChar(); continue }
        fun more(): Int = getByte_0(at + i++) and 63
        when {
            c < -32 -> r[n++] = ((c and 31 shl 6) or more()).toChar()
            c < -16 -> r[n++] = ((c and 15 shl 12) or (more() shl 6) or more()).toChar()
            else -> {
                val all = ((c and 7 shl 18) or (more() shl 12) or (more() shl 6) or more()) - 0x10000
                r[n++] = (0xD800 or (all shr 10)).toChar()
                r[n++] = (0xDC00 or (all and 1023)).toChar()
            }
        }
    }
    free_0(at, length)
    return r.concatToString(0, n)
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

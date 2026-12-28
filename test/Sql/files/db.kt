// Made from Sql in C#. Change it there. It needs guest.kt.
@file:OptIn(ExperimentalWasmInterop::class)
package guest.db

import guest.*
import kotlin.wasm.*

/** Values of all kinds that SQLite has, for compiled plugins, which want types: a letter for each in Kinds, and the value in the list for that letter. n: null, w: Wholes, f: Numbers, t: Texts, b: Bytes. */
data class SqlValues(
    val kinds: String,
    val wholes: List<Long>,
    val numbers: List<Double>,
    val texts: List<String>,
    val bytes: List<ByteArray>,
)

data class SqlRows(
    /** Empty when there is no row. */
    val columns: List<String>,
    /** Row after row. */
    val values: SqlValues,
)

/** The game's database for plugins and scripts, as "db". They read all of it, and write nothing until you raise MostChanges. Copy this file and change it; it needs no tick but the one for classes with [Guest]. docs/sql.md */
object db {
    /** Such as 3019003 for 3.19.3. A script asks it before it uses what came later, such as window functions, 3025000. */
    val version: Int
        get() = version_1()
    /** For compiled plugins: one statement that begins with SELECT, WITH or VALUES, and a value for each of its question marks.
     * @throws GuestFailed with the reason when it does not work */
    fun table(sql: String, values: SqlValues): SqlRows {
        val mark_0 = top_0
        val a_0 = text_0(sql)
        val a_1 = room_0(40)
        put_0(a_1, values)
        val to_0 = room_0(56)
        ready_0(mark_0)
        table_2(at_0(a_0), length_0(a_0), getInt_0(a_1), getInt_0(a_1 + 4), getInt_0(a_1 + 8), getInt_0(a_1 + 12), getInt_0(a_1 + 16), getInt_0(a_1 + 20), getInt_0(a_1 + 24), getInt_0(a_1 + 28), getInt_0(a_1 + 32), getInt_0(a_1 + 36), to_0)
        check_0(to_0, 4)
        return get_SqlRows_0(to_0 + 4)
    }
    /** For compiled plugins: one INSERT, UPDATE, DELETE or REPLACE, whole or not at all. Gives how many rows it changed.
     * @throws GuestFailed with the reason when it does not work */
    fun change(sql: String, values: SqlValues): Int {
        val mark_0 = top_0
        val a_0 = text_0(sql)
        val a_1 = room_0(40)
        put_0(a_1, values)
        val to_0 = room_0(16)
        ready_0(mark_0)
        change_3(at_0(a_0), length_0(a_0), getInt_0(a_1), getInt_0(a_1 + 4), getInt_0(a_1 + 8), getInt_0(a_1 + 12), getInt_0(a_1 + 16), getInt_0(a_1 + 20), getInt_0(a_1 + 24), getInt_0(a_1 + 28), getInt_0(a_1 + 32), getInt_0(a_1 + 36), to_0)
        check_0(to_0, 4)
        return getInt_0(to_0 + 4)
    }
}

private fun put_0(at_0: Int, x_0: SqlValues) {
    putLong_0(at_0, text_0(x_0.kinds))
    putLong_0(at_0 + 8, list_0(x_0.wholes, 8) { p_1, x_1 -> putLong_0(p_1, x_1) })
    putLong_0(at_0 + 16, list_0(x_0.numbers, 8) { p_1, x_1 -> putLong_0(p_1, x_1.toRawBits()) })
    putLong_0(at_0 + 24, list_0(x_0.texts, 8) { p_1, x_1 -> putLong_0(p_1, text_0(x_1)) })
    putLong_0(at_0 + 32, list_0(x_0.bytes, 8) { p_1, x_1 -> putLong_0(p_1, bytes_0(x_1)) })
}
private fun get_SqlValues_0(at_0: Int): SqlValues = SqlValues(getText_0(at_0), getList_0(at_0 + 8, 8) { p_1 -> getLong_0(p_1) }, getList_0(at_0 + 16, 8) { p_1 -> Double.fromBits(getLong_0(p_1)) }, getList_0(at_0 + 24, 8) { p_1 -> getText_0(p_1) }, getList_0(at_0 + 32, 8) { p_1 -> getBytes_0(p_1) })
private fun put_0(at_0: Int, x_0: SqlRows) {
    putLong_0(at_0, list_0(x_0.columns, 8) { p_1, x_1 -> putLong_0(p_1, text_0(x_1)) })
    put_0(at_0 + 8, x_0.values)
}
private fun get_SqlRows_0(at_0: Int): SqlRows = SqlRows(getList_0(at_0, 8) { p_1 -> getText_0(p_1) }, get_SqlValues_0(at_0 + 8))
@WasmImport("guest:db/db", "version") private external fun version_1(): Int
@WasmImport("guest:db/db", "table") private external fun table_2(r0: Int, r1: Int, r2: Int, r3: Int, r4: Int, r5: Int, r6: Int, r7: Int, r8: Int, r9: Int, r10: Int, r11: Int, r12: Int)
@WasmImport("guest:db/db", "change") private external fun change_3(r0: Int, r1: Int, r2: Int, r3: Int, r4: Int, r5: Int, r6: Int, r7: Int, r8: Int, r9: Int, r10: Int, r11: Int, r12: Int)

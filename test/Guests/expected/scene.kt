// Made from Scene in C#. Change it there. It needs guest.kt.
@file:OptIn(ExperimentalWasmInterop::class)
package guest.scene

import guest.*
import kotlin.wasm.*

class Foe internal constructor(number: Int) : GuestObject(number) {
    override fun drop_0(number: Int) = foe_1(number)
    var hp: Int
        get() = hp_2(number_0)
        set(value) { set_hp_3(number_0, value) }
    fun hit(by: Int): Int = hit_4(number_0, by)
    /** @throws GuestFailed with the reason when it does not work */
    fun bite(): Int {
        val to_0 = place_0(16)
        bite_5(number_0, to_0)
        check_0(to_0, 4)
        return getInt_0(to_0 + 4)
    }
}

data class Blow(
    val who: Foe,
    val points: Int,
)

object scene {
    /** Close it when you are done with it, best with `use { }`. */
    fun nearest(): Foe = Foe(nearest_6())
    /** Close it when you are done with it, best with `use { }`. */
    fun find(): Foe = Foe(find_7())
    /** Close it when you are done with it, best with `use { }`. */
    fun seek(): Foe? {
        val to_0 = place_0(8)
        seek_8(to_0)
        return if (getByte_0(to_0) == 0) null else Foe(getInt_0(to_0 + 4))
    }
    /** Close each of them when you are done with it. */
    fun all(): List<Foe> {
        val to_0 = place_0(8)
        all_9(to_0)
        return getList_0(to_0, 4) { p_1 -> Foe(getInt_0(p_1)) }
    }
    /** Close it when you are done with it, best with `use { }`. */
    fun last(): Blow {
        val to_0 = place_0(8)
        last_10(to_0)
        return get_Blow_0(to_0)
    }
    /** Close it when you are done with it, best with `use { }`.
     * The answer can take a while, and the caller waits. */
    fun wait(): Foe = Foe(wait_11())
    fun take(foe: Foe) { take_12(foe.number_0) }
}

@WasmImport("guest:scene/scene", "[resource-drop]foe") private external fun foe_1(r0: Int)
@WasmImport("guest:scene/scene", "[method]foe.hp") private external fun hp_2(r0: Int): Int
@WasmImport("guest:scene/scene", "[method]foe.set-hp") private external fun set_hp_3(r0: Int, r1: Int)
@WasmImport("guest:scene/scene", "[method]foe.hit") private external fun hit_4(r0: Int, r1: Int): Int
@WasmImport("guest:scene/scene", "[method]foe.bite") private external fun bite_5(r0: Int, r1: Int)
private fun put_0(at_0: Int, x_0: Blow) {
    putInt_0(at_0, x_0.who.give_0())
    putInt_0(at_0 + 4, x_0.points)
}
private fun get_Blow_0(at_0: Int): Blow = Blow(Foe(getInt_0(at_0)), getInt_0(at_0 + 4))
@WasmImport("guest:scene/scene", "nearest") private external fun nearest_6(): Int
@WasmImport("guest:scene/scene", "find") private external fun find_7(): Int
@WasmImport("guest:scene/scene", "seek") private external fun seek_8(r0: Int)
@WasmImport("guest:scene/scene", "all") private external fun all_9(r0: Int)
@WasmImport("guest:scene/scene", "last") private external fun last_10(r0: Int)
@WasmImport("guest:scene/scene", "wait") private external fun wait_11(): Int
@WasmImport("guest:scene/scene", "take") private external fun take_12(r0: Int)

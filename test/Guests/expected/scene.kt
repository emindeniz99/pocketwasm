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
    companion object {
        // Whether this app has it. A plugin that asks starts in an older app too.
        fun hasHp(): Boolean = HAS_hp_6() != 0
        fun hasSetHp(): Boolean = HAS_set_hp_7() != 0
        fun hasHit(): Boolean = HAS_hit_8() != 0
        fun hasBite(): Boolean = HAS_bite_9() != 0
    }
}

data class Blow(
    val who: Foe,
    val points: Int,
)

object scene {
    /** Close it when you are done with it, best with `use { }`. */
    fun nearest(): Foe = Foe(nearest_10())
    /** Close it when you are done with it, best with `use { }`. */
    fun find(): Foe = Foe(find_11())
    /** Close it when you are done with it, best with `use { }`. */
    fun seek(): Foe? {
        val to_0 = place_0(8)
        seek_12(to_0)
        return if (getByte_0(to_0) == 0) null else Foe(getInt_0(to_0 + 4))
    }
    /** Close each of them when you are done with it. */
    fun all(): List<Foe> {
        val to_0 = place_0(8)
        all_13(to_0)
        return getList_0(to_0, 4) { p_1 -> Foe(getInt_0(p_1)) }
    }
    /** Close it when you are done with it, best with `use { }`. */
    fun last(): Blow {
        val to_0 = place_0(8)
        last_14(to_0)
        return get_Blow_0(to_0)
    }
    /** Close it when you are done with it, best with `use { }`.
     * The answer can take a while, and the caller waits. */
    fun wait(): Foe = Foe(wait_15())
    fun take(foe: Foe) { take_16(foe.number_0) }
    // Whether this app has it. A plugin that asks starts in an older app too.
    fun hasNearest(): Boolean = HAS_nearest_17() != 0
    fun hasFind(): Boolean = HAS_find_18() != 0
    fun hasSeek(): Boolean = HAS_seek_19() != 0
    fun hasAll(): Boolean = HAS_all_20() != 0
    fun hasLast(): Boolean = HAS_last_21() != 0
    fun hasWait(): Boolean = HAS_wait_22() != 0
    fun hasTake(): Boolean = HAS_take_23() != 0
}

@WasmImport("guest:scene/scene", "[resource-drop]foe") private external fun foe_1(r0: Int)
@WasmImport("guest:scene/scene", "[method]foe.hp") private external fun hp_2(r0: Int): Int
@WasmImport("guest:scene/scene", "[method]foe.set-hp") private external fun set_hp_3(r0: Int, r1: Int)
@WasmImport("guest:scene/scene", "[method]foe.hit") private external fun hit_4(r0: Int, r1: Int): Int
@WasmImport("guest:scene/scene", "[method]foe.bite") private external fun bite_5(r0: Int, r1: Int)
@WasmImport("guest:scene/scene", "[static]foe.HAS-hp") private external fun HAS_hp_6(): Int
@WasmImport("guest:scene/scene", "[static]foe.HAS-set-hp") private external fun HAS_set_hp_7(): Int
@WasmImport("guest:scene/scene", "[static]foe.HAS-hit") private external fun HAS_hit_8(): Int
@WasmImport("guest:scene/scene", "[static]foe.HAS-bite") private external fun HAS_bite_9(): Int
private fun put_0(at_0: Int, x_0: Blow) {
    putInt_0(at_0, x_0.who.give_0())
    putInt_0(at_0 + 4, x_0.points)
}
private fun get_Blow_0(at_0: Int): Blow = Blow(Foe(getInt_0(at_0)), getInt_0(at_0 + 4))
@WasmImport("guest:scene/scene", "nearest") private external fun nearest_10(): Int
@WasmImport("guest:scene/scene", "find") private external fun find_11(): Int
@WasmImport("guest:scene/scene", "seek") private external fun seek_12(r0: Int)
@WasmImport("guest:scene/scene", "all") private external fun all_13(r0: Int)
@WasmImport("guest:scene/scene", "last") private external fun last_14(r0: Int)
@WasmImport("guest:scene/scene", "wait") private external fun wait_15(): Int
@WasmImport("guest:scene/scene", "take") private external fun take_16(r0: Int)
@WasmImport("guest:scene/scene", "HAS-nearest") private external fun HAS_nearest_17(): Int
@WasmImport("guest:scene/scene", "HAS-find") private external fun HAS_find_18(): Int
@WasmImport("guest:scene/scene", "HAS-seek") private external fun HAS_seek_19(): Int
@WasmImport("guest:scene/scene", "HAS-all") private external fun HAS_all_20(): Int
@WasmImport("guest:scene/scene", "HAS-last") private external fun HAS_last_21(): Int
@WasmImport("guest:scene/scene", "HAS-wait") private external fun HAS_wait_22(): Int
@WasmImport("guest:scene/scene", "HAS-take") private external fun HAS_take_23(): Int

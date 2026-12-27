// Made from Game in C#. Change it there. It needs guest.kt.
@file:OptIn(ExperimentalWasmInterop::class)
package guest.game

import guest.*
import kotlin.wasm.*

enum class Rarity { Common, Rare, Epic }

/** Something that the shop sells. A struct is copied. */
data class Offer(
    val name: String,
    val price: Int,
    val rarity: Rarity,
)

/** A hero of the player. The object stays in C#, and guests hold a number for it. */
class Hero internal constructor(number: Int) : GuestObject(number) {
    override fun drop_0(number: Int) = hero_1(number)
    val name: String
        get() {
            val to_0 = place_0(8)
            name_2(number_0, to_0)
            return getText_0(to_0)
        }
    val hp: Int
        get() = hp_3(number_0)
    /** Drinks a potion. */
    fun heal(points: Int): Int = heal_4(number_0, points)
}

/** The game, as guests see it. */
object game {
    /** What the player owns. */
    val gold: Int
        get() = gold_5()
    /** A line in the log of the game. */
    fun log(text: String) {
        val mark_0 = top_0
        val a_0 = text_0(text)
        ready_0(mark_0)
        log_6(at_0(a_0), length_0(a_0))
    }
    /** Takes gold for something.
     * @throws GuestFailed with the reason when it does not work */
    fun pay(price: Int) {
        val to_0 = place_0(16)
        pay_7(price, to_0)
        check_0(to_0, 4)
    }
    /** What the shop has today. */
    fun offers(): List<Offer> {
        val to_0 = place_0(8)
        offers_8(to_0)
        return getList_0(to_0, 16) { p_1 -> get_Offer_0(p_1) }
    }
    /** The hero with this name, or nothing.
     * Close it when you are done with it, best with `use { }`. */
    fun find(name: String): Hero? {
        val mark_0 = top_0
        val a_0 = text_0(name)
        val to_0 = room_0(8)
        ready_0(mark_0)
        find_9(at_0(a_0), length_0(a_0), to_0)
        return if (getByte_0(to_0) == 0) null else Hero(getInt_0(to_0 + 4))
    }
    /** Asks the player. Gives the number of the button from 0 on, or nothing when the window was closed.
     * The answer can take a while, and the caller waits. */
    fun ask(text: String, buttons: List<String>): Int? {
        val mark_0 = top_0
        val a_0 = text_0(text)
        val a_1 = list_0(buttons, 8) { p_1, x_1 -> putLong_0(p_1, text_0(x_1)) }
        ready_0(mark_0)
        return later_0(8) { to_0 ->
            ask_10(at_0(a_0), length_0(a_0), at_0(a_1), length_0(a_1), to_0)
            if (getByte_0(to_0) == 0) null else getInt_0(to_0 + 4)
        }
    }
}

private fun put_0(at_0: Int, x_0: Offer) {
    putLong_0(at_0, text_0(x_0.name))
    putInt_0(at_0 + 8, x_0.price)
    putByte_0(at_0 + 12, x_0.rarity.ordinal)
}
private fun get_Offer_0(at_0: Int): Offer = Offer(getText_0(at_0), getInt_0(at_0 + 8), Rarity.entries[getByte_0(at_0 + 12)])
@WasmImport("guest:game/game", "[resource-drop]hero") private external fun hero_1(r0: Int)
@WasmImport("guest:game/game", "[method]hero.name") private external fun name_2(r0: Int, r1: Int)
@WasmImport("guest:game/game", "[method]hero.hp") private external fun hp_3(r0: Int): Int
@WasmImport("guest:game/game", "[method]hero.heal") private external fun heal_4(r0: Int, r1: Int): Int
@WasmImport("guest:game/game", "gold") private external fun gold_5(): Int
@WasmImport("guest:game/game", "log") private external fun log_6(r0: Int, r1: Int)
@WasmImport("guest:game/game", "pay") private external fun pay_7(r0: Int, r1: Int)
@WasmImport("guest:game/game", "offers") private external fun offers_8(r0: Int)
@WasmImport("guest:game/game", "find") private external fun find_9(r0: Int, r1: Int, r2: Int)
@WasmImport("guest:game/game", "ask") private external fun ask_10(r0: Int, r1: Int, r2: Int, r3: Int, r4: Int)

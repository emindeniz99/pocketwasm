// Made from Game in C#. Change it there. It needs guest.kt.
@file:OptIn(ExperimentalWasmInterop::class)
package guest.game

import guest.*
import kotlin.wasm.*

class Hero internal constructor(number: Int) : GuestObject(number) {
    override fun drop_0(number: Int) = hero_1(number)
    val name: String
        get() {
            val to_0 = place_0(8)
            name_2(number_0, to_0)
            return getText_0(to_0)
        }
    fun fly(high: Int): Int = fly_3(number_0, high)
    companion object {
        // Whether this app has it. A plugin that asks starts in an older app too.
        fun hasName(): Boolean = HAS_name_4() != 0
        fun hasFly(): Boolean = HAS_fly_5() != 0
    }
}

data class Offer(
    val name: String,
    val price: Int,
)

class Boss internal constructor(number: Int) : GuestObject(number) {
    override fun drop_0(number: Int) = boss_object_6(number)
    val name: String
        get() {
            val to_0 = place_0(8)
            name_7(number_0, to_0)
            return getText_0(to_0)
        }
    fun hit(points: Int): Int = hit_8(number_0, points)
    companion object {
        // Whether this app has it. A plugin that asks starts in an older app too.
        fun hasName(): Boolean = HAS_name_9() != 0
        fun hasHit(): Boolean = HAS_hit_10() != 0
    }
}

enum class Mood { Sad, Happy }

data class PictureOffer(
    val name: String,
    val price: Int,
    val picture: String,
    val mood: Mood,
)

object game {
    val gold: Int
        get() = gold_11()
    fun log(text: String) {
        val mark_0 = top_0
        val a_0 = text_0(text)
        ready_0(mark_0)
        log_12(at_0(a_0), length_0(a_0))
    }
    /** Close it when you are done with it, best with `use { }`. */
    fun find(name: String): Hero {
        val mark_0 = top_0
        val a_0 = text_0(name)
        ready_0(mark_0)
        return Hero(find_13(at_0(a_0), length_0(a_0)))
    }
    fun offers(): List<Offer> {
        val to_0 = place_0(8)
        offers_14(to_0)
        return getList_0(to_0, 12) { p_1 -> get_Offer_0(p_1) }
    }
    /** A gift for the player. */
    fun gift(count: Int) { gift_15(count) }
    /** Close it when you are done with it, best with `use { }`. */
    fun boss(): Boss = Boss(boss_16())
    fun offersWithPictures(): List<PictureOffer> {
        val to_0 = place_0(8)
        offers_with_pictures_17(to_0)
        return getList_0(to_0, 24) { p_1 -> get_PictureOffer_0(p_1) }
    }
    /** @throws GuestFailed with the reason when it does not work */
    fun sell(name: String): String {
        val mark_0 = top_0
        val a_0 = text_0(name)
        val to_0 = room_0(16)
        ready_0(mark_0)
        sell_18(at_0(a_0), length_0(a_0), to_0)
        check_0(to_0, 4)
        return getText_0(to_0 + 4)
    }
    /** The answer can take a while, and the caller waits. */
    fun dice(text: String): Int {
        val mark_0 = top_0
        val a_0 = text_0(text)
        ready_0(mark_0)
        return dice_19(at_0(a_0), length_0(a_0))
    }
    fun night(): Int = night_20()
    var hasNight: Boolean
        get() = has_night_21() != 0
        set(value) { set_has_night_22((if (value) 1 else 0)) }
    // Whether this app has it. A plugin that asks starts in an older app too.
    fun hasGold(): Boolean = HAS_gold_23() != 0
    fun hasLog(): Boolean = HAS_log_24() != 0
    fun hasFind(): Boolean = HAS_find_25() != 0
    fun hasOffers(): Boolean = HAS_offers_26() != 0
    fun hasGift(): Boolean = HAS_gift_27() != 0
    fun hasBoss(): Boolean = HAS_boss_28() != 0
    fun hasOffersWithPictures(): Boolean = HAS_offers_with_pictures_29() != 0
    fun hasSell(): Boolean = HAS_sell_30() != 0
    fun hasDice(): Boolean = HAS_dice_31() != 0
    fun hasHasNight(): Boolean = HAS_has_night_32() != 0
    fun hasSetHasNight(): Boolean = HAS_set_has_night_33() != 0
}

@WasmImport("guest:game/game", "[resource-drop]hero") private external fun hero_1(r0: Int)
@WasmImport("guest:game/game", "[method]hero.name") private external fun name_2(r0: Int, r1: Int)
@WasmImport("guest:game/game", "[method]hero.fly") private external fun fly_3(r0: Int, r1: Int): Int
@WasmImport("guest:game/game", "[static]hero.HAS-name") private external fun HAS_name_4(): Int
@WasmImport("guest:game/game", "[static]hero.HAS-fly") private external fun HAS_fly_5(): Int
private fun put_0(at_0: Int, x_0: Offer) {
    putLong_0(at_0, text_0(x_0.name))
    putInt_0(at_0 + 8, x_0.price)
}
private fun get_Offer_0(at_0: Int): Offer = Offer(getText_0(at_0), getInt_0(at_0 + 8))
@WasmImport("guest:game/game", "[resource-drop]boss-object") private external fun boss_object_6(r0: Int)
@WasmImport("guest:game/game", "[method]boss-object.name") private external fun name_7(r0: Int, r1: Int)
@WasmImport("guest:game/game", "[method]boss-object.hit") private external fun hit_8(r0: Int, r1: Int): Int
@WasmImport("guest:game/game", "[static]boss-object.HAS-name") private external fun HAS_name_9(): Int
@WasmImport("guest:game/game", "[static]boss-object.HAS-hit") private external fun HAS_hit_10(): Int
private fun put_0(at_0: Int, x_0: PictureOffer) {
    putLong_0(at_0, text_0(x_0.name))
    putInt_0(at_0 + 8, x_0.price)
    putLong_0(at_0 + 12, text_0(x_0.picture))
    putByte_0(at_0 + 20, x_0.mood.ordinal)
}
private fun get_PictureOffer_0(at_0: Int): PictureOffer = PictureOffer(getText_0(at_0), getInt_0(at_0 + 8), getText_0(at_0 + 12), Mood.entries[getByte_0(at_0 + 20)])
@WasmImport("guest:game/game", "gold") private external fun gold_11(): Int
@WasmImport("guest:game/game", "log") private external fun log_12(r0: Int, r1: Int)
@WasmImport("guest:game/game", "find") private external fun find_13(r0: Int, r1: Int): Int
@WasmImport("guest:game/game", "offers") private external fun offers_14(r0: Int)
@WasmImport("guest:game/game", "gift") private external fun gift_15(r0: Int)
@WasmImport("guest:game/game", "boss") private external fun boss_16(): Int
@WasmImport("guest:game/game", "offers-with-pictures") private external fun offers_with_pictures_17(r0: Int)
@WasmImport("guest:game/game", "sell") private external fun sell_18(r0: Int, r1: Int, r2: Int)
@WasmImport("guest:game/game", "dice") private external fun dice_19(r0: Int, r1: Int): Int
@WasmImport("guest:game/game", "night") private external fun night_20(): Int
@WasmImport("guest:game/game", "has-night") private external fun has_night_21(): Int
@WasmImport("guest:game/game", "set-has-night") private external fun set_has_night_22(r0: Int)
@WasmImport("guest:game/game", "HAS-gold") private external fun HAS_gold_23(): Int
@WasmImport("guest:game/game", "HAS-log") private external fun HAS_log_24(): Int
@WasmImport("guest:game/game", "HAS-find") private external fun HAS_find_25(): Int
@WasmImport("guest:game/game", "HAS-offers") private external fun HAS_offers_26(): Int
@WasmImport("guest:game/game", "HAS-gift") private external fun HAS_gift_27(): Int
@WasmImport("guest:game/game", "HAS-boss") private external fun HAS_boss_28(): Int
@WasmImport("guest:game/game", "HAS-offers-with-pictures") private external fun HAS_offers_with_pictures_29(): Int
@WasmImport("guest:game/game", "HAS-sell") private external fun HAS_sell_30(): Int
@WasmImport("guest:game/game", "HAS-dice") private external fun HAS_dice_31(): Int
@WasmImport("guest:game/game", "HAS-has-night") private external fun HAS_has_night_32(): Int
@WasmImport("guest:game/game", "HAS-set-has-night") private external fun HAS_set_has_night_33(): Int

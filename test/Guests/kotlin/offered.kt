// What the plugin offers to the class Echo in C#: each value goes back as it came.
import guest.GuestFailed
import guest.echo.*

object Offered : Echo {
    private var told = 0
    override fun bool(x: Boolean) = x
    override fun u8(x: UByte) = x
    override fun s8(x: Byte) = x
    override fun u16(x: UShort) = x
    override fun s16(x: Short) = x
    override fun u32(x: UInt) = x
    override fun s32(x: Int) = x
    override fun u64(x: ULong) = x
    override fun s64(x: Long) = x
    override fun f32(x: Float) = x
    override fun f64(x: Double) = x
    override fun text(x: String) = x
    override fun bytes(x: ByteArray) = x
    override fun rarity(x: Rarity) = x
    override fun side(x: Side) = x
    override fun maybe(x: Int?) = x
    override fun maybeText(x: String?) = x
    override fun point(x: Point) = x
    override fun price(x: Price) = x
    override fun thing(x: Thing) = x
    override fun maybeThing(x: Thing?) = x
    override fun things(x: List<Thing>) = x
    override fun texts(x: List<String>) = x
    override fun lists(x: List<List<Int>>) = x
    override fun many(a: String, m: Long, r: Thing, to: Boolean, all: String?, result: Double) = "$a$m${r.name}${r.path.size}$to${all ?: "none"}$result"
    override fun tell(text: String) { told += text.length }
    override fun told() = told
    override fun pay(price: Double) = if (price > 100) throw GuestFailed("not enough gold: 97") else 100 - price
    override fun check(good: Boolean) { if (!good) throw GuestFailed("not good") }
}

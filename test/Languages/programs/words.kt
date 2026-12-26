// words.js in Kotlin.
fun number(text: String): Int = text.toIntOrNull() ?: throw IllegalArgumentException("no number: $text")

fun main() {
    val counts = HashMap<String, Int>()
    var x = 1L
    repeat(20000) {
        x = x * 16807 % 2147483647
        val word = "w" + x % 500
        counts[word] = (counts[word] ?: 0) + 1
    }
    val all = counts.entries.sortedWith(compareByDescending<Map.Entry<String, Int>> { it.value }.thenBy { it.key })
    for ((word, count) in all.take(3)) println("$word $count")
    println("${all.size} words, hash ${all.fold(0) { hash, (word, count) -> (hash * 31 + count * word.length) % 1000003 }}")
    try {
        println(number("12") + number("30"))
        println(number("12x"))
    } catch (e: IllegalArgumentException) {
        println(e.message)
    }
    println("Grüße ✓")
}

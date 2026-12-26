// words.js in Scala, for Scala.js.
import scala.collection.mutable

object Words {
  def number(text: String): Int =
    if (text.forall(_.isDigit)) text.toInt else throw new IllegalArgumentException("no number: " + text)

  def main(args: Array[String]): Unit = {
    val counts = mutable.HashMap[String, Int]()
    var x = 1L
    for (_ <- 1 to 20000) {
      x = x * 16807 % 2147483647
      counts.updateWith("w" + x % 500)(n => Some(n.getOrElse(0) + 1))
    }
    val all = counts.toSeq.sortBy { case (word, count) => (-count, word) }
    for ((word, count) <- all.take(3)) println(word + " " + count)
    println(s"${all.size} words, hash ${all.foldLeft(0) { case (hash, (word, count)) => (hash * 31 + count * word.length) % 1000003 }}")
    try {
      println(number("12") + number("30"))
      println(number("12x"))
    } catch { case e: IllegalArgumentException => println(e.getMessage) }
    println("Grüße ✓")
  }
}

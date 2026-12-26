// words.js in MoonBit.
suberror NoNumber {
  NoNumber(String)
}

fn number(text : String) -> Int raise NoNumber {
  let mut n = 0
  for c in text {
    if c < '0' || c > '9' {
      raise NoNumber(text)
    }
    n = n * 10 + (c.to_int() - '0'.to_int())
  }
  n
}

fn main {
  let counts : Map[String, Int] = {}
  let mut x = 1L
  for i = 0; i < 20000; i = i + 1 {
    x = x * 16807L % 2147483647L
    let word = "w" + (x % 500L).to_string()
    counts[word] = counts.get_or_default(word, 0) + 1
  }
  let all = counts.to_array()
  all.sort_by((a, b) => if a.1 != b.1 {
    b.1 - a.1
  } else {
    a.0.lexical_compare(b.0)
  })
  for i = 0; i < 3; i = i + 1 {
    println("\{all[i].0} \{all[i].1}")
  }
  let mut hash = 0
  for e in all {
    hash = (hash * 31 + e.1 * e.0.length()) % 1000003
  }
  println("\{all.length()} words, hash \{hash}")
  try {
    println(number("12") + number("30"))
    println(number("12x"))
  } catch {
    NoNumber(text) => println("no number: \{text}")
  }
  println("Grüße ✓")
}

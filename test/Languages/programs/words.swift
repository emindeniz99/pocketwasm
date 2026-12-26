// words.js in Swift, for the SDK for WASI and for embedded Swift.
struct NoNumber: Error { let text: String }

func number(_ text: String) throws(NoNumber) -> Int {
  guard let n = Int(text) else { throw NoNumber(text: text) }
  return n
}

func tryNumbers() throws(NoNumber) {
  print(try number("12") + number("30"))
  print(try number("12x"))
}

// Not at the top level: embedded Swift 6.4 prints warnings about actors there.
func words() {
  var counts: [String: Int] = [:]
  var x: Int64 = 1
  for _ in 0..<20000 {
    x = x * 16807 % 2147483647
    counts["w" + String(x % 500), default: 0] += 1
  }
  var all: [(word: String, count: Int)] = []
  for (word, count) in counts { all.append((word, count)) }
  all.sort { $0.count != $1.count ? $0.count > $1.count : $0.word < $1.word }
  for e in all[..<3] { print(e.word + " " + String(e.count)) }
  var hash = 0
  for e in all { hash = (hash * 31 + e.count * e.word.utf8.count) % 1000003 }
  print(String(all.count) + " words, hash " + String(hash))
  do { try tryNumbers() } catch { print("no number: " + error.text) }
  print("Grüße ✓")
}

words()

// words.js in AssemblyScript. It has no exceptions yet: throw ends the program through env.abort, so the error is a value here and the last line throws.
function number(text: string): i32 {
  for (let i = 0; i < text.length; i++) if (text.charCodeAt(i) < 48 || text.charCodeAt(i) > 57) return -1;
  return I32.parseInt(text);
}

export function main(): void {
  const counts = new Map<string, i32>();
  let x: i64 = 1;
  for (let i = 0; i < 20000; i++) {
    x = (x * 16807) % 2147483647;
    const word = "w" + (x % 500).toString();
    counts.set(word, (counts.has(word) ? counts.get(word) : 0) + 1);
  }
  const all = counts.keys();
  const by = counts;
  for (let i = 1; i < all.length; i++) {
    // A closure cannot see counts, so this sorts by itself.
    const word = all[i], n = by.get(word);
    let j = i - 1;
    while (j >= 0 && (by.get(all[j]) < n || (by.get(all[j]) == n && all[j] > word))) { all[j + 1] = all[j]; j--; }
    all[j + 1] = word;
  }
  for (let i = 0; i < 3; i++) console.log(all[i] + " " + counts.get(all[i]).toString());
  let hash = 0;
  for (let i = 0; i < all.length; i++) hash = (hash * 31 + counts.get(all[i]) * all[i].length) % 1000003;
  console.log(all.length.toString() + " words, hash " + hash.toString());
  console.log((number("12") + number("30")).toString());
  if (number("12x") < 0) console.log("no number: 12x");
  console.log("Grüße ✓");
}

// What a game sees when a script fails.
export function fail(): void { throw new Error("no number: 12x"); }

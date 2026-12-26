// The program that each language writes in its own way: a map from texts to numbers, sorting, a text with letters beyond ASCII, an error that is thrown and caught, printing.
function number(text) {
  if (!/^[0-9]+$/.test(text)) throw new Error("no number: " + text);
  return parseInt(text, 10);
}
const counts = new Map();
let x = 1;
for (let i = 0; i < 20000; i++) {
  x = (x * 16807) % 2147483647;
  const word = "w" + (x % 500);
  counts.set(word, (counts.get(word) || 0) + 1);
}
const all = [...counts.entries()].sort((a, b) => b[1] - a[1] || (a[0] < b[0] ? -1 : 1));
for (const [word, count] of all.slice(0, 3)) console.log(word + " " + count);
let hash = 0;
for (const [word, count] of all) hash = (hash * 31 + count * word.length) % 1000003;
console.log(all.length + " words, hash " + hash);
try {
  console.log(number("12") + number("30"));
  console.log(number("12x"));
} catch (e) {
  console.log(e.message);
}
console.log("Grüße ✓");

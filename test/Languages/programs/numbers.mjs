// 20,000 numbers of all kinds as JavaScript writes them, for `languages numbers`.
let x = 1;
const next = () => (x = (x * 16807) % 2147483647), bits = new DataView(new ArrayBuffer(8)), lines = [];
for (let i = 0; i < 20000; i++) {
  let v;
  switch (next() % 5) {
    case 0: bits.setInt32(0, next() * 2); bits.setInt32(4, next() * 2); v = bits.getFloat64(0); break;
    case 1: v = (next() % 100000) / 8; break; // many halves
    case 2: v = (next() % 1000000) / 1000; break;
    case 3: v = -(next() % 1000) / next(); break;
    default: v = next() * next();
  }
  if (!isFinite(v)) continue;
  const digits = next() % 20;
  bits.setFloat64(0, v);
  lines.push([bits.getBigInt64(0), digits, String(v), v.toFixed(digits), v.toExponential(digits), v.toExponential(), v.toPrecision(digits + 1)].join(" "));
}
console.log(lines.join("\n"));

// 20,000 numbers of all kinds and the largest and smallest ones as JavaScript writes them, and texts at the edges as it reads them, for `languages numbers`.
let x = 1;
const next = () => (x = (x * 16807) % 2147483647), bits = new DataView(new ArrayBuffer(8)), lines = [];
const edges = [Number.MAX_VALUE, -Number.MAX_VALUE, 1.797693134862315e308, 2 ** 1023, Number.MIN_VALUE, -Number.MIN_VALUE, 2.2250738585072014e-308, 0, 1];
for (let i = 0; i < 20000 + edges.length; i++) {
  let v;
  if (i >= 20000) v = edges[i - 20000]; else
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
for (const text of ["1e400", "-1e400", "1.8e308", "1E+309", "1e-400", "-1e-400", "-0", "+7", "-0.5e1", "1e99999999999", "1e-99999999999", "1" + "0".repeat(400), "-1" + "0".repeat(400) + ".5", ".5", "5.", "1e", "1e+", "1.5.2", "--1", "e5", ".", "1e5e5", "9e999x"]) {
  const v = Number(text);
  bits.setFloat64(0, v);
  lines.push(`read ${text} ${isNaN(v) ? "none" : bits.getBigInt64(0)}`);
}
console.log(lines.join("\n"));

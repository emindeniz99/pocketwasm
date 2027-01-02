// The one list of cases: each has to give the same bytes in .NET, in the Worker and on the page. A case is what the Worker takes, README.md of samples/server/worker, and a name.
import fs from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { plan } from '../../scripts/compare.mjs'
import { build, bundle } from '../../scripts/disk.mjs'
import { stripper } from '../../typescript/typescript.mjs'

const here = path.dirname(fileURLToPath(import.meta.url)), root = path.join(here, '../../..'), text = (...p) => fs.readFileSync(path.join(...p), 'utf8')
// 2026-12-31T12:11:03.250Z. The page and the Worker take the time of the visitor; here all have this one.
export const clock = 1798719063250
const seed = 20261231

const js = (name, script, more) => ({ name: 'js ' + name, language: 'js', script, clock, seed, ...more }), lua = (name, script, more) => ({ name: 'lua ' + name, language: 'lua', script, clock, seed, ...more })

/** As the page has them, and as it sends them: TypeScript without its types. */
const plain = stripper(fs.readFileSync(path.join(root, 'tools/typescript/typescript.wasm')))
const examples = fs.readdirSync(path.join(root, 'tools/page/examples')).sort().map(f => ({ f, kind: path.extname(f).slice(1), all: text(root, 'tools/page/examples', f) })).map(({ f, kind, all }) => ({ name: 'page ' + f, language: kind === 'lua' ? 'lua' : 'js', script: kind === 'ts' ? plain(all, f) : all, clock, seed }))

const scripts = [
  // Numbers.
  js('sums', '[0.1 + 0.2, 2 ** 53, 2 ** 53 + 1, 2 ** 53 + 2, 1 / 3, 1e21, 1e-7, 5e-324, 1.7976931348623157e308, -0, 0.1 * 3, 9.95.toFixed(1), 1.005.toFixed(2), (25).toString(36), 0.000001234, 123456789012345680000]'),
  js('as text', 'const all = [0.1 + 0.2, 2 ** 53, 1e21, 1e-7, 5e-324, -0, NaN, Infinity, 1 / 3]; for (const x of all) console.log(String(x), JSON.stringify(x), x.toPrecision(17), x.toExponential(), x.toFixed(3)); all.map(String).join()'),
  js('one that is none', 'console.log(0 / 0, Math.sqrt(-1), Number("x")); 0 / 0'),
  js('one without an end', '-1 / 0'),
  js('less than nothing', '-0'),
  js('the bits of none', 'const f = new Float64Array([0 / 0, NaN, -NaN, Infinity - Infinity, Math.sqrt(-1), Math.log(-1), 0 * Infinity, Infinity % 2]); const g = new Float32Array(f); [...new Uint8Array(f.buffer), "", ...new Uint8Array(g.buffer)].join(" ")'),
  js('sinus and others', 'let s = []; for (const f of ["sin", "cos", "tan", "asin", "atan", "exp", "expm1", "log1p", "sinh", "tanh", "cbrt", "log10", "log2"]) for (const x of [0.1, 0.7, 1e-9]) s.push(f + " " + Math[f](x)); s.push(Math.sin(1e22), Math.exp(700), Math.pow(1.1, 1000), Math.hypot(3e-200, 4e-200), Math.atan2(-0, -1)); s.join("\\n")'),
  js('whole numbers', '[2147483647 + 1 | 0, -1 >>> 0, 1 << 31, 5 % -3, -5 % 3, Math.round(-0.5), Math.round(2.5), 0xffffffff * 0xffffffff, Math.imul(0xffffffff, 5), 2 ** 31 * 2 ** 31]'),
  js('large whole numbers', '(2n ** 200n).toString() + " " + BigInt.asIntN(64, 2n ** 63n) + " " + (-7n / 2n)'),
  js('luck', 'const a = []; for (let i = 0; i < 5; i++) a.push(Math.random()); a'),
  js('luck with another clock', 'Math.random()', { clock: 0.5 }),
  js('luck at the end of time', 'Math.random()', { clock: 9.1e12 }),
  js('text to number', '["1e1000", " 12 ", "0x1f", "1_000", "", ".5", "9007199254740993", "0.1e-6"].map(Number).join() + parseFloat("3.14abc") + parseInt("08")'),
  lua('sums', 'print(0.1 + 0.2, 2^53, 2^53 + 1, 1/3, 1e21, 1e-7, 5e-324, -0.0, 0/0, -(0/0), 1/0, 7 // 2, -7 // 2, -7 % 3, 7 / 2) return 0.1 + 0.2'),
  lua('whole numbers', 'print(math.maxinteger, math.maxinteger + 1 == math.mininteger, 1 << 63, 3 | 4.0, math.tointeger(2^53), 9007199254740993, 1e15, 1e16, math.type(2^53)) return 2^53 // 1 | 0'),
  lua('as text', 'print(string.format("%.17g %5.2f %g %x %q %a", 0.1, 2.675, 1e20, 255, 1/3, 0.1), string.format("%d", 3.0), tostring(3.0), tostring(-0.0)) return tostring(0/0)'),
  lua('sinus and others', 'for _, x in ipairs { 0.1, 0.7, 1e22 } do print(math.sin(x), math.cos(x), math.exp(x / 1e20), math.log(x), math.log(x, 2), x ^ 0.3) end return math.pi'),
  lua('luck', 'local t = {} for i = 1, 5 do t[i] = math.random(1000000) end return t'),
  lua('luck with another seed', 'return math.random()', { seed: -1 }),
  lua('the order of a table', 'local t = {} for i = 1, 40 do t["k" .. i * 7919] = i end local s = {} for k in pairs(t) do s[#s + 1] = k end return table.concat(s, " ")'),
  // Dates.
  js('now', '[new Date().toISOString(), Date.now(), String(new Date()), new Date().toLocaleString(), new Date().getTimezoneOffset(), new Date().getHours()].join(" | ")'),
  js('now, between two milliseconds', '[Date.now(), new Date().getTime(), performance.now()]', { clock: clock + 0.75 }),
  js('dates', '[new Date(2024, 1, 29).toISOString(), new Date(2024, 1, 30).getDate(), Date.parse("2026-03-29T01:30:00+01:00"), Date.parse("Mar 29, 2026"), new Date(8.64e15).toISOString(), String(new Date(8.64e15 + 1)), new Date(-1).toISOString(), new Date("2026-02-30").getTime(), new Date(0).toString(), Date.UTC(99, 0)].join("\\n")'),
  js('a date as the result', 'new Date(0)'),
  js('what the clock does meanwhile', 'const from = Date.now(); for (let i = 0; i < 1e4; i++); Date.now() - from'),
  // Text.
  js('emoji', 'const s = "👩‍👩‍👧 çğış İ 日本 𝄞"; console.log(s); [s.length, [...s].length, s.toUpperCase(), s.toLowerCase(), "ß".toUpperCase(), s.split("").reverse().join("").length, s.normalize("NFD").length, encodeURIComponent("👑ğ"), "a👑b".indexOf("b")]'),
  js('half of an emoji', 'console.log("a\\ud83d", "\\ude00b"); "\\ud83d"'),
  js('signs that nobody sees', 'console.log("a\\u0000b\\u0007\\u001b[31m\\r\\nc\\u2028d\\ufeff"); "\\t\\"\\\\\\u007f\\u0080"'),
  js('several lines', 'console.log("one\\ntwo\\n"); console.log(""); console.log("\\n"); "a\\nresult: 7\\nb"'),
  js('what a line can be', 'console.log(1, "two", [3, [4]], { five: 5 }, null, undefined, true, 6n, Symbol("s"), () => 1); console.error("e"); console.warn("w")'),
  js('sorting', 'const a = []; for (let i = 0; i < 300; i++) a.push({ k: i * 7919 % 13, i }); a.sort((x, y) => x.k - y.k); a.map(x => x.i).join() + ["b", "a", "ä", "Z", "👑", "\\uffff"].sort().join("") + ["b", "a", "ä", "Z"].sort((x, y) => x.localeCompare(y)).join("")'),
  js('patterns', '["2026-12-31".replace(/(\\d+)-(\\d+)-(\\d+)/, "$3.$2.$1"), "aaa".match(/a+?/g).length, /\\p{L}+/u.exec("çığ 1")[0], "x".padStart(5, "ab"), "ıI".replace(/i/gi, "*")]'),
  js('a pattern that takes long', '/^(a+)+$/.test("a".repeat(40) + "b")'),
  lua('emoji', 'local s = "👑 çğış" print(s, #s, utf8.len(s), s:upper(), s:reverse():len()) for p, c in utf8.codes("a👑") do print(p, c) end return s:sub(1, 2)'),
  lua('signs that nobody sees', 'print("a\\0b\\r\\n") return "\\255\\254"'),
  // Values that come back.
  js('nothing', 'undefined'), js('null', 'null'), js('a list', '[1, [2, "a"], null, undefined, true, { a: 1, "b c": [] }]'), js('a function', '() => 1'), js('bytes', 'new Uint8Array([1, 2, 255])'), js('a map', 'new Map([[1, 2]])'),
  js('a value in itself', 'const a = []; a.push(a); a'), js('deep in each other', 'let a = 1; for (let i = 0; i < 200; i++) a = [a]; a'), js('the game itself', 'game'),
  lua('several values', 'return 1, 2'), lua('a table', 'return { 1, 2, x = { y = "z" } }'), lua('a list', 'return { 1, 2.5, "a", true }'), lua('nothing', 'local a = 1'),
  // The game.
  js('the game says no', 'try { game.buy("horse", 500) } catch (e) { console.log(e.name, e.message, e instanceof Error) } game.buy("potion", 30); [game.gold, game.bag(), Object.keys(game).length, typeof game.sell]'),
  js('wrong values for the game', 'for (const a of [["x"], ["x", "y"], [1, 1], ["x", 1.5], ["x", 2 ** 40], ["x", null], ["x", -1]]) try { game.buy(...a); console.log("bought", ...a) } catch (e) { console.log(e.message) }'),
  js('a refusal that nobody catches', 'game.buy("horse", 500)'),
  js('the game cannot be changed', '"use strict"; try { game.gold = 5000 } catch (e) { console.log(e.message) } game.gold'),
  lua('wrong values for the game', 'for _, a in ipairs { { "x" }, { "x", "y" }, { "x", 1.5 }, { "x", 1 << 40 }, { "x", -1 } } do print(pcall(game.buy, table.unpack(a))) end return game.bag()'),
  // Limits.
  js('an endless loop', 'console.log("begins"); for (;;);', { steps: 5e6 }), lua('an endless loop', 'print("begins") while true do end', { steps: 5e6 }),
  js('an endless loop that prints', 'for (let i = 0; ; i++) console.log("line " + i)', { steps: 5e6 }), lua('an endless loop that catches', 'while true do pcall(error, "x") end', { steps: 5e6 }),
  js('a step too few', 'let n = 0; for (let i = 0; i < 1e5; i++) n += i; n', { steps: 1e6 }), js('and enough', 'let n = 0; for (let i = 0; i < 1e5; i++) n += i; n', { steps: 5e6 }),
  js('without an end in itself', 'const f = n => f(n + 1) + 1; f(0)'), js('200 deep', 'const f = n => n ? 1 + f(n - 1) : 0; f(200)'), lua('without an end in itself', 'local function f(n) return 1 + f(n + 1) end return f(0)', { steps: 5e6 }),
  lua('calls in calls of C', 'local function f(n) if n == 0 then return 0 end local good, value = pcall(f, n - 1) return good and value + 1 or value end return f(150), f(1000)'),
  js('too much memory', 'const a = []; for (;;) a.push(new Uint8Array(1e6))', { megabytes: 8 }), js('too much memory, small pieces', 'const a = []; for (;;) a.push({ n: a.length })', { megabytes: 4 }),
  js('memory that comes back', 'let n = 0; for (let i = 0; i < 60; i++) { try { const a = []; for (;;) a.push(new Uint8Array(3e6)) } catch { n++ } } n', { megabytes: 16 }),
  lua('too much memory', 'local s = "x" while true do s = s .. s end', { megabytes: 8 }), lua('too much memory, small pieces', 'local t = {} while true do t[#t + 1] = { #t } end', { megabytes: 4 }),
  js('all that a Worker gives', 'const a = []; let n = 0; try { for (;;) { a.push(new Uint8Array(1 << 20).fill(n)); n++ } } catch (e) { console.log(e.message) } n', { megabytes: 32 }),
  js('a long result', '"0123456789".repeat(7000)'), js('a long result, cut in an emoji', '"x" + "👑".repeat(33000)'), js('a long error', 'throw new Error("no ".repeat(3000))'), js('a long line', 'console.log("short"); console.log("x".repeat(70000)); console.log("short again")'),
  // Mistakes, each with its line.
  js('a mistake with its line', 'const a = 1\n\nconst shop = {}\nfunction price(x) {\n  return shop[x].price\n}\nprice("horse")'), js('a wrong word', 'const a = 1\nconst b = ;\n'), js('an error of its own', 'class Mine extends Error { name = "Mine" }\nthrow new Mine("ğ 👑\\nsecond line")'), js('a throw that is no error', 'throw { code: 7 }'), js('a throw of nothing', 'throw undefined'),
  js('a promise that fails', 'Promise.reject(new Error("later"))'), js('a promise', 'let r = 0; Promise.resolve(5).then(x => { r = x; console.log("then", x) }); console.log("first"); r'), js('await', 'const x = await Promise.resolve(5); x'), js('no eval of the browser', 'typeof fetch + typeof document + typeof process + typeof require + typeof std'),
  lua('a mistake with its line', 'local shop = {}\nlocal function price(x)\n  return shop[x].price\nend\nreturn price("horse")'), lua('a wrong word', 'local a = 1\nlocal b = = 2'), lua('an error that is a table', 'error({ code = 7 })'), lua('an error without a place', 'error("no", 0)'), lua('no files', 'return tostring(io) .. tostring(os) .. tostring(require) .. tostring(load)'),
  // A text that is none of ours in front of the script.
  js('a mark of Windows in front', '\ufeff// ğ\n1 + 1'), js('an empty script', ''), lua('an empty script', ''), js('Windows ends of lines', 'let a = 1\r\nlet b = 2\r\nnull.x'),
  // A function and its input. tools/run counts only the last call, so the page is not asked.
  js('a function', 'console.log("top"); function reward(level, name, list, more) { return { gold: level * 1.5, name: name + "👑", first: list[0], more } }', { function: 'reward', arguments: [7, 'Çağla', [null, true], { a: [1.5, 'x'] }], page: false }),
  js('a function that is not there', '1', { function: 'nothing', page: false }), js('a function that fails', 'function f(x) {\n  return x.y.z\n}', { function: 'f', arguments: [{}], page: false }),
  js('a top and a function share their steps', 'for (let i = 0; i < 2e5; i++);\nfunction f() { for (;;); }', { function: 'f', steps: 5e6, page: false }),
  lua('a function', 'function reward(level, kills) return math.floor(kills * (10 + level // 5) * 1.5), math.type(level), level end', { function: 'reward', arguments: [12, 30], page: false }),
]

/** An event and what plan() makes of its tests. */
function event(name, file, tests, more) {
  const got = bundle(file, path.join(root, 'samples/scripts/game.d.ts')), { wasm } = build(got), p = plan(tests, got.functions)
  if (p.wrong.length) throw new Error(p.wrong.join('\n'))
  return { name: 'event ' + name, event: Buffer.from(wasm).toString('base64'), tests: { clock: p.clock, later: p.later, tests: p.tests, seed: 7 }, ...more }
}
const sample = (one) => event(one, path.join(root, 'samples/scripts', one + '.ts'), JSON.parse(text(root, 'samples/scripts', one + '.test.json')))
const loop = (name, tests, more) => event(name, path.join(here, 'loop.ts'), { game: { coins: 7 }, tests: tests.map(([name, ...steps]) => ({ name, steps: steps.map(s => typeof s === 'number' ? { wait: s } : { call: 'visit', with: [s] }) })) }, more)
export const events = () => [
  sample('gift'), sample('offer'),
  loop('with luck and the time', [['once', 'plain', 60, 'plain'], ['again', 'plain']]),
  loop('without an end, then another test', [['never ends', 'forever', 'plain'], ['works', 'plain']], { steps: 1e6 }),
  loop('that fills its memory', [['fills', 'fills']], { megabytes: 4 }),
  loop('that waits', [['waits', 'waits', 60, 60]]),
  { ...loop('that is no module', []), event: Buffer.from('no module').toString('base64') },
]
export const cases = () => [...examples, ...scripts, ...events()]

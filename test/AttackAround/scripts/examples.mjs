// examples.mjs KNOWN CORE FOLDER: takes the examples out of the pages as they stand and compiles them, each in a method that has only what the text around it names. Then those that can run do.
import { execFileSync, spawnSync } from 'node:child_process'
import fs from 'node:fs'
import path from 'node:path'
import { tests } from './known.mjs'

const t = tests(process.argv[2], 'examples'), core = path.resolve(process.argv[3]), out = path.resolve(process.argv[4]), project = path.join(out, 'examples')
fs.mkdirSync(project, { recursive: true })
const blocks = (page, kind) => [...fs.readFileSync(path.join(core, page), 'utf8').matchAll(new RegExp('```' + kind + '\n([^]*?)```', 'g'))].map(m => m[1])
// n: the place of the block, or how it begins.
const use = 'using System; using System.IO; using System.Collections; using System.Collections.Generic; using System.Threading.Tasks; using PocketWasm; using PocketWasm.Scripts;'
const method = (before, code, head = 'static void Do()') => `static class C { ${before}\n${head} {\n#line 1\n${code}\n} }`
// The words that stand for something of the game.
const dialogs = 'class Shop { public void Show(Offer o) { } } class Dialog { public void Show(string s, Action<int> f) { } } class Offer { } static Shop shop = new Shop(); static Dialog dialog = new Dialog(); static int coins = 1; static byte[] file = null; static class JsonUtility { public static T FromJson<T>(string s) { return default; } } static class Time { public static float deltaTime = 0; }'
const cases = [
  ['docs/use.md', 'Execution call = ', b => `static class C { static Instance instance = null; static long script = 0; static void Show(object o) { }\n#line 1\n${b.replace('Execution call', 'static Execution call').replace('instance.Begin("eval", script)', 'null').replace('void Update', 'static void Update')}\n}`],
  ['docs/use.md', 'imports.Add("game", "load"', b => method('static Imports imports = null; static void StartDownload(string s, Action<int> done) { }', b)],
  ['docs/use.md', 'var loader = new Loader(', b => method('static class Application { public static string persistentDataPath = ""; } static string Hash(byte[] b) { return ""; } static string hashFromMyConfiguration = ""; static Imports imports = null; static Store store = null; static Task<byte[]> Download(string s) { return null; }', b, 'static async Task Do()')],
  ['plugins/wasi/README.md', 0, b => method('static string folder = ""; static byte[] scoresFile = null, wasiFile = null, filesFile = null; static void Show(byte[] b) { }', b)],
  ['tools/scripts/README.md', 0, b => method(dialogs, b)],
]
fs.writeFileSync(path.join(project, 'examples.csproj'), `<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Library</OutputType><TargetFramework>net10.0</TargetFramework><LangVersion>9.0</LangVersion><EnableDefaultCompileItems>false</EnableDefaultCompileItems><NoWarn>$(NoWarn);0219;0649;0169;1998;0414;0168</NoWarn></PropertyGroup><ItemGroup><Compile Include="${core}/src/PocketWasm/*.cs;${core}/tools/scripts/csharp/*.cs;$(Example)" /></ItemGroup></Project>`)
for (const [page, n, wrap] of cases) {
  const file = path.join(project, 'example.cs'), block = blocks(page, 'csharp').find((b, i) => i === n || b.startsWith(n))
  if (!block) { t.check(`example ${n} of ${page} is there`, false, 'no such block'); continue }
  fs.writeFileSync(file, `${use}\n${wrap(block)}\n`)
  const r = spawnSync('dotnet', ['build', project, '-c', 'Release', '-v', 'q', '-nologo', '-clp:NoSummary', `-p:Example=${file}`], { encoding: 'utf8' })
  t.check(`example ${n} of ${page} compiles`, r.status === 0, [...new Set(r.stdout.split('\n').filter(l => /error/.test(l)))].slice(0, 2).map(l => l.replace(/ \[.*/, '')).join(' '))
}
// The scripts of the pages, beside the game.d.ts of the samples.
const scripts = path.join(out, 'scripts'); fs.mkdirSync(scripts, { recursive: true }); fs.copyFileSync(path.join(core, 'samples/scripts/game.d.ts'), path.join(scripts, 'game.d.ts'))
blocks('tools/scripts/docs/programmer.md', 'ts').forEach((b, i) => {
  const file = path.join(scripts, `programmer${i}.ts`); fs.writeFileSync(file, b)
  let end = ''; try { execFileSync(process.execPath, [path.join(core, 'tools/scripts/build.mjs'), file, '-o', file.replace('.ts', '.wasm')], { stdio: 'pipe', encoding: 'utf8' }) } catch (e) { end = e.stdout + e.stderr }
  t.check(`script ${i + 1} of programmer.md is made`, end === '', end)
})
process.exit(t.done())

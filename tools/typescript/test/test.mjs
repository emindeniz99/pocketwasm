// test.mjs MODULE: what typescript.mjs makes of the scripts beside this file.
import fs from 'node:fs'
import { isTypeScript, stripper } from '../typescript.mjs'

const strip = stripper(fs.readFileSync(process.argv[2])), read = (name) => fs.readFileSync(new URL(name, import.meta.url), 'utf8')
process.stdout.write(strip(read('good.ts'), 'good.ts'))
for (const line of read('wrong.txt').trimEnd().split('\n')) {
  try { console.log(`${line}\nRIGHT ${strip(line.replaceAll('\\n', '\n'), 'a.ts')}`) }
  catch (error) { console.log(`${line}\n${error.message}`) }
}
const same = (what, got, wanted) => { if (got !== wanted) { console.log(`WRONG ${what}: ${JSON.stringify(got)}`); process.exitCode = 1 } }
same('the mark and the line ends of Windows', strip('\ufefflet a: number = 1\r\nlet b: string\r\n'), 'let a         = 1\r\nlet b        \r\n')
same('nothing', strip(''), '')
same('names', ['a.ts', 'a.TS.txt', 'a.d.ts', 'game.d.ts.txt', 'a.js'].map(isTypeScript).join(), 'true,true,false,false,false')
// What goes away leaves blanks, as many as JavaScript counts letters: each place behind it stays, also beside letters that are more than one byte.
for (const name of ['shop', 'ö', '日本', '😀', 'sh\u2028op']) {
  const text = `import { type A } from './${name}'; /* ${name} */ export {}; let x: number = 1; export {}\nimport {\n  type B } from '${name}'; export {}; const last = 2`, script = strip(text, 'a.ts'), lines = script.split(/[\n\u2028]/)
  same(`the length beside ${name}`, lines.map(l => l.length).join(), text.split(/[\n\u2028]/).map(l => l.length).join())
  for (const part of ['let x', '= 1;', 'const last = 2']) same(`${part} beside ${name}`, script.indexOf(part), text.indexOf(part))
  same(`nothing else beside ${name}`, script.replaceAll(name, '').replace(/[\s;]/g, ''), '/**/letx=1constlast=2')
}

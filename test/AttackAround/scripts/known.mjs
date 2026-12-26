// Counts for the parts in JavaScript, as Tests.cs does: a test whose fault stands in known.txt has to fail.
import fs from 'node:fs'
export function tests(file, part) {
  const known = new Set(fs.readFileSync(file, 'utf8').split('\n').filter(l => l.startsWith(part + ' ') && l.includes(' | ')).map(l => l.slice(part.length + 1, l.indexOf(' | '))))
  let count = 0, wrong = 0, expected = 0
  return {
    note: (text) => console.log('  ' + text),
    check(name, good, what = '') {
      count++
      const was = known.delete(name)
      if (good && !was) return
      what = String(what).slice(0, 300)
      if (good) { wrong++; console.log(`REPAIRED ${name}: take it out of known.txt`) } else if (was) { expected++; console.log(`known ${name}: ${what}`) } else { wrong++; console.log(`WRONG ${name}: ${what}`) }
    },
    done() {
      for (const name of known) { wrong++; console.log(`NOT TRIED ${name}: known.txt names it, and no test has this name`) }
      console.log(`${count} tests, ${wrong} wrong, ${expected} known faults`)
      return wrong || !count ? 1 : 0
    },
  }
}

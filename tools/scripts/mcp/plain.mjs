// What an author wrote, for a person at a terminal: what looks like something else, or like nothing, stands there as its number.
const number = (c) => `\\u{${c.codePointAt(0).toString(16)}}`
// No letter, digit, sign or plain blank; or one without a form of its own; or one that is written from right to left, which moves the text beside it.
const odd = /[^\p{L}\p{N}\p{P}\p{S} \n\t]|[\p{Default_Ignorable_Code_Point}\u2800]|[\p{Script=Arabic}\p{Script=Hebrew}\p{Script=Syriac}\p{Script=Thaana}\p{Script=Nko}\p{Script=Samaritan}\p{Script=Mandaic}\p{Script=Adlam}]/gu
// Letters of other alphabets that look like ours, in one word with ours.
const alike = /[\p{Script=Cyrillic}\p{Script=Greek}\p{Script=Armenian}\p{Script=Cherokee}\p{Script=Lisu}\uff00-\uffef]/gu
export const plain = (s) => String(s).replace(odd, number).replace(/[\p{L}\p{N}_$]+/gu, w => /\p{Script=Latin}/u.test(w) ? w.replace(alike, number) : w)

const count = (n) => n.toLocaleString('en')
/** With the number of each line, so that no line looks like one of ours, and with long emptiness as a number. */
export function listed(text) {
  const lines = plain(text).split('\n'), width = String(lines.length).length, r = []
  for (let i = 0; i < lines.length; i++) {
    let end = i
    while (end < lines.length && !lines[end].trim()) end++
    if (end - i > 3) { r.push(`[${count(end - i)} empty lines]`); i = end - 1; continue }
    r.push(`${String(i + 1).padStart(width)} | ${lines[i].replace(/[ \t]{40,}/g, b => `[${count(b.length)} blanks]`)}`)
  }
  return r.join('\n')
}

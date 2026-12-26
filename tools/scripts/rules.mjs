// What JZ 1.0.3 does otherwise than JavaScript, as messages for the author, each with its line. From the list in JZ's README and from trying each one; test/rules has an example for every rule.
// error: JZ refuses it, or the script stops there. warning: it runs, and gives something else.
import ts from 'typescript'
import { message } from './glue.mjs'

// Methods, by the type that they belong to.
const methods = {
  String: {
    toUpperCase: 'changes only the letters a to z here: "ä" stays "ä". Write such texts in capitals yourself',
    toLowerCase: 'changes only the letters A to Z here: "Ä" stays "Ä"',
    toLocaleUpperCase: ['error', 'does not exist here; texts for each language belong into the game'],
    toLocaleLowerCase: ['error', 'does not exist here; texts for each language belong into the game'],
    localeCompare: 'compares character codes here: "B" comes before "a", and "ä" after "z"',
    normalize: 'gives the text back as it is',
  },
  Number: { toLocaleString: ['error', 'does not exist here: let the game write numbers for the player'] },
  Date: {
    ...Object.fromEntries(['getFullYear', 'getMonth', 'getDate', 'getDay', 'getHours', 'getMinutes', 'toString', 'toDateString', 'toTimeString'].map(n => [n, 'means UTC here, not the time zone of the player. Say so with the UTC form, such as getUTCHours, or ask the game'])),
    ...Object.fromEntries(['getTimezoneOffset', 'toLocaleString', 'toLocaleDateString', 'toLocaleTimeString', 'setDate', 'setMonth', 'setFullYear', 'setHours', 'setMinutes', 'setSeconds', 'setMilliseconds', 'setUTCDate', 'setUTCMonth', 'setUTCFullYear', 'setUTCHours', 'setUTCMinutes', 'setUTCSeconds', 'setUTCMilliseconds', 'setTime'].map(n => [n, ['error', 'does not exist here. Make a new Date from milliseconds: new Date(day.getTime() + 86400000)']])),
  },
}
// Members of the objects of the language.
const members = {
  Object: {
    freeze: 'does nothing here: the object can still change', isFrozen: 'gives false here', seal: 'does nothing here', preventExtensions: 'does nothing here',
    setPrototypeOf: ['error', 'does not exist here: use a class'],
    defineProperty: 'ignores writable, enumerable and configurable here, and refuses get and set', defineProperties: 'ignores writable, enumerable and configurable here, and refuses get and set',
  },
  Math: {
    random: 'gives other numbers for each player and each test: when it matters who gets what, take the number from the game',
    ...Object.fromEntries(['sin', 'cos', 'tan', 'asin', 'acos', 'atan', 'atan2', 'exp', 'expm1', 'log', 'log2', 'log10', 'log1p', 'pow', 'sinh', 'cosh', 'tanh', 'hypot'].map(n => [n, 'can differ in the last digits: round before you compare or show the result'])),
  },
}
const missing = {
  Proxy: 'Proxy does not exist here', Reflect: 'Reflect does not exist here: use Object.keys and the like', Intl: 'Intl does not exist here: let the game write numbers and dates for the player', Temporal: 'Temporal does not exist here: use Date',
  Atomics: 'Atomics does not exist here: a script runs on one thread', SharedArrayBuffer: 'SharedArrayBuffer does not exist here: a script runs on one thread',
  eval: 'eval does not exist here: a script is compiled before it is sent', Function: 'new Function does not exist here: a script is compiled before it is sent',
}
const weak = 'keeps its objects alive here: delete what you do not need'

export function rules(file, checker) {
  const out = []
  const say = (level, node, text) => { out.push(message(level, node, text, file)) }
  const built = (node) => { const s = ts.isIdentifier(node) && checker.getSymbolAtLocation(node); return s && s.declarations?.every(d => /[\\/]lib\.[^\\/]*\.d\.ts$/.test(d.getSourceFile().fileName)) ? node.text : null }
  const typeName = (node) => { const t = checker.getApparentType(checker.getNonNullableType(checker.getTypeAtLocation(node))); return t.isUnion() ? checker.getApparentType(t.types[0]).symbol?.name : t.symbol?.name }
  const ascii = (node) => ts.isStringLiteralLike(node) && /^[\x00-\x7f]*$/.test(node.text)

  const visit = (node) => {
    if (ts.isTypeNode(node) && !ts.isExpressionWithTypeArguments(node)) return
    if (ts.isIdentifier(node) && !ts.isPropertyAccessExpression(node.parent) && Object.hasOwn(missing, node.text) && built(node)) say('error', node, missing[node.text])
    if (ts.isPropertyAccessExpression(node)) {
      const name = node.name.text, from = built(node.expression)
      if (name === 'raw' && (from === 'String' || typeName(node.expression) === 'TemplateStringsArray')) say('error', node.name, 'raw does not exist here: a template has only its finished texts')
      if (Object.hasOwn(missing, from ?? '')) say('error', node, missing[from])
      const rule = from && Object.hasOwn(members, from) ? members[from][name] : null
      if (rule) say(...(Array.isArray(rule) ? [rule[0], node, `${from}.${name} ${rule[1]}`] : ['warning', node, `${from}.${name} ${rule}`]))
      else if (!from) {
        const type = typeName(node.expression), own = Object.hasOwn(methods, type ?? '') && Object.hasOwn(methods[type], name) ? methods[type][name] : null
        if (own && !(type === 'String' && ascii(node.expression))) say(...(Array.isArray(own) ? [own[0], node.name, `${name} ${own[1]}`] : ['warning', node.name, `${name} ${own}`]))
        if ((name === 'stack' || name === 'cause') && /Error$/.test(type ?? '')) say('warning', node.name, `an error has only name and message here: ${name} is undefined`)
      }
    }
    if (ts.isNewExpression(node)) {
      const name = built(node.expression), a = node.arguments ?? []
      if (['WeakMap', 'WeakSet', 'WeakRef'].includes(name)) say('warning', node, `${name} ${weak}`)
      if (name === 'Date' && a.length > 1) say('warning', node, 'new Date(year, month, ...) means UTC here, not the time zone of the player: write new Date(Date.UTC(year, month, ...))')
    }
    // The text for a moment, in new Date(text) and Date.parse(text).
    const moment = ts.isNewExpression(node) && built(node.expression) === 'Date' && node.arguments?.length === 1 || ts.isCallExpression(node) && ts.isPropertyAccessExpression(node.expression) && node.expression.name.text === 'parse' && built(node.expression.expression) === 'Date' ? node.arguments[0] : null
    if (moment && !(ts.isStringLiteralLike(moment) && moment.text.length === 10) && checker.getTypeAtLocation(moment).flags & ts.TypeFlags.StringLike)
      say('warning', moment, 'only the day of such a text is read here, and the time in it is lost: take the numbers out of it and give them to Date.UTC(year, month - 1, day, hour, minute)')
    if ((ts.isNewExpression(node) || ts.isCallExpression(node)) && built(node.expression) === 'RegExp' && !(node.arguments?.[0] && ts.isStringLiteralLike(node.arguments[0]))) say('error', node, 'a regular expression has to be known when the script is compiled: write it as /.../ or RegExp("...")')
    if (ts.isRegularExpressionLiteral(node)) {
      const [, body, flags] = node.text.match(/^\/([^]*)\/(\w*)$/)
      if (/[dv]/.test(flags)) say('error', node, `the flag ${flags.match(/[dv]/)[0]} of a regular expression does not exist here`)
      if (/\\p\{/i.test(body)) say('error', node, '\\p{...} does not exist here: name the characters, such as [a-zäöüß]')
      if (/i/.test(flags) && /[^\x00-\x7f]/.test(body)) say('warning', node, 'the flag i knows only the letters a to z here')
    }
    if (ts.isBinaryExpression(node)) {
      const op = node.operatorToken.kind
      if ((op === ts.SyntaxKind.AsteriskAsteriskToken || op === ts.SyntaxKind.AsteriskAsteriskEqualsToken) && checker.getTypeAtLocation(node.left).flags & ts.TypeFlags.BigIntLike) say('error', node, 'a bigint has no ** here: multiply in a loop')
      if (op === ts.SyntaxKind.InstanceOfKeyword && !built(node.right)) {
        const base = checker.getTypeAtLocation(node.left), right = checker.getTypeAtLocation(node.right).getConstructSignatures()[0]?.getReturnType()
        if (right?.getProperty('message') && right.getProperty('name')) say('error', node, 'instanceof does not work for your own class of errors here: give it a field, such as kind, and look at that')
      }
    }
    if (ts.isBigIntLiteral(node) && BigInt(node.text.slice(0, -1)) >= 2n ** 63n) say('warning', node, 'a bigint has 64 bits here: this one is too large')
    if (ts.isOmittedExpression(node) && ts.isArrayLiteralExpression(node.parent)) say('warning', node.parent, 'a gap in a list is an element with the value undefined here')
    if (ts.isElementAccessExpression(node) && ts.isPrefixUnaryExpression(node.argumentExpression) && node.argumentExpression.operator === ts.SyntaxKind.MinusToken && checker.isArrayType(checker.getTypeAtLocation(node.expression)))
      say('warning', node, 'a list has no place with a number below 0: such a value is lost here. at(-1) gives the last one')
    if (ts.isCallExpression(node)) for (const a of node.arguments) if (['parseInt', 'parseFloat', 'isNaN', 'isFinite'].includes(built(a))) say('error', a, `${a.text} cannot be handed over here: write x => ${a.text}(x)`)
    if (ts.isAwaitExpression(node) && !ts.findAncestor(node, ts.isFunctionLike)) say('error', node, 'await has to stand in an async function')
    ts.forEachChild(node, visit)
  }
  visit(file)
  return out
}

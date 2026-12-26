// Notes in a script which line runs, so that a report from a phone says it: glue_at(line) before each statement. No source map can do it: that of JZ needs a module that is not optimized, and an error that a script threw has left its place when the game hears of it.
// It asks for nothing of Node, so it runs in a browser too.
import ts from 'typescript'

// The number of a note is that of the file, many times, and the line.
export const most = 100000

/** What to insert into the text of a file: [from, to, text], in the order of the places. number: that of the file, from 0. checker: of TypeScript. */
export function notes(file, number, checker) {
  const all = [], put = (at, text, to = at) => { all.push([at, to, text]) }, say = (node) => `glue_at(${number * most + file.getLineAndCharacterOfPosition(node.getStart(file)).line + 1})`
  const plain = (s) => !ts.isFunctionDeclaration(s) && !ts.isClassDeclaration(s) && !ts.isInterfaceDeclaration(s) && !ts.isTypeAliasDeclaration(s) && !ts.isImportDeclaration(s) && !ts.isExportDeclaration(s) && !ts.isExportAssignment(s) && !ts.isEmptyStatement(s) && !ts.isBlock(s) && !s.modifiers?.some(m => m.kind === ts.SyntaxKind.DeclareKeyword)
  // The script takes the error itself: .catch(f), or .then(f, g).
  const hears = (e) => ts.isCallExpression(e) && ts.isPropertyAccessExpression(e.expression) && (e.expression.name.text === 'catch' || e.expression.name.text === 'then' && e.arguments.length > 1)
  const lineOf = (node) => file.getLineAndCharacterOfPosition(node.getStart(file)).line
  // A single statement behind if, else, for or while gets braces, when it stands in a line of its own.
  const alone = (s) => s && plain(s) && !ts.isIfStatement(s) && lineOf(s) !== lineOf(s.parent)
  const braces = new Set(), back = new Set()
  const walk = (node) => {
    if (ts.isTypeNode(node)) return
    const isAwait = ts.isAwaitExpression(node), isShort = ts.isArrowFunction(node.parent ?? node) && node.parent.body === node && !ts.isBlock(node), start = node.getStart(file)
    if (braces.has(node)) put(start, `{${say(node)};`)
    else if (node.parent && (ts.isSourceFile(node.parent) || ts.isBlock(node.parent) || ts.isCaseOrDefaultClause(node.parent)) && node.parent.statements.includes(node) && plain(node)) put(start, say(node) + ';')
    // One without a body in braces often runs later, such as behind then. One with async has no caller that goes on in its line.
    const isQuick = isShort && !node.parent.modifiers?.some(m => m.kind === ts.SyntaxKind.AsyncKeyword)
    if (isShort) put(start, isQuick ? `{ const glue_was = glue_now(); ${say(node)}; const glue_gives = ` : `(${say(node)}, `)
    if (isAwait) put(start, 'glue_back(')
    // A promise that nobody waits for: what goes wrong in it would be lost.
    const isLoose = ts.isExpressionStatement(node) && !ts.isAwaitExpression(node.expression) && !hears(node.expression) && checker.getTypeAtLocation(node.expression).symbol?.name === 'Promise'
    if (isLoose) put(start, 'glue_loose(')
    if (ts.isIfStatement(node)) for (const s of [node.thenStatement, node.elseStatement]) if (alone(s)) braces.add(s)
    if (ts.isIterationStatement(node, false) && alone(node.statement)) braces.add(node.statement)
    // A function that gives a value: whoever called it goes on in its own line then.
    const gives = ts.isReturnStatement(node) && node.expression && back.has(ts.findAncestor(node, ts.isFunctionLike))
    if (gives) put(start, '{ const glue_gives = ', node.expression.getStart(file))
    // Its own line, and not that of a class whose constructor ran last.
    if (ts.isThrowStatement(node)) put(start, '{ const glue_thrown = ', node.expression.getStart(file))
    if (ts.isFunctionLike(node) && node.body && ts.isBlock(node.body) && !node.asteriskToken && !node.modifiers?.some(m => m.kind === ts.SyntaxKind.AsyncKeyword)) { back.add(node); put(node.body.getStart(file) + 1, ' const glue_was = glue_now();') }
    ts.forEachChild(node, walk)
    if (isLoose) put(node.expression.end, ')')
    if (ts.isThrowStatement(node)) put(node.expression.end, `; ${say(node)}; throw glue_thrown }`)
    if (gives) put(node.expression.end, '; glue_at(glue_was); return glue_gives }')
    // What ran meanwhile has notes of its own.
    if (isAwait) put(node.end, `, ${number * most + file.getLineAndCharacterOfPosition(start).line + 1})`)
    if (isShort) put(node.end, isQuick ? '; glue_at(glue_was); return glue_gives }' : ')')
    if (ts.isConstructorDeclaration(node) && node.body) put(node.body.end - 1, ';glue_at(glue_was);')
    if (braces.has(node)) put(node.end, '}')
  }
  walk(file)
  return all.map((e, i) => [...e, i]).sort((a, b) => a[0] - b[0] || a[3] - b[3])
}

/** The place in the author's text for one in the text with the notes. list: what notes() gave, and what else was put in; lines and columns from 1. */
export function original(text, list, line, column) {
  let at = 0
  for (let i = 1; i < line; i++) at = text.indexOf('\n', at) + 1
  // All that was put in before it on this line. Nothing that is put in has a line break.
  for (const [from, to, by] of list) if (from >= at && from < at + column - 1) column -= Math.max(0, Math.min(by.length - (to - from), column - 1 - (from - at)))
  return { line, column }
}

/** What a script says of its place, "42" or "1:42" for the second file, as { file, line }. files: the names in their order. */
export const place = (text, files) => { const m = /^(?:(\d+):)?(\d+)$/.exec(text ?? ''); return m && +m[2] ? { file: files[+(m[1] ?? 0)], line: +m[2] } : null }

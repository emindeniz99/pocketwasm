// types.mjs FOLDER CASE...: what the compiler of TypeScript says of the .d.ts files of each case, as JSON: { CASE: [lines without the types of a browser, lines with them] }. All in one process, because it takes a second to begin and to read its own library. Environment: TSC.
import { readdirSync } from "node:fs";
import { createRequire } from "node:module";
import { dirname } from "node:path";
const ts = createRequire(import.meta.url)(dirname(process.env.TSC) + "/typescript.js");
const [folder, ...cases] = process.argv.slice(2), libraries = new Map(), said = {};
for (const one of cases) {
  const files = readdirSync(`${folder}/${one}`).filter(f => f.endsWith(".d.ts")).map(f => `${folder}/${one}/${f}`);
  said[one] = ["lib.es2022.d.ts", "lib.es2022.d.ts lib.dom.d.ts"].map(lib => {
    const options = { strict: true, noEmit: true, target: ts.ScriptTarget.ES2022, lib: lib.split(" "), types: [], skipDefaultLibCheck: true }, host = ts.createCompilerHost(options), read = host.getSourceFile;
    host.getSourceFile = (name, ...more) => {
      if (!name.includes("/typescript/")) return read(name, ...more);
      if (!libraries.has(name)) libraries.set(name, read(name, ...more));
      return libraries.get(name);
    };
    const program = ts.createProgram(files, options, host);
    return ts.sortAndDeduplicateDiagnostics(ts.getPreEmitDiagnostics(program)).filter(d => d.category === ts.DiagnosticCategory.Error)
      .map(d => (d.file ? `${d.file.fileName.replace(/^.*\//, "")}(${Object.values(d.file.getLineAndCharacterOfPosition(d.start)).map(n => n + 1)}): ` : "") + `error TS${d.code}: ` + ts.flattenDiagnosticMessageText(d.messageText, "\n").split("\n")[0]);
  });
}
console.log(JSON.stringify(said));

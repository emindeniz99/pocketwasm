#!/usr/bin/env node
// node publish.mjs [-known] [-key KEY.pem] NAME VERSION COMPONENT.wasm OUT.wasm: makes the ordinary module that a game downloads of a component, with the plugins for WASI that it needs in it, and signs it.
// It says which C# the game needs for it. -known: for a game that knows the functions when it is built and does without ConvertedComponent.cs. Without a key only the name and the version are in the file. Needs Node 18 or newer, and nothing else.
import { execFileSync } from "node:child_process";
import crypto from "node:crypto";
import { mkdtempSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { join } from "node:path";
import { fileURLToPath } from "node:url";
import { gzipSync } from "node:zlib";
import { about, sign } from "../../tools/sign.mjs";
import { place } from "./made/made.mjs";

const all = process.argv.slice(2), isKnown = all[0] === "-known" && !!all.shift(), key = all[0] === "-key" ? all.splice(0, 2)[1] : null, [name, version, component, out] = all;
if (all.length !== 4) { console.error("node publish.mjs [-known] [-key KEY.pem] NAME VERSION COMPONENT.wasm OUT.wasm"); process.exit(2); }
const here = fileURLToPath(new URL(".", import.meta.url)), work = mkdtempSync(join(tmpdir(), "publish-"));
const run = (command, ...rest) => execFileSync(command, rest, { stdio: ["ignore", "inherit", "inherit"] });
try {
	const made = {}, plugin = p => made[p] ??= place(p, work);
	// What is still asked of WASI says which plugin is missing. Each stays out when nobody needs it, for even a part of one asks the game for something.
	let plugins = [], module, imports;
	const convert = (...how) => {
		run(process.execPath, here + "join/join.mjs", ...how, plugin("join"), component, ...plugins.map(plugin), work + "/out.wasm");
		// V8 checks it too.
		module = new WebAssembly.Module(readFileSync(work + "/out.wasm"));
		imports = WebAssembly.Module.imports(module);
		// For ConvertedComponent.cs the functions of the game stand among the exports: "<interface#name", and ">" for the end of a resource.
		for (const { name: n } of WebAssembly.Module.exports(module)) if (/^[<>]/.test(n)) { const at = n.lastIndexOf("#"); imports.push({ module: n.slice(1, at), name: n.slice(at + 1) }); }
	};
	for (;;) {
		convert();
		const asks = x => imports.some(i => x.test(i.module)), known = "(cli|clocks|filesystem|io|random)", more = new Set(plugins);
		if (asks(new RegExp(`^wasi:${known}/.*@0\\.[23]\\.`))) more.add("wasi2");
		if (asks(new RegExp(`^wasi:(${known}|http)/.*@0\\.3\\.`))) more.add("wasi3");
		if (asks(/^wasi:http\/(?!incoming).*@0\.2\./)) more.add("wasi2http");
		if (asks(/^wasi:http\/.*@0\.3\./)) more.add("wasi2http").add("http3");
		if (asks(/^wasi:sockets\/.*@0\.3\./)) more.add("sockets3");
		if (more.has("wasi2http")) more.delete("wasi2");
		if (more.size === plugins.length && plugins.every(p => more.has(p))) break;
		plugins = ["wasi2", "wasi2http", "wasi3", "http3", "sockets3"].filter(p => more.has(p));
	}
	if (isKnown) convert("--known");
	const file = readFileSync(work + "/out.wasm"), result = key ? sign(crypto.createPrivateKey(readFileSync(key)), name, version, file) : about(name, version, file);
	writeFileSync(out, result);

	const has = x => imports.some(i => i.module === x);
	const ofInterface = {};
	for (const i of imports) if (!["app", "http", "sockets", "component", "stacks-1"].includes(i.module)) (ofInterface[i.module] ??= []).push(i.name);
	const keys = Object.fromEntries(["store", "atomics", "batch"].flatMap(x => ["", "2"].map(n => [`wasi:keyvalue/${x}@0.2.0-draft${n}`, "WasiKeyValue.cs"])));
	// They give their functions to ConvertedComponent.cs, so a game without it has to give these itself.
	const small = isKnown ? {} : { "wasi:config/store@0.2.0-rc.1": "WasiConfig.cs", "wasi:logging/logging@0.1.0-draft": "WasiLogging.cs", ...keys };
	const nobody = Object.keys(ofInterface).filter(x => x.startsWith("wasi:") && !small[x]), game = Object.keys(ofInterface).filter(x => !x.startsWith("wasi:"));
	const kb = n => `${Math.round(n / 1000).toLocaleString("en")} KB`;
	console.log(`${out}: ${kb(result.length)}, ${kb(gzipSync(result, { level: 9 }).length)} with gzip, ${key ? "signed as" : "not signed,"} ${name} ${version}`);
	console.log(`plugins in it: ${plugins.join(", ") || "none"}`);
	const needs = [...new Set(Object.keys(ofInterface).map(x => small[x])), !isKnown && "ConvertedComponent.cs"].filter(Boolean);
	console.log(`C# beside the core: ${needs.join(", ") || "none"}`);
	if (has("http")) console.log("it can ask servers: any over https, or only those that the game lists, in Servers of the Unity component or HttpRules.Hosts");
	if (has("sockets")) console.log("it can connect to servers: the app needs the tick Sockets, and the same list says to which");
	for (const x of game) console.log(`the game gives ${x || "of its own"}: ${[...new Set(ofInterface[x])].join(", ")}`);
	if (nobody.length) console.log(`nobody gives ${nobody.join(", ")}: set MissingFunctionsTrap, or give them`);
} catch (error) {
	if (error.status === undefined) console.error(error.message);
	process.exitCode = 1;
} finally {
	rmSync(work, { recursive: true, force: true });
}

#!/usr/bin/env node
// node made.mjs [-check]: makes the converter and the plugins for WASI, which lie here so that publish.mjs needs Node alone, on every system. Needs clang, lld and wasm-tools itself.
// -check: ends with 1 when the files here are not those of the sources. With the clang of made.txt it builds them again and compares each byte.
import { execFileSync } from "node:child_process";
import crypto from "node:crypto";
import { mkdtempSync, readdirSync, readFileSync, realpathSync, rmSync, writeFileSync } from "node:fs";
import { tmpdir } from "node:os";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const here = dirname(fileURLToPath(import.meta.url)), above = dirname(here), names = ["join", "wasi2", "wasi2http", "wasi3", "http3", "sockets3"];
const told = () => Object.fromEntries(readFileSync(join(here, "made.txt"), "utf8").trim().split(/\r?\n/).map(line => [line.slice(0, line.indexOf(" ")), line.slice(line.indexOf(" ") + 1)]));
// Git may have written the lines as Windows ends them.
function sum() {
	const all = crypto.createHash("sha256");
	for (const folder of ["", "join/"]) for (const one of readdirSync(join(above, folder)).sort())
		if (/\.(c|h|wit|sh)$/.test(one)) all.update(folder + one + "\n").update(readFileSync(join(above, folder, one), "utf8").replaceAll("\r\n", "\n"));
	return all.digest("hex");
}
function build(name, out) {
	execFileSync(join(above, name === "join" ? "join/build.sh" : "build.sh"), name === "join" ? [out] : [name, out], { stdio: ["ignore", "inherit", "inherit"] });
	return out;
}

/** The place of one of them. Somebody who changes the sources gets one that is built now, into the folder work. */
export const place = (name, work) => told().sources === sum() ? join(here, name + ".wasm") : build(name, join(work, name + ".wasm"));

if (process.argv[1] && realpathSync(process.argv[1]) === fileURLToPath(import.meta.url)) {
	const clang = () => execFileSync("clang", ["--version"], { encoding: "utf8" }).split("\n")[0];
	if (process.argv[2] !== "-check") {
		for (const one of names) build(one, join(here, one + ".wasm"));
		writeFileSync(join(here, "made.txt"), `sources ${sum()}\nclang ${clang()}\n`);
	} else if (told().sources !== sum()) {
		console.log("WRONG: the sources have changed since the files in plugins/components/made were made: node plugins/components/made/made.mjs");
		process.exitCode = 1;
	} else if (told().clang !== clang()) console.log("made of these sources, by another clang");
	else {
		const work = mkdtempSync(join(tmpdir(), "made-")), other = names.filter(one => !readFileSync(build(one, join(work, one + ".wasm"))).equals(readFileSync(join(here, one + ".wasm"))));
		rmSync(work, { recursive: true, force: true });
		console.log(other.length ? `WRONG: built again these are other files: ${other.join(", ")}` : `${names.length} files, the same when they are built again`);
		process.exitCode = other.length ? 1 : 0;
	}
}

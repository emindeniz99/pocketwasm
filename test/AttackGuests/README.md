# Attacks on the bindings for guests

Tests that try to break [one class for every guest](../../docs/guests.md): the generator, `GuestHost`, `ScriptHost` and the bridges of QuickJS, Lua and Python. `./run.sh` runs all of them in two and a half minutes. [known.txt](known.txt) has the faults that stand, each with file, line, cause and what it means for a game. A test whose fault is repaired says `REPAIRED`, and its line goes out. [The report](../../docs/research/2026-12-26-attacks-on-the-guests.md) has the worst first.

| | |
|---|---|
| `names/cases.txt` | 103 checks of 87 pieces of a game's C#: words of other languages, records, overloads, nullable things, hidden members, two types with one name |
| `names/Names.cs` | gives each to the generator, compiles what it writes, and asks wasm-tools and wit-bindgen about the `.wit` file |
| `names/files.py` | asks TypeScript, LuaLS, clang and rustc about the files of each case |
| `run/Plug.cs`, `run/plug.wat` | a plugin that keeps to the rules, and one with 100,000 random places and lengths |
| `run/Script.cs` | the same attacks on scripts in JavaScript, Lua and Python |
| `il2cpp.sh`, `mono.sh` | `run/` as Unity's players and its editor run it. Nothing of the first may be published |

`ONLY=js ./run.sh` runs one part: `names`, `files`, `plug`, `js`, `lua`, `python` or `checked`. `run.sh` prints the folder with the modules at its end, and the other two scripts take it.

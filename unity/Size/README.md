# What the package adds to a Unity game

`ticks.sh` builds a game with and without each part and writes the difference into this table and into [`WasmSizes.cs`](../Editor/WasmSizes.cs), which the page *Project Settings > WebAssembly* shows. KB of 1,000 bytes: machine
code and metadata of a game for ARM64 with Android's `-Os`, each zipped, by the il2cpp of Unity 6000.0. Unity's own C++ is not in the numbers.

| Part | Minimal | High |
|---|---:|---:|

Full and Small are what the package adds, the component included. A line of a part is what a game saves without it, and for signed modules what it pays for them. The game uses saved states here; one that does not, and has the
stripping level High, does not have them anyway. The line for modules from a server holds the C# only: a game that did not use the network before also gets that part of Unity's C++.

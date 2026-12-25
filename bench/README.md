# What the core adds to a game, and how fast it is

`size.sh` builds programs for Linux with Unity's own compiler, linker, il2cpp and libil2cpp (6000.0.85f1), without the editor and without a licence, and compares each with the same program that has an empty class
in the place of the core. `where.py` lists the functions that make the difference.

You need the SDK of .NET 10, clang, lld, ninja, llvm and Python 3. The first run reads 5.3 GB and keeps 0.3 GB in `~/.cache/csharp-wasm-core-bench`, or in the folder that `BENCH` names.

**Everything there holds Unity's code. Never commit, publish or upload it, nor a program that was built there.**

The scripts come from [csharp-js-engine](../../csharp-js-engine/bench).

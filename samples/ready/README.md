# Ready programs from npm

Files that others published, unchanged, with the C# that they need. [docs/ready-programs.md](../../docs/ready-programs.md) says what each is good for and how to look at another one.

| File | What it is |
|---|---|
| `Zstd.cs`, `Markdown.cs`, `Shaper.cs`, `Physics.cs`, `Layout.cs`, `Ways.cs` | A class for each of six programs. Copy what you need |
| `Emscripten.cs`, `Embind.cs` | What modules of Emscripten ask their JavaScript for |
| `Others.cs` | One call each for a regular expression, Box2D and a WebP picture |
| `names.py` | Prints which short name is which function, from a package's JavaScript |
| `get.py` | Downloads the files, with a SHA-256 for each |
| `expected.mjs` | Makes `Expected.cs`: what the packages give in Node |

`./run.sh` runs the 29 checks, `IL2CPP=1 ./run.sh` as an IL2CPP program.

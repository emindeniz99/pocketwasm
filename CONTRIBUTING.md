# Contributing

Thank you for looking. One person maintains this with AI agents, so please open an issue before a change of more than a few lines: it may be in work already.

## A bug

The smallest module that shows it, what you expected, and what V8 or wasmtime says. Tell whether it ran on .NET, on Mono or as IL2CPP code. For a module that gets out of its limits see [SECURITY.md](SECURITY.md).

## A change

You need Linux, or macOS with bash 4 or newer, and:

- git, curl, and clang 18 with lld and llvm (`apt-get install clang lld llvm`)
- [mise](https://mise.jdx.dev/installing-mise.html), and once `mise install` in this folder. It brings what [mise.toml](mise.toml) names, in the versions of `mise.lock`: .NET, Node, pnpm, Python, Rust with its targets, wasm-tools and ninja. Then `mise exec -- test/check.sh`, or [let your shell do it](https://mise.jdx.dev/getting-started.html#activate-mise)

Without mise, install the same tools by hand.

On a Mac: `brew install bash coreutils`, and `$(brew --prefix)/opt/coreutils/libexec/gnubin` first on the `PATH`. Apple's clang has no WebAssembly, so take clang and lld of [wasi-sdk](https://github.com/WebAssembly/wasi-sdk/releases) 24 or of `brew install llvm lld`, and put them before Apple's.

```sh
test/check.sh                  # everything on .NET, 20 minutes with 4 cores; the first time also 1.5 GB of downloads
test/check.sh core spec        # parts of it: test/check.sh -help
LONG=1 test/check.sh           # before a release: random tests with all their seeds
tools/format.sh                # gives the C# its form; the check looks whether it did
```

The part `languages` takes up to 10 GB below `~/.cache/pocketwasm-tests`; the others take 2. The folders of single runs go after a day. What cannot be built on your machine is NOT TRIED, and the line says what is missing. More, when you touched it:

| | |
|---|---|
| `test/il2cpp.sh` | the tests as programs of Unity's il2cpp for Linux: faults that .NET hides. [What it downloads](bench/README.md) |
| `test/mono.sh` | the same on Mono, as in Unity's editor |
| `unity/check.sh`, `unity/il2cpp.sh`, `unity/Trial/check.sh` | the Unity package, the same as code of Unity's il2cpp with each stripping level, and the app that tries everything on a phone |
| `test/Attack`, `test/AttackAround` | the attacks |
| `test/coverage.sh` | is each branch of the core that a game gets at first taken by a test? Two minutes, a part of `test/check.sh` |
| `test/Faults/branches.py` | does a test notice when such a branch goes the wrong way? [What it found](proof/coverage.md) |
| `proof` | proofs about Tiny with Z3, for all inputs: [what is proven and what is not](proof/numbers.md). After a change of the compiler, the main loop, the numbers, the memory or the validator |
| `test/Sanitizers/run.sh`, `test/Fuzz/run.sh TARGET`, `test/Faults/memory.py` | clang's sanitizers over the machine code of Unity, an hour of fuzzing for one target, faults on a device without memory: [proof/tools.md](proof/tools.md) |
| `test/Faults/plant.py`, `hosts.py`, `components.py`, `browser.py`, `java.py` | do the tests notice faults? The first takes an hour, the second needs go. Nothing beside them, for a slow test looks like one that noticed something |
| `test/Faults/table.py` | which tests notice which fault, all of them: before you join or drop a test. Hours. [What it said](docs/research/2026-12-28-fewer-tests.md) |
| `tools/scripts/test/run.sh` | events in TypeScript and the panel; after `pnpm install --frozen-lockfile` in `tools/scripts`, and in its `panel` with [Playwright](https://playwright.dev) |
| `tools/page/test.mjs` | [the page to try it](tools/page/README.md#test), in a browser |
| `site/test.mjs` | [the website](site/README.md#test), in a browser. `site/check.sh` needs none, and `test/check.sh pages` runs it |
| `tools/sizes.py` | measures what each part adds to a game and writes all tables that show it, ten minutes. `tools/sizes.py check` fails when they are of another core |
| `bench/size.sh`, `bench/speed.sh` | two states of the core side by side: what they add, and how fast they are |

1. Read [AGENTS.md](AGENTS.md). Its rules for code and tests hold for people too, above all: safe C# 9 only, and nothing that makes a game larger without a reason.
2. Write a test that fails without your change. The official tests decide what is right, then V8.
3. A change that users notice gets a line in [CHANGELOG.md](CHANGELOG.md) and in the page about it.
4. Speed and size: numbers of `bench` before and after, from one machine.

Code that you took from somewhere keeps its notice and gets a line in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). Never commit files of Unity or a program that was built with them. With a pull request you agree that your work is under the [MIT licence](LICENSE).

## Commits

`<type>(<area>): <what it does>`, as in [Conventional Commits](https://www.conventionalcommits.org), at most 72 characters, such as `fix(validator): refuse a second start function`. Areas: `core`, `components`, `plugins`, `unity`, `scripts`, `to-csharp`, `tests`, `bench`, `docs`, `ci`. The body says why. Name an AI that wrote the commit in a `Co-Authored-By:` line.

Pull requests are merged with a merge commit, never squashed or rebased: the single commits are the record of how a thing was found.

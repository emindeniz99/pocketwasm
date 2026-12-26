# Security

**The engine is made to keep a module in,** and it is new. Nobody from outside has attacked it. AI agents that did not write it did: they found dozens of faults, and those in the core that a module can use are repaired. [What they found](docs/research/2026-12-26-repairs-after-the-attack.md), and [an independent reading](docs/research/2026-12-26-review.md).

**Not repaired: components of strangers through the converter** of `plugins/components`, above all async ones. Such a file can hold the game for ever or take gigabytes. [All that is open](docs/security-check.md#what-is-open).

**You have to decide whether it may go into a product?** [What is shown, what is not, and a plan for a day](docs/security-check.md).

**No expert in cryptography has read the Ed25519 code** in `src/WasmCore/Signature.cs`. It is off without the define `WASM_SIGNATURES`. Until somebody has, send your modules over HTTPS and compare a SHA-256 that comes with your configuration.

## What counts

A module, a component or a saved file that does one of these has found a hole, whatever it looks like:

- it reads, writes or calls something that the game did not give it, or a file outside of its folder
- it ends the process, or an exception that is no `WasmTrap` and not your own comes out
- it runs on after its fuel, or holds much more memory than `Limits` allows and [what comes on top](docs/security-check.md#what-limitsbytes-does-not-count)
- it leaves the engine or another module in a state that harms what runs later
- a program asks a server that is not on the list of `HttpRules`

A C# function that you gave to the module and that does something dangerous is no hole of the engine. Neither is a wrong result of a module that you run without the validator.

## How to report

Use **Report a vulnerability** on the Security page of this repository on GitHub, not an issue. Send the module, the C# around it with its `Limits`, the defines, and the runtime: .NET, Mono or IL2CPP. One person maintains this, so an answer can take a week. There is no reward.

Only the newest version gets repairs.

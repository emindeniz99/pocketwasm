# Security

**The engine is made to keep a module in,** and it is new. Nobody from outside has attacked it. AI agents that did not write it did: they found dozens of faults, and all that a module can use are repaired. [What still stands](docs/security-check.md#what-is-open). [What they found](docs/research/2026-12-26-repairs-after-the-attack.md), [an independent reading](docs/research/2026-12-26-review.md), and [a review of 2027-01-01 with what became of its 15 findings](docs/research/2027-01-01-security-review.md).

**You have to decide whether it may go into a product?** [What is shown, what is not, and a plan for a day](docs/security-check.md).

**No expert in cryptography has read the Ed25519 code** in `src/PocketWasm/Signature.cs`. It is off without the define `WASM_SIGNATURES`. Until somebody has, send your modules over HTTPS and compare a SHA-256 that comes with your configuration.

## What counts

A module, a component or a saved file that does one of these has found a hole, whatever it looks like:

- it reads, writes or calls something that the game did not give it, or a file outside of its folder
- it ends the process, or an exception that is no `WasmTrap` and not your own comes out
- it runs on after its fuel, or holds much more memory than `Limits` allows and [what comes on top](docs/security-check.md#what-limitsbytes-does-not-count)
- it leaves the engine or another module in a state that harms what runs later
- a program asks a server that the list of `HttpRules` does not allow. At first the list is `"*"`, any server over https. **You run plugins of strangers? Write a list,** in *Servers* of the Unity component or in `HttpRules.Hosts`
- a program talks to an address that the list of `Sockets.Hosts` does not allow, in a game with the tick *Sockets*. That another name on the same address can be reached is no hole: [what the list does not hold](docs/sockets.md#to-whom)

A C# function that you gave to the module and that does something dangerous is no hole of the engine. Neither is a window file of the sample *Windows* that does more than a script could: [it is as trusted as the code of the app](unity/windows.md#send-a-window-later). Neither is a wrong result of a module that you run without the validator.

## How to report

Use **Report a vulnerability** on the Security page of this repository on GitHub, not an issue. Send the module, the C# around it with its `Limits`, the defines, and the runtime: .NET, Mono or IL2CPP. One person maintains this, so an answer can take a week. There is no reward.

Only the newest version gets repairs.

# Signatures in the standard's format

`tools/sign.mjs` and the class `Signature` have a format of their own. `StandardSignature.cs` and `sign.mjs` here have the one of [tool-conventions/Signatures.md](https://github.com/WebAssembly/tool-conventions/blob/main/Signatures.md), so a tool such as [wasmsign2](https://github.com/wasm-signatures/wasmsign2) can check and sign the same files.

```csharp
var loader = new Loader(folder, StandardSignature.Of(publicKey));
```

`node sign.mjs key.pem quickjs 3 in.wasm out.wasm` signs. It takes out a name, a version and a signature that the file brings, and the game refuses a file with two names, which another tool may have signed. The game needs `WASM_SIGNATURES`, because the check of Ed25519 is that of the core.

| | `Signature`, the core's | the standard's |
|---|---|---|
| Where | the last section, `signature.ed25519`: 64 bytes | the first section, `signature`: version, kind of hash, hashes, one signature or several |
| What is signed | all bytes before it | SHA-256 of all bytes behind it |
| Name and version of the module | section `about`, signed | not in the standard. The same section `about`, signed with the rest |
| Several signers, parts of a file, a signature in a file of its own | no | yes. `StandardSignature` wants one good signature of Ed25519 for the whole file and passes over the others |
| Signatures that a quantum computer cannot make | no | SLH-DSA, 7,856 bytes; not checked here |

**The text and the tool do not agree yet** (2026-12-26): the text calls itself a work in progress, and wasmsign2 0.3.1 writes a length before each set of hashes and each signature that the text does not mention. These files are like those of the tool.

`test/Signatures/run.sh` checks both ways when `WASMSIGN2` names the tool.

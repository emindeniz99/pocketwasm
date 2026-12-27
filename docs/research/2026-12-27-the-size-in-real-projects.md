# What the package adds to a real download

2026-12-27, the package at d1d717e25 in new projects that Unity made itself (`-createProject`), 2022.3.62f3 and 6000.3.27f2. **[sizes.md](../sizes.md) is right:** it says 201 KB for Full and 131 for Tiny, from il2cpp on Linux, and the downloads of real builds say the same to 5 KB.

| KB of 1,000 bytes, more than the same game without the engine | Full | Tiny |
|---|---:|---:|
| sizes.md, Minimal | 201.4 | 130.6 |
| **Android, the download for one phone from the AAB:** 6000.3 | **205.6** | **136.1** |
| 2022.3 | **205.5** | **134.5** |
| **iOS, machine code and metadata, zipped:** 6000.3 | **203.2** | **133.7** |
| 2022.3 | **206.8** | **135.9** |
| The APK itself, 6000.3 and 2022.3 | 208.1, 208.9 | 138.4, 136.6 |

The game is [unity/Size/Program.cs](../../unity/Size/Program.cs), which uses `UnityWebRequest` with and without the engine, and each part that it has. One phone is the Moto: `bundletool build-apks` and `get-size total` with its description. For iOS an archive is exported for all devices; Xcode's own report on sizes rounds to 0.1 MB and says 9.0, 9.2 and 9.1 MB in 6000.3, 7.1, 7.3 and 7.2 in 2022.3, for the game alone, with Full and with Tiny.

## Whole downloads

| Android, one phone, KB | 6000.3 | 2022.3 |
|---|---:|---:|
| An empty new project | 13,696 | 8,043 |
| and one `UnityWebRequest` | 14,371 | 8,573 |
| The game of unity/Size without the engine | 14,377 | 8,577 |
| with Full | 14,582 | 8,783 |
| with Full, and only the component in use | 14,580 | 8,781 |
| with Tiny | 14,513 | 8,712 |

- **The package alone costs 1 to 2 KB as long as no code of the game names it.** Unity leaves such an assembly out, also with Minimal. So nobody pays for having it in the project.
- **Who uses only the component pays for all of Full,** less 2 to 3 KB. With Minimal a tick saves its part whether the game uses it or not, as the page says.
- `UnityWebRequest` costs a game that does not have it 675 KB in 6000.3 and 531 in 2022.3. sizes.md says 620.

## What was set, and what Unity had set

6000.3 has IL2CPP, ARM64, Minimal and "Optimize for speed" in a new project. **2022.3 has Mono, ARMv7 and no stripping for Android,** which no store takes, so IL2CPP and ARM64 were set there; its stripping level is Minimal then by itself. For iOS the deployment target is 15.0, for Xcode 27.2 takes no lower one. Everything else is as Unity makes it.

[Sz.cs](scripts/real-size/Sz.cs) chooses the ticks by the page's own `Apply` and builds. Nothing was sent anywhere.

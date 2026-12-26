# What each part adds to a game

`bench/size.sh` printed this: what the core adds to an IL2CPP program for Linux, less the same program with empty classes, in bytes. Program and metadata are zipped, each alone, as an app store sends them. Each line from the third on is the core with the validator and that part.
ARM64 with `-Os` is a small Android build. Minimal is Unity's default stripping level for IL2CPP, High removes more. A game that already uses files, cryptography or the like of .NET pays less for the parts that need it.
[features.md](features.md) has the parts by feature.
The lines "and atomics" and those with "tools/lower" came later, on 2026-12-26: what each adds to pausing or to memory in pieces in a run of its own, put on top of the line above it.

| arm64, -Os, stripping High | adds, zipped | of it metadata | machine code |
|---|---:|---:|---:|
| the core | 45290 | 7271 | 64864 |
| with the validator | 52278 | 8319 | 74348 |
| and SIMD | 60241 | 9060 | 86756 |
| and relaxed SIMD | 60592 | 9243 | 88012 |
| and exceptions | 56826 | 8824 | 81444 |
| and tail calls | 51570 | 8354 | 75112 |
| and typed references | 58299 | 9026 | 83104 |
| and garbage collection | 72416 | 10852 | 104948 |
| and saving a state | 55669 | 8634 | 80104 |
| and WASI | 59818 | 10338 | 88456 |
| and objects and proposals | 77663 | 11188 | 111668 |
| and services | 78041 | 12806 | 111260 |
| and memory in pieces | 53682 | 8419 | 77404 |
| and modules of tools/lower | 54611 | 8676 | 79292 |
| and modules of tools/lower with values | 55283 | 8854 | 80644 |
| and other memories | 54175 | 8632 | 78360 |
| and pausing | 57852 | 10198 | 79672 |
| and atomics | 61011 | 10644 | 84756 |
| and joining | 60527 | 9392 | 88756 |
| and the loader | 54944 | 8784 | 78668 |
| and functions as C# | 53726 | 8578 | 75940 |
| and the loader with signatures | 62206 | 10423 | 88044 |
| everything | 146907 | 20118 | 209284 |

| arm64, -Os, stripping Minimal | adds, zipped | of it metadata | machine code |
|---|---:|---:|---:|
| the core | 54779 | 8991 | 74436 |
| with the validator | 61333 | 9961 | 83328 |
| and SIMD | 71824 | 10870 | 95788 |
| and relaxed SIMD | 73078 | 11116 | 97108 |
| and exceptions | 67398 | 10493 | 90316 |
| and tail calls | 61612 | 10010 | 84104 |
| and typed references | 68863 | 10861 | 92580 |
| and garbage collection | 85669 | 13324 | 115384 |
| and saving a state | 61266 | 9961 | 83344 |
| and WASI | 69090 | 10725 | 93120 |
| and objects and proposals | 90393 | 13667 | 123580 |
| and services | 88261 | 14073 | 118468 |
| and memory in pieces | 63527 | 10114 | 86536 |
| and modules of tools/lower | 65158 | 10425 | 88372 |
| and modules of tools/lower with values | 68226 | 10699 | 90548 |
| and other memories | 64338 | 10173 | 87320 |
| and pausing | 67890 | 10933 | 88872 |
| and atomics | 70609 | 11498 | 94112 |
| and joining | 67796 | 10664 | 91228 |
| and the loader | 66767 | 10642 | 87608 |
| and functions as C# | 70795 | 12170 | 90584 |
| and the loader with signatures | 75180 | 12601 | 97260 |
| everything | 156489 | 23270 | 211732 |

| x64, -O3, stripping High | adds, zipped | of it metadata | machine code |
|---|---:|---:|---:|
| the core | 51919 | 7271 | 72096 |
| with the validator | 58330 | 8319 | 82416 |
| everything | 170343 | 20118 | 242320 |

| x64, -O3, stripping Minimal | adds, zipped | of it metadata | machine code |
|---|---:|---:|---:|
| the core | 65192 | 8991 | 83808 |
| with the validator | 73357 | 9961 | 93920 |
| everything | 178088 | 23270 | 245520 |

| arm64, -O3, stripping High | adds, zipped | of it metadata | machine code |
|---|---:|---:|---:|
| the core | 51693 | 7271 | 76676 |
| with the validator | 58198 | 8319 | 87848 |
| everything | 163722 | 20118 | 248024 |

| arm64, -O3, stripping Minimal | adds, zipped | of it metadata | machine code |
|---|---:|---:|---:|
| the core | 61959 | 8991 | 88804 |
| with the validator | 70551 | 9961 | 99672 |
| everything | 173251 | 23270 | 251532 |

| x64, -Os, stripping High | adds, zipped | of it metadata | machine code |
|---|---:|---:|---:|
| the core | 48918 | 7271 | 59124 |
| with the validator | 54779 | 8319 | 67509 |
| everything | 149036 | 20118 | 196192 |

| x64, -Os, stripping Minimal | adds, zipped | of it metadata | machine code |
|---|---:|---:|---:|
| the core | 52723 | 8991 | 68111 |
| with the validator | 60258 | 9961 | 76040 |
| everything | 155282 | 23270 | 198669 |

## Components

Measured apart from the tables above, before the calls of a trap were there, for ARM64 with `-Os` and the stripping level High. [What is behind the numbers](research/2026-12-26-components.md).

| With `WASM_COMPONENTS`, and without it | adds, zipped | of it metadata | machine code |
|---|---:|---:|---:|
| the core with the validator and pausing, without | 58589 | 10274 | 81132 |
| the same, with | 152156 | 26668 | 204068 |
| and services and other memories, for WASI, without | 88798 | 14151 | 126260 |
| the same, with | 184021 | 30789 | 249624 |
| the same, with `WASM_NO_ASYNC` | 164748 | 26718 | 224816 |
| that for WASI without the validator, without | 81800 | 13273 | 116720 |
| the same, with `WASM_NO_ASYNC` | 142645 | 23455 | 196556 |
| everything, without | 144963 | 19528 | 207856 |
| everything, with | 240773 | 36896 | 331840 |

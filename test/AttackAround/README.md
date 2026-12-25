# Attacks on what stands around the core

The other half of [test/Attack](../Attack): the loader, saved states, the glue of scripts, the package for Unity, and pausing when the core has it. Written by somebody who did not write the code.

`./run.sh [SEED] [COUNT]` builds and runs all parts. `CORE=FOLDER` attacks another checkout, `PARTS="loader"` runs some of them. `known.txt` names each fault that stands, with file, line, cause and how bad it is for a game. Repair one and its test says so: take the line out then.

| Part | What it does |
|---|---|
| `loader` | Files cut at each byte, with each bit turned, exchanged, locked; a full disk, no rights, names; two threads that keep at once; a chain of three downloads that each end between any two steps; what `strace` sees reach the disk |

You need what `test/check.sh` needs, and strace. Linux only.

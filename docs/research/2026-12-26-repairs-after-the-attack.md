# What an attack on the core found, and how it is repaired

2026-12-26. A second session read the source line by line and wrote a module or a program against each promise that looked weak: `test/Attack`, parts `lines` and `repairs`. 22 of them broke the core. All 22 are repaired, each at its cause, and the same thought led to eleven more places.

## The worst first

| What a module could do | Cause | Now |
|---|---|---|
| Treat an object as one of any other type, and read and write behind its end. The module was valid | The compiler leaves out a `ref.cast` behind `br_on_cast_fail`. It took "as many blocks are open" for "no jump comes here" | It asks for the last place that a jump comes to, which it knows for other reasons |
| Use more memory than `Limits.Bytes`, without end | An exception stood in the list before it was counted. A collection without fuel ended the call in between, and the next one took off what was never added | What could not be counted leaves the list |
| Call a function of another module that nobody gave it | WASI links unknown names with the type that the module gives, and answers 58. The module said that this is a function | A C# function without a signature gives no number for a reference: only 0, or what `Store.Reference` gave |
| Run for ever | `Call.Spend` with a length below 0 gave fuel back. The README shows that use | A trap |
| With a changed state: write into the middle of other objects | Each odd number passed as a reference, also for a structure | Numbers in a state pass the same check as those of C# |

## The rest

- `memory.grow`, `table.grow` and the heap took bytes and then paid fuel. Without fuel the bytes stayed counted, and a few such calls used up the store.
- `return_call_ref` compared lists of types without paying: 1.2 billion for 2.4 MB of file.
- `memory.fill` of more than a gigabyte wrote everything and then ended in a trap.
- Types and segments of an instance, and catch clauses of a function, counted nowhere: 27 MB for each instance of a file of 4.5 MB.
- `Call.Result` wrote into a register that the module does not have.
- The start function 2^32 - 1 counted as none, and an import could have the form of a table with a first value.
- The dictionary of `Imports` used the hash code of Unity's class library, which is the same everywhere.
- Without garbage collection, a collection of exceptions that ran out of fuel lost all exceptions in globals and tables.

## The same thought in other places

The attack had no test for these. All have one now but the one about .NET's memory, which a test cannot make short on each machine.

- Fuel also wrapped around when a module asked for 2^63 - 1 steps several times while C# caught each trap, in a plain call and in one that can stop.
- A C# function without a signature whose result comes later, with `Call.Wait`, had the hole of WASI too.
- A module could say that a C# function gives 1,000 results, and read what other modules had left in the registers.
- `throw_ref` took an odd number, or an object of C#, for the exception at that place of the list.
- When .NET had no memory for a larger table or heap, the bytes stayed counted.
- The compiler asked for no room while it gathered catch clauses.
- `wasm.join`, which came to the core meanwhile, paid ten steps for each byte of a module, and the validator allowed itself 2^28 comparisons for any file. A module of 43 KB took 50 ms to check and paid for 2. Its work now follows the length of the module.
- The types that a refused module brings stayed in the store without being counted, also after the core began to count types.

Three more came with memory in pieces, and were repaired when it was merged:

- A memory whose pages have one byte counted one byte, and a write makes a piece of 64 KB. A file of 58 KB could take 320 MB. Such a memory counts in whole pieces.
- `Call.Bytes` makes a copy when the bytes lie in two pieces. A loop made the core copy 6 MB four million times. The bytes cost fuel now, one step for 16.
- `Save` did not come to an end for more than a gigabyte: the double of 2^30 is below 0, as in `memory.fill`.

## Planted faults that no test noticed

`test/Faults/plant.py` changes the core at one place and looks whether a test fails. Six known ones got through. The tests that notice them now:

| Fault | Test |
|---|---|
| The compiler does not ask for room while code grows | A function that is too long and then has an operation that does not exist: it has to end at the limit |
| The clause of an outer block catches first; a clause catches another kind; a throw just behind a block is caught | `test/Spec/own/clauses.wast` |
| A segment that was used at the start can be read again, for data and for elements | `test/Spec/own/segments.wast`. The one for elements had been planted in the wrong line |

Two more turned up: a table that grows beyond the limit of bytes, and old globals after an exception that came through C#. Both have a test.

## Two faults that JZ's tests found

The core had repaired both before this work: a comparison took the constant of one arm of an `if` for both, and an exception of a module did not cross a C# function. `test/Spec/own/joined.wast` and the part `callbacks` of `test/Safety` test them.

## What games see

- A C# function that was added with `null` for its signature may not give a number as a reference any more. Say `r` or `e` when it should.
- `Call.Spend` with a number below 0 and `Call.Result` for a result that does not exist are traps.
- `Call.Bytes` takes some fuel for the length.
- `Store.BytesUsed` is a little higher: some 500 bytes for an instance and 330 for each new type.

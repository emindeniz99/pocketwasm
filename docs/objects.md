# Where the objects of a module live

Decided on 2026-12-25, before the code of `WASM_GC`. WebAssembly 3.0 lets a module make objects that a collector frees. Registers, tables and globals of this core hold whole numbers, so an object needs a place.

**Decision: the store has a heap of its own, one `int[]`, with a small collector. A reference is a whole number.** The other shape, objects of C# in a second array beside the registers, was the first guess. It lost by numbers.

## The two shapes

| | Objects of C# | Heap of the store |
|---|---|---|
| A reference | an object in a second array, at the same place as the register | the place of the object in the `int[]`, in the register that is there already |
| Who frees | C#'s collector | a collector of the core: it marks what is reachable, new objects go into the gaps |
| What an object takes | the header of .NET, then fields of 8 bytes, or arrays for them | 4 bytes, then each field: 4 or 8 bytes |

## Measured

`bench/shapes.sh`: a small loop over register code as the core has it, once for each shape. IL2CPP, x64, `-O3`, the median of three runs of five rounds each, on a shared machine whose times differ by up to a third.

| For each step | arrays in the object | fields in the object | the same, .NET checks each store | heap |
|---|---:|---:|---:|---:|
| make an object with a number and two references | 168 ns | 106 ns | 112 ns | **10 ns** |
| the same while 300,000 others live | 151 ns | 88 ns | 91 ns | **28 ns** |
| go to the next object and add its number (5 instructions) | 11 ns | 15 ns | 19 ns | **9 ns** |
| the same with a test of the type | 17 ns | 18 ns | 18 ns | **10 ns** |
| read and write an element of an array (6 instructions) | 15 ns | 17 ns | 13 ns | 15 ns |
| bytes for one object | 160 | 113 | 113 | **16** |

| One collection | heap | IL2CPP's collector |
|---|---:|---:|
| 10,000 objects alive | 0.13 to 0.26 ms | 8 to 12 ms |
| 300,000 alive, one behind the other | 4.3 ms | 20 ms |
| 300,000 alive, anywhere | 15 ms | 62 ms |

IL2CPP's collector also goes through the 1 MB of the second array and the runtime's own data, which is most of its 8 ms.

## What else counts

**For the heap**

1. *The limit is exact.* The heap is an array that counts against `Limits.Bytes`. With objects of C#, nobody tells the core which are gone. It would need to go through all of them itself to know, which is the larger half of a collector.
2. *The game does not pay.* Each collection of IL2CPP goes through the objects of the whole game. What a script throws away would make those collections more frequent. An `int[]` holds no references, so C#'s collector does not even look into it.
3. *Little changes elsewhere.* A copy, a `select`, a table and a global stay what they are. The compiler need not know which operand is a reference.
4. *A saved state* can hold the heap as it is. Objects of C# would need code that writes and reads them.

**Against it**

1. *A pause.* The core's collector works in one go; Unity's splits its work over frames. 15 ms for 300,000 objects is a frame. A game can collect when it suits, for example while it loads: `Store.Collect()`.
2. *An object that both sides hold in a ring* is never freed: C# holds one of the module, and that one holds the C# object. Each side alone frees well.

## How C# and a module share objects

- A module gets an object of C# as a number from `Store.Reference(object)`. When the module forgets it, the next collection of the store lets it go, and C# can free it.
- C# keeps an object of a module with `Store.Hold(reference)`. The module's object lives as long as that holder does.

## How it is built

- An object starts at an even place of the `int[]`: the number of its type, then its fields; an array has its length after its type. A field of 8, 16 or 32 bits or a reference takes one place, 64 bits two, a vector four. Arrays are packed.
- A reference is that place, so it is even and above 0. An `i31` is its value times two plus one, so it is odd and needs no object. An object of C# is even and below 0. Null is 0.
- Registers are not marked by type: a number that looks like a reference keeps an object for longer than needed. That does no harm, and it cannot make a wrong reference, because a bit for each two places says where an object starts.
- A collection costs fuel, in proportion to what it goes through.

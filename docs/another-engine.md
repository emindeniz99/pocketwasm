# Another script engine, and the tests

For who works on the bindings. A game needs none of it.

## The bytes between C# and a script engine

QuickJS, Lua and Python take [the class of the game](guests.md) this way. Another engine, such as Ruby, needs no new C#: the engine gets a file in C like [lua.c](../plugins/guests/lua.c) or [python.c](../plugins/guests/python/python.c), which includes [guest.h](../plugins/guests/guest.h).

A value is a byte for its kind, and then its content. Numbers have their lowest byte first.

| Kind | | Content |
|---|---|---|
| 0, 1, 2 | null, false, true | |
| 3 | whole number | 4 bytes |
| 4 | whole number | 8 bytes |
| 5 | number | 8 bytes, a double. For `Run` and `Call` JavaScript gives each number so |
| 6, 7 | text in UTF-8, bytes | length in 4 bytes, then the bytes |
| 8 | list | count in 4 bytes, then the values |
| 9 | object with names | count in 4 bytes, then a text without its kind and a value for each |
| 10 | record of a known type | the type's number in 4 bytes, then a value for each field in order |
| 11 | object of the game | its number and its type's number, 4 bytes each |

An answer begins with one more byte: 0 a value follows, 1 the text of an error, 2 the number of an answer that comes later, 3 the text of an error about a wrong argument.

| The engine exports | |
|---|---|
| `guest_start(at, length, sum)` | the names of all types and members, as text, and a sum of them. guest.h reads it |
| `guest_room(length)` | gives the place where C# may write so many bytes. C# asks for 0 bytes first: 0 for an answer says that the engine is new |
| `guest_run(at, length)`, `guest_call(at, length)` | runs a script, calls a function. Gives the place of the answer, with its length before it |
| `guest_done(number, at, length)` | an answer that came later |
| `guest_collect()` | collects, so that forgotten objects go. Those here also clear the pages that are free then, and the app gets that memory back |
| `guest_forget()` | the engine goes on from a saved state, or from a file in which it [has started already](../tools/started/README.md): the objects that it held are gone. Gives the sum that it started with. **When `guest_room(0)` is not 0 in a new engine,** C# calls this before the start, and it has to give 0 |

| It imports from `guest` | |
|---|---|
| `call(object, member, at, length, room)` | uses a member. The answer stands in the place of the arguments. A length below zero: the engine makes room for so many bytes and fetches the answer with `answer(at)` |
| `drop(object, times)` | the engine lets go of an object that it got so many times. C# keeps it when it has sent it more often: then it is on its way again |
| `leave(number)` | a script gave up this question, and nobody waits for its answer |
| `print`, `failed` | a line, an error that no call of C# can give |
| `time(clock)`, `seed()` | nanoseconds, of clock 0 since 1970, of 1 since some moment. Four random bytes. With these two an engine needs no WASI |

**An engine may ask for a function more,** and an app that does not have it answers with -52. So one file is right for old and new apps. Ask once at the start, with harmless arguments, and give each new function a result: [the rules](doors.md#the-rules).

## Tests

`test/Guests/run.sh` sends each type both ways through Rust, C, Kotlin (when there is Java), JavaScript, Lua and Python, with modules that lie and 50,000 damaged values, and calls a function for each type that a plugin in Rust or Kotlin offers. Python takes minutes to build, so the tests say `LEFT OUT Python` until `WITH_PYTHON=1` allowed that once. `test/Verifier/run.sh` does so with 764 calls of a finished program and compares each answer with V8. `test/Guests/types/run.sh` asks TypeScript and LuaLS. `test/AttackGuests/run.sh` tries to break all of it: names that C# or a guest keeps for itself, endless recursion, handlers that throw. [What it found](research/2026-12-26-attacks-on-the-guests.md) is repaired. `test/Faults/guests.py` plants mistakes in the code and looks whether the tests find them.

# Made from Sql in C#. Change it there. The names of types are for annotations: scripts cannot use them in another way.
import builtins
import typing

class GameError(builtins.Exception):
    """The game says no."""

def create_task[T](run: typing.Coroutine[typing.Any, typing.Any, T], /) -> typing.Awaitable[T]:
    """Lets it run beside this script. await gives its result."""

class SqlValues(typing.Protocol):
    """Values of all kinds that SQLite has, for compiled plugins, which want types: a letter for each in Kinds, and the value in the list for that letter. n: null, w: Wholes, f: Numbers, t: Texts, b: Bytes."""
    kinds: builtins.str
    wholes: builtins.list[builtins.int]
    numbers: builtins.list[builtins.float]
    texts: builtins.list[builtins.str]
    bytes: builtins.list[builtins.bytes]

class SqlValuesDict(typing.TypedDict):
    kinds: builtins.str
    wholes: typing.Sequence[builtins.int]
    numbers: typing.Sequence[builtins.float]
    texts: typing.Sequence[builtins.str]
    bytes: typing.Sequence[builtins.bytes | builtins.bytearray]

class SqlRows(typing.Protocol):
    columns: builtins.list[builtins.str]
    """Empty when there is no row."""
    values: SqlValues
    """Row after row."""

class SqlRowsDict(typing.TypedDict):
    columns: typing.Sequence[builtins.str]
    values: SqlValues | SqlValuesDict

@typing.final
class _Db:
    @builtins.property
    def version(self) -> builtins.int:
        """Such as 3019003 for 3.19.3. A script asks it before it uses what came later, such as window functions, 3025000."""
    def rows(self, sql: builtins.str, /, *values: typing.Any) -> builtins.list[typing.Any]:
        """One statement that begins with SELECT, WITH or VALUES, and a value for each of its question marks. A script gets a list of objects, one for each row, with the names of the columns."""
    def table(self, sql: builtins.str, values: SqlValues | SqlValuesDict, /) -> SqlRows:
        """For compiled plugins: one statement that begins with SELECT, WITH or VALUES, and a value for each of its question marks.
        Raises GameError with the reason when it does not work."""
    def execute(self, sql: builtins.str, /, *values: typing.Any) -> builtins.int:
        """One INSERT, UPDATE, DELETE or REPLACE, whole or not at all, and a value for each of its question marks. Tables, indexes and transactions belong to the game. Gives how many rows it changed."""
    def change(self, sql: builtins.str, values: SqlValues | SqlValuesDict, /) -> builtins.int:
        """For compiled plugins: one INSERT, UPDATE, DELETE or REPLACE, whole or not at all. Gives how many rows it changed.
        Raises GameError with the reason when it does not work."""

db: _Db
"""The game's database for plugins and scripts, as "db". They read all of it, and write nothing until you raise MostChanges. Copy this file and change it; it needs no tick but the one for classes with [Guest]. docs/sql.md"""

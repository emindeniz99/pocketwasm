# Made from Scene in C#. Change it there. The names of types are for annotations: scripts cannot use them in another way.
from collections.abc import Awaitable, Coroutine, Sequence
from typing import Any, Literal, NotRequired, Protocol, TypeAlias, TypedDict, final

class GameError(Exception):
    """The game says no."""

def create_task[T](run: Coroutine[Any, Any, T], /) -> Awaitable[T]:
    """Lets it run beside this script. await gives its result."""

@final
class Foe:
    hp: int
    def hit(self, by: int, /) -> int: ...
    def bite(self, /) -> int:
        """Raises GameError with the reason when it does not work."""

class Blow(Protocol):
    who: Foe
    points: int

class BlowDict(TypedDict):
    who: Foe
    points: int

@final
class _Scene:
    @property
    def nearest(self) -> Foe: ...
    def find(self, /) -> Foe: ...
    def seek(self, /) -> Foe | None: ...
    def all(self, /) -> list[Foe]: ...
    def last(self, /) -> Blow: ...
    async def wait(self, /) -> Foe: ...
    def take(self, foe: Foe, /) -> None: ...

scene: _Scene

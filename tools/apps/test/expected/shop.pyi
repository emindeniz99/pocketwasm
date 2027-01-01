# Made from Shop in C#. Change it there. The names of types are for annotations: scripts cannot use them in another way.
from collections.abc import Awaitable, Coroutine, Sequence
from typing import Any, Literal, NotRequired, Protocol, TypeAlias, TypedDict, final

class GameError(Exception):
    """The game says no."""

def create_task[T](run: Coroutine[Any, Any, T], /) -> Awaitable[T]:
    """Lets it run beside this script. await gives its result."""

@final
class _Shop:
    def buy(self, name: str, /) -> bool: ...

shop: _Shop
"""The shop of the game.
Not every app has it. Ask first: if "shop" in globals():
Since app 2.1."""

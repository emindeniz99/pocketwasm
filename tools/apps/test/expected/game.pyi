# Made from Game in C#. Change it there. The names of types are for annotations: scripts cannot use them in another way.
from collections.abc import Awaitable, Coroutine, Sequence
from typing import Any, Literal, NotRequired, Protocol, TypeAlias, TypedDict, final

class GameError(Exception):
    """The game says no."""

def create_task[T](run: Coroutine[Any, Any, T], /) -> Awaitable[T]:
    """Lets it run beside this script. await gives its result."""

Rarity: TypeAlias = Literal["common", "rare", "legendary"]
"""How rare a thing is.
"legendary": since app 2.1. An older one takes it for an error."""

@final
class Hero:
    hp: int
    def hit(self, by: int, /) -> int: ...
    def fly(self, height: float, /) -> bool:
        """Up, for a while.
        Not every app has it. Ask first: if hasattr(hero, "fly"):
        Since app 2.1."""

class Offer(Protocol):
    name: str
    left: str
    """Not every app has it.
    Since app 2.1."""

class OfferDict(TypedDict):
    name: str
    left: NotRequired[str]

@final
class _Game:
    @property
    def gold(self) -> int: ...
    best: Rarity
    def pay(self, price: int, /) -> None: ...
    def hero(self, /) -> Hero:
        """Not every app has it. Ask first: if hasattr(game, "hero"):
        Since app 2.0."""
    def offers(self, /) -> list[Offer]:
        """Not every app has it. Ask first: if hasattr(game, "offers"):
        Since app 2.0."""
    @property
    def bonus(self) -> str:
        """Not every app has it. Ask first: if hasattr(game, "bonus"):
        Since app 2.1."""
    def gift(self, count: int, why: str = ..., /) -> None:
        """Gives gold.
        Not every app has it. Ask first: if hasattr(game, "gift"):
        Since app 2.1."""
    async def ask(self, text: str, /) -> int | None:
        """Not every app has it. Ask first: if hasattr(game, "ask"):
        Since app 3.0."""
    def old(self, count: int, /) -> None:
        """Only for a while.
        Not every app has it. Ask first: if hasattr(game, "old"):
        Since app 2.0.
        The last app that has it is 2.1."""

game: _Game
"""What scripts can do."""

# Made from Game in C#. Change it there. The names of types are for annotations: scripts cannot use them in another way.
from collections.abc import Awaitable, Coroutine, Sequence
from typing import Any, Literal, NotRequired, Protocol, TypeAlias, TypedDict, final

class GameError(Exception):
    """The game says no."""

def create_task[T](run: Coroutine[Any, Any, T], /) -> Awaitable[T]:
    """Lets it run beside this script. await gives its result."""

Rarity: TypeAlias = Literal["common", "rare", "epic"]

class Offer(Protocol):
    """Something that the shop sells. A struct is copied."""
    name: str
    price: int
    rarity: Rarity

class OfferDict(TypedDict):
    name: str
    price: int
    rarity: Rarity

@final
class Hero:
    """A hero of the player. The object stays in C#, and guests hold a number for it."""
    @property
    def name(self) -> str: ...
    @property
    def hp(self) -> int: ...
    def heal(self, points: int, /) -> int:
        """Drinks a potion."""

@final
class _Game:
    @property
    def gold(self) -> int:
        """What the player owns."""
    def log(self, text: str, /) -> None:
        """A line in the log of the game."""
    def pay(self, price: int, /) -> None:
        """Takes gold for something.
        Raises GameError with the reason when it does not work."""
    def offers(self, /) -> list[Offer]:
        """What the shop has today."""
    def find(self, name: str, /) -> Hero | None:
        """The hero with this name, or nothing."""
    async def ask(self, text: str, buttons: Sequence[str], /) -> int | None:
        """Asks the player. Gives the number of the button from 0 on, or nothing when the window was closed."""

game: _Game
"""The game, as guests see it."""

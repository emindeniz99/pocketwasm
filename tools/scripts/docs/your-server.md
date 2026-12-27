# What your server has to do

**A player owns the phone.** They can change every file on it, turn its clock, and put themselves between your game and your server with a proxy. A signature keeps strangers out of your events. It does not keep a player out of their own phone.

**A gift of 5 gems that nobody else sees needs no server.** If a thing is worth money, or other players see it, your server does the seven things below. If your players have accounts, it does the first four in any case: else somebody with two phones meets each event twice.

## Seven things

1. **It has the bag.** The phone shows what the server says that the player has.
2. **It knows who asks.** Each request of an event passes through `Before` of `UnityGame`. Put the token of the account there, and take HTTPS only:
   `protected override void Before(UnityWebRequest request) { request.SetRequestHeader("Authorization", "Bearer " + token); }`
   Give the account as `Player` too. Then two players on one phone have files of their own. Log in before the first event begins.
3. **It gives each giving once for an account, by its name.** `Give` of your game gets the name, and it is the same on each phone: `weekend/reward/chest`. Keep all names, also old ones. When the same name comes again, the server answers as it did the first time and gives nothing. So the game may ask again after a bad network, and two phones cannot take a reward twice. A gift without a name, from `giveItems`, comes as `weekend/once/` and 32 letters that no phone makes again.
4. **It keeps what the events save, beside the bag.** That is `Load` and `Save` of your game. With the bag alone nobody loses a reward, but the second phone knows nothing of the first: it asks again and gives nothing, and it counts a row of days of its own.
5. **It says what time it is.** It decides by its own clock whether an event is on and which day it is. The time on the phone is for the clocks that the player sees.
6. **It counts and checks.** So many givings a day for each event, no more than the event may give, no price that is not in its list, no more levels won than the time allows. The rules of `EventHost` do the same on the phone, against a mistake in a script. Against a player only those of the server hold.
7. **It draws the prizes that are worth something, and it checks receipts with the store.** `giveDrawn` draws on the phone. Let the script ask with `request` in place of it, and give what the answer says.

**A state of a module is no proof.** `Save()` of an instance gives bytes without a signature. To take none that is older, keep a number beside it on your server that only grows.

## What your game does

`Give` returns before a server can answer, and the network can be away. So the game writes the name and the things into a file of its own first, sends them, and takes them out when the server has answered. What stands there at the next start is sent again.

`Load` answers at once too. Get all texts of the player when they log in, and begin the events after that. `Save` changes them in memory and sends them; the last one wins.

## Keys and clocks

- **One key for each game.** A signed order names its game. The signature of a module alone does not, so with one key for two games a player can put the module of one into the other.
- **For a game on a web page,** let the server send `Access-Control-Expose-Headers: Date, Age` when the events come from another address than the page. Without it the browser keeps the time of the server from the game, and events follow the clock of the player.
- **A clock that was wrong once** must not lock a player out. The templates and the host take a saved day after tomorrow for none; do the same in your scripts and on your server.

[Money and cheating](../../../docs/research/2026-12-27-money-and-cheating.md) has what a player can try, and who stops it. [A month of a studio](../../../docs/research/2026-12-27-a-month-of-a-studio.md) plays each player with two phones.

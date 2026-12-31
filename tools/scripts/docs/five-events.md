# Five events that work

Each one is a template of the panel, with its settings, its tests, its picture, and its texts in English and Turkish. Choose one, change what it says and gives, check it and save it: [the way in seven pictures](designer.md).

| Event | English | Turkish |
|---|---|---|
| **Weekend offer** (`offer`)<br>A chest in the shop for an hour. In the second half it costs less. A player can buy it once. | ![A window with a chest: buy it for 400 coins?](pictures/event-offer-en.png) | ![The same in Turkish](pictures/event-offer-tr.png) |
| **Seven days of rewards** (`daily`)<br>One reward for each day on which the player comes, and the best one on the seventh. Who misses a day begins again, or goes on: you choose. | ![A window with a calendar: day 1 of 7, 50 gold](pictures/event-daily-en.png) | ![The same in Turkish](pictures/event-daily-tr.png) |
| **Wheel of fortune** (`wheel`)<br>One free turn a day. The player sees the chance of each prize before the turn. | ![A window with a wheel and the chances of five prizes](pictures/event-wheel-en.png) | ![The same in Turkish](pictures/event-wheel-tr.png) |
| **Questionnaire** (`questions`)<br>Up to ten questions with buttons, and a gift for the answers. Who closes it goes on with the same question the next time. | ![A window with a questionnaire: three short questions](pictures/event-questions-en.png) | ![The same in Turkish](pictures/event-questions-tr.png) |
| **Treasure hunt** (`hunt`)<br>One clue a day. The right place brings a find, and the last one the treasure. A clock counts down to the next clue. | ![A window with a map: a clue and three places](pictures/event-hunt-en.png) | ![The same in Turkish](pictures/event-hunt-tr.png) |

## And two for a game with more building blocks

| Event | English | Turkish |
|---|---|---|
| **Level race** (`race`)<br>Win so many levels while the event runs. The bar moves with each level, and at the end there is a reward. Half of the players see another title, and your statistics say which one works. | ![A window with a chest, a bar at 2 of 5, a clock and a button to play](pictures/event-race-en.png) | ![The same in Turkish](pictures/event-race-tr.png) |
| **Balloon** (`balloon`)<br>Once a day a balloon flies over the scene. Whoever touches it gets a reward, the same again for an ad, and a message on the phone a day later. | ![A balloon over the scene](pictures/event-balloon-en.png) | ![The same in Turkish](pictures/event-balloon-tr.png) |

The race needs a game with version 2 of the [building blocks](building-blocks.md), and the balloon one with version 3. An older game does not show them.

## What each one needs from your game

- **All:** the functions of [samples/scripts](../../../samples/scripts), and the pictures of [samples/scripts/pictures](../../../samples/scripts/pictures) in `Assets/Resources/events`. We drew them for this project, and `make.mjs` makes the PNG files of the SVG files. The sound `coins` and the effect `sparkle` are names: put your own there, or leave the field empty.
- **Names of things:** `NameOf` in your game says "50 gold" in the language of the player. In the test game they are fields of **Demo Game**.
- **The questionnaire** sends the answers to `/events/answers` of your server, as `{"id":"spring-questions","answers":[0,2,1]}`: the place of each button, counted from 0. Without a network it sends them the next time. It sends no name of the player.
- **A row of days forgives one day of UTC.** Whoever lives far from Greenwich and comes once on each day of their own can miss one of ours. The daily reward begins again after two missing days. A script of your own can count the player's days: `Math.floor((Date.now() + facts().minutesFromUtc * 60000) / 86400000)`. The template does not, for a player who sets another zone has the next day up to a day early, and who flies over the date line misses one.
- **Days** are those of UTC, by the clock that you give the script. With the clock of the device a player can turn it on: take the time of your server.

## The wheel is fair, and what that means

- **The game draws, not the script.** `giveDrawn` in `EventHost.cs` draws a number and gives the prize in one step. The script hears what came, and cannot draw again.
- **The chance is what the form says.** 40 shares of 100 are 40 %. A test draws 30,000 times and counts.
- **The player sees the chances first.** The form refuses a text without `{chances}`.
- **It costs nothing.** For a turn that costs money or things bought with it, many countries and both app stores have rules of their own. Ask somebody who knows them first.
- **A player can change what the device keeps,** and so turn again. When a prize is worth something, let your server draw: set `Draw`, and keep what `Save` gets on the server.

## What is not tried

These five did not run on a phone or in Unity yet. The sample *Event* of [the package](../../../unity/README.md#what-was-tried) did, but that is another and smaller one. The tests play each one from beginning to end on the host in C#, and on four engines.

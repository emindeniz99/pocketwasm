# The event demo in a real Unity

2027-01-01. [The demo](2026-12-31-a-demo-of-events.md) was written against a stand-in for Unity. Here it is in Unity 6000.6.7f1, as [the list for the Mac](../../unity/MAC.md#the-build-for-the-demo-page) says: in Chrome on a computer, in Chrome on a Moto G Play 2024, in Safari on an iPad.

![An offer, seven days, the wheel, an offer for a big spender](2027-01-01-the-event-demo-in-unity/windows.jpg)

**It works, and looks as the stand-in drew it.** Nothing is cut off and nothing stands in two lines. The pieces of the wheel have no gap, and it stops at the prize that the page names. The three windows fit at 390 x 340 points too.

## What was wrong

| | |
|---|---|
| **The project did not compile.** `DemoBuild.cs` used fields that are there only after `Prepare` | repaired |
| **13.3 MB in place of 8.2.** A project without `ProjectVersion.txt` is an old one for Unity, and gets its shop, its analytics and all modules | repaired |
| The module for asset bundles was missing | repaired |
| **Large letters were thin.** Unity's own font has no thick ones, and *Bold* adds one point of the screen at each size | repaired, `Thick.cs` |
| The light behind the flower stood out of its field | repaired |
| A title that was written while the keyboard was open stayed coarse behind it: Unity stretches the letters that it has | repaired |
| **A phone that had the last build did not start the new one,** "memory access out of bounds": its browser had kept the code for ten minutes and got the new data. All builds had the same names | repaired: the names come from what is in the files |
| **In Safari the game stood too low above the keyboard,** and a pull at the form threw the page back. Safari moves the page under the keyboard and tells `position: sticky` only a part of it | repaired: the page measures |
| The picture in the 2 % of the wheel was a few points large | gone, by a line in the script |

## The size

| | Goes over the network |
|---|---:|
| the games alone | 6.4 MB |
| both, stripping as Unity has it | 8.2 MB |
| **both, stripping High** | **7.7 MB** |

All five games and all of the event demo work with High, so that one is taken. The guess was 7 MB.

## How long until the offer is there

Seconds from the start of the page, its files from a computer in the same room:

| | The first time | Again |
|---|---:|---:|
| Chrome on a computer | 4 | 4 |
| Moto | 5.2 | 4.7 to 5.7 |
| iPad, without `https` | 5.5 | 5.2 |

**Two of them are the script, which waits that long on purpose,** and half a second is the flight of the window. The garden is there after 1 s on the computer and after 2.6 to 3.4 on the Moto. Unity's logo took 2.3 s more and is gone: Unity 6 lets everybody leave it out. Over a real network the first time takes as long as 7.7 MB take.

## Does the window follow the finger?

**Yes, each price is seen.** 90 prices in 90 frames gave 90 different pictures of the button on the computer and the Moto, 89 on the iPad.

| On the screen after, ms | Middle | Longest |
|---|---:|---:|
| Chrome on a computer | 7 | 10 |
| Moto | 13 to 23 | 57 |
| iPad | 25 | 30 |

A finger that pulls the price does not move the page, one beside it or up from it does. The pictures come at 60 a second on both.

## With the keyboard open

![The Moto, and a view as narrow as a phone on the iPad](2027-01-01-the-event-demo-in-unity/phones.jpg)

The game gets smaller and stays above the field. **The title in its window can be read, but it is the smallest thing there that matters:** letters of 11 points, where the field has 16.

## An endless loop

It is stopped after 20 million steps, and the game plays on with the script from before. The longest picture each time, six times:

| | ms |
|---|---:|
| Chrome on a computer | 73 to 109 |
| Moto | 391 to 437 |
| iPad, without `https` | 1,220 to 1,286 |

1,000 spins take 42, 139 and 401 ms. [Safari is slow without `https`](2026-12-31-the-games-in-a-real-unity.md#a-page-over-plain-http-is-slow-in-safari), so the iPad's numbers are to be taken again from the page that is online.

**Ten minutes with the page open** leave the Moto at 28 °C, as it was before.

## `windows.color` in the editor

Right on a text, a text of TextMeshPro, a picture and a button, also with half of it let through, and back to white. `red`, `#f80`, `#ff88zz` and an empty text give the script an error that says how a colour is written.

## Not tried

Firefox, which is not on this computer, and Safari on it. An iPhone. `test-events.mjs`, which needs Playwright: its points were gone through by a page that tests itself. Nobody from outside has looked at it.

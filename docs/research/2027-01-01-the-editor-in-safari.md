# The editor of the demo page in Safari

2027-01-01, <https://emindeniz99.github.io/pocketwasm/> at 8192d22d. Chrome 159 on a Mac with real keys. An iPad Pro 11" with an M5, on its side: Apple's web view in [an app](2027-01-01-the-editor-in-safari/Edit.swift) that opens **the keyboard of the system** and types through the call that a key makes, with [this script](2027-01-01-the-editor-in-safari/edit.js) on the page. Safari itself was opened for pictures only, for nobody could touch the screen.

**In Chrome all of it works. On the iPad it works too, but three things are hidden while the keyboard is open.** Two of them have one cause.

| On the iPad, with the keyboard | As it is | With the repair below |
|---|---|---|
| Page with scripts: the list after `game.` | **there, and not to be seen**, in both editors | seen |
| Games: the line below the editor that says the mistake | under the keyboard in 5 of 6 tries | seen in 18 of 18 |
| Games, editor of VS Code: the line that is written | under the keyboard in 2 of 3 places | seen in 9 of 9 |
| Games in a view of 402 points, as wide as a phone: the line that is written | under it after the first letters | seen |

## The cause and a repair

While its keyboard is open, Safari counts the scroll of the page in `visualViewport.offsetTop` too: `scrollY` 57, `offsetTop` 57 and `pageTop` 57 at once. `getBoundingClientRect` counts from what is seen already. So who adds `offsetTop` counts the scroll twice. **`pageTop - scrollY` is right in both ways of counting:** 0 here, and `offsetTop` where a browser does what the standard says.

1. `tools/scripts/panel/page/editor.js`, `seen`. CodeMirror takes the line for one that is off the screen and puts its list to -10,000:

   ```js
   const seen = () => { const v = visualViewport, left = v.pageLeft - scrollX, top = v.pageTop - scrollY; return { left, top, right: left + v.width, bottom: top + v.height } }
   ```

2. `tools/page/page/writer.js`, the end of the listener for `resize`. In the event itself Safari is still on its way (`scrollY` 435, then 0), and the page went 813 points up in place of 57 down. The same numbers a tenth of a second later are right. 100 ms, 300 ms and two frames all did it:

   ```js
   clearTimeout(settled)
   settled = setTimeout(() => {
     const { top, bottom } = parent.getBoundingClientRect(), from = v.pageTop - scrollY
     if (top < from || bottom > from + v.height) scrollBy(0, top - from)
     now.show(now.at)
   }, 100)
   ```

3. **Monaco's list is `position: fixed`,** and Safari fixes it to the beginning of the page. A `margin-top` of `offsetTop - (pageTop - scrollY)` on `.overflowingContentWidgets > *`, set anew after each scroll, brings it back. Not on `.overflowingOverlayWidgets`: the box with the explanation follows the list by itself. In the games the list was right then; on the page with scripts it still lay 11 points too high, over half of its line. Lists that are not fixed may be better, which was not tried.

All three were tried on the page as it is online, from outside. No file is changed.

![The list on the page with scripts: as it is, and repaired](2027-01-01-the-editor-in-safari/list.jpg)

![The line with the mistake: as it is, and repaired](2027-01-01-the-editor-in-safari/below.jpg)

## What works

| | Chrome | iPad |
|---|---|---|
| Suggestions after `stage.` in `arena.ts` | 0.2 s the first time, 0.1 in the editor of VS Code | 0.05 to 0.8 s |
| A wrong type in `arena.ts` | the line below says it after 0.3 s | the same |
| The switch to the editor of VS Code | 0.7 s the first time, and back | 0.4 to 1.4 s |
| All six tabs, in both editors | yes | yes |
| An endless loop in `weather.lua` and `quiz.js` | stopped, the game from before goes on | the same |
| Share | copies the address, 4,335 letters | puts it into the address; copying wants a finger |
| The shared link in a fresh browser | asks first, plays after *Play it*, and is still there after another tab | not tried |
| TypeScript on the page with scripts: *Run*, `game.`, a mistake | yes, in both editors | the list and the mistake; *Run* was not tried |

- **Safari does not zoom in** when the keyboard opens, and nothing is wider than the screen, at 1,408 and at 402 points.
- The keyboard takes 484 of 938 points. The editor gets lower by itself, and all is as before when the keyboard goes.
- **Memory:** a game alone 475 MB with the process for the graphics, with TypeScript 499, with the editor of VS Code too 504, after all six tabs 528.
- **It lives:** 90 seconds behind another app, and ten minutes on the screen. The game answers, and what was written is there.
- **The event panel in dark mode can be read,** in Safari itself.
- Light and dark: the page with scripts has both. The games are dark in both, by design as it seems.

## A small one in the games

A mistake shows as a red box in the game for some seconds. **It stays when the mistake is gone, and even over another game:** `board.lua` broken, then the tab `quiz.js`, and the box covers *Points*. `StageView.cs` only counts `messageTime` down. A new script that is right could set it to 0. That is C#, so it needs a new build, and it can wait for one.

## Not looked at

A finger. Safari with its own bars and the keyboard at once. The iPad upright, a small keyboard, one of Bluetooth. An iPhone: a view of 402 points on an iPad has the width and not the keyboard of one. Firefox.

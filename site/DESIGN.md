# The look: sky, hill and one gold cube

The pages stand in the world of the demo game ([how the look was chosen](../docs/design/drafts/README.md)): its sky at the top, its green hill below, white under it. At night it is the same hill after dark. All values are in [look.css](public/look/look.css), and nothing else sets a colour or a typeface.

**Logo.** The square of WebAssembly with its round notch is a pocket, and one gold cube drops in. It is the sign everywhere: the head, the tab, the avatar, the package. It has no face, no shadow and no fade. Around it stays room of half a cube. The files are in [logo](logo).

**One head and one body.** Each page has the same head, with the same five words at the same places, and [head.mjs](src/head.mjs) writes it. On a phone the words have a line of their own, and none of them is hidden. One page is different: the front page of a phone has one row with Docs and GitHub, for somebody who does not know yet what this is should not read five words first. Events, games and code each have a button there, in their part. Below it comes the sky with one sentence, the tool on a white card, and the hill with three notes: [band.mjs](src/band.mjs). Only the card differs from page to page, and the sun moves on a little from tab to tab. A guide has a low sky with its title and the search, and then white paper to read. Going from one page to the next, the head stands still and the rest fades. Light and dark are those of the reader's system, until somebody presses the button at the end of the head: [light.js](public/look/light.js). Colours are written once as `light-dark(day, night)`, and nothing asks `prefers-color-scheme`.

**The ground of a page is the sky.** Safari on an iPhone colours its bars like the ground, and shows it when one pulls a page beyond its ends; it does not look at `theme-color` since version 26. So the ground, the head and the foot have one and the same blue, without a fade, and the bars do not change while one scrolls. What is white paints itself.

**Colours, and what each one says**

| | |
|---|---|
| Gold | this changed: the value, the handle of the slider, the cube that hops, the full stop of a headline. The small cube at a tab says where one is |
| Green | press here to go on. One thick button in a part; the second one is white with a dark edge |
| Indigo, lilac on dark | the pocket, and the line around what a key has reached |
| A dark card | code that goes to a game. Where somebody writes, and in the guides, code is quiet, on a pale green |

Letters stand at 4.5 to 1 or more on what is behind them, and `test.mjs` measures it.

**Letters.** Rubik for titles and text, JetBrains Mono for code. Headlines are short and heavy, and the words below them plain.

**Tabs are for languages alone.** The same script in another language stands behind a tab at the top of its dark card, and nothing else of the front page is behind one. All texts lie above each other and the card is as high as the highest, so nothing moves.

**The cube moves when something was sent, and only then.** It hops from the form to the script to the phone in 0.9 seconds, and rests in the third pocket, which is then the logo. At the start it does that once by itself. For somebody who wants no motion nothing moves, and the values change at once.

**The mascot** is the cube with eyes that looks out of the pocket. It stands on the page for a wrong address and beside "Built with AI". It is never the logo.

**Pictures of the game are real,** out of the running demo. Drawn are only the sky, the sun, the clouds and the hills. Pictures are AVIF, and the film has a button that stops it.

**Not like this**

- gold for decoration or for a button, or a second colour for "changed"
- a face in the logo, or the mascot in the head, the tab or a guide
- a drawn screen of a game, or a number that nobody measured
- a second typeface for titles, or a shadow below something that one cannot use
- words hidden on a phone, or a part that one has to swipe sideways. Only a row of files or examples slides

# The website in Safari: what only Safari did

2027-01-01 and 2027-01-02, Safari 27.2 in the simulator of an iPhone 17 and on an iPad. All tests of the website run in Chromium, and these did not show there.

| What one saw | Cause | Now |
|---|---|---|
| a page without layout, minutes after a new version | `look/head.css` kept its name, GitHub Pages lets a browser keep each file for ten minutes, and the phone put the old one on the new page | each file that is no page has its content in its name, and the files of the last three builds stay online: `site/names.mjs`, tested by `site/back.mjs` |
| dark strips behind the clock and the buttons after *Full screen* and *Close* | Safari keeps the colour of what lay over the window for as long as that is drawn at all | the game is not drawn for two frames on *Close*: `tools/page/page/full.js` |
| Unity's window "An error occurred" on *Share* | Safari runs a script of its own there, its error reaches the page as "Script error." without a file, and Unity takes it for one of the game | `errorHandler` drops an error without a file |
| the icon on the home screen always opened the first game | Safari asks for one web app manifest for each load of a page, the first that it sees | no manifest on iPhone and iPad: title, name and address of the page say it. Others get the manifest of the open game |
| the page went up by a third of the screen when one opened folded lines. Chromium does it too | browsers hold still what stands below | `overflow-anchor: none` for the front page, with a test |

**Still so:** on the page of the events the strip behind the clock stays a little darker after *Close*, until one scrolls. A tab that was opened in light and comes back in dark blinks light blue for 0.05 seconds.

A script that loaded a page again when one of its files was gone was written and taken out on the same day: with names by content nobody needs it, and it could take away what somebody wrote.
